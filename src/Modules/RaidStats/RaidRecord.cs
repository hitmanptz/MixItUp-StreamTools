using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Newtonsoft.Json;

namespace StreamTools.Modules.RaidStats
{
    public sealed class RaidRecord
    {
        [JsonProperty(Required = Required.Always)]
        public string Direction { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string UserId { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string Name { get; set; }

        [JsonProperty(Required = Required.Always)]
        public long Viewers { get; set; }

        [JsonProperty(Required = Required.Always)]
        public DateTimeOffset At { get; set; }

        public static RaidRecord FromArguments(string direction, Func<string, string> arg, DateTimeOffset now)
        {
            bool outgoing = direction == "outgoing";
            string id = arg(outgoing ? "raidUserId" : "userId");
            string name = arg(outgoing ? "raidUser" : "user");
            if (string.IsNullOrWhiteSpace(name))
                name = arg(outgoing ? "raidUserName" : "userName");

            if (!long.TryParse(arg("viewers"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long viewers))
                throw new InvalidOperationException("Raid viewer count is missing or invalid. Check the raid trigger arguments.");

            var record = new RaidRecord
            {
                Direction = direction,
                UserId = id,
                Name = string.IsNullOrWhiteSpace(name) ? id : name,
                Viewers = viewers,
                At = now
            };

            if (!record.IsValid())
                throw new InvalidOperationException("Raid user ID, direction, or viewer count is invalid. Check the raid trigger arguments.");

            return record;
        }

        public bool IsValid()
        {
            return (Direction == "incoming" || Direction == "outgoing") &&
                UserId != null && Regex.IsMatch(UserId, "^[0-9]+$") &&
                !string.IsNullOrWhiteSpace(Name) && Viewers >= 0 && At != default(DateTimeOffset);
        }
    }
}