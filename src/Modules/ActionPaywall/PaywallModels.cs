using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace StreamTools.Modules.ActionPaywall
{
    public sealed class PaywallRule
    {
        [JsonProperty("actionName")]
        public string ActionName { get; set; }

        [JsonProperty("actionId")]
        public string ActionId { get; set; }

        [JsonProperty("minPointsTier")]
        public int MinPointsTier { get; set; }

        [JsonProperty("minFreeTier")]
        public int MinFreeTier { get; set; }

        [JsonProperty("enabled")]
        public bool Enabled { get; set; }

        public PaywallRule()
        {
            ActionName = "";
            ActionId = "";
            MinPointsTier = PaywallTier.Everyone;
            MinFreeTier = PaywallTier.Tier1;
            Enabled = true;
        }

        public bool IsValid()
        {
            return !string.IsNullOrWhiteSpace(ActionName) &&
                PaywallTier.IsValidTier(MinPointsTier) &&
                PaywallTier.IsValidTier(MinFreeTier);
        }

        public PaywallRule Clone()
        {
            return new PaywallRule
            {
                ActionName = ActionName ?? "",
                ActionId = ActionId ?? "",
                MinPointsTier = MinPointsTier,
                MinFreeTier = MinFreeTier,
                Enabled = Enabled
            };
        }
    }

    public sealed class PaywallSettings
    {
        public const string DefaultRewardDeniedMessage = "@{user}, this reward requires {pointsTier}!";
        public const string DefaultRewardDisabledMessage = "@{user}, {action} cannot be redeemed with Channel Points right now.";
        public const string DefaultCommandAlwaysPaidMessage = "@{user}, {action} can only be triggered using Channel Points!";
        public const string DefaultCommandPointsOrSubMessage = "@{user}, free command access requires {freeTier} (or redeem with Channel Points if you are {pointsTier})!";
        public const string DefaultCommandSubOnlyMessage = "@{user}, this command is only available for {freeTier}!";

        [JsonProperty("enforceDefaultRule")]
        public bool EnforceDefaultRule { get; set; }

        [JsonProperty("defaultMinPointsTier")]
        public int DefaultMinPointsTier { get; set; }

        [JsonProperty("defaultMinFreeTier")]
        public int DefaultMinFreeTier { get; set; }

        [JsonProperty("bypassBroadcaster")]
        public bool BypassBroadcaster { get; set; }

        [JsonProperty("bypassModerators")]
        public bool BypassModerators { get; set; }

        [JsonProperty("bypassVips")]
        public bool BypassVips { get; set; }

        [JsonProperty("rewardDeniedMessage")]
        public string RewardDeniedMessage { get; set; }

        [JsonProperty("rewardDisabledMessage")]
        public string RewardDisabledMessage { get; set; }

        [JsonProperty("commandAlwaysPaidMessage")]
        public string CommandAlwaysPaidMessage { get; set; }

        [JsonProperty("commandPointsOrSubMessage")]
        public string CommandPointsOrSubMessage { get; set; }

        [JsonProperty("commandSubOnlyMessage")]
        public string CommandSubOnlyMessage { get; set; }

        public PaywallSettings()
        {
            EnforceDefaultRule = false;
            DefaultMinPointsTier = PaywallTier.Everyone;
            DefaultMinFreeTier = PaywallTier.Tier1;
            BypassBroadcaster = true;
            BypassModerators = false;
            BypassVips = false;
            RewardDeniedMessage = DefaultRewardDeniedMessage;
            RewardDisabledMessage = DefaultRewardDisabledMessage;
            CommandAlwaysPaidMessage = DefaultCommandAlwaysPaidMessage;
            CommandPointsOrSubMessage = DefaultCommandPointsOrSubMessage;
            CommandSubOnlyMessage = DefaultCommandSubOnlyMessage;
        }

        public void Normalize()
        {
            if (!PaywallTier.IsValidTier(DefaultMinPointsTier))
                DefaultMinPointsTier = PaywallTier.Everyone;
            if (!PaywallTier.IsValidTier(DefaultMinFreeTier))
                DefaultMinFreeTier = PaywallTier.Tier1;
            if (RewardDeniedMessage == null)
                RewardDeniedMessage = DefaultRewardDeniedMessage;
            if (RewardDisabledMessage == null)
                RewardDisabledMessage = DefaultRewardDisabledMessage;
            if (CommandAlwaysPaidMessage == null)
                CommandAlwaysPaidMessage = DefaultCommandAlwaysPaidMessage;
            if (CommandPointsOrSubMessage == null)
                CommandPointsOrSubMessage = DefaultCommandPointsOrSubMessage;
            if (CommandSubOnlyMessage == null)
                CommandSubOnlyMessage = DefaultCommandSubOnlyMessage;
        }

        public PaywallSettings Clone()
        {
            return new PaywallSettings
            {
                EnforceDefaultRule = EnforceDefaultRule,
                DefaultMinPointsTier = DefaultMinPointsTier,
                DefaultMinFreeTier = DefaultMinFreeTier,
                BypassBroadcaster = BypassBroadcaster,
                BypassModerators = BypassModerators,
                BypassVips = BypassVips,
                RewardDeniedMessage = RewardDeniedMessage ?? "",
                RewardDisabledMessage = RewardDisabledMessage ?? "",
                CommandAlwaysPaidMessage = CommandAlwaysPaidMessage ?? "",
                CommandPointsOrSubMessage = CommandPointsOrSubMessage ?? "",
                CommandSubOnlyMessage = CommandSubOnlyMessage ?? ""
            };
        }
    }

    public sealed class PaywallConfig
    {
        [JsonProperty("version")]
        public int Version { get; set; }

        [JsonProperty("settings")]
        public PaywallSettings Settings { get; set; }

        [JsonProperty("rules")]
        public List<PaywallRule> Rules { get; set; }

        public PaywallConfig()
        {
            Version = 1;
            Settings = new PaywallSettings();
            Rules = new List<PaywallRule>();
        }

        public void Normalize()
        {
            if (Version <= 0) Version = 1;
            if (Settings == null) Settings = new PaywallSettings();
            Settings.Normalize();
            if (Rules == null) Rules = new List<PaywallRule>();
        }

        public PaywallRule FindRule(string actionId, string actionName, string rewardTitle)
        {
            if (Rules == null || Rules.Count == 0)
                return null;

            if (!string.IsNullOrWhiteSpace(actionId))
            {
                var byId = Rules.FirstOrDefault(r =>
                    !string.IsNullOrWhiteSpace(r.ActionId) &&
                    string.Equals(r.ActionId.Trim(), actionId.Trim(), StringComparison.OrdinalIgnoreCase));
                if (byId != null) return byId;
            }

            if (!string.IsNullOrWhiteSpace(actionName))
            {
                var byName = Rules.FirstOrDefault(r =>
                    string.Equals((r.ActionName ?? "").Trim(), actionName.Trim(), StringComparison.OrdinalIgnoreCase));
                if (byName != null) return byName;
            }

            if (!string.IsNullOrWhiteSpace(rewardTitle))
            {
                var byReward = Rules.FirstOrDefault(r =>
                    string.Equals((r.ActionName ?? "").Trim(), rewardTitle.Trim(), StringComparison.OrdinalIgnoreCase));
                if (byReward != null) return byReward;
            }

            return null;
        }

        public PaywallConfig Clone()
        {
            return new PaywallConfig
            {
                Version = Version,
                Settings = (Settings ?? new PaywallSettings()).Clone(),
                Rules = (Rules ?? new List<PaywallRule>()).Select(r => r.Clone()).ToList()
            };
        }
    }
}
