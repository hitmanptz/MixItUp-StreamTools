using System;
using System.Collections.Generic;
using System.Globalization;

namespace StreamTools.Modules.ActionPaywall
{
    public sealed class TierOption
    {
        public int Value { get; private set; }
        public string Label { get; private set; }

        public TierOption(int value, string label)
        {
            Value = value;
            Label = label;
        }

        public override string ToString()
        {
            return Label;
        }
    }

    public static class PaywallTier
    {
        public const int Everyone = 0;
        public const int Tier1 = 1000;
        public const int Tier2 = 2000;
        public const int Tier3 = 3000;
        public const int Never = 9999;

        public static IList<TierOption> CreatePointsOptions()
        {
            return new List<TierOption>
            {
                new TierOption(Everyone, "Everyone (0)"),
                new TierOption(Tier1, "Tier 1+ (1000)"),
                new TierOption(Tier2, "Tier 2+ (2000)"),
                new TierOption(Tier3, "Tier 3 only (3000)"),
                new TierOption(Never, "Disabled (Reward blocked)")
            };
        }

        public static IList<TierOption> CreateFreeOptions()
        {
            return new List<TierOption>
            {
                new TierOption(Never, "Never free (Always paid)"),
                new TierOption(Everyone, "Everyone (Free for all)"),
                new TierOption(Tier1, "Tier 1+ subscribers"),
                new TierOption(Tier2, "Tier 2+ subscribers"),
                new TierOption(Tier3, "Tier 3 subscribers")
            };
        }

        public static bool IsValidTier(int tier)
        {
            return tier == Everyone || tier == Tier1 || tier == Tier2 || tier == Tier3 || tier == Never;
        }

        public static int ParseSubTier(string rawTier)
        {
            if (string.IsNullOrWhiteSpace(rawTier))
                return Tier1;

            int numeric;
            if (int.TryParse(rawTier.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out numeric))
            {
                return numeric >= 1 && numeric <= 3 ? numeric * 1000 : numeric;
            }

            string normalized = rawTier.Trim().ToLowerInvariant();
            if (normalized.IndexOf("3", StringComparison.Ordinal) >= 0) return Tier3;
            if (normalized.IndexOf("2", StringComparison.Ordinal) >= 0) return Tier2;
            if (normalized.IndexOf("1", StringComparison.Ordinal) >= 0 ||
                normalized.IndexOf("prime", StringComparison.Ordinal) >= 0) return Tier1;

            return Tier1;
        }

        public static string FormatTier(int tier)
        {
            switch (tier)
            {
                case Everyone: return "everyone";
                case Tier1: return "Tier 1+ subscribers";
                case Tier2: return "Tier 2+ subscribers";
                case Tier3: return "Tier 3 subscribers";
                case Never: return "nobody";
                default: return "subscribers";
            }
        }

        public static string FormatShortPoints(int tier)
        {
            switch (tier)
            {
                case Everyone: return "Everyone";
                case Tier1: return "Tier 1+";
                case Tier2: return "Tier 2+";
                case Tier3: return "Tier 3";
                case Never: return "Disabled";
                default: return tier.ToString(CultureInfo.InvariantCulture);
            }
        }

        public static string FormatShortFree(int tier)
        {
            switch (tier)
            {
                case Everyone: return "Everyone";
                case Tier1: return "Tier 1+";
                case Tier2: return "Tier 2+";
                case Tier3: return "Tier 3";
                case Never: return "Never (Always Paid)";
                default: return tier.ToString(CultureInfo.InvariantCulture);
            }
        }

        public static string DescribeRule(int minPointsTier, int minFreeTier)
        {
            if (minPointsTier >= Never && minFreeTier >= Never)
                return "Locked (bypass roles only)";

            if (minPointsTier >= Never)
                return "Command only · " + FormatShortFree(minFreeTier) + " free";

            if (minFreeTier >= Never)
                return "Always paid (" + FormatShortPoints(minPointsTier) + " w/ Points)";

            if (minFreeTier <= Everyone)
                return "Free for everyone (Points refunded)";

            if (minPointsTier >= minFreeTier)
                return FormatShortFree(minFreeTier) + " free (Points refunded)";

            return FormatShortPoints(minPointsTier) + " w/ Points · " + FormatShortFree(minFreeTier) + " free";
        }
    }
}
