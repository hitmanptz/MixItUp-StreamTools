using System;
using System.Text.RegularExpressions;

namespace StreamTools.Modules.ActionPaywall
{
    public sealed class PaywallUserStatus
    {
        public string UserId { get; set; }
        public bool IsBroadcaster { get; set; }
        public bool IsModerator { get; set; }
        public bool IsVip { get; set; }
        public bool IsSubscribed { get; set; }
        public string RawSubTier { get; set; }
    }

    public sealed class PaywallRuntime
    {
        public Func<string, string> GetArg { get; set; }
        public Func<string, string> ResolveUserIdByLogin { get; set; }
        public Func<string, string, PaywallUserStatus> ResolveUserStatus { get; set; }
        public string Redemption { get; set; } = "none";
        public Action<string> SendMessage { get; set; }
        public Action<string> LogInfo { get; set; }
        public Action<string> LogWarn { get; set; }
    }

    public static class PaywallEvaluator
    {
        private const string RewardTriggerName = "Reward Redemption";
        private const string CommandTriggerName = "Command Triggered";

        public static bool Evaluate(string dataFolder, PaywallRuntime runtime)
        {
            if (runtime == null)
                throw new ArgumentNullException(nameof(runtime));

            var store = new PaywallStore(PaywallStore.GetDefaultPath(dataFolder));
            var config = store.Load();
            return Evaluate(config, runtime);
        }

