using System;
using System.Collections.Generic;
using System.Linq;

namespace StreamTools.Modules.RaidStats
{
    public sealed class RaidSummary
    {
        public string UserId { get; set; }
        public string Name { get; set; }
        public long Sent { get; set; }
        public long Received { get; set; }
        public long ViewersSent { get; set; }
        public long ViewersReceived { get; set; }
        public DateTimeOffset? LastSent { get; set; }
        public DateTimeOffset? LastReceived { get; set; }

        public static List<RaidSummary> FromRecords(IEnumerable<RaidRecord> records)
        {
            return records.GroupBy(record => record.UserId).Select(group =>
            {
                var sent = group.Where(record => record.Direction == "outgoing").ToList();
                var received = group.Where(record => record.Direction == "incoming").ToList();
                return new RaidSummary
                {
                    UserId = group.Key,
                    Name = group.OrderByDescending(record => record.At).First().Name,
                    Sent = sent.Count,
                    Received = received.Count,
                    ViewersSent = sent.Sum(record => record.Viewers),
                    ViewersReceived = received.Sum(record => record.Viewers),
                    LastSent = sent.Select(record => (DateTimeOffset?)record.At).Max(),
                    LastReceived = received.Select(record => (DateTimeOffset?)record.At).Max()
                };
            }).OrderByDescending(row => row.Received).ThenByDescending(row => row.Sent).ToList();
        }
    }
}