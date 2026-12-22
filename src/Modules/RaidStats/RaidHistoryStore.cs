using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;

namespace StreamTools.Modules.RaidStats
{
    public sealed class RaidHistoryStore
    {
        private static readonly object FileLock = new object();
        private readonly string path;

        public RaidHistoryStore(string path)
        {
            this.path = path;
        }

        public List<RaidRecord> Load()
        {
            lock (FileLock)
            {
                if (!File.Exists(path)) return new List<RaidRecord>();
                try
                {
                    var records = JsonConvert.DeserializeObject<List<RaidRecord>>(File.ReadAllText(path));
                    if (records == null || records.Any(record => record == null || !record.IsValid()))
                        throw new JsonException("Invalid raid history.");
                    return records;
                }
                catch (JsonException ex)
                {
                    throw new InvalidOperationException(
                        "Cannot read raid_history.json. History has not been changed. " +
                        "Fix the file or restore its .bak backup.", ex);
                }
            }
        }

        public bool Record(RaidRecord record)
        {
            if (record == null || !record.IsValid())
                throw new InvalidOperationException("Invalid raid record.");

            lock (FileLock)
            {
                var records = Load();
                if (records.Any(previous => previous.UserId == record.UserId &&
                    previous.Direction == record.Direction && previous.Viewers == record.Viewers &&
                    Math.Abs((previous.At - record.At).TotalSeconds) <= 10))
                {
                    return false;
                }

                records.Add(record);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllText(temporary, JsonConvert.SerializeObject(records, Formatting.Indented), new UTF8Encoding(false));
                    if (File.Exists(path))
                        File.Replace(temporary, path, path + ".bak");
                    else
                        File.Move(temporary, path);
                }
                finally
                {
                    if (File.Exists(temporary)) File.Delete(temporary);
                }
                return true;
            }
        }
    }
}