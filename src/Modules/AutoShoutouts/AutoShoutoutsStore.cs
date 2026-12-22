using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace StreamTools.Modules.AutoShoutouts
{
    public sealed class AutoShoutoutsStore
    {
        private static readonly object FileLock = new object();
        private readonly string path;

        public AutoShoutoutsStore(string path)
        {
            this.path = path;
        }

        public List<string> Load()
        {
            lock (FileLock)
            {
                return Read();
            }
        }

        private List<string> Read()
        {
            if (!File.Exists(path)) return new List<string>();
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json)) return new List<string>();

            try
            {
                var array = JToken.Parse(json) as JArray;
                if (array == null || array.Any(value => value.Type != JTokenType.String ||
                    !Regex.IsMatch((string)value, "^[0-9]+$")))
                {
                    throw new JsonException("Expected an array of Twitch user ID strings.");
                }
                return array.Select(value => (string)value).Distinct().ToList();
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException(
                    "Cannot read auto_shoutout.json. The file has not been changed. " +
                    "Fix the JSON or restore a backup, then click Refresh.", ex);
            }
        }

        public bool Add(string id)
        {
            if (id == null || !Regex.IsMatch(id, "^[0-9]+$"))
                throw new InvalidOperationException("Twitch returned an invalid user ID.");
            return Change(id, true);
        }

        public bool Remove(string id)
        {
            return Change(id, false);
        }

        private bool Change(string id, bool adding)
        {
            lock (FileLock)
            {
                var ids = Read();
                if (adding)
                {
                    if (ids.Contains(id)) return false;
                    ids.Add(id);
                }
                else if (!ids.Remove(id))
                {
                    return false;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllText(temporary, JsonConvert.SerializeObject(ids), new UTF8Encoding(false));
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