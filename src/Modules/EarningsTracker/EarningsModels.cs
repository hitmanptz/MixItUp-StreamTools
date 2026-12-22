using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Newtonsoft.Json;

namespace StreamTools.Modules.EarningsTracker
{
    public static class EarningsPlatform
    {
        public const string Twitch = "Twitch";
        public const string Kick = "Kick";
        public const string YouTube = "YouTube";
        public const string Streamlabs = "Streamlabs";
        public const string StreamElements = "StreamElements";
        public const string Kofi = "Ko-fi";
        public const string Patreon = "Patreon";
        public const string Manual = "Manual";

        public static bool IsDonationPlatform(string platform)
        {
            return string.Equals(platform, Streamlabs, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(platform, StreamElements, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(platform, Kofi, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(platform, Patreon, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsStreamingPlatform(string platform)
        {
            return string.Equals(platform, Twitch, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(platform, Kick, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(platform, YouTube, StringComparison.OrdinalIgnoreCase);
        }

        public static string Normalize(string platform)
        {
            if (string.IsNullOrWhiteSpace(platform))
                return Manual;

            string trimmed = platform.Trim();
            if (string.Equals(trimmed, Twitch, StringComparison.OrdinalIgnoreCase)) return Twitch;
            if (string.Equals(trimmed, Kick, StringComparison.OrdinalIgnoreCase)) return Kick;
            if (string.Equals(trimmed, YouTube, StringComparison.OrdinalIgnoreCase)) return YouTube;
            if (string.Equals(trimmed, Streamlabs, StringComparison.OrdinalIgnoreCase)) return Streamlabs;
            if (string.Equals(trimmed, StreamElements, StringComparison.OrdinalIgnoreCase)) return StreamElements;
            if (string.Equals(trimmed, Kofi, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "kofi", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, "ko_fi", StringComparison.OrdinalIgnoreCase)) return Kofi;
            if (string.Equals(trimmed, Patreon, StringComparison.OrdinalIgnoreCase)) return Patreon;
            if (string.Equals(trimmed, Manual, StringComparison.OrdinalIgnoreCase)) return Manual;
            return trimmed;
        }
    }

    public static class EarningsEventKind
    {
        public const string Sub = "Sub";
        public const string Resub = "Resub";
        public const string GiftedSub = "GiftedSub";
        public const string Bits = "Bits";
        public const string Kicks = "Kicks";
        public const string Donation = "Donation";
        public const string SuperChat = "SuperChat";
        public const string SuperSticker = "SuperSticker";
    }

    public static class EarningsTier
    {
        public const string Prime = "Prime";
        public const string Tier1 = "Tier 1";
        public const string Tier2 = "Tier 2";
        public const string Tier3 = "Tier 3";
        public const string KickSub = "Kick Sub";
        public const string YouTubeMember = "YT Member";
        public const string KofiSub = "Ko-fi Sub";
        public const string PatreonTier = "Patreon";

        public static string Normalize(string platform, string rawTier)
        {
            string normalizedPlatform = EarningsPlatform.Normalize(platform);
            string raw = (rawTier ?? "").Trim();

            if (string.Equals(normalizedPlatform, EarningsPlatform.Twitch, StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(raw))
                    return Tier1;

                string lower = raw.ToLowerInvariant().Replace("_", " ").Replace("-", " ").Trim();
                if (lower.IndexOf("prime", StringComparison.Ordinal) >= 0)
                    return Prime;
                if (lower == "3" || lower == "3000" || lower.IndexOf("tier 3", StringComparison.Ordinal) >= 0 || lower == "tier3" || lower == "t3")
                    return Tier3;
                if (lower == "2" || lower == "2000" || lower.IndexOf("tier 2", StringComparison.Ordinal) >= 0 || lower == "tier2" || lower == "t2")
                    return Tier2;
                if (lower == "1" || lower == "1000" || lower.IndexOf("tier 1", StringComparison.Ordinal) >= 0 || lower == "tier1" || lower == "t1")
                    return Tier1;
                return raw;
            }

            if (string.Equals(normalizedPlatform, EarningsPlatform.Kick, StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(raw) || string.Equals(raw, "tier 1", StringComparison.OrdinalIgnoreCase) || raw == "1")
                    return KickSub;
                if (raw.StartsWith("Kick", StringComparison.OrdinalIgnoreCase))
                    return raw;
                return "Kick " + raw;
            }

            if (string.Equals(normalizedPlatform, EarningsPlatform.YouTube, StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(raw))
                    return YouTubeMember;
                if (raw.StartsWith("YT:", StringComparison.OrdinalIgnoreCase) ||
                    raw.StartsWith("YT ", StringComparison.OrdinalIgnoreCase) ||
                    raw.StartsWith("YouTube", StringComparison.OrdinalIgnoreCase))
                    return raw;
                return "YT: " + raw;
            }

            if (string.Equals(normalizedPlatform, EarningsPlatform.Kofi, StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(raw))
                    return KofiSub;
                if (raw.StartsWith("Ko-fi", StringComparison.OrdinalIgnoreCase) ||
                    raw.StartsWith("Kofi", StringComparison.OrdinalIgnoreCase))
                    return raw;
                int numericTier;
                if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out numericTier))
                    return "Ko-fi Tier " + numericTier;
                return "Ko-fi: " + raw;
            }

            if (string.Equals(normalizedPlatform, EarningsPlatform.Patreon, StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(raw))
                    return PatreonTier;
                if (raw.StartsWith("Patreon", StringComparison.OrdinalIgnoreCase))
                    return raw;
                return "Patreon: " + raw;
            }

            return string.IsNullOrWhiteSpace(raw) ? Tier1 : raw;
        }
    }

    public static class EarningsMonth
    {
        public static string FromTimestamp(DateTimeOffset at)
        {
            return at.ToLocalTime().ToString("yyyy-MM", CultureInfo.InvariantCulture);
        }

        public static string CurrentMonthKey(DateTimeOffset? now = null)
        {
            return FromTimestamp(now ?? DateTimeOffset.UtcNow);
        }

        public static string FormatMonthLabel(string monthKey)
        {
            DateTime parsed;
            if (!TryParseMonthKey(monthKey, out parsed))
                return monthKey ?? "";

            return parsed.ToString("MMMM 'of' yyyy", CultureInfo.InvariantCulture);
        }

        public static bool TryParseMonthKey(string monthKey, out DateTime parsed)
        {
            return DateTime.TryParseExact(
                (monthKey ?? "").Trim(),
                "yyyy-MM",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out parsed);
        }

        public static string NormalizeName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "";

            string trimmed = name.Trim();
            while (trimmed.StartsWith("@", StringComparison.Ordinal))
                trimmed = trimmed.Substring(1).Trim();

            return trimmed.ToLowerInvariant();
        }
    }

    public sealed class EarningEventRecord
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("at")]
        public DateTimeOffset At { get; set; }

        [JsonProperty("platform")]
        public string Platform { get; set; }

        [JsonProperty("kind")]
        public string Kind { get; set; }

        [JsonProperty("tier")]
        public string Tier { get; set; }

        [JsonProperty("quantity")]
        public int Quantity { get; set; }

        [JsonProperty("bits")]
        public long Bits { get; set; }

        [JsonProperty("kicks")]
        public long Kicks { get; set; }

        [JsonProperty("amount")]
        public decimal Amount { get; set; }

        [JsonProperty("currency")]
        public string Currency { get; set; }

        [JsonProperty("note")]
        public string Note { get; set; }

        [JsonProperty("sourceUserName")]
        public string SourceUserName { get; set; }

        [JsonProperty("sourceUserId")]
        public string SourceUserId { get; set; }

        [JsonProperty("dedupKey")]
        public string DedupKey { get; set; }

        public EarningEventRecord()
        {
            Id = Guid.NewGuid().ToString("N");
            Platform = EarningsPlatform.Manual;
            Kind = EarningsEventKind.Sub;
            Tier = "";
            Currency = "";
            Note = "";
            SourceUserName = "";
            SourceUserId = "";
            DedupKey = "";
        }

        public void Normalize()
        {
            if (string.IsNullOrWhiteSpace(Id))
                Id = Guid.NewGuid().ToString("N");
            Platform = EarningsPlatform.Normalize(Platform);
            Kind = string.IsNullOrWhiteSpace(Kind) ? EarningsEventKind.Sub : Kind.Trim();
            Tier = (Tier ?? "").Trim();
            if (Quantity < 0) Quantity = 0;
            if (Bits < 0) Bits = 0;
            if (Kicks < 0) Kicks = 0;
            if (Amount < 0m) Amount = 0m;
            Currency = string.IsNullOrWhiteSpace(Currency) ? "" : Currency.Trim().ToUpperInvariant();
            Note = (Note ?? "").Trim();
            SourceUserName = (SourceUserName ?? "").Trim();
            SourceUserId = (SourceUserId ?? "").Trim();
            DedupKey = (DedupKey ?? "").Trim();
        }

        public EarningEventRecord Clone()
        {
            return new EarningEventRecord
            {
                Id = Id ?? "",
                At = At,
                Platform = Platform ?? "",
                Kind = Kind ?? "",
                Tier = Tier ?? "",
                Quantity = Quantity,
                Bits = Bits,
                Kicks = Kicks,
                Amount = Amount,
                Currency = Currency ?? "",
                Note = Note ?? "",
                SourceUserName = SourceUserName ?? "",
                SourceUserId = SourceUserId ?? "",
                DedupKey = DedupKey ?? ""
            };
        }
    }

    public sealed class ViewerEarningEntry
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("monthKey")]
        public string MonthKey { get; set; }

