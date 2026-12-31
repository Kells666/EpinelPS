using System.Text.RegularExpressions;
using EpinelPS.Controllers;
using EpinelPS.LobbyServer.Event;

namespace EpinelPS.Data;

/// <summary>What one entry of the admin event page switches on, in words a player knows.</summary>
public sealed record EventOverview(int BannerId, int EventId, string Slug, string Title, bool IsCollab, bool IsLarge,
    string Month, List<string> Parts, List<(string Zh, string En)> Characters, bool BringsOldBanners)
{
    // Titles of the events in client 154. Newer ones are looked up in the game text, if the server has it.
    private static readonly Dictionary<string, string> Titles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ce_01"] = "CHAINSAW MAN", ["bow-wowparadise"] = "BOW-WOW PARADISE", ["cherryblossom"] = "CHERRY BLOSSOM",
        ["ltk"] = "L.T.K -License to Kill-", ["overzone"] = "Over Zone", ["bunny777"] = "BUNNY X 777",
        ["queensorder"] = "QUEEN'S ORDER", ["bluewaterisland"] = "BLUEWATER ISLAND", ["nya-nyaparadise"] = "NYA NYA PARADISE",
        ["goldenship"] = "GOLDEN SHIP", ["seayouagain"] = "SEA, YOU, AGAIN", ["ce002"] = "NieR:Automata",
        ["schooloflock"] = "SCHOOL OF LOCK", ["dazzlingcupid"] = "DAZZLING CUPID", ["acpufreeze"] = "A.C.P.U.! FREEZE!",
        ["redash"] = "RED ASH", ["alonesurvivor"] = "ALONE SURVIVOR", ["neverland"] = "NEVERLAND",
        ["newyearnewsword"] = "NEW YEAR, NEW SWORD", ["lionheart"] = "LION HEART", ["dirtybackyard"] = "DIRTY BACKYARD",
        ["perfectmaid"] = "PERFECT MAID", ["boomsday"] = "BOOMS DAY", ["ce003"] = "Re:ZERO",
        ["killthelord"] = "KILL THE LORD", ["onemoretime"] = "ONE MORE TIME", ["lastkingdom"] = "LAST KINGDOM",
        ["darkhero"] = "D.ARK HERO", ["goldencoinrush"] = "GOLDEN COIN RUSH", ["claymore"] = "CLAY, MORE!",
        ["beautyfullshot"] = "BEAUTY FULL SHOT", ["juveniledays"] = "JUVENILE DAYS", ["colorless"] = "COLORLESS",
        ["ce004"] = "YOU CAN (NOT) EVADE", ["jinxplayer"] = "JINX PLAYER", ["phantomthiefvsdetective"] = "PHANTOM THIEF VS DETECTIVE",
        ["lifeagain"] = "LIFE AGAIN", ["oldtales"] = "OLD TALES", ["secretgarden"] = "SECRET GARDEN",
        ["icedragonsaga"] = "ICE DRAGON SAGA", ["footstepwalkrun"] = "FOOTSTEP, WALK, RUN", ["wisdomspring"] = "WISDOM SPRING",
        ["romanticvalentine"] = "ROMANTIC VALENTINE", ["ce005"] = "SECOND QUEST", ["forrest"] = "FOR REST",
        ["newflavor"] = "NEW FLAVOR", ["trueflavor"] = "TRUE FLAVOR", ["unbreakablesphere"] = "UNBREAKABLE SPHERE",
        ["arcanearchive"] = "ARCANE ARCHIVE", ["lordforjustice"] = "LORD, FOR JUSTICE", ["ce006"] = "MEMORIES TELLER",
        ["overthehorizon"] = "OVER THE HORIZON", ["boomtheghost"] = "BOOM! THE GHOST!", ["absolute"] = "ABSOLUTE",
        ["coinsinrush"] = "COINS IN RUSH", ["ce007"] = "REBORN EVIL", ["goninjathief"] = "GO! NINJA THIEF!",
        ["goddessfall"] = "GODDESS FALL", ["blankticket"] = "BLANK TICKET", ["terminusticket"] = "TERMINUS TICKET",
        ["arkguardian"] = "ARK GUARDIAN", ["sineditor"] = "SIN EDITOR", ["fatalmaid"] = "FATAL MAID",
        ["ce008"] = "LIE CAUSE RECOIL", ["enterheaven"] = "ENTER HEAVEN", ["2x2love"] = "2X2 LOVE",
        ["goodworld"] = "GOOD WORLD", ["staranis"] = "STAR ANIS", ["bsideidol"] = "B-SIDE IDOL",
        ["bitterspice"] = "BITTER SPICE", ["arkranger"] = "ARK RANGER", ["wavetoyou"] = "WAVE TO YOU",
        ["projectmatis"] = "PROJECT MATIS", ["ce009"] = "PERSONA ON FRONTLINE", ["greatvillainunion"] = "GREAT VILLAIN UNION",
        ["coinrushshowdown"] = "COIN RUSH SHOWDOWN", ["littlewitchtrick"] = "LITTLE WITCH TRICK", ["marian"] = "MARIA-n",
        ["skyontherock"] = "SKY ON THE ROCK", ["acpuhohoholdit"] = "A.C.P.U.! HO HO HOLD IT!"
    };

    private static readonly Dictionary<EventSystemType, string> PartOf = new()
    {
        [EventSystemType.StoryEvent] = "story", [EventSystemType.FieldHubEvent] = "story",
        [EventSystemType.ChallengeModeEvent] = "challenge", [EventSystemType.CooperationEvent] = "coop",
        [EventSystemType.ShopEvent] = "shop", [EventSystemType.LoginEvent] = "login", [EventSystemType.EventPass] = "pass",
        [EventSystemType.PickupGachaEvent] = "recruit", [EventSystemType.BoxGachaEvent] = "costume",
        [EventSystemType.GachaPayback] = "payback"
    };

    private static readonly string[] Order = ["story", "challenge", "coop", "minigame", "shop", "login", "pass", "recruit", "payback", "costume"];

    /// <summary>Every event that can be switched on, newest first.</summary>
    public static List<EventOverview> All()
    {
        var titles = GameData.Instance.archiveRecordManagerTable.Values
            .Where(r => r.RecordMainArchiveEventId != 0 && !string.IsNullOrEmpty(r.RecordTitleLocale))
            .GroupBy(r => r.RecordMainArchiveEventId).ToDictionary(g => g.Key, g => g.First().RecordTitleLocale!);
        return [.. GameData.Instance.LobbyPrivateBannerTable.Values.Reverse().Select(b => Describe(b, titles))];
    }

    private static EventOverview Describe(LobbyPrivateBannerRecord banner, Dictionary<int, string> titles)
    {
        var data = GameData.Instance;
        string slug = (banner.PrivateBannerResource ?? "").Replace("btn_event_enter_", "");
        // Events from 2022-2023 share one resource table, so each of them also brings the banners of all the others
        var own = data.eventManagers.Values.Where(e => e.Id == banner.EventId || e.ParentsEventId == banner.EventId || e.SetField == banner.EventId).ToList();
        bool old = own.Any(e => e.Id != banner.EventId && e.EventBannerResourceTable == "event_old");
        var events = old ? own : [.. EventHelper.GetBannerEventIds(banner).Where(data.eventManagers.ContainsKey).Select(id => data.eventManagers[id])];

        var parts = events.Select(e => PartOf.GetValueOrDefault(e.EventSystemType, IsMinigame(e.EventSystemType) ? "minigame" : ""))
            .Where(p => p != "").ToHashSet();
        var pickups = events.Where(e => e.EventSystemType == EventSystemType.PickupGachaEvent).Select(e => e.Id).ToHashSet();
        var groups = data.gachaTypes.Values.Where(g => g.Type == GachaPremiumType.GachaPickup && pickups.Contains(g.EventId)).Select(g => g.PickupCharGroupId).ToHashSet();
        var characters = data.GachaListProb.Values.Where(l => l.GachaSubType == GachaSubType.PickupCharacter && groups.Contains(l.GroupId))
            .Select(l => l.GachaId).Distinct().Where(data.CharacterTable.ContainsKey)
            .Select(id => AdminApiController.AdminNames(data.CharacterTable[id].NameLocalkey)).Distinct().ToList();

        bool collab = slug.StartsWith("ce0") || slug.StartsWith("ce_");
        return new(banner.Id, banner.EventId, slug, FindTitle(slug, titles.GetValueOrDefault(banner.EventId)), collab,
            data.eventManagers.GetValueOrDefault(banner.EventId)?.EventSystemType == EventSystemType.FieldHubEvent,
            FindMonth(events), [.. Order.Where(parts.Contains)], characters, old);
    }

    private static bool IsMinigame(EventSystemType type) =>
        (int)type is 14 or 18 or 19 or 23 or 24 or 25 or 29 or 30 or 31 or 32 or 33 or 34 or 35 or 36 or 37 or 38 or 39 or 41 or 42 or 43 or 44
            or 50 or 51 or 52 or 53 or 54 or 56 or 57 or 60 or 61 or 62 or 64 or 65 or 67 or 70;

    private static string FindTitle(string slug, string? archiveKey)
    {
        string Text(string key)
        {
            var text = LocaleNameResolver.Resolve(key, "en");
            return text == key ? "" : text.Trim();
        }
        if (Titles.TryGetValue(slug, out var known)) return known;
        if (archiveKey != null && Text(archiveKey) is { Length: > 0 } archive) return archive;
        if (Text($"Locale_Bgm:bgm_theme_{slug}_01") is { Length: > 0 } theme) return theme;
        // Profile rewards are called "TITLE Special Sticker I"
        foreach (var key in new[] { $"sticker_{slug}_01_name", $"bg_{slug}_01_name", $"title_{slug}_name", $"sticker_{slug}_02_name" })
            if (Regex.Match(Text("Locale_Profile:" + key), @"^(.+?) (Premium|Special) ") is { Success: true } m) return m.Groups[1].Value;
        return slug;
    }

    private static string FindMonth(List<EventManagerRecord> events)
    {
        foreach (var e in events)
            if (Regex.Match(e.EventBannerResourceTable ?? "", @"^event_(\d\d)(\d\d)\d\d$") is { Success: true } m)
                return $"20{m.Groups[1].Value}-{m.Groups[2].Value}";
        return "";
    }
}
