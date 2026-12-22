"""Build Mix It Up Group Action imports without accessing a live profile."""
import json
from pathlib import Path
from uuid import NAMESPACE_URL, uuid5


OUTPUT = Path(__file__).resolve().parent / "artifacts" / "win-x64" / "actions"


def action(kind, **fields):
    return {"$type": f"MixItUp.Base.Model.Actions.{kind}ActionModel, MixItUp.Base",
            "Type": kind, "Enabled": True, "Name": kind, **fields}


def assign(key, value):
    return action("SpecialIdentifier", SpecialIdentifierName=key, ReplacementText=value,
                  ReplaceSpecialIdentifiersInFunctions=True)


def when(key, value, *actions):
    clause = {"ComparisionType": "Equals", "Value1": "$" + key, "Value2": value, "Value3": ""}
    return action("Conditional", Operator="And", Clauses=[clause], Actions=actions)


def request(endpoint, fields, *outputs):
    actions = []
    body = {}
    for key, value in fields.items():
        if key in ("actionName", "userName", "tier", "message", "recipientUser", "kicks.name"):
            identifier = "stinput" + key.lower().replace(".", "")
            actions.append(assign(identifier, f"uriescape({value})"))
            body[key + "Encoded"] = "$" + identifier
        else:
            body[key] = value
    # A failed request leaves previous identifiers intact. Clear branch selectors first.
    mapping = {key: "st" + key.lower() for key in outputs}
    actions.extend(assign(identifier, "unset") for identifier in mapping.values())
    actions.append(action("WebRequest", Url="http://127.0.0.1:8912/" + endpoint,
                          HttpMethod="POST", CustomHeaders={"X-StreamTools": "1"},
                          RequestBody=json.dumps(body), ResponseType="JSONToSpecialIdentifiers",
                          JSONToSpecialIdentifiers=mapping))
    return actions


def export(name, actions):
    def identify(node, path):
        node["ID"] = str(uuid5(NAMESPACE_URL, "MixItUp-StreamTools/" + path))
        for index, child in enumerate(node.get("Actions", [])):
            identify(child, f"{path}/{index}")

    command = {"$type": "MixItUp.Base.Model.Commands.CustomCommandModel, MixItUp.Base",
               "Name": "StreamTools " + name, "Type": "Custom", "IsEnabled": True, "Actions": actions}
    identify(command, name)
    (OUTPUT / (name + ".miucommand")).write_text(json.dumps(command, indent=2) + "\n", encoding="utf-8")


def twitch():
    user = dict(userId="$usertwitchid", userName="$username")
    roles = dict(userId="$usertwitchid", broadcastUserId="$streamerusertwitchid", isModerator="$userismod")
    for endpoint in ("command", "reward"):
        fields = dict(roles, userName="$username", actionName="$commandname", isVip="$userisvip",
                      isSubscribed="$userissubscriber", tier="$usersubtier")
        actions = request(endpoint, fields, "allowed", "redemption", "message", "hasMessage")
        if endpoint == "reward":
            for result, status in (("cancel", "Canceled"), ("fulfill", "Fulfilled")):
                actions.append(when("stredemption", result, action("Twitch", ActionType="UpdateRedemptionStatus",
                                                                  RedemptionStatus=status)))
        actions.append(when("sthasmessage", "true", action("Chat", ChatText="$stmessage")))
        actions.append(when("stallowed", "true", assign("stgranted", "true")))
        export("Paywall-" + endpoint, actions)

    for endpoint in ("add", "remove"):
        export("Shoutout-" + endpoint, request(endpoint, dict(roles, targetId="$targetusertwitchid"), "changed"))
    for mode, login in (("auto", "$username"), ("manual", "$targetusername")):
        shout = [action("Twitch", ActionType="SendShoutout", Username=login),
                 action("Chat", ChatText=f"Go check out {login}! https://twitch.tv/{login}")]
        if mode == "auto":
            shout = request("shoutout", {"userId": "$usertwitchid"}, "shoutout") + [when("stshoutout", "true", *shout)]
        export("Shoutout-" + mode, shout)
    export("Raid-incoming", request("raid", dict(user, direction="incoming", viewers="$raidviewercount"), "saved"))
    outgoing = dict(direction="outgoing", userId="$targetusertwitchid", userName="$arg1text", viewers="$raidviewercount")
    export("Raid-outgoing", request("raid", outgoing, "saved"))


def earnings():
    def event(kind, **fields):
        fields.update(eventType=kind, userName="$username")
        if kind.startswith(("Twitch", "Kick", "YouTube")):
            fields["userId"] = "$usertwitchid" if kind.startswith("Twitch") else (
                "$userkickid" if kind.startswith("Kick") else "$userid")
        export(kind, request("earning", fields, "saved"))

    sub = dict(tier="$usersubplan", isMultiMonth="true", multiMonthDuration="$usersubdurationmonths")
    event("TwitchSub", **sub)
    event("TwitchResub", **sub, cumulative="$usersubmonths")
    event("TwitchGiftSub", tier="$usersubplan", monthsGifted="$usersubmonthsgifted",
          recipientUser="$targetusername", anonymous="$isanonymous")
    event("TwitchGiftBomb", tier="$usersubplan", gifts="$subsgiftedamount", anonymous="$isanonymous")
    event("TwitchCheer", bits="$bitsamount", anonymous="$isanonymous", message="$message")
    event("KickSub", duration="$usersubmonths")
    event("KickResub", monthsSubscribed="$usersubmonths")
    event("KickGiftSub", recipientUser="$targetusername")
    event("KickMassGiftSub", count="$subsgiftedamount")
    event("KickKicks", kicksAmount="$kicksamount", message="$message", **{"kicks.name": "$giftname"})
    event("YouTubeNewSponsor", tier="$usersubplan")
    event("YouTubeMemberMilestone", tier="$usersubplan", months="$usersubmonths", message="$message")
    event("YouTubeMembershipGift", tier="$usersubplan")
    event("YouTubeMassMembershipGift", tier="$usersubplan", count="$subsgiftedamount")
    event("YouTubeSuperChat", amount="$amountnumber", currency="$currencytype", message="$message")
    event("YouTubeSuperSticker", amount="$amountnumber", currency="$currencytype")
    for kind in ("StreamlabsDonation", "StreamElementsTip", "KofiDonation", "KofiSubscription",
                 "KofiResubscription", "KofiShopOrder", "KofiCommission"):
        fields = dict(amount="$donationamountnumber", currency="USD", message="$donationmessage")
        if kind in ("KofiSubscription", "KofiResubscription"):
            fields["tier"] = "$kofitiername"
        event(kind, **fields)
    for kind in ("PatreonPledgeCreated", "PatreonPledgeUpdated"):
        event(kind, amount="$patreontieramount", currency="USD", tier="$patreontiername", userId="$usertwitchid")


if __name__ == "__main__":
    OUTPUT.mkdir(parents=True, exist_ok=True)
    twitch()
    earnings()