        [JsonProperty("displayName")]
        public string DisplayName { get; set; }

        [JsonProperty("normalizedNames")]
        public List<string> NormalizedNames { get; set; }

        [JsonProperty("platformUserIds")]
        public Dictionary<string, string> PlatformUserIds { get; set; }

        [JsonProperty("createdPlatform")]
        public string CreatedPlatform { get; set; }

        [JsonProperty("platforms")]
        public List<string> Platforms { get; set; }

        [JsonProperty("subsByTier")]
        public Dictionary<string, int> SubsByTier { get; set; }

        [JsonProperty("resubsByTier")]
        public Dictionary<string, int> ResubsByTier { get; set; }

        [JsonProperty("giftedSubsByTier")]
        public Dictionary<string, int> GiftedSubsByTier { get; set; }

        [JsonProperty("bits")]
        public long Bits { get; set; }

        [JsonProperty("kicks")]
        public long Kicks { get; set; }

        [JsonProperty("donationsByCurrency")]
        public Dictionary<string, decimal> DonationsByCurrency { get; set; }

        [JsonProperty("superChatsByCurrency")]
        public Dictionary<string, decimal> SuperChatsByCurrency { get; set; }

        [JsonProperty("donationCount")]
        public int DonationCount { get; set; }

        [JsonProperty("superChatCount")]
        public int SuperChatCount { get; set; }