        public static bool Evaluate(PaywallConfig config, PaywallRuntime runtime)
        {
            if (runtime == null)
                throw new ArgumentNullException(nameof(runtime));

            if (config == null)
                config = new PaywallConfig();
            config.Normalize();

            var settings = config.Settings;

            // Only wired chat commands and rewards reach this evaluator.
            string triggerName = Arg(runtime, "triggerName");
            bool isReward = string.Equals(triggerName, RewardTriggerName, StringComparison.OrdinalIgnoreCase);
            bool isCommand = string.Equals(triggerName, CommandTriggerName, StringComparison.OrdinalIgnoreCase);
            if (!isReward && !isCommand)
            {
                return false;
            }

            // 1. Resolve target action name & ID reliably
            string actionNameArg = Arg(runtime, "actionName").Trim();
            string actionIdArg = Arg(runtime, "actionId").Trim();
            string rewardTitle = Arg(runtime, "rewardTitle").Trim();
            if (string.IsNullOrWhiteSpace(rewardTitle))
                rewardTitle = Arg(runtime, "rewardName").Trim();

            string resolvedActionName = !string.IsNullOrWhiteSpace(actionNameArg)
                ? actionNameArg
                : rewardTitle;
            string resolvedActionId = actionIdArg;

            // 2. Match explicit rule or fall back to global default policy
            var rule = config.FindRule(resolvedActionId, resolvedActionName, isReward ? rewardTitle : "");
            int minPointsTier;
            int minFreeTier;

            if (rule != null)
            {
                if (!rule.Enabled)
                {
                    LogInfo(runtime, "[ActionPaywall] Rule is paused for Action=" + resolvedActionName + "; allowing execution.");
                    return true;
                }

                minPointsTier = rule.MinPointsTier;
                minFreeTier = rule.MinFreeTier;
            }
            else if (settings.EnforceDefaultRule)
            {
                minPointsTier = settings.DefaultMinPointsTier;
                minFreeTier = settings.DefaultMinFreeTier;
            }
            else
            {
                return true;
            }

            // 3. Resolve user ID, roles, and subscription tier
            string userLogin = Arg(runtime, "userName");
            string displayName = Arg(runtime, "user");
            if (string.IsNullOrWhiteSpace(displayName))
                displayName = userLogin;

            string userId = Arg(runtime, "userId");
            if (string.IsNullOrWhiteSpace(userId) && !string.IsNullOrWhiteSpace(userLogin) && runtime.ResolveUserIdByLogin != null)
            {
                userId = runtime.ResolveUserIdByLogin(userLogin) ?? "";
            }

            if (string.IsNullOrWhiteSpace(userId))
            {
                LogWarn(runtime, "[ActionPaywall] Cannot resolve Twitch user ID for " + userLogin + "; denying execution. Review pending rewards if applicable.");
                return false;
            }

            bool isBroadcaster = ParseBool(Arg(runtime, "isBroadcaster"));
            bool isModerator = ParseBool(Arg(runtime, "isModerator"));
            bool isVip = ParseBool(Arg(runtime, "isVip"));

            string broadcastUserId = Arg(runtime, "broadcastUserId");
            if (!isBroadcaster && !string.IsNullOrWhiteSpace(broadcastUserId) &&
                string.Equals(broadcastUserId.Trim(), userId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                isBroadcaster = true;
            }

            bool isSubscribed = false;
            string rawTier = "";

            if (runtime.ResolveUserStatus != null)
            {
                var status = runtime.ResolveUserStatus(userId, userLogin);
                if (status != null)
                {
                    if (status.IsBroadcaster) isBroadcaster = true;
                    if (status.IsModerator) isModerator = true;
                    if (status.IsVip) isVip = true;
                    isSubscribed = status.IsSubscribed;
                    rawTier = status.RawSubTier ?? "";
                }
            }

            bool isBypassed =
                (settings.BypassBroadcaster && isBroadcaster) ||
                (settings.BypassModerators && isModerator) ||
                (settings.BypassVips && isVip);

            int userTier = isSubscribed ? PaywallTier.ParseSubTier(rawTier) : PaywallTier.Everyone;
            if (!PaywallTier.IsValidTier(userTier) || userTier == PaywallTier.Never)
                userTier = PaywallTier.Everyone;

            LogInfo(runtime,
                "[ActionPaywall] User=" + userLogin +
                " | UserId=" + userId +
                " | IsSubscribed=" + isSubscribed +
                " | RawTier=" + rawTier +
                " | ParsedTier=" + userTier +
                " | Bypass=" + isBypassed +
                " | Action=" + resolvedActionName +
                " | Rule=(" + minPointsTier + "," + minFreeTier + ")" +
                " | Trigger=" + triggerName);

            // 4. Enforce Channel Reward vs. Chat Command rules
            if (isReward)
            {
                // Mix It Up owns the redemption ID. Return the decision to the reward command.
                runtime.Redemption = "cancel";

                if (isBypassed)
                {
                    return true;
                }

                if (minPointsTier >= PaywallTier.Never)
                {
                    SendFormatted(runtime, settings.RewardDisabledMessage, displayName, resolvedActionName, minPointsTier, minFreeTier, minPointsTier);
                    return false;
                }

                if (userTier < minPointsTier)
                {
                    SendFormatted(runtime, settings.RewardDeniedMessage, displayName, resolvedActionName, minPointsTier, minFreeTier, minPointsTier);
                    return false;
                }

                if (userTier < minFreeTier)
                    runtime.Redemption = "fulfill";

                return true;
            }
            else
            {
                if (isBypassed)
                    return true;

                if (userTier < minFreeTier)
                {
                    string template;
                    if (minFreeTier >= PaywallTier.Never && minPointsTier >= PaywallTier.Never)
                        template = "@{user}, {action} is currently unavailable.";
                    else if (minFreeTier >= PaywallTier.Never)
                        template = settings.CommandAlwaysPaidMessage;
                    else if (minPointsTier < minFreeTier)
                        template = settings.CommandPointsOrSubMessage;
                    else
                        template = settings.CommandSubOnlyMessage;

                    SendFormatted(runtime, template, displayName, resolvedActionName, minPointsTier, minFreeTier, minFreeTier);
                    return false;
                }

                return true;
            }
        }

        public static string FormatMessage(
            string template,
            string displayName,
            string actionName,
            int minPointsTier,
            int minFreeTier,
            int primaryTier)
        {
            if (string.IsNullOrWhiteSpace(template))
                return "";

            string pointsLabel = PaywallTier.FormatTier(minPointsTier);
            string freeLabel = PaywallTier.FormatTier(minFreeTier);
            string primaryLabel = PaywallTier.FormatTier(primaryTier);

            string result = template;
            result = ReplaceToken(result, "{user}", displayName ?? "");
            result = ReplaceToken(result, "{action}", actionName ?? "");
            result = ReplaceToken(result, "{pointsTier}", pointsLabel);
            result = ReplaceToken(result, "{freeTier}", freeLabel);
            result = ReplaceToken(result, "{tier}", primaryLabel);
            return result.Trim();
        }

        private static string ReplaceToken(string input, string token, string value)
        {
            return Regex.Replace(input, Regex.Escape(token), value.Replace("$", "$$"), RegexOptions.IgnoreCase);
        }

        private static void SendFormatted(
            PaywallRuntime runtime,
            string template,
            string displayName,
            string actionName,
            int minPointsTier,
            int minFreeTier,
            int primaryTier)
        {
            if (runtime.SendMessage == null)
                return;

            string formatted = FormatMessage(template, displayName, actionName, minPointsTier, minFreeTier, primaryTier);
            if (!string.IsNullOrWhiteSpace(formatted))
                runtime.SendMessage(formatted);
        }

        private static string Arg(PaywallRuntime runtime, string key)
        {
            if (runtime.GetArg == null) return "";
            return runtime.GetArg(key) ?? "";
        }

        private static bool ParseBool(string value)
        {
            bool parsed;
            return !string.IsNullOrWhiteSpace(value) && bool.TryParse(value.Trim(), out parsed) && parsed;
        }

        private static void LogInfo(PaywallRuntime runtime, string message)
        {
            if (runtime.LogInfo != null) runtime.LogInfo(message);
        }

        private static void LogWarn(PaywallRuntime runtime, string message)
        {
            if (runtime.LogWarn != null) runtime.LogWarn(message);
        }
    }
}
