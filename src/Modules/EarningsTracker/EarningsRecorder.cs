using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace StreamTools.Modules.EarningsTracker
{
    public static class EarningsRecorder
    {
        public static bool RecordFromTrigger(
            string dataFolder,
            string eventType,
            string eventSource,
            Func<string, string> arg,
            DateTimeOffset now)
        {
            if (arg == null)
                throw new ArgumentNullException(nameof(arg));

            var store = new EarningsStore(EarningsStore.GetDefaultPath(dataFolder));
            var settings = store.LoadSettings();

            if (settings.IgnoreTestEvents && ParseBool(arg("isTest")))
                return false;

            if (ParseBool(arg("isFromSharedChatGuest")))
                return false;

            IncomingEarning incoming = ParseTrigger(eventType, eventSource, arg, now, settings);
            if (incoming == null)
                return false;

            return store.Record(incoming);
        }

        public static bool RecordManual(string dataFolder, IncomingEarning incoming)
        {
            var store = new EarningsStore(EarningsStore.GetDefaultPath(dataFolder));
            return store.Record(incoming);
        }

        public static IncomingEarning ParseTrigger(
            string eventType,
            string eventSource,
            Func<string, string> arg,
            DateTimeOffset now,
            EarningsSettings settings)
        {
            string normalizedType = NormalizeToken(eventType);
            string normalizedSource = NormalizeToken(eventSource);

            // Streamlabs Donation
            if (normalizedType == "streamlabsdonation" ||
                (normalizedSource == "streamlabs" && normalizedType.IndexOf("donation", StringComparison.Ordinal) >= 0))
            {
                return BuildStreamlabsDonation(arg, now);
            }

            // StreamElements Tip
            if (normalizedType == "streamelementstip" ||
                (normalizedSource == "streamelements" && normalizedType.IndexOf("tip", StringComparison.Ordinal) >= 0))
            {
                return BuildStreamElementsTip(arg, now);
            }

            // Ko-fi triggers
            if (normalizedType == "kofidonation" ||
                (normalizedSource == "kofi" && normalizedType.IndexOf("donation", StringComparison.Ordinal) >= 0))
            {
                return BuildKofiPayment(arg, now, EarningsEventKind.Donation, "");
            }

            if (normalizedType == "kofisubscription" || normalizedType == "kofisub" ||
                (normalizedSource == "kofi" && normalizedType == "subscription"))
            {
                return BuildKofiSubscription(arg, now, false);
            }

            if (normalizedType == "kofiresubscription" || normalizedType == "kofiresub" ||
                (normalizedSource == "kofi" && normalizedType == "resubscription"))
            {
                return BuildKofiSubscription(arg, now, true);
            }

            if (normalizedType == "kofishoporder" ||
                (normalizedSource == "kofi" && normalizedType.IndexOf("shop", StringComparison.Ordinal) >= 0))
            {
                return BuildKofiPayment(arg, now, EarningsEventKind.Donation, "Shop Order");
            }

            if (normalizedType == "koficommission" ||
                (normalizedSource == "kofi" && normalizedType.IndexOf("commission", StringComparison.Ordinal) >= 0))
            {
                return BuildKofiPayment(arg, now, EarningsEventKind.Donation, "Commission");
            }

            // Patreon triggers
            if (normalizedType == "patreonpledgecreated" ||
                (normalizedSource == "patreon" && normalizedType.IndexOf("pledgecreated", StringComparison.Ordinal) >= 0))
            {
                return BuildPatreonPledge(arg, now, false);
            }

            if (normalizedType == "patreonpledgeupdated" ||
                (normalizedSource == "patreon" && normalizedType.IndexOf("pledgeupdated", StringComparison.Ordinal) >= 0))
            {
                return BuildPatreonPledge(arg, now, true);
            }

            // Twitch triggers
            if (normalizedType == "twitchsub" || normalizedType == "twitchsubscription")
                return BuildTwitchSub(arg, now, false);

            if (normalizedType == "twitchresub" || normalizedType == "twitchresubscription")
                return BuildTwitchSub(arg, now, true);

            if (normalizedType == "twitchgiftsub" || normalizedType == "twitchgiftsubscription")
                return BuildTwitchGiftSub(arg, now, settings);

            if (normalizedType == "twitchgiftbomb" || normalizedType == "twitchcommunitygift")
                return BuildTwitchGiftBomb(arg, now);

            if (normalizedType == "twitchcheer")
                return BuildTwitchCheer(arg, now);

            // Kick triggers
            if (normalizedType == "kicksubscription" || normalizedType == "kicksub")
                return BuildKickSub(arg, now, false);

            if (normalizedType == "kickresubscription" || normalizedType == "kickresub" || normalizedType == "kickgiftresubscription")
                return BuildKickSub(arg, now, true);

            if (normalizedType == "kickgiftsubscription" || normalizedType == "kickgiftsub")
                return BuildKickGiftSub(arg, now);

            if (normalizedType == "kickmassgiftsubscription" || normalizedType == "kickmassgiftsub" || normalizedType == "kickgiftbomb")
                return BuildKickMassGiftSub(arg, now);

            if (normalizedType == "kickkicksgifted" || normalizedType == "kickkicks" || normalizedType == "kickgift")
                return BuildKickKicks(arg, now);

            // YouTube triggers
            if (normalizedType == "youtubenewsponsor")
                return BuildYouTubeMembership(arg, now, false);

            if (normalizedType == "youtubemembermilestone")
                return BuildYouTubeMembership(arg, now, true);

            if (normalizedType == "youtubemembershipgift" || normalizedType == "youtubemassmembershipgift")
                return BuildYouTubeMembershipGift(arg, now);

            if (normalizedType == "youtubesuperchat")
                return BuildYouTubeSuper(arg, now, false);

            if (normalizedType == "youtubesupersticker")
                return BuildYouTubeSuper(arg, now, true);

            // Fallback inference from arguments when eventType is omitted or custom
            return InferFromArguments(normalizedSource, arg, now, settings);
        }

        private static IncomingEarning InferFromArguments(
            string normalizedSource,
            Func<string, string> arg,
            DateTimeOffset now,
            EarningsSettings settings)
        {
            if (!string.IsNullOrWhiteSpace(arg("donationAmount")) || !string.IsNullOrWhiteSpace(arg("donationFrom")))
                return BuildStreamlabsDonation(arg, now);

            if (!string.IsNullOrWhiteSpace(arg("tipAmount")) || !string.IsNullOrWhiteSpace(arg("tipUsername")))
                return BuildStreamElementsTip(arg, now);

            if (normalizedSource == "kofi")
            {
                if (!string.IsNullOrWhiteSpace(arg("tier")))
                    return BuildKofiSubscription(arg, now, false);
                if (!string.IsNullOrWhiteSpace(arg("amount")))
                    return BuildKofiPayment(arg, now, EarningsEventKind.Donation, "");
            }

            if (normalizedSource == "patreon")
                return BuildPatreonPledge(arg, now, false);

            if (!string.IsNullOrWhiteSpace(arg("kicks.amount")))
                return BuildKickKicks(arg, now);

            if (!string.IsNullOrWhiteSpace(arg("microAmount")))
            {
                bool isSticker = !string.IsNullOrWhiteSpace(arg("stickerId")) || !string.IsNullOrWhiteSpace(arg("stickerAltText"));
                return BuildYouTubeSuper(arg, now, isSticker);
            }

            if (ParseLong(arg("bits")) > 0)
                return BuildTwitchCheer(arg, now);

            if (normalizedSource == "youtube")
            {
                if (ParseInt(arg("count")) > 0 && !string.IsNullOrWhiteSpace(arg("tier")))
                    return BuildYouTubeMembershipGift(arg, now);
                if (!string.IsNullOrWhiteSpace(arg("levelName")))
                    return BuildYouTubeMembership(arg, now, ParseInt(arg("months")) > 1);
            }

            if (normalizedSource == "kick")
            {
                if (ParseInt(arg("count")) > 0)
                    return BuildKickMassGiftSub(arg, now);
                if (!string.IsNullOrWhiteSpace(arg("recipient.userName")) || !string.IsNullOrWhiteSpace(arg("recipient.userLogin")))
                    return BuildKickGiftSub(arg, now);
                if (ParseInt(arg("monthsSubscribed")) > 1)
                    return BuildKickSub(arg, now, true);
            }

            if (normalizedSource == "twitch")
            {
                if (ParseInt(arg("gifts")) > 0)
                    return BuildTwitchGiftBomb(arg, now);
                if (!string.IsNullOrWhiteSpace(arg("recipientUser")) || !string.IsNullOrWhiteSpace(arg("recipientUserName")))
                    return BuildTwitchGiftSub(arg, now, settings);
                if (ParseInt(arg("cumulative")) > 1)
                    return BuildTwitchSub(arg, now, true);
                if (!string.IsNullOrWhiteSpace(arg("tier")))
                    return BuildTwitchSub(arg, now, false);
            }

            return null;
        }

        private static IncomingEarning BuildTwitchSub(Func<string, string> arg, DateTimeOffset now, bool isResub)
        {
            string tier = FirstNonEmpty(arg("tier"), arg("subTier"), EarningsTier.Tier1);
            bool isMultiMonth = ParseBool(arg("isMultiMonth"));
            int multiMonthDuration = ParseInt(arg("multiMonthDuration"));
            int multiMonthTenure = ParseInt(arg("multiMonthTenure"));

            int quantity = 1;
            if (isMultiMonth && multiMonthDuration > 1 && multiMonthTenure <= 0)
                quantity = multiMonthDuration;

            string note = "";
            if (isResub)
            {
                int cumulative = ParseInt(FirstNonEmpty(arg("cumulative"), arg("cumulativeMonths")));
                if (cumulative > 0)
                    note = cumulative + " months total";
            }
            else if (quantity > 1)
            {
                note = quantity + "-month prepaid sub";
            }

            return new IncomingEarning
            {
                Platform = EarningsPlatform.Twitch,
                Kind = isResub ? EarningsEventKind.Resub : EarningsEventKind.Sub,
                UserId = FirstNonEmpty(arg("userId")),
                DisplayName = FirstNonEmpty(arg("user"), arg("userName"), arg("userLogin")),
                UserLogin = FirstNonEmpty(arg("userLogin"), arg("userName"), arg("user")),
                Tier = EarningsTier.Normalize(EarningsPlatform.Twitch, tier),
                Quantity = quantity,
                Note = note,
                DedupKey = BuildDedupKey("twitch-sub", FirstNonEmpty(arg("msgId"), arg("messageId"), arg("id"))),
                At = now
            };
        }

        private static IncomingEarning BuildTwitchGiftSub(Func<string, string> arg, DateTimeOffset now, EarningsSettings settings)
        {
            bool fromGiftBomb = ParseBool(arg("fromGiftBomb"));
            if (fromGiftBomb && (settings == null || settings.IgnoreTwitchGiftSubFromGiftBomb))
                return null;

            bool isAnon = ParseBool(arg("anonymous"));
            string tier = FirstNonEmpty(arg("tier"), arg("subTier"), EarningsTier.Tier1);
            int monthsGifted = Math.Max(1, ParseInt(FirstNonEmpty(arg("monthsGifted"), arg("duration"))));
            string recipient = FirstNonEmpty(arg("recipientUser"), arg("recipientUserName"));

            string note = "";
            if (!string.IsNullOrWhiteSpace(recipient))
                note = "To " + recipient + (monthsGifted > 1 ? " (" + monthsGifted + " months)" : "");
            else if (monthsGifted > 1)
                note = monthsGifted + " months gifted";

            return new IncomingEarning
            {
                Platform = EarningsPlatform.Twitch,
                Kind = EarningsEventKind.GiftedSub,
                UserId = isAnon ? "" : FirstNonEmpty(arg("userId")),
                DisplayName = isAnon ? "Anonymous" : FirstNonEmpty(arg("user"), arg("userName"), arg("userLogin")),
                UserLogin = isAnon ? "" : FirstNonEmpty(arg("userLogin"), arg("userName"), arg("user")),
                Tier = EarningsTier.Normalize(EarningsPlatform.Twitch, tier),
                Quantity = monthsGifted,
                Note = note,
                DedupKey = BuildDedupKey("twitch-giftsub", FirstNonEmpty(arg("msgId"), arg("messageId"), arg("id"))),
                At = now,
                IsAnonymous = isAnon
            };
        }

        private static IncomingEarning BuildTwitchGiftBomb(Func<string, string> arg, DateTimeOffset now)
        {
            bool isAnon = ParseBool(arg("anonymous"));
            string tier = FirstNonEmpty(arg("tier"), arg("subTier"), EarningsTier.Tier1);
            int gifts = Math.Max(1, ParseInt(FirstNonEmpty(arg("gifts"), arg("subBombCount"), arg("count"))));
            int monthsGifted = Math.Max(1, ParseInt(arg("monthsGifted")));
            int totalSubMonths = gifts * monthsGifted;

            string note = gifts > 1 ? "Gift bomb (" + gifts + " subs)" : "Gift bomb (1 sub)";
            if (monthsGifted > 1)
                note += " x" + monthsGifted + " months";

            return new IncomingEarning
            {
                Platform = EarningsPlatform.Twitch,
                Kind = EarningsEventKind.GiftedSub,
                UserId = isAnon ? "" : FirstNonEmpty(arg("userId")),
                DisplayName = isAnon ? "Anonymous" : FirstNonEmpty(arg("user"), arg("userName"), arg("userLogin")),
                UserLogin = isAnon ? "" : FirstNonEmpty(arg("userLogin"), arg("userName"), arg("user")),
                Tier = EarningsTier.Normalize(EarningsPlatform.Twitch, tier),
                Quantity = totalSubMonths,
                Note = note,
                DedupKey = BuildDedupKey("twitch-giftbomb", FirstNonEmpty(arg("msgId"), arg("messageId"), arg("id"))),
                At = now,
                IsAnonymous = isAnon
            };
        }

        private static IncomingEarning BuildTwitchCheer(Func<string, string> arg, DateTimeOffset now)
        {
            long bits = ParseLong(FirstNonEmpty(arg("bits"), arg("cheerBits")));
            if (bits <= 0) return null;

            bool isAnon = ParseBool(arg("anonymous"));
            string message = Truncate(FirstNonEmpty(arg("message"), arg("rawInput")), 120);

            return new IncomingEarning
            {
                Platform = EarningsPlatform.Twitch,
                Kind = EarningsEventKind.Bits,
                UserId = isAnon ? "" : FirstNonEmpty(arg("userId")),
                DisplayName = isAnon ? "Anonymous" : FirstNonEmpty(arg("user"), arg("userName"), arg("userLogin")),
                UserLogin = isAnon ? "" : FirstNonEmpty(arg("userLogin"), arg("userName"), arg("user")),
                Bits = bits,
                Note = message,
                DedupKey = BuildDedupKey("twitch-cheer", FirstNonEmpty(arg("msgId"), arg("messageId"), arg("id"))),
                At = now,
                IsAnonymous = isAnon
            };
        }

        private static IncomingEarning BuildKickSub(Func<string, string> arg, DateTimeOffset now, bool isResub)
        {
            int duration = Math.Max(1, ParseInt(FirstNonEmpty(arg("duration"), arg("monthsGifted"))));
            int monthsSubscribed = ParseInt(arg("monthsSubscribed"));
            string tier = EarningsTier.Normalize(EarningsPlatform.Kick, arg("tier"));

            string note = "";
            if (isResub && monthsSubscribed > 0)
                note = monthsSubscribed + " months total";
            else if (duration > 1)
                note = duration + " months";

            return new IncomingEarning
            {
                Platform = EarningsPlatform.Kick,
                Kind = isResub ? EarningsEventKind.Resub : EarningsEventKind.Sub,
                UserId = FirstNonEmpty(arg("userId")),
                DisplayName = FirstNonEmpty(arg("user"), arg("userName"), arg("userLogin")),
                UserLogin = FirstNonEmpty(arg("userLogin"), arg("userName"), arg("user")),
                Tier = tier,
                Quantity = duration,
                Note = note,
                DedupKey = BuildDedupKey("kick-sub", FirstNonEmpty(arg("messageId"), arg("id"))),
                At = now
            };
        }

        private static IncomingEarning BuildKickGiftSub(Func<string, string> arg, DateTimeOffset now)
        {
            int quantity = Math.Max(1, ParseInt(FirstNonEmpty(arg("monthsGifted"), arg("duration"), arg("count"))));
            string tier = EarningsTier.Normalize(EarningsPlatform.Kick, arg("tier"));
            string recipient = FirstNonEmpty(arg("recipient.userName"), arg("recipient.userLogin"), arg("recipientUser"));

            return new IncomingEarning
            {
                Platform = EarningsPlatform.Kick,
                Kind = EarningsEventKind.GiftedSub,
                UserId = FirstNonEmpty(arg("userId")),
                DisplayName = FirstNonEmpty(arg("user"), arg("userName"), arg("userLogin")),
                UserLogin = FirstNonEmpty(arg("userLogin"), arg("userName"), arg("user")),
                Tier = tier,
                Quantity = quantity,
                Note = string.IsNullOrWhiteSpace(recipient) ? "" : "To " + recipient,
                DedupKey = BuildDedupKey("kick-giftsub", FirstNonEmpty(arg("messageId"), arg("id"))),
                At = now
            };
        }

        private static IncomingEarning BuildKickMassGiftSub(Func<string, string> arg, DateTimeOffset now)
        {
            int count = Math.Max(1, ParseInt(FirstNonEmpty(arg("count"), arg("gifts"))));
            string tier = EarningsTier.Normalize(EarningsPlatform.Kick, arg("tier"));

            return new IncomingEarning
            {
                Platform = EarningsPlatform.Kick,
                Kind = EarningsEventKind.GiftedSub,
                UserId = FirstNonEmpty(arg("userId")),
                DisplayName = FirstNonEmpty(arg("user"), arg("userName"), arg("userLogin")),
                UserLogin = FirstNonEmpty(arg("userLogin"), arg("userName"), arg("user")),
                Tier = tier,
                Quantity = count,
                Note = "Mass gift (" + count + " subs)",
                DedupKey = BuildDedupKey("kick-massgift", FirstNonEmpty(arg("messageId"), arg("id"))),
                At = now
            };
        }

        private static IncomingEarning BuildKickKicks(Func<string, string> arg, DateTimeOffset now)
        {
            long kicks = ParseLong(FirstNonEmpty(arg("kicks.amount"), arg("kicksAmount"), arg("amount"), arg("kicks")));
            if (kicks <= 0) return null;

            string giftName = FirstNonEmpty(arg("kicks.name"), arg("kicks.tier"));
            string msg = Truncate(FirstNonEmpty(arg("message"), arg("rawInput")), 100);
            string note = !string.IsNullOrWhiteSpace(giftName) && !string.IsNullOrWhiteSpace(msg)
                ? giftName + " · " + msg
                : FirstNonEmpty(giftName, msg);

            string rawId = FirstNonEmpty(arg("messageId"), arg("id"), arg("kicks.createdAt"));

            return new IncomingEarning
            {
                Platform = EarningsPlatform.Kick,
                Kind = EarningsEventKind.Kicks,
                UserId = FirstNonEmpty(arg("userId")),
                DisplayName = FirstNonEmpty(arg("user"), arg("userName"), arg("userLogin")),
                UserLogin = FirstNonEmpty(arg("userLogin"), arg("userName"), arg("user")),
                Kicks = kicks,
                Note = note,
                DedupKey = BuildDedupKey("kick-kicks", rawId),
                At = now
            };
        }

        private static IncomingEarning BuildYouTubeMembership(Func<string, string> arg, DateTimeOffset now, bool isMilestone)
        {
            string tier = EarningsTier.Normalize(EarningsPlatform.YouTube, FirstNonEmpty(arg("levelName"), arg("tier")));
            int months = ParseInt(arg("months"));
            string message = Truncate(arg("message"), 100);
            string note = "";
            if (isMilestone && months > 0)
                note = months + " months" + (string.IsNullOrWhiteSpace(message) ? "" : " · " + message);
            else if (ParseBool(arg("isUpgrade")))
                note = "Membership upgrade";

            return new IncomingEarning
            {
                Platform = EarningsPlatform.YouTube,
                Kind = isMilestone ? EarningsEventKind.Resub : EarningsEventKind.Sub,
                UserId = FirstNonEmpty(arg("userId")),
                DisplayName = FirstNonEmpty(arg("user"), arg("userName"), arg("userLogin")),
                UserLogin = FirstNonEmpty(arg("userLogin"), arg("userName"), arg("user")),
                Tier = tier,
                Quantity = 1,
                Note = note,
                DedupKey = BuildDedupKey("yt-member", FirstNonEmpty(arg("messageId"), arg("id"))),
                At = now
            };
        }

        private static IncomingEarning BuildYouTubeMembershipGift(Func<string, string> arg, DateTimeOffset now)
        {
            int count = Math.Max(1, ParseInt(FirstNonEmpty(arg("count"), arg("gifts"))));
            string tier = EarningsTier.Normalize(EarningsPlatform.YouTube, FirstNonEmpty(arg("tier"), arg("levelName")));

            return new IncomingEarning
            {
                Platform = EarningsPlatform.YouTube,
                Kind = EarningsEventKind.GiftedSub,
                UserId = FirstNonEmpty(arg("userId")),
                DisplayName = FirstNonEmpty(arg("user"), arg("userName"), arg("userLogin")),
                UserLogin = FirstNonEmpty(arg("userLogin"), arg("userName"), arg("user")),
                Tier = tier,
                Quantity = count,
                Note = "Gifted " + count + " membership" + (count == 1 ? "" : "s"),
                DedupKey = BuildDedupKey("yt-gift", FirstNonEmpty(arg("id"), arg("messageId"))),
                At = now
            };
        }

        private static IncomingEarning BuildYouTubeSuper(Func<string, string> arg, DateTimeOffset now, bool isSticker)
        {
            decimal amount = 0m;
            long micros = ParseLong(arg("microAmount"));
            if (micros > 0)
                amount = micros / 1000000m;
            else
                amount = ParseDecimal(arg("amount"));

            if (amount <= 0m) return null;

            string currency = FirstNonEmpty(arg("currencyCode"), arg("currency"), "USD").ToUpperInvariant();
            string note = isSticker
                ? Truncate(FirstNonEmpty(arg("stickerAltText"), "Super Sticker"), 120)
                : Truncate(arg("message"), 120);

            return new IncomingEarning
            {
                Platform = EarningsPlatform.YouTube,
                Kind = isSticker ? EarningsEventKind.SuperSticker : EarningsEventKind.SuperChat,
                UserId = FirstNonEmpty(arg("userId")),
                DisplayName = FirstNonEmpty(arg("user"), arg("userName"), arg("userLogin")),
                UserLogin = FirstNonEmpty(arg("userLogin"), arg("userName"), arg("user")),
                Amount = amount,
                Currency = currency,
                Note = note,
                DedupKey = BuildDedupKey(isSticker ? "yt-sticker" : "yt-superchat", FirstNonEmpty(arg("messageId"), arg("id"))),
                At = now
            };
        }

        private static IncomingEarning BuildStreamlabsDonation(Func<string, string> arg, DateTimeOffset now)
        {
            decimal amount = ParseDecimal(FirstNonEmpty(arg("donationAmount"), arg("donationFormattedAmount"), arg("amount")));
            if (amount <= 0m) return null;

            string currency = FirstNonEmpty(arg("donationCurrency"), arg("currency"), "USD").ToUpperInvariant();
            string donor = FirstNonEmpty(arg("donationFrom"), arg("user"), arg("userName"));
            string message = Truncate(FirstNonEmpty(arg("donationMessage"), arg("message")), 120);
            bool isAnon = string.IsNullOrWhiteSpace(donor) ||
                string.Equals(donor.Trim(), "anonymous", StringComparison.OrdinalIgnoreCase);

            return new IncomingEarning
            {
                Platform = EarningsPlatform.Streamlabs,
                Kind = EarningsEventKind.Donation,
                DisplayName = isAnon ? "Anonymous" : donor.Trim(),
                UserLogin = isAnon ? "" : donor.Trim(),
                Amount = amount,
                Currency = currency,
                Note = message,
                DedupKey = BuildDedupKey("streamlabs-dono", FirstNonEmpty(arg("donationId"), arg("id"))),
                At = now,
                IsAnonymous = isAnon
            };
        }

        private static IncomingEarning BuildStreamElementsTip(Func<string, string> arg, DateTimeOffset now)
        {
            decimal amount = ParseDecimal(FirstNonEmpty(arg("tipAmount"), arg("amount")));
            if (amount <= 0m) return null;

            string currency = FirstNonEmpty(arg("tipCurrency"), arg("currency"), "USD").ToUpperInvariant();
            string donor = FirstNonEmpty(arg("tipUsername"), arg("user"), arg("userName"));
            string message = Truncate(FirstNonEmpty(arg("tipMessage"), arg("message")), 120);
            bool isAnon = string.IsNullOrWhiteSpace(donor) ||
                string.Equals(donor.Trim(), "anonymous", StringComparison.OrdinalIgnoreCase);

            return new IncomingEarning
            {
                Platform = EarningsPlatform.StreamElements,
                Kind = EarningsEventKind.Donation,
                DisplayName = isAnon ? "Anonymous" : donor.Trim(),
                UserLogin = isAnon ? "" : donor.Trim(),
                Amount = amount,
                Currency = currency,
                Note = message,
                DedupKey = BuildDedupKey("streamelements-tip", FirstNonEmpty(arg("tipId"), arg("id"))),
                At = now,
                IsAnonymous = isAnon
            };
        }

        private static IncomingEarning BuildKofiPayment(Func<string, string> arg, DateTimeOffset now, string kind, string label)
        {
            decimal amount = ParseDecimal(arg("amount"));
            if (amount <= 0m) return null;

            string currency = FirstNonEmpty(arg("currency"), "USD").ToUpperInvariant();
            string donor = FirstNonEmpty(arg("from"), arg("user"), arg("userName"));
            string message = Truncate(arg("message"), 120);
            string note = !string.IsNullOrWhiteSpace(label) && !string.IsNullOrWhiteSpace(message)
                ? label + " · " + message
                : FirstNonEmpty(label, message);

            bool isAnon = string.IsNullOrWhiteSpace(donor) ||
                string.Equals(donor.Trim(), "anonymous", StringComparison.OrdinalIgnoreCase);

            return new IncomingEarning
            {
                Platform = EarningsPlatform.Kofi,
                Kind = kind,
                DisplayName = isAnon ? "Anonymous" : donor.Trim(),
                UserLogin = isAnon ? "" : donor.Trim(),
                Amount = amount,
                Currency = currency,
                Note = note,
                DedupKey = BuildDedupKey("kofi", FirstNonEmpty(arg("messageId"), arg("id"))),
                At = now,
                IsAnonymous = isAnon
            };
        }

        private static IncomingEarning BuildKofiSubscription(Func<string, string> arg, DateTimeOffset now, bool isResub)
        {
            decimal amount = ParseDecimal(arg("amount"));
            string currency = FirstNonEmpty(arg("currency"), "USD").ToUpperInvariant();
            string donor = FirstNonEmpty(arg("from"), arg("user"), arg("userName"));
            string tier = EarningsTier.Normalize(EarningsPlatform.Kofi, FirstNonEmpty(arg("tier"), arg("tierName")));
            string message = Truncate(arg("message"), 120);

            bool isAnon = string.IsNullOrWhiteSpace(donor) ||
                string.Equals(donor.Trim(), "anonymous", StringComparison.OrdinalIgnoreCase);

            return new IncomingEarning
            {
                Platform = EarningsPlatform.Kofi,
                Kind = isResub ? EarningsEventKind.Resub : EarningsEventKind.Sub,
                DisplayName = isAnon ? "Anonymous" : donor.Trim(),
                UserLogin = isAnon ? "" : donor.Trim(),
                Tier = tier,
                Quantity = 1,
                Amount = amount,
                Currency = currency,
                Note = message,
                DedupKey = BuildDedupKey("kofi-sub", FirstNonEmpty(arg("messageId"), arg("id"))),
                At = now,
                IsAnonymous = isAnon
            };
        }

        private static IncomingEarning BuildPatreonPledge(Func<string, string> arg, DateTimeOffset now, bool isUpdate)
        {
            string donor = FirstNonEmpty(
                arg("attributes.full_name"),
                arg("user.attributes.full_name"),
                arg("user.full_name"),
                arg("full_name"),
                arg("user"),
                arg("userName"));

            long amountCents = ParseLong(FirstNonEmpty(
                arg("attributes.will_pay_amount_cents"),
                arg("attributes.currently_entitled_amount_cents"),
                arg("will_pay_amount_cents"),
                arg("currently_entitled_amount_cents"),
                arg("entitledTiers[0].Attributes.amount_cents"),
                arg("entitledTiers.0.Attributes.amount_cents")));

            decimal amount = amountCents > 0
                ? amountCents / 100m
                : ParseDecimal(FirstNonEmpty(arg("amount"), arg("pledgeAmount")));

            string currency = FirstNonEmpty(arg("currency"), arg("attributes.currency"), "USD").ToUpperInvariant();
            string rawTier = FirstNonEmpty(
                arg("entitledTiers[0].updatedToTier"),
                arg("entitledTiers[0].Attributes.title"),
                arg("entitledTiers.0.updatedToTier"),
                arg("entitledTiers.0.Attributes.title"),
                arg("tier"));
            string tier = EarningsTier.Normalize(EarningsPlatform.Patreon, rawTier);

            bool isAnon = string.IsNullOrWhiteSpace(donor) ||
                string.Equals(donor.Trim(), "anonymous", StringComparison.OrdinalIgnoreCase);

            return new IncomingEarning
            {
                Platform = EarningsPlatform.Patreon,
                Kind = isUpdate ? EarningsEventKind.Resub : EarningsEventKind.Sub,
                UserId = FirstNonEmpty(arg("user.id"), arg("userId")),
                DisplayName = isAnon ? "Anonymous" : donor.Trim(),
                UserLogin = isAnon ? "" : donor.Trim(),
                Tier = tier,
                Quantity = 1,
                Amount = amount,
                Currency = currency,
                Note = isUpdate ? "Patreon pledge updated" : "Patreon pledge",
                DedupKey = BuildDedupKey("patreon", FirstNonEmpty(arg("eventId"), arg("id"))),
                At = now,
                IsAnonymous = isAnon
            };
        }

        private static string BuildDedupKey(string prefix, string rawId)
        {
            if (string.IsNullOrWhiteSpace(rawId))
                return "";
            return prefix + ":" + rawId.Trim();
        }

        private static string NormalizeToken(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return "";
            return Regex.Replace(raw.Trim(), "[^a-zA-Z0-9]", "").ToLowerInvariant();
        }

        private static string FirstNonEmpty(params string[] values)
        {
            if (values == null) return "";
            foreach (var v in values)
            {
                if (!string.IsNullOrWhiteSpace(v))
                    return v.Trim();
            }
            return "";
        }

        private static bool ParseBool(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string trimmed = raw.Trim();
            if (trimmed == "1") return true;
            bool parsed;
            return bool.TryParse(trimmed, out parsed) && parsed;
        }

        private static int ParseInt(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return 0;
            int parsed;
            if (int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                return parsed;
            decimal dec;
            if (decimal.TryParse(raw.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out dec))
                return (int)Math.Truncate(dec);
            return 0;
        }

        private static long ParseLong(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return 0;
            long parsed;
            if (long.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
                return parsed;
            decimal dec;
            if (decimal.TryParse(raw.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out dec))
                return (long)Math.Truncate(dec);
            return 0;
        }

        private static decimal ParseDecimal(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return 0m;
            string cleaned = raw.Trim();

            decimal direct;
            // Mix It Up can format decimal amounts with the current locale's comma.
            if (decimal.TryParse(cleaned, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out direct))
                return direct;

            // Strip currency symbols / letters (e.g. "$5.00", "€10,50", "CA$12.00")
            var match = Regex.Match(cleaned, @"[0-9]+([.,][0-9]+)?");
            if (!match.Success) return 0m;

            string token = match.Value;
            if (token.IndexOf(',') >= 0 && token.IndexOf('.') < 0)
                token = token.Replace(',', '.');

            decimal parsed;
            return decimal.TryParse(token, NumberStyles.Number, CultureInfo.InvariantCulture, out parsed)
                ? parsed
                : 0m;
        }

        private static string Truncate(string text, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string trimmed = text.Trim();
            if (trimmed.Length <= maxLength) return trimmed;
            return trimmed.Substring(0, maxLength - 1) + "…";
        }
    }
}
