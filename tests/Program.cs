using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using StreamTools;
using StreamTools.Modules.ActionPaywall;
using StreamTools.Modules.EarningsTracker;
using StreamTools.Modules.RaidStats;

static void Check(bool ok, string name)
{
    if (!ok) throw new Exception("Failed: " + name);
}

var folder = Directory.CreateTempSubdirectory("streamtools-checks-");
using var fake = new HttpClient(new DeveloperApi());
var api = new MixItUpApi(fake);
await using var server = EventBridge.Create(folder.FullName, api, Console.Error.WriteLine, 0);
await server.StartAsync();
try
{
    using var client = new HttpClient { BaseAddress = new Uri(server.Urls.Single()) };
    async Task<JsonElement> Post(string endpoint, object data)
    {
        using var result = await client.PostAsJsonAsync(endpoint, data);
        result.EnsureSuccessStatusCode();
        return await result.Content.ReadFromJsonAsync<JsonElement>();
    }

    Check((await client.PostAsJsonAsync("earning", new { })).StatusCode == HttpStatusCode.Forbidden, "header required");
    client.DefaultRequestHeaders.Add("X-StreamTools", "1");
    Check(api.FindTwitchUser("alice").Id == "42", "platform ID rather than Mix It Up ID");
    Check(api.GetCommands().Actions.Count == 2, "paginated commands");
    var store = new PaywallStore(PaywallStore.GetDefaultPath(folder.FullName));
    store.UpsertRule(new PaywallRule { ActionName = "Play Game", MinFreeTier = 2000, MinPointsTier = 1000 });
    object Viewer(string tier, string broadcaster = "1") => new
    {
        actionNameEncoded = "Play%20Game", userName = "alice", userId = "42", broadcastUserId = broadcaster,
        isSubscribed = (tier != "").ToString(), tier
    };
    var denied = await Post("command", Viewer("Tier 1"));
    Check(!denied.GetProperty("allowed").GetBoolean() && denied.GetProperty("hasMessage").GetBoolean(), "deny command");
    Check(api.GetCommands().Actions[1].WiringLabel == "Wired", "observed wiring");
    foreach (var (tier, broadcaster, allowed, redemption) in new[]
    {
        ("", "1", false, "cancel"), ("Tier 1", "1", true, "fulfill"),
        ("Tier 2", "1", true, "cancel"), ("", "42", true, "cancel")
    })
    {
        var result = await Post("reward", Viewer(tier, broadcaster));
        Check(result.GetProperty("allowed").GetBoolean() == allowed &&
              result.GetProperty("redemption").GetString() == redemption, "reward " + tier + "/" + broadcaster);
    }

    var editor = new { userId = "1", targetId = "42", isModerator = "true" };
    Check((await client.PostAsJsonAsync("add", new { userId = "1", targetId = "42" })).StatusCode == HttpStatusCode.Forbidden,
        "viewer cannot add");
    await Post("add", editor);
    Check((await Post("shoutout", new { userId = "42" })).GetProperty("shoutout").GetBoolean(), "shoutout added");
    await Post("remove", editor);
    Check(!(await Post("shoutout", new { userId = "42" })).GetProperty("shoutout").GetBoolean(), "shoutout removed");

    var incoming = new { direction = "incoming", userId = "42", userName = "alice", viewers = "17" };
    await Post("raid", incoming);
    await Post("raid", incoming);
    await Post("raid", new { direction = "outgoing", userNameEncoded = "alice", viewers = "10" });
    var raids = new RaidHistoryStore(Path.Combine(folder.FullName, "raid_history.json")).Load();
    Check(raids.Count == 2 && raids.Last().Direction == "outgoing" && raids.Last().UserId == "42", "raid lookup and dedup");

    await Post("earning", new { eventType = "TwitchCheer", bits = "999", isTest = "true" });
    int events = 0;
    foreach (string path in Directory.GetFiles("artifacts/win-x64/actions", "*.miucommand"))
    {
        using var template = JsonDocument.Parse(File.ReadAllText(path));
        foreach (var action in template.RootElement.GetProperty("Actions").EnumerateArray())
        {
            if (!action.TryGetProperty("Url", out var url) || !url.GetString().EndsWith("/earning")) continue;
            var fields = JsonSerializer.Deserialize<Dictionary<string, string>>(action.GetProperty("RequestBody").GetString());
            foreach (var key in fields.Keys.ToList())
            {
                if (!fields[key].StartsWith('$')) continue;
                fields[key] = key switch
                {
                    "tierEncoded" => "Tier%202", "userNameEncoded" => "alice", "currency" => "EUR",
                    "amount" => "12,50", "anonymous" => "false", "bits" => "100", _ => "2"
                };
            }
            Check((await Post("earning", fields)).GetProperty("saved").GetBoolean(), path);
            events++;
        }
    }
    var entries = new EarningsStore(EarningsStore.GetDefaultPath(folder.FullName)).Load().Entries;
    var history = entries.SelectMany(e => e.Events).ToList();
    Check(events == 25 && history.Count == events && entries.Sum(e => e.Bits) == 100, "all earnings and test suppression");
    Check(history.Any(e => e.Amount == 12.50m) && !history.Any(e => e.Amount == 1250m), "decimal comma");
    Console.WriteLine("Bridge checks passed, including all 25 earnings templates.");
}
finally
{
    await server.StopAsync();
    folder.Delete(true);
}

sealed class DeveloperApi : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var data = request.RequestUri.PathAndQuery switch
        {
            "/api/v2/users/Twitch/alice" => """{"User":{"ID":"internal","PlatformData":{"Twitch":{"ID":"42","Username":"alice"}}}}""",
            "/api/v2/commands?skip=0&pageSize=100" => """{"Commands":[{"Name":"Other","ID":"1"}],"TotalCount":2}""",
            "/api/v2/commands?skip=1&pageSize=100" => """{"Commands":[{"Name":"Play Game","ID":"2","Triggers":["!play"]}],"TotalCount":2}""",
            _ => throw new Exception("Unexpected API request: " + request.RequestUri)
        };
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(data) });
    }
}
