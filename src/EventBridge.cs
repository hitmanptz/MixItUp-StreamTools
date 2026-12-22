using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using StreamTools.Modules.ActionPaywall;
using StreamTools.Modules.AutoShoutouts;
using StreamTools.Modules.EarningsTracker;
using StreamTools.Modules.RaidStats;

namespace StreamTools;

internal static class EventBridge
{
    public static WebApplication Create(string folder, MixItUpApi api, Action<string> log, int port = 8912)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory });
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.Listen(IPAddress.Loopback, port);
            options.Limits.MaxRequestBodySize = 32768;
        });
        var app = builder.Build();
        var shoutouts = new AutoShoutoutsStore(Path.Combine(folder, "PeterTTX_Data", "auto_shoutout.json"));
        app.Use(async (context, next) =>
        {
            var request = context.Request;
            if (request.Host.Host != "127.0.0.1" || request.Headers.ContainsKey("Origin") ||
                request.Headers["X-StreamTools"] != "1")
            {
                context.Response.StatusCode = 403;
                return;
            }
            try { await next(context); }
            catch (Exception ex)
            {
                log(ex.ToString());
                if (!context.Response.HasStarted) context.Response.StatusCode = 500;
            }
        });

        app.MapPost("/{operation}", (string operation, Dictionary<string, string> body) =>
        {
            // Mix It Up substitutes values into JSON verbatim. Templates URI-escape free text.
            string Arg(string key)
            {
                string value = body.GetValueOrDefault(key) ?? "";
                if (body.TryGetValue(key + "Encoded", out string encoded) && encoded != null)
                    value = Uri.UnescapeDataString(encoded);
                return value.Trim();
            }
            bool Flag(string key) => bool.TryParse(Arg(key), out bool value) && value;
            bool ValidId(string key) => Regex.IsMatch(Arg(key), "^[0-9]+$");
            var now = DateTimeOffset.UtcNow;
            switch (operation)
            {
                case "earning":
                    if (Arg("eventType") == "") return Results.BadRequest();
                    bool saved = EarningsRecorder.RecordFromTrigger(folder, Arg("eventType"), Arg("source"), Arg, now);
                    return Results.Ok(new { saved });

                case "raid":
                    if (Flag("isTest") || Flag("isFromSharedChatGuest")) return Results.Ok(new { saved = false });
                    string direction = Arg("direction");
                    if (direction != "incoming" && direction != "outgoing") return Results.BadRequest();
                    if (direction == "outgoing")
                    {
                        body["raidUser"] = Arg("userName");
                        body["raidUserId"] = ValidId("userId") ? Arg("userId") : api.FindTwitchUser(Arg("userName"))?.Id;
                        if (!ValidId("raidUserId")) return Results.BadRequest();
                    }
                    else if (!ValidId("userId")) return Results.BadRequest();
                    if (!long.TryParse(Arg("viewers"), out long count) || count < 0) return Results.BadRequest();
                    return Results.Ok(new { saved = RaidRecorder.Record(folder, direction, Arg, now) });

                case "shoutout":
                    if (!ValidId("userId")) return Results.BadRequest();
                    return Results.Ok(new { shoutout = shoutouts.Load().Contains(Arg("userId")) });

                case "add":
                case "remove":
                    if (!ValidId("userId") || (!Flag("isModerator") && Arg("broadcastUserId") != Arg("userId")))
                        return Results.StatusCode(403);
                    if (!ValidId("targetId")) return Results.BadRequest();
                    bool changed = operation == "add" ? shoutouts.Add(Arg("targetId")) : shoutouts.Remove(Arg("targetId"));
                    return Results.Ok(new { changed });

                case "command":
                case "reward":
                    if (Arg("actionName") == "" || Arg("actionName").StartsWith('$') || !ValidId("userId") ||
                        !bool.TryParse(Arg("isSubscribed"), out bool subscribed)) return Results.BadRequest();
                    body["triggerName"] = operation == "command" ? "Command Triggered" : "Reward Redemption";
                    string message = "";
                    var runtime = new PaywallRuntime
                    {
                        GetArg = Arg,
                        ResolveUserStatus = (_, _) => new PaywallUserStatus { IsSubscribed = subscribed, RawSubTier = Arg("tier") },
                        SendMessage = text => message = text,
                        LogWarn = log
                    };
                    bool allowed = PaywallEvaluator.Evaluate(folder, runtime);
                    api.MarkChecked(Arg("actionId"), Arg("actionName"));
                    return Results.Ok(new { allowed, message, hasMessage = message.Length != 0, redemption = runtime.Redemption });

                default:
                    return Results.NotFound();
            }
        });
        return app;
    }
}