        [JsonProperty("firstAt")]
        public DateTimeOffset FirstAt { get; set; }

        [JsonProperty("lastAt")]
        public DateTimeOffset LastAt { get; set; }

        [JsonProperty("events")]
        public List<EarningEventRecord> Events { get; set; }

        public ViewerEarningEntry()
        {
            Id = Guid.NewGuid().ToString("N");
            MonthKey = "";
            DisplayName = "";
            NormalizedNames = new List<string>();
            PlatformUserIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            CreatedPlatform = EarningsPlatform.Manual;
            Platforms = new List<string>();
            SubsByTier = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            ResubsByTier = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            GiftedSubsByTier = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            DonationsByCurrency = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            SuperChatsByCurrency = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            Events = new List<EarningEventRecord>();
        }

        [JsonIgnore]
        public int TotalSelfSubs
        {
            get
            {
                return (SubsByTier == null ? 0 : SubsByTier.Values.Sum()) +
                    (ResubsByTier == null ? 0 : ResubsByTier.Values.Sum());
            }
        }

        [JsonIgnore]
        public int TotalGiftedSubs
        {
            get { return GiftedSubsByTier == null ? 0 : GiftedSubsByTier.Values.Sum(); }
        }

        [JsonIgnore]
        public bool IsUnmatchedDonation
        {
            get
            {
                if (Platforms == null || Platforms.Count == 0)
                    return EarningsPlatform.IsDonationPlatform(CreatedPlatform);

                bool hasDonation = Platforms.Any(EarningsPlatform.IsDonationPlatform);
                bool hasStreaming = Platforms.Any(EarningsPlatform.IsStreamingPlatform);
                return hasDonation && !hasStreaming;
            }
        }

