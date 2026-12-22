# StreamTools for Mix It Up

The Windows companion ports [StreamTools for Streamer.bot](https://github.com/hitmanptz/StreamerBot-StreamTools)
with its original Fluent controls, layout, light and dark palettes, About page, and module manifests.
Auto theme follows Windows. No Streamer.bot installation or access to its data is required.

Mix It Up doesn't offer the original DLL host. StreamTools reads Twitch users and commands from
the [Developer API v2](https://mixitup.bot/docs/reference/developer-api) and receives events through
imported [Group Actions](https://mixitup.bot/docs/actions/group-action). It doesn't edit your bot profile.

## Install

1. Extract the Windows x64 package. Run `StreamTools.exe` as your normal Windows user.
   Keep the window open or minimized while streaming. Closing it stops event collection and paywall responses.
   To start automatically, use **Events > Application Launch > External Program** in Mix It Up.
2. In Mix It Up, connect **Services > Developer API**. Leave network sharing off.
   The API runs on localhost port 8911. The companion listens on `127.0.0.1:8912` only.
   Use one profile at a time. Local programs running on your computer are trusted.
3. In each relevant event or command editor, add a **Group Action**, choose **Import Actions**,
   and select the matching `.miucommand` from `actions/`. Inspect the actions and save the command.
   These are action groups, not whole-profile imports. Don't wire both generic and platform events for one notification.
4. Use **Refresh** in the relevant module after an event. Mix It Up's Test Command can perform
   real actions and write data. To test recording without saving, add `"isTest":"true"` to the
   Web Request JSON body. Keep **Ignore test events** checked for earnings.

## Action Paywall

- In StreamTools, choose **All Mix It Up commands**, pick the command, and set the minimum
  Channel Points tier and free tier. You can pause rules, configure defaults, bypass roles,
  and customize denial messages. Use distinct command names. The templates match `$commandname`;
  if you rename a command, update the rule or send its stable `actionId` in the Web Request.
- Import `Paywall-command` into a Twitch chat command or `Paywall-reward` into the **linked command**
  for a Twitch reward created and managed by Mix It Up. Disable **Skip Reward Request Queue**.
  The channel-wide redemption event cannot update redemption status. To use one rule for two commands,
  replace `$commandname` in both `uriescape(...)` actions with the same rule name.
- **Move all protected actions inside the final `$stallowed` equals `true` conditional**, replacing
  the placeholder `stgranted` assignment. Actions outside it still run. A failed request won't
  grant access. Unlisted commands pass unless the default rule is enforced. Paused and unmatched
  rules leave redemption status alone. Active rules cancel denied, free and bypassed redemptions,
  fulfill paid redemptions, and send configured denial messages. Check pending rewards if the app was offline.
- Test with a harmless action before going live. After Refresh, **Wired** means a check arrived
  this session; **Unknown** is not proof that wiring is missing. The API doesn't expose nested actions.

## Auto Shoutouts and Raid Stats

- Add Twitch logins in Auto Shoutouts. Import `Shoutout-auto` into **Chat User Entrance**,
  restricted to Twitch. It checks the stored numeric Twitch ID before sending the native shoutout
  and chat message. Edit the message in the group. Mix It Up's entrance exclusions still apply.
- Optionally create moderator/broadcaster-only Twitch chat commands for `Shoutout-add`,
  `Shoutout-remove`, and `Shoutout-manual`. Pass the target as the first argument, e.g. `!so @alice`.
  The add/remove groups also check the caller's role at the bridge.
- Import `Raid-incoming` into **Twitch Channel Raided** and `Raid-outgoing` into
  **Twitch Channel Outgoing Raid Completed**. Outgoing raids use the destination login and
  fall back to Developer API lookup when the target ID isn't available. Raid Stats keeps lifetime
  history, dates, viewer totals, sorting and search.

## Earnings Tracker

Monthly and all-time views, tier breakdowns, manual entries, viewer merging, persistent aliases,
CSV export and local history use the original StreamTools data model. Pick one group per event:

| Mix It Up events (in order) | Group files (without extension) |
| --- | --- |
| Twitch subscribed, resubscribed, subscription gifted, mass subscriptions gifted, bits cheered | `TwitchSub`, `TwitchResub`, `TwitchGiftSub`, `TwitchGiftBomb`, `TwitchCheer` |
| Kick subscribed, resubscribed, subscription gifted, mass subscriptions gifted, Kicks gifted | `KickSub`, `KickResub`, `KickGiftSub`, `KickMassGiftSub`, `KickKicks` |
| YouTube new member, member milestone, membership gifted, mass membership gifted, Super Chat, Super Sticker | `YouTubeNewSponsor`, `YouTubeMemberMilestone`, `YouTubeMembershipGift`, `YouTubeMassMembershipGift`, `YouTubeSuperChat`, `YouTubeSuperSticker` |
| Streamlabs donation, StreamElements donation | `StreamlabsDonation`, `StreamElementsTip` |
| Ko-fi tip, first membership, recurring membership, shop order, commission | `KofiDonation`, `KofiSubscription`, `KofiResubscription`, `KofiShopOrder`, `KofiCommission` |
| Patreon Subscribed | `PatreonPledgeCreated` or `PatreonPledgeUpdated`, not both |

Enable Mix It Up's mass gift filtering if using individual and batch events together.
For Streamlabs, StreamElements, Ko-fi and Patreon, **set the currency in the imported request**
if it isn't USD. These integrations don't reliably supply a currency code. Patreon reports new
members and tier changes through the same event, not same-tier renewals. Choose the classification
you want or use manual entries. Recording depends on notifications delivered by Mix It Up; it doesn't backfill.

## Data and troubleshooting

Data lives in `%LOCALAPPDATA%\MixItUp-StreamTools\Data`. Back up this directory before migration.
With both apps closed, you can copy `earnings_tracker.json`, `raid_history.json`,
`PeterTTX_Data\auto_shoutout.json`, and `streamtools_theme.json` from an existing StreamTools data
folder. Recreate paywalls for Mix It Up commands; the original action IDs aren't Mix It Up IDs.

Check `errors.log` in the data directory and the Mix It Up logs for failures. Web Requests are
local POSTs with header `X-StreamTools: 1` and a JSON object of string values. Free text in
the imports uses `uriescape` and an `Encoded` suffix. Responses expose `saved`, `changed`,
`shoutout`, or the paywall fields `allowed`, `redemption`, `hasMessage` and `message`.
Never expose the ports publicly.

## Build and verify

Use .NET 10 SDK and Python 3.9+ from the repository root:

```sh
dotnet publish src/StreamTools.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o artifacts/win-x64
python3 build_actions.py
dotnet run --project tests/BridgeChecks.csproj -c Release --self-contained true
```

The executable and 33 imports are in `artifacts/win-x64`. The cross-platform checks use
temporary data, real loopback HTTP and a simulated Developer API, not a live bot. Verify UI,
action imports, identifiers and reward outcomes on Windows before using them live.

MIT license. Original StreamTools by HitmanptZ. Auto Shoutout concept by PeterTTX.
