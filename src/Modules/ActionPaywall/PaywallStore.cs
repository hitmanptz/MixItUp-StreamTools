using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;

namespace StreamTools.Modules.ActionPaywall
{
    public sealed class PaywallStore
    {
        public const string FileName = "action_paywall.json";

        private static readonly object FileLock = new object();
        private static string cachedPath;
        private static DateTime cachedWriteUtc;
        private static long cachedLength;
        private static PaywallConfig cachedConfig;

        private readonly string path;

        public PaywallStore(string path)
        {
            this.path = path;
        }

        public static string GetDefaultPath(string dataFolder)
        {
            return Path.Combine(dataFolder, FileName);
        }

        public PaywallConfig Load()
        {
            lock (FileLock)
            {
                return ReadLocked().Clone();
            }
        }

        public bool UpsertRule(PaywallRule rule)
        {
            if (rule == null || !rule.IsValid())
                throw new InvalidOperationException("Enter a valid action name and paywall tiers.");

            string normalizedName = rule.ActionName.Trim();
            string normalizedId = (rule.ActionId ?? "").Trim();

            lock (FileLock)
            {
                var config = ReadLocked();
                var existing = config.Rules.FirstOrDefault(r =>
                    (!string.IsNullOrWhiteSpace(normalizedId) &&
                     !string.IsNullOrWhiteSpace(r.ActionId) &&
                     string.Equals(r.ActionId.Trim(), normalizedId, StringComparison.OrdinalIgnoreCase)) ||
                    string.Equals((r.ActionName ?? "").Trim(), normalizedName, StringComparison.OrdinalIgnoreCase));

                bool isUpdate = existing != null;
                if (isUpdate)
                {
                    existing.ActionName = normalizedName;
                    if (!string.IsNullOrWhiteSpace(normalizedId))
                        existing.ActionId = normalizedId;
                    existing.MinPointsTier = rule.MinPointsTier;
                    existing.MinFreeTier = rule.MinFreeTier;
                    existing.Enabled = rule.Enabled;
                }
                else
                {
                    config.Rules.Add(new PaywallRule
                    {
                        ActionName = normalizedName,
                        ActionId = normalizedId,
                        MinPointsTier = rule.MinPointsTier,
                        MinFreeTier = rule.MinFreeTier,
                        Enabled = rule.Enabled
                    });
                }

                config.Rules = config.Rules
                    .OrderBy(r => r.ActionName, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                WriteLocked(config);
                return isUpdate;
            }
        }

        public bool RemoveRule(string actionName, string actionId = null)
        {
            if (string.IsNullOrWhiteSpace(actionName) && string.IsNullOrWhiteSpace(actionId))
                return false;

            string trimmedName = (actionName ?? "").Trim();
            string trimmedId = (actionId ?? "").Trim();

            lock (FileLock)
            {
                var config = ReadLocked();
                int removed = config.Rules.RemoveAll(r =>
                    (!string.IsNullOrWhiteSpace(trimmedId) &&
                     !string.IsNullOrWhiteSpace(r.ActionId) &&
                     string.Equals(r.ActionId.Trim(), trimmedId, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrWhiteSpace(trimmedName) &&
                     string.Equals((r.ActionName ?? "").Trim(), trimmedName, StringComparison.OrdinalIgnoreCase)));

                if (removed == 0)
                    return false;

                WriteLocked(config);
                return true;
            }
        }

        public bool SetRuleEnabled(string actionName, string actionId, bool enabled)
        {
            string trimmedName = (actionName ?? "").Trim();
            string trimmedId = (actionId ?? "").Trim();

            lock (FileLock)
            {
                var config = ReadLocked();
                var existing = config.Rules.FirstOrDefault(r =>
                    (!string.IsNullOrWhiteSpace(trimmedId) &&
                     !string.IsNullOrWhiteSpace(r.ActionId) &&
                     string.Equals(r.ActionId.Trim(), trimmedId, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrWhiteSpace(trimmedName) &&
                     string.Equals((r.ActionName ?? "").Trim(), trimmedName, StringComparison.OrdinalIgnoreCase)));

                if (existing == null || existing.Enabled == enabled)
                    return false;

                existing.Enabled = enabled;
                WriteLocked(config);
                return true;
            }
        }

        public void SaveSettings(PaywallSettings settings)
        {
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));

            var copy = settings.Clone();
            copy.Normalize();

            lock (FileLock)
            {
                var config = ReadLocked();
                config.Settings = copy;
                WriteLocked(config);
            }
        }

        private PaywallConfig ReadLocked()
        {
            if (!File.Exists(path))
            {
                if (string.Equals(cachedPath, path, StringComparison.OrdinalIgnoreCase))
                {
                    cachedConfig = null;
                    cachedPath = null;
                }
                return new PaywallConfig();
            }

            var info = new FileInfo(path);
            if (cachedConfig != null &&
                string.Equals(cachedPath, path, StringComparison.OrdinalIgnoreCase) &&
                cachedWriteUtc == info.LastWriteTimeUtc &&
                cachedLength == info.Length)
            {
                return cachedConfig.Clone();
            }

            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
                return new PaywallConfig();

            try
            {
                var config = JsonConvert.DeserializeObject<PaywallConfig>(json);
                if (config == null)
                    throw new JsonException("Expected a JSON object for Action Paywall configuration.");

                config.Normalize();
                if (config.Rules.Any(r => r == null || !r.IsValid()))
                    throw new JsonException("One or more paywall rules are invalid.");

                // Deduplicate case-insensitively by ActionName keeping the last entry
                var deduped = new Dictionary<string, PaywallRule>(StringComparer.OrdinalIgnoreCase);
                foreach (var rule in config.Rules)
                {
                    rule.ActionName = rule.ActionName.Trim();
                    rule.ActionId = (rule.ActionId ?? "").Trim();
                    deduped[rule.ActionName] = rule;
                }
                config.Rules = deduped.Values
                    .OrderBy(r => r.ActionName, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                cachedPath = path;
                cachedWriteUtc = info.LastWriteTimeUtc;
                cachedLength = info.Length;
                cachedConfig = config.Clone();

                return config;
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException(
                    "Cannot read " + FileName + ". The file has not been changed. " +
                    "Fix the JSON or restore its .bak backup, then click Refresh.", ex);
            }
        }

        private void WriteLocked(PaywallConfig config)
        {
            config.Normalize();
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                string serialized = JsonConvert.SerializeObject(config, Formatting.Indented);
                File.WriteAllText(temporary, serialized, new UTF8Encoding(false));
                if (File.Exists(path))
                    File.Replace(temporary, path, path + ".bak");
                else
                    File.Move(temporary, path);

                var info = new FileInfo(path);
                cachedPath = path;
                cachedWriteUtc = info.LastWriteTimeUtc;
                cachedLength = info.Length;
                cachedConfig = config.Clone();
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }
    }
}