        [JsonIgnore]
        public string PlatformsDisplay
        {
            get
            {
                if (Platforms == null || Platforms.Count == 0)
                    return CreatedPlatform ?? "";
                return string.Join(" + ", Platforms);
            }
        }

        public void AddNormalizedName(string rawName)
        {
            string normalized = EarningsMonth.NormalizeName(rawName);
            if (string.IsNullOrEmpty(normalized))
                return;

            if (NormalizedNames == null)
                NormalizedNames = new List<string>();

            if (!NormalizedNames.Any(n => string.Equals(n, normalized, StringComparison.OrdinalIgnoreCase)))
                NormalizedNames.Add(normalized);
        }

        public void AddPlatform(string platform)
        {
            string normalized = EarningsPlatform.Normalize(platform);
            if (string.IsNullOrWhiteSpace(CreatedPlatform))
                CreatedPlatform = normalized;

            if (Platforms == null)
                Platforms = new List<string>();

            if (!Platforms.Any(p => string.Equals(p, normalized, StringComparison.OrdinalIgnoreCase)))
                Platforms.Add(normalized);
        }

        public void SetPlatformUserId(string platform, string userId)
        {
            if (string.IsNullOrWhiteSpace(platform) || string.IsNullOrWhiteSpace(userId))
                return;

            string normalizedPlatform = EarningsPlatform.Normalize(platform);
            if (PlatformUserIds == null)
                PlatformUserIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            PlatformUserIds[normalizedPlatform] = userId.Trim();
        }

