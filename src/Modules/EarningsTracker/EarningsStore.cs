using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;

namespace StreamTools.Modules.EarningsTracker
{
    public sealed class EarningsStore
    {
        public const string FileName = "earnings_tracker.json";

        private static readonly object FileLock = new object();
        private static string cachedPath;
        private static DateTime cachedWriteUtc;
        private static long cachedLength;
        private static EarningsData cachedData;

        private readonly string path;

        public EarningsStore(string path)
        {
            this.path = path;
        }

        public static string GetDefaultPath(string dataFolder)
        {
            return Path.Combine(dataFolder, FileName);
        }

        public EarningsData Load()
        {
            lock (FileLock)
            {
                return ReadLocked().Clone();
            }
        }

        public EarningsSettings LoadSettings()
        {
            lock (FileLock)
            {
                return ReadLocked().Settings.Clone();
            }
        }

        public void SaveSettings(EarningsSettings settings)
        {
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));

            var copy = settings.Clone();
            copy.Normalize();

            lock (FileLock)
            {
                var data = ReadLocked();
                data.Settings = copy;
                WriteLocked(data);
            }
        }

        public bool RemoveAlias(string aliasKey)
        {
            string normalized = EarningsMonth.NormalizeName(aliasKey);
            if (string.IsNullOrEmpty(normalized))
                return false;

            lock (FileLock)
            {
                var data = ReadLocked();
                if (!data.Settings.ViewerAliases.Remove(normalized))
                    return false;

                WriteLocked(data);
                return true;
            }
        }

        public bool Record(IncomingEarning incoming)
        {
            if (incoming == null)
                throw new ArgumentNullException(nameof(incoming));

            DateTimeOffset timestamp = incoming.At == default(DateTimeOffset)
                ? DateTimeOffset.UtcNow
                : incoming.At;

            string monthKey = EarningsMonth.FromTimestamp(timestamp);
            string platform = EarningsPlatform.Normalize(incoming.Platform);
            string kind = string.IsNullOrWhiteSpace(incoming.Kind) ? EarningsEventKind.Sub : incoming.Kind.Trim();
            string tier = string.IsNullOrWhiteSpace(incoming.Tier)
                ? ""
                : EarningsTier.Normalize(platform, incoming.Tier);

            if (string.Equals(kind, EarningsEventKind.Sub, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(kind, EarningsEventKind.Resub, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(kind, EarningsEventKind.GiftedSub, StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(tier))
                    tier = EarningsTier.Normalize(platform, "");
                if (incoming.Quantity <= 0)
                    incoming.Quantity = 1;
            }
            else if (string.Equals(kind, EarningsEventKind.Bits, StringComparison.OrdinalIgnoreCase))
            {
                if (incoming.Bits <= 0) return false;
            }
            else if (string.Equals(kind, EarningsEventKind.Kicks, StringComparison.OrdinalIgnoreCase))
            {
                if (incoming.Kicks <= 0) return false;
            }
            else if (string.Equals(kind, EarningsEventKind.Donation, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(kind, EarningsEventKind.SuperChat, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(kind, EarningsEventKind.SuperSticker, StringComparison.OrdinalIgnoreCase))
            {
                if (incoming.Amount <= 0m) return false;
            }

            string rawDisplay = (incoming.DisplayName ?? "").Trim();
            string rawLogin = (incoming.UserLogin ?? "").Trim();
            string rawUserId = (incoming.UserId ?? "").Trim();
            bool isAnon = incoming.IsAnonymous ||
                (string.IsNullOrWhiteSpace(rawDisplay) && string.IsNullOrWhiteSpace(rawLogin));

            string effectiveDisplayName = isAnon
                ? "Anonymous"
                : (!string.IsNullOrWhiteSpace(rawDisplay) ? rawDisplay : rawLogin);

            string dedupKey = (incoming.DedupKey ?? "").Trim();

            var ev = new EarningEventRecord
            {
                Id = Guid.NewGuid().ToString("N"),
                At = timestamp,
                Platform = platform,
                Kind = kind,
                Tier = tier,
                Quantity = incoming.Quantity,
                Bits = incoming.Bits,
                Kicks = incoming.Kicks,
                Amount = incoming.Amount,
                Currency = string.IsNullOrWhiteSpace(incoming.Currency) ? "" : incoming.Currency.Trim().ToUpperInvariant(),
                Note = (incoming.Note ?? "").Trim(),
                SourceUserName = effectiveDisplayName,
                SourceUserId = isAnon ? "" : rawUserId,
                DedupKey = dedupKey
            };
            ev.Normalize();

            lock (FileLock)
            {
                var data = ReadLocked();
                var monthEntries = data.Entries
                    .Where(e => string.Equals(e.MonthKey, monthKey, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (IsDuplicateEvent(monthEntries, ev))
                    return false;

                var candidateNames = BuildCandidateNames(data.Settings, isAnon, rawDisplay, rawLogin);
                ViewerEarningEntry matched = FindMatchingEntry(
                    monthEntries,
                    data.Settings,
                    platform,
                    isAnon ? "" : rawUserId,
                    candidateNames,
                    isAnon);

                if (matched != null)
                {
                    bool wasDonationOnly = matched.IsUnmatchedDonation;

                    matched.AddPlatform(platform);
                    if (!isAnon)
                    {
                        if (EarningsPlatform.IsStreamingPlatform(platform) && !string.IsNullOrWhiteSpace(rawUserId))
                            matched.SetPlatformUserId(platform, rawUserId);

                        matched.AddNormalizedName(rawDisplay);
                        matched.AddNormalizedName(rawLogin);

                        if (string.IsNullOrWhiteSpace(matched.DisplayName) ||
                            (wasDonationOnly && EarningsPlatform.IsStreamingPlatform(platform) && !string.IsNullOrWhiteSpace(effectiveDisplayName)))
                        {
                            matched.DisplayName = effectiveDisplayName;
                        }
                    }

                    matched.Events.Add(ev);
                    matched.RecalculateFromEvents();
                }
                else
                {
                    string displayName = ResolvePreferredDisplayName(data.Settings, isAnon, effectiveDisplayName, rawLogin);
                    var created = new ViewerEarningEntry
                    {
                        Id = Guid.NewGuid().ToString("N"),
                        MonthKey = monthKey,
                        DisplayName = displayName,
                        CreatedPlatform = platform,
                        FirstAt = timestamp,
                        LastAt = timestamp
                    };

                    created.AddPlatform(platform);
                    if (isAnon)
                    {
                        created.AddNormalizedName("Anonymous");
                    }
                    else
                    {
                        created.AddNormalizedName(displayName);
                        created.AddNormalizedName(rawDisplay);
                        created.AddNormalizedName(rawLogin);
                        if (EarningsPlatform.IsStreamingPlatform(platform) && !string.IsNullOrWhiteSpace(rawUserId))
                            created.SetPlatformUserId(platform, rawUserId);
                    }

                    created.Events.Add(ev);
                    created.RecalculateFromEvents();
                    data.Entries.Add(created);
                }

                WriteLocked(data);
                return true;
            }
        }

        public bool MergeEntries(string sourceEntryId, string targetEntryId, bool rememberAlias)
        {
            if (string.IsNullOrWhiteSpace(sourceEntryId) || string.IsNullOrWhiteSpace(targetEntryId))
                throw new InvalidOperationException("Select both a source and a target viewer entry to merge.");

            if (string.Equals(sourceEntryId, targetEntryId, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Cannot merge a viewer entry into itself.");

            lock (FileLock)
            {
                var data = ReadLocked();
                var source = data.Entries.FirstOrDefault(e => string.Equals(e.Id, sourceEntryId, StringComparison.OrdinalIgnoreCase));
                var target = data.Entries.FirstOrDefault(e => string.Equals(e.Id, targetEntryId, StringComparison.OrdinalIgnoreCase));

                if (source == null || target == null)
                    throw new InvalidOperationException("One of the selected viewer entries no longer exists. Click Refresh and try again.");

                if (!string.Equals(source.MonthKey, target.MonthKey, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Entries can only be merged within the same month.");

                foreach (var kv in source.PlatformUserIds)
                {
                    if (!target.PlatformUserIds.ContainsKey(kv.Key) && !string.IsNullOrWhiteSpace(kv.Value))
                        target.SetPlatformUserId(kv.Key, kv.Value);
                }

                foreach (var p in source.Platforms)
                    target.AddPlatform(p);

                foreach (var name in source.NormalizedNames)
                    target.AddNormalizedName(name);
                target.AddNormalizedName(source.DisplayName);

                if (rememberAlias)
                {
                    string targetNorm = EarningsMonth.NormalizeName(target.DisplayName);
                    var aliasCandidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    string sourceDisplayNorm = EarningsMonth.NormalizeName(source.DisplayName);
                    if (!string.IsNullOrEmpty(sourceDisplayNorm))
                        aliasCandidates.Add(sourceDisplayNorm);

                    foreach (var name in source.NormalizedNames)
                    {
                        string norm = EarningsMonth.NormalizeName(name);
                        if (!string.IsNullOrEmpty(norm))
                            aliasCandidates.Add(norm);
                    }

                    foreach (var alias in aliasCandidates)
                    {
                        if (string.Equals(alias, "anonymous", StringComparison.OrdinalIgnoreCase)) continue;
                        if (string.Equals(alias, targetNorm, StringComparison.OrdinalIgnoreCase)) continue;
                        data.Settings.ViewerAliases[alias] = target.DisplayName;
                    }
                }

                foreach (var ev in source.Events)
                    target.Events.Add(ev.Clone());

                target.RecalculateFromEvents();
                data.Entries.Remove(source);

                WriteLocked(data);
                return true;
            }
        }

        public bool DeleteEvent(string entryId, string eventId)
        {
            if (string.IsNullOrWhiteSpace(entryId) || string.IsNullOrWhiteSpace(eventId))
                return false;

            lock (FileLock)
            {
                var data = ReadLocked();
                var entry = data.Entries.FirstOrDefault(e => string.Equals(e.Id, entryId, StringComparison.OrdinalIgnoreCase));
                if (entry == null)
                    return false;

                int removed = entry.Events.RemoveAll(ev => string.Equals(ev.Id, eventId, StringComparison.OrdinalIgnoreCase));
                if (removed == 0)
                    return false;

                if (entry.Events.Count == 0)
                    data.Entries.Remove(entry);
                else
                    entry.RecalculateFromEvents();

                WriteLocked(data);
                return true;
            }
        }

        public bool DeleteEntry(string entryId)
        {
            if (string.IsNullOrWhiteSpace(entryId))
                return false;

            lock (FileLock)
            {
                var data = ReadLocked();
                int removed = data.Entries.RemoveAll(e => string.Equals(e.Id, entryId, StringComparison.OrdinalIgnoreCase));
                if (removed == 0)
                    return false;

                WriteLocked(data);
                return true;
            }
        }

        public static List<string> GetAvailableMonthKeys(IEnumerable<ViewerEarningEntry> entries)
        {
            if (entries == null)
                return new List<string>();

            return entries
                .Where(e => e != null && !string.IsNullOrWhiteSpace(e.MonthKey))
                .Select(e => e.MonthKey.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(k => k, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static List<ViewerEarningEntry> BuildAllTimeRollup(IEnumerable<ViewerEarningEntry> entries, EarningsSettings settings)
        {
            var rollup = new List<ViewerEarningEntry>();
            if (entries == null)
                return rollup;

            var ordered = entries
                .Where(e => e != null)
                .OrderBy(e => e.FirstAt)
                .ToList();

            foreach (var source in ordered)
            {
                bool isAnon = source.NormalizedNames.Any(n => string.Equals(n, "anonymous", StringComparison.OrdinalIgnoreCase));
                var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var n in source.NormalizedNames)
                    AddCandidateAndAlias(candidates, settings, n);
                AddCandidateAndAlias(candidates, settings, source.DisplayName);

                ViewerEarningEntry target = null;
                if (!isAnon && source.PlatformUserIds != null)
                {
                    foreach (var kv in source.PlatformUserIds)
                    {
                        target = rollup.FirstOrDefault(r =>
                        {
                            string existingId;
                            return r.PlatformUserIds.TryGetValue(kv.Key, out existingId) &&
                                string.Equals(existingId, kv.Value, StringComparison.OrdinalIgnoreCase);
                        });
                        if (target != null) break;
                    }
                }

                if (target == null)
                {
                    target = rollup.FirstOrDefault(r =>
                    {
                        bool rAnon = r.NormalizedNames.Any(n => string.Equals(n, "anonymous", StringComparison.OrdinalIgnoreCase));
                        if (isAnon != rAnon) return false;
                        if (isAnon) return true;
                        return r.NormalizedNames.Any(n => candidates.Contains(n));
                    });
                }

                if (target == null)
                {
                    var clone = source.Clone();
                    clone.MonthKey = "ALL";
                    rollup.Add(clone);
                }
                else
                {
                    foreach (var kv in source.PlatformUserIds)
                        target.SetPlatformUserId(kv.Key, kv.Value);
                    foreach (var p in source.Platforms)
                        target.AddPlatform(p);
                    foreach (var n in source.NormalizedNames)
                        target.AddNormalizedName(n);
                    foreach (var ev in source.Events)
                        target.Events.Add(ev.Clone());
                    target.RecalculateFromEvents();
                }
            }

            return rollup;
        }

        private static bool IsDuplicateEvent(IList<ViewerEarningEntry> monthEntries, EarningEventRecord incoming)
        {
            if (monthEntries == null || monthEntries.Count == 0)
                return false;

            if (!string.IsNullOrEmpty(incoming.DedupKey))
            {
                foreach (var entry in monthEntries)
                {
                    if (entry.Events.Any(previous =>
                        !string.IsNullOrEmpty(previous.DedupKey) &&
                        string.Equals(previous.DedupKey, incoming.DedupKey, StringComparison.OrdinalIgnoreCase)))
                    {
                        return true;
                    }
                }
            }

            // Secondary protection against duplicate webhook delivery (e.g., Streamlabs/StreamElements firing twice)
            bool isDonation = string.Equals(incoming.Kind, EarningsEventKind.Donation, StringComparison.OrdinalIgnoreCase);
            double windowSeconds = isDonation ? 10.0 : 2.0;

            foreach (var entry in monthEntries)
            {
                foreach (var previous in entry.Events)
                {
                    if (!string.Equals(previous.Platform, incoming.Platform, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!string.Equals(previous.Kind, incoming.Kind, StringComparison.OrdinalIgnoreCase)) continue;
                    if (Math.Abs((previous.At - incoming.At).TotalSeconds) > windowSeconds) continue;
                    if (!string.Equals(EarningsMonth.NormalizeName(previous.SourceUserName), EarningsMonth.NormalizeName(incoming.SourceUserName), StringComparison.OrdinalIgnoreCase)) continue;
                    if (!string.Equals(previous.Tier, incoming.Tier, StringComparison.OrdinalIgnoreCase)) continue;
                    if (previous.Quantity != incoming.Quantity) continue;
                    if (previous.Bits != incoming.Bits) continue;
                    if (previous.Kicks != incoming.Kicks) continue;
                    if (previous.Amount != incoming.Amount) continue;
                    if (!string.Equals(previous.Currency, incoming.Currency, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!string.Equals(previous.Note, incoming.Note, StringComparison.OrdinalIgnoreCase)) continue;

                    return true;
                }
            }

            return false;
        }

        private static HashSet<string> BuildCandidateNames(
            EarningsSettings settings,
            bool isAnon,
            string displayName,
            string userLogin)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (isAnon)
            {
                set.Add("anonymous");
                return set;
            }

            AddCandidateAndAlias(set, settings, displayName);
            AddCandidateAndAlias(set, settings, userLogin);
            return set;
        }

        private static void AddCandidateAndAlias(HashSet<string> set, EarningsSettings settings, string rawName)
        {
            string normalized = EarningsMonth.NormalizeName(rawName);
            if (string.IsNullOrEmpty(normalized))
                return;

            set.Add(normalized);

            if (settings != null && settings.ViewerAliases != null)
            {
                string mapped;
                if (settings.ViewerAliases.TryGetValue(normalized, out mapped))
                {
                    string mappedNorm = EarningsMonth.NormalizeName(mapped);
                    if (!string.IsNullOrEmpty(mappedNorm))
                        set.Add(mappedNorm);
                }

                // Also add any alias keys that map TO this canonical name
                foreach (var kv in settings.ViewerAliases)
                {
                    if (string.Equals(EarningsMonth.NormalizeName(kv.Value), normalized, StringComparison.OrdinalIgnoreCase))
                    {
                        string keyNorm = EarningsMonth.NormalizeName(kv.Key);
                        if (!string.IsNullOrEmpty(keyNorm))
                            set.Add(keyNorm);
                    }
                }
            }
        }

        private static string ResolvePreferredDisplayName(
            EarningsSettings settings,
            bool isAnon,
            string displayName,
            string userLogin)
        {
            if (isAnon)
                return "Anonymous";

            if (settings != null && settings.ViewerAliases != null)
            {
                string normDisplay = EarningsMonth.NormalizeName(displayName);
                string mapped;
                if (!string.IsNullOrEmpty(normDisplay) && settings.ViewerAliases.TryGetValue(normDisplay, out mapped) && !string.IsNullOrWhiteSpace(mapped))
                    return mapped.Trim();

                string normLogin = EarningsMonth.NormalizeName(userLogin);
                if (!string.IsNullOrEmpty(normLogin) && settings.ViewerAliases.TryGetValue(normLogin, out mapped) && !string.IsNullOrWhiteSpace(mapped))
                    return mapped.Trim();
            }

            return displayName;
        }

        private static ViewerEarningEntry FindMatchingEntry(
            IList<ViewerEarningEntry> monthEntries,
            EarningsSettings settings,
            string platform,
            string userId,
            HashSet<string> candidateNames,
            bool isAnon)
        {
            if (monthEntries == null || monthEntries.Count == 0)
                return null;

            if (isAnon)
            {
                return monthEntries.FirstOrDefault(e =>
                    e.NormalizedNames.Any(n => string.Equals(n, "anonymous", StringComparison.OrdinalIgnoreCase)));
            }

            // 1. Exact platform + UserId match (handles display name changes on Twitch/Kick/YouTube)
            if (EarningsPlatform.IsStreamingPlatform(platform) && !string.IsNullOrWhiteSpace(userId))
            {
                string trimmedId = userId.Trim();
                var byId = monthEntries.FirstOrDefault(e =>
                {
                    string existingId;
                    return e.PlatformUserIds.TryGetValue(platform, out existingId) &&
                        string.Equals(existingId, trimmedId, StringComparison.OrdinalIgnoreCase);
                });
                if (byId != null)
                    return byId;
            }

            // 2. Cross-platform & donation username/alias match (case-insensitive)
            var nameMatches = monthEntries.Where(e =>
            {
                if (e.NormalizedNames.Any(n => string.Equals(n, "anonymous", StringComparison.OrdinalIgnoreCase)))
                    return false;

                if (e.NormalizedNames.Any(n => candidateNames.Contains(n)))
                    return true;

                string entryDisplayNorm = EarningsMonth.NormalizeName(e.DisplayName);
                if (!string.IsNullOrEmpty(entryDisplayNorm) && candidateNames.Contains(entryDisplayNorm))
                    return true;

                if (settings != null && settings.ViewerAliases != null)
                {
                    foreach (var n in e.NormalizedNames)
                    {
                        string mapped;
                        if (settings.ViewerAliases.TryGetValue(n, out mapped) &&
                            candidateNames.Contains(EarningsMonth.NormalizeName(mapped)))
                        {
                            return true;
                        }
                    }
                }

                return false;
            })
            .OrderBy(e => e.IsUnmatchedDonation ? 1 : 0)
            .ThenBy(e => e.FirstAt)
            .ToList();

            return nameMatches.FirstOrDefault();
        }

        private EarningsData ReadLocked()
        {
            if (!File.Exists(path))
            {
                if (string.Equals(cachedPath, path, StringComparison.OrdinalIgnoreCase))
                {
                    cachedData = null;
                    cachedPath = null;
                }
                return new EarningsData();
            }

            var info = new FileInfo(path);
            if (cachedData != null &&
                string.Equals(cachedPath, path, StringComparison.OrdinalIgnoreCase) &&
                cachedWriteUtc == info.LastWriteTimeUtc &&
                cachedLength == info.Length)
            {
                return cachedData.Clone();
            }

            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
                return new EarningsData();

            try
            {
                var data = JsonConvert.DeserializeObject<EarningsData>(json);
                if (data == null)
                    throw new JsonException("Expected a JSON object for Earnings Tracker data.");

                data.Normalize();

                cachedPath = path;
                cachedWriteUtc = info.LastWriteTimeUtc;
                cachedLength = info.Length;
                cachedData = data.Clone();

                return data;
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException(
                    "Cannot read " + FileName + ". History has not been changed. " +
                    "Fix the file or restore its .bak backup, then click Refresh.", ex);
            }
        }

        private void WriteLocked(EarningsData data)
        {
            data.Normalize();
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                string serialized = JsonConvert.SerializeObject(data, Formatting.Indented);
                File.WriteAllText(temporary, serialized, new UTF8Encoding(false));
                if (File.Exists(path))
                    File.Replace(temporary, path, path + ".bak");
                else
                    File.Move(temporary, path);

                var info = new FileInfo(path);
                cachedPath = path;
                cachedWriteUtc = info.LastWriteTimeUtc;
                cachedLength = info.Length;
                cachedData = data.Clone();
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }
    }
}
