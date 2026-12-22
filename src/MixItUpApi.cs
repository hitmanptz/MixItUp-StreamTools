using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using StreamTools.Core;
using StreamTools.Modules.ActionPaywall;

namespace StreamTools;

internal sealed class MixItUpApi(HttpClient http)
{
    // V2 doesn't expose command actions. Only report checks actually seen this session.
    private readonly ConcurrentDictionary<string, bool> observed = new(StringComparer.OrdinalIgnoreCase);

    public void MarkChecked(string id, string name) => observed[id.Length > 0 ? id : name] = true;

    private JObject Get(string route, bool allowMissing = false)
    {
        using var response = http.GetAsync("http://localhost:8911/api/v2/" + route).GetAwaiter().GetResult();
        if (allowMissing && response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return JObject.Parse(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
    }

    public ToolUser FindTwitchUser(string input)
    {
        string key = input.Trim().TrimStart('@');
        if (!Regex.IsMatch(key, "^[a-zA-Z0-9_]{1,25}$")) return null;
        var user = Get("users/Twitch/" + key, true)?["User"]?["PlatformData"]?["Twitch"];
        string id = (string)user?["ID"];
        string login = (string)user?["Username"];
        if (!Regex.IsMatch(id ?? "", "^[0-9]+$") || string.IsNullOrWhiteSpace(login)) return null;
        return new ToolUser(id, login);
    }

    public ActionCatalogResult GetCommands()
    {
        var commands = new List<DiscoveredAction>();
        try
        {
            int skip = 0;
            do
            {
                var page = Get($"commands?skip={skip}&pageSize=100");
                var items = page["Commands"] as JArray ?? throw new InvalidDataException("Missing Commands array.");
                if (items.Count == 0) break;
                foreach (var item in items)
                {
                    string id = (string)item["ID"] ?? "";
                    string name = (string)item["Name"];
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    var triggers = item["Triggers"]?.Values<string>() ?? [];
                    string label = string.Join(", ", triggers);
                    if (label.Length == 0) label = (string)item["Type"] ?? "";
                    if ((bool?)item["IsEnabled"] == false) label += " (disabled)";
                    commands.Add(new DiscoveredAction(id, name, (string)item["GroupName"] ?? "", label,
                        observed.ContainsKey(id) || observed.ContainsKey(name) ? "Wired" : "Unknown"));
                }
                skip += items.Count;
                if (skip >= (int?)page["TotalCount"] || page["TotalCount"] == null) break;
            } while (true);
            return new(commands, "");
        }
        catch (Exception ex)
        {
            return new([], "Check Mix It Up > Services > Developer API. " + ex.Message);
        }
    }
}