        public void RecalculateFromEvents()
        {
            SubsByTier = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            ResubsByTier = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            GiftedSubsByTier = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            DonationsByCurrency = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            SuperChatsByCurrency = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
            Bits = 0;
            Kicks = 0;
            DonationCount = 0;
            SuperChatCount = 0;

            if (Events == null)
                Events = new List<EarningEventRecord>();

            if (Events.Count > 0)
            {
                Events = Events.OrderBy(e => e.At).ToList();
                FirstAt = Events[0].At;
                LastAt = Events[Events.Count - 1].At;

                if (string.IsNullOrWhiteSpace(CreatedPlatform))
                    CreatedPlatform = EarningsPlatform.Normalize(Events[0].Platform);

                var rebuiltPlatforms = new List<string>();
                if (!string.IsNullOrWhiteSpace(CreatedPlatform))
                    rebuiltPlatforms.Add(EarningsPlatform.Normalize(CreatedPlatform));

                foreach (var ev in Events)
                {
                    if (ev == null) continue;
                    ev.Normalize();

                    if (!rebuiltPlatforms.Any(p => string.Equals(p, ev.Platform, StringComparison.OrdinalIgnoreCase)))
                        rebuiltPlatforms.Add(ev.Platform);

                    if (!string.IsNullOrWhiteSpace(ev.SourceUserName))
                        AddNormalizedName(ev.SourceUserName);

                    if (!string.IsNullOrWhiteSpace(ev.SourceUserId) && EarningsPlatform.IsStreamingPlatform(ev.Platform))
                        SetPlatformUserId(ev.Platform, ev.SourceUserId);

                    if (string.Equals(ev.Kind, EarningsEventKind.Sub, StringComparison.OrdinalIgnoreCase))
                    {
                        string tier = EarningsTier.Normalize(ev.Platform, ev.Tier);
                        AddInt(SubsByTier, tier, Math.Max(1, ev.Quantity));
                        if (ev.Amount > 0m)
                        {
                            string subCurrency = string.IsNullOrWhiteSpace(ev.Currency) ? "USD" : ev.Currency.Trim().ToUpperInvariant();
                            AddDecimal(DonationsByCurrency, subCurrency, ev.Amount);
                        }
                    }
                    else if (string.Equals(ev.Kind, EarningsEventKind.Resub, StringComparison.OrdinalIgnoreCase))
                    {
                        string tier = EarningsTier.Normalize(ev.Platform, ev.Tier);
                        AddInt(ResubsByTier, tier, Math.Max(1, ev.Quantity));
                        if (ev.Amount > 0m)
                        {
                            string resubCurrency = string.IsNullOrWhiteSpace(ev.Currency) ? "USD" : ev.Currency.Trim().ToUpperInvariant();
                            AddDecimal(DonationsByCurrency, resubCurrency, ev.Amount);
                        }
                    }
                    else if (string.Equals(ev.Kind, EarningsEventKind.GiftedSub, StringComparison.OrdinalIgnoreCase))
                    {
                        string tier = EarningsTier.Normalize(ev.Platform, ev.Tier);
                        AddInt(GiftedSubsByTier, tier, Math.Max(1, ev.Quantity));
                    }
                    else if (string.Equals(ev.Kind, EarningsEventKind.Bits, StringComparison.OrdinalIgnoreCase))
                    {
                        Bits += ev.Bits;
                    }
                    else if (string.Equals(ev.Kind, EarningsEventKind.Kicks, StringComparison.OrdinalIgnoreCase))
                    {
                        Kicks += ev.Kicks;
                    }
                    else if (string.Equals(ev.Kind, EarningsEventKind.Donation, StringComparison.OrdinalIgnoreCase))
                    {
                        string currency = string.IsNullOrWhiteSpace(ev.Currency) ? "USD" : ev.Currency.Trim().ToUpperInvariant();
                        AddDecimal(DonationsByCurrency, currency, ev.Amount);
                        DonationCount++;
                    }
                    else if (string.Equals(ev.Kind, EarningsEventKind.SuperChat, StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(ev.Kind, EarningsEventKind.SuperSticker, StringComparison.OrdinalIgnoreCase))
                    {
                        string currency = string.IsNullOrWhiteSpace(ev.Currency) ? "USD" : ev.Currency.Trim().ToUpperInvariant();
                        AddDecimal(SuperChatsByCurrency, currency, ev.Amount);
                        SuperChatCount++;
                    }
                }

                Platforms = rebuiltPlatforms;
            }
        }

        public void Normalize()
        {
            if (string.IsNullOrWhiteSpace(Id))
                Id = Guid.NewGuid().ToString("N");
            MonthKey = (MonthKey ?? "").Trim();
            DisplayName = (DisplayName ?? "").Trim();
            if (NormalizedNames == null)
                NormalizedNames = new List<string>();
            if (PlatformUserIds == null)
                PlatformUserIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            else
                PlatformUserIds = new Dictionary<string, string>(PlatformUserIds, StringComparer.OrdinalIgnoreCase);

            CreatedPlatform = EarningsPlatform.Normalize(CreatedPlatform);

            if (Platforms == null)
                Platforms = new List<string>();
            if (Platforms.Count == 0 && !string.IsNullOrWhiteSpace(CreatedPlatform))
                Platforms.Add(CreatedPlatform);

            if (Events == null)
                Events = new List<EarningEventRecord>();

            if (!string.IsNullOrWhiteSpace(DisplayName))
                AddNormalizedName(DisplayName);

            if (Events.Count > 0)
            {
                RecalculateFromEvents();
            }
            else
            {
                SubsByTier = new Dictionary<string, int>(SubsByTier ?? new Dictionary<string, int>(), StringComparer.OrdinalIgnoreCase);
                ResubsByTier = new Dictionary<string, int>(ResubsByTier ?? new Dictionary<string, int>(), StringComparer.OrdinalIgnoreCase);
                GiftedSubsByTier = new Dictionary<string, int>(GiftedSubsByTier ?? new Dictionary<string, int>(), StringComparer.OrdinalIgnoreCase);
                DonationsByCurrency = new Dictionary<string, decimal>(DonationsByCurrency ?? new Dictionary<string, decimal>(), StringComparer.OrdinalIgnoreCase);
                SuperChatsByCurrency = new Dictionary<string, decimal>(SuperChatsByCurrency ?? new Dictionary<string, decimal>(), StringComparer.OrdinalIgnoreCase);
            }
        }

        public ViewerEarningEntry Clone()
        {
            return new ViewerEarningEntry
            {
                Id = Id ?? "",
                MonthKey = MonthKey ?? "",
                DisplayName = DisplayName ?? "",
                NormalizedNames = new List<string>(NormalizedNames ?? new List<string>()),
                PlatformUserIds = new Dictionary<string, string>(PlatformUserIds ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase),
                CreatedPlatform = CreatedPlatform ?? "",
                Platforms = new List<string>(Platforms ?? new List<string>()),
                SubsByTier = new Dictionary<string, int>(SubsByTier ?? new Dictionary<string, int>(), StringComparer.OrdinalIgnoreCase),
                ResubsByTier = new Dictionary<string, int>(ResubsByTier ?? new Dictionary<string, int>(), StringComparer.OrdinalIgnoreCase),
                GiftedSubsByTier = new Dictionary<string, int>(GiftedSubsByTier ?? new Dictionary<string, int>(), StringComparer.OrdinalIgnoreCase),
                Bits = Bits,
                Kicks = Kicks,
                DonationsByCurrency = new Dictionary<string, decimal>(DonationsByCurrency ?? new Dictionary<string, decimal>(), StringComparer.OrdinalIgnoreCase),
                SuperChatsByCurrency = new Dictionary<string, decimal>(SuperChatsByCurrency ?? new Dictionary<string, decimal>(), StringComparer.OrdinalIgnoreCase),
                DonationCount = DonationCount,
                SuperChatCount = SuperChatCount,
                FirstAt = FirstAt,
                LastAt = LastAt,
                Events = (Events ?? new List<EarningEventRecord>()).Select(e => e.Clone()).ToList()
            };
        }

        public Dictionary<string, int> GetCombinedSelfSubsByTier()
        {
            var combined = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (SubsByTier != null)
            {
                foreach (var kv in SubsByTier)
                    AddInt(combined, kv.Key, kv.Value);
            }
            if (ResubsByTier != null)
            {
                foreach (var kv in ResubsByTier)
                    AddInt(combined, kv.Key, kv.Value);
            }
            return combined;
        }

        public string FormatSelfSubsSummary()
        {
            return FormatTierBreakdown(GetCombinedSelfSubsByTier());
        }

        public string FormatGiftedSubsSummary()
        {
            return FormatTierBreakdown(GiftedSubsByTier);
        }

        public static string FormatTierBreakdown(IDictionary<string, int> byTier)
        {
            if (byTier == null || byTier.Count == 0)
                return "";

            int total = byTier.Values.Sum();
            if (total <= 0)
                return "";

            var parts = byTier
                .Where(kv => kv.Value > 0)
                .OrderBy(kv => TierSortOrder(kv.Key))
                .ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                .Select(kv => kv.Value == 1 ? kv.Key : kv.Key + " x" + kv.Value)
                .ToList();

            if (parts.Count == 0)
                return "";

            return total.ToString("N0", CultureInfo.CurrentCulture) + " (" + string.Join(", ", parts) + ")";
        }

        public static string FormatCurrencyMap(IDictionary<string, decimal> byCurrency)
        {
            if (byCurrency == null || byCurrency.Count == 0)
                return "";

            var parts = byCurrency
                .Where(kv => kv.Value > 0m)
                .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                .Select(kv => FormatCurrencyAmount(kv.Value, kv.Key))
                .ToList();

            return string.Join(", ", parts);
        }

        public static string FormatCurrencyAmount(decimal amount, string currencyCode)
        {
            string code = string.IsNullOrWhiteSpace(currencyCode) ? "USD" : currencyCode.Trim().ToUpperInvariant();
            string symbol = GetCurrencySymbol(code);
            if (!string.IsNullOrEmpty(symbol))
                return symbol + amount.ToString("N2", CultureInfo.CurrentCulture) + " " + code;
            return amount.ToString("N2", CultureInfo.CurrentCulture) + " " + code;
        }

        public static string GetCurrencySymbol(string currencyCode)
        {
            string code = (currencyCode ?? "").Trim().ToUpperInvariant();
            if (code == "USD") return "$";
            if (code == "EUR") return "€";
            if (code == "GBP") return "£";
            if (code == "CAD") return "CA$";
            if (code == "AUD") return "A$";
            if (code == "BRL") return "R$";
            if (code == "JPY") return "¥";
            return "";
        }

        private static int TierSortOrder(string tier)
        {
            if (string.Equals(tier, EarningsTier.Prime, StringComparison.OrdinalIgnoreCase)) return 0;
            if (string.Equals(tier, EarningsTier.Tier1, StringComparison.OrdinalIgnoreCase)) return 1;
            if (string.Equals(tier, EarningsTier.Tier2, StringComparison.OrdinalIgnoreCase)) return 2;
            if (string.Equals(tier, EarningsTier.Tier3, StringComparison.OrdinalIgnoreCase)) return 3;
            if (string.Equals(tier, EarningsTier.KickSub, StringComparison.OrdinalIgnoreCase)) return 4;
            return 5;
        }

        private static void AddInt(IDictionary<string, int> map, string key, int delta)
        {
            if (delta <= 0) return;
            int current;
            map[key] = map.TryGetValue(key, out current) ? current + delta : delta;
        }

        private static void AddDecimal(IDictionary<string, decimal> map, string key, decimal delta)
        {
            if (delta <= 0m) return;
            decimal current;
            map[key] = map.TryGetValue(key, out current) ? current + delta : delta;
        }
    }

