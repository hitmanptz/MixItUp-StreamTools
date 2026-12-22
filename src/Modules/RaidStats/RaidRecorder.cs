using System;
using System.IO;

namespace StreamTools.Modules.RaidStats
{
    public static class RaidRecorder
    {
        public static bool Record(
            string dataFolder,
            string direction,
            Func<string, string> arg,
            DateTimeOffset now)
        {
            var record = RaidRecord.FromArguments(direction, arg, now);
            var store = new RaidHistoryStore(Path.Combine(dataFolder, "raid_history.json"));
            return store.Record(record);
        }
    }
}