    public sealed class EarningsSettings
    {
        [JsonProperty("ignoreTestEvents")]
        public bool IgnoreTestEvents { get; set; }

        [JsonProperty("ignoreTwitchGiftSubFromGiftBomb")]
        public bool IgnoreTwitchGiftSubFromGiftBomb { get; set; }

        [JsonProperty("viewerAliases")]
        public Dictionary<string, string> ViewerAliases { get; set; }

        public EarningsSettings()
        {
            IgnoreTestEvents = true;
            IgnoreTwitchGiftSubFromGiftBomb = true;
            ViewerAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        public void Normalize()
        {
            if (ViewerAliases == null)
            {
                ViewerAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }
            else
            {
                var normalizedAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var kv in ViewerAliases)
                {
                    string aliasKey = EarningsMonth.NormalizeName(kv.Key);
                    string target = (kv.Value ?? "").Trim();
                    if (!string.IsNullOrEmpty(aliasKey) && !string.IsNullOrEmpty(target) &&
                        !string.Equals(aliasKey, EarningsMonth.NormalizeName(target), StringComparison.OrdinalIgnoreCase))
                    {
                        normalizedAliases[aliasKey] = target;
                    }
                }
                ViewerAliases = normalizedAliases;
            }
        }

        public EarningsSettings Clone()
        {
            return new EarningsSettings
            {
                IgnoreTestEvents = IgnoreTestEvents,
                IgnoreTwitchGiftSubFromGiftBomb = IgnoreTwitchGiftSubFromGiftBomb,
                ViewerAliases = new Dictionary<string, string>(ViewerAliases ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase)
            };
        }
    }

    public sealed class EarningsData
    {
        [JsonProperty("version")]
        public int Version { get; set; }

        [JsonProperty("settings")]
        public EarningsSettings Settings { get; set; }

        [JsonProperty("entries")]
        public List<ViewerEarningEntry> Entries { get; set; }

        public EarningsData()
        {
            Version = 1;
            Settings = new EarningsSettings();
            Entries = new List<ViewerEarningEntry>();
        }

        public void Normalize()
        {
            if (Version <= 0) Version = 1;
            if (Settings == null) Settings = new EarningsSettings();
            Settings.Normalize();
            if (Entries == null) Entries = new List<ViewerEarningEntry>();
            Entries = Entries.Where(e => e != null && !string.IsNullOrWhiteSpace(e.MonthKey)).ToList();
            foreach (var entry in Entries)
                entry.Normalize();
        }

        public EarningsData Clone()
        {
            return new EarningsData
            {
                Version = Version,
                Settings = (Settings ?? new EarningsSettings()).Clone(),
                Entries = (Entries ?? new List<ViewerEarningEntry>()).Select(e => e.Clone()).ToList()
            };
        }
    }

    public sealed class IncomingEarning
    {
        public string Platform { get; set; }
        public string Kind { get; set; }
        public string UserId { get; set; }
        public string DisplayName { get; set; }
        public string UserLogin { get; set; }
        public string Tier { get; set; }
        public int Quantity { get; set; }
        public long Bits { get; set; }
        public long Kicks { get; set; }
        public decimal Amount { get; set; }
        public string Currency { get; set; }
        public string Note { get; set; }
        public string DedupKey { get; set; }
        public DateTimeOffset At { get; set; }
        public bool IsAnonymous { get; set; }
    }
}
