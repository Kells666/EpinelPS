using EpinelPS.Data;
using EpinelPS.Database;
using EpinelPS.Utils;

namespace EpinelPS.LobbyServer.Guild;

/// <summary>
/// Unions with a single member, the founder. The union is stored in the founder's save.
/// </summary>
public static class Unions
{
    private const int Master = 1;
    private const int DailyLimit = 100;                                 // DailyGuildMemberContributionLimit
    private const int CreationPrice = 500;                              // GuildCreationCurrencyValue, in gems
    private const int MinJoinLevel = 10, MaxJoinLevel = 100;
    private const int Unranked = (int)UnionRaidRankingTier.Beginner;    // 0 would be Challenger, which needs a tier number

    private static IEnumerable<User> Founders => JsonDb.Instance.Users.Where(u => u.Guild.Union != null);
    private static User? Find(long id) => id > 0 ? Founders.FirstOrDefault(u => u.Guild.guildId == id) : null;

    private static int Today(User user) => user.Guild.Union!.ActivityByDay.GetValueOrDefault(Day(0));
    private static int Week(User user) { int from = Day(-6); return user.Guild.Union!.ActivityByDay.Where(p => p.Key >= from).Sum(p => p.Value); }
    private static int Day(int offset) => int.Parse(DateTime.UtcNow.AddHours(-JsonDb.Instance.ResetHourUtcTime).AddDays(offset).ToString("yyyyMMdd"));

    private static NetGuildData Data(User user)
    {
        var u = user.Guild.Union!;
        return new NetGuildData
        {
            Gsn = user.Guild.guildId ?? 0, Name = u.Name, Desc = u.Desc, Notice = u.Notice, Locale = u.Locale, Emblem = u.Emblem,
            JoinType = u.JoinType, JoinLevel = u.JoinLevel, Grade = u.Grade, Exp = u.Exp, ActivityPoint = u.ActivityPoint,
            ActivityPointDaily = Today(user), ActivityPointRecent = Week(user), UnionRaidTier = Unranked
        };
    }

    public static NetSimpleGuildData? Summary(User user) => user.Guild.Union is not { } u ? null : new NetSimpleGuildData
    {
        Gsn = user.Guild.guildId ?? 0, Name = u.Name, Emblem = u.Emblem, Grade = u.Grade, MemberCount = 1, ActivityPoint = u.ActivityPoint,
        ActivityPointDaily = Today(user), ActivityPointRecent = Week(user), UnionRaidTier = Unranked
    };

    private static NetGuildMemberData Member(User user)
    {
        var profile = LobbyHandler.CreateWholeUserDataFromDbUser(user);
        return new NetGuildMemberData
        {
            Usn = (long)user.ID, Nickname = profile.Nickname, Type = Master, JoinedAt = user.Guild.Union!.CreatedAt, Lv = profile.Lv,
            Server = profile.Server, LastActionAt = profile.LastActionAt, Icon = profile.Icon, IconPrism = profile.IconPrism, Frame = profile.Frame,
            TeamCombat = NetUtils.GetDisplayedTeam(user).TeamCombat, UserTitleId = profile.UserTitleId,
            ActivityPointDaily = Today(user), ActivityPointRecent = Week(user),
            SendMailAt = new(), UserTitleDisplayData = new()
        };
    }

    private static bool NameTaken(string name, User except) =>
        Founders.Any(u => u != except && string.Equals(u.Guild.Union!.Name, name, StringComparison.OrdinalIgnoreCase));

    private static bool PayGems(User user, long cost)
    {
        long fromFree = Math.Min(Math.Max(0, user.GetCurrencyVal(CurrencyType.FreeCash)), cost), fromPaid = cost - fromFree;
        if (user.GetCurrencyVal(CurrencyType.ChargeCash) < fromPaid) return false;
        if (fromFree > 0) user.AddCurrency(CurrencyType.FreeCash, -fromFree);
        if (fromPaid > 0) user.AddCurrency(CurrencyType.ChargeCash, -fromPaid);
        return true;
    }

    private static IEnumerable<NetUserCurrencyData> Gems(User user) => new[] { CurrencyType.FreeCash, CurrencyType.ChargeCash }
        .Select(t => new NetUserCurrencyData { Type = (int)t, Value = user.GetCurrencyVal(t) });

    public static ResCreateGuild Create(User user, ReqCreateGuild req)
    {
        if (user.Guild.Union != null) return new() { Result = CreateGuildResult.AlreadyJoin };
        string name = req.Name.Trim();
        if (name.Length is 0 or > 20) return new() { Result = CreateGuildResult.Inappropriate };
        if (NameTaken(name, user)) return new() { Result = CreateGuildResult.ExistName };
        int emblem = req.Emblem == 0 ? 1 : req.Emblem;
        if (!GameData.Instance.GuildEmblemTable.TryGetValue(emblem, out var row) || row.Grade > 1)
            throw new BadHttpRequestException("This emblem is not available to a new union.", 400);
        if (!PayGems(user, CreationPrice)) throw new BadHttpRequestException("Not enough gems to create a union.", 400);

        int id = 1;
        while (JsonDb.Instance.Users.Any(u => u.Guild.guildId == id)) id++;
        user.Guild.guildId = id;
        user.Guild.LeaveAt = null;
        user.Guild.Union = new UnionData { Name = name, Emblem = emblem, Locale = req.Locale, JoinLevel = MinJoinLevel, CreatedAt = DateTime.UtcNow.Ticks };
        JsonDb.Save();

        var response = new ResCreateGuild { Guild = Data(user), Members = { Member(user) } };
        response.Currencies.AddRange(Gems(user));
        return response;
    }

    public static ResGetGuild Get(User user, ReqGetGuild req)
    {
        var response = new ResGetGuild { IsSimple = req.IsSimple };
        if (user.Guild.Union == null || (req.Gsn != 0 && req.Gsn != user.Guild.guildId)) return response;
        response.Guild = Data(user);
        response.Members.Add(Member(user));
        return response;
    }

    public static ResGetGuildPublicInfo PublicInfo(long id)
    {
        var response = new ResGetGuildPublicInfo();
        if (Find(id) is not { } founder) return response;
        response.Guild = Data(founder);
        response.Members.Add(Member(founder));
        return response;
    }

    public static ResRecommendGuildList Recommend()
    {
        var response = new ResRecommendGuildList();
        response.Guilds.AddRange(Founders.Select(u => Summary(u)!));
        return response;
    }

    public static ResSearchGuildList Search(string text)
    {
        var response = new ResSearchGuildList();
        text = text.Trim();
        if (text.Length > 0)
            response.Guilds.AddRange(Founders.Where(u => u.Guild.guildId.ToString() == text || u.Guild.Union!.Name.Contains(text, StringComparison.OrdinalIgnoreCase)).Select(u => Summary(u)!));
        return response;
    }

    public static ResGetGuildLog Log(User user) => user.Guild.Union is not { } union
        ? new() { Result = GetGuildLogResult.NotMember }
        : new() { Logs = { new NetGuildLog { Seq = 1, Id = "GUILD_JOURNAL_GUILD_CREATE", CreatedAt = union.CreatedAt, Arguments = { new NetGuildLogArgs { Value = LobbyHandler.CreateWholeUserDataFromDbUser(user).Nickname } } } } };

    public static ResGetGuildChatList Chat(User user) => user.Guild.Union == null
        ? new() { Result = GetGuildChatListResult.NotMember }
        : new() { MemberList = { Member(user) } };

    public static ResUpdateGuildNotice SetNotice(User user, ReqUpdateGuildNotice req)
    {
        var response = new ResUpdateGuildNotice { BanEndTime = new() };
        if (user.Guild.Union is not { } union) { response.Result = SetGuildNoticeResult.NotMember; return response; }
        if (req.Notice.Length > 200) { response.Result = SetGuildNoticeResult.Inappropriate; return response; }
        union.Notice = req.Notice;
        JsonDb.Save();
        return response;
    }

    public static ResUpdateGuildSettings2 SetSettings(User user, ReqUpdateGuildSettings2 req)
    {
        var response = new ResUpdateGuildSettings2 { BanEndTime = new() };
        if (user.Guild.Union is not { } union) { response.Result = SetGuildDescResult.NotMember; return response; }
        if (!GameData.Instance.GuildEmblemTable.TryGetValue(req.Emblem, out var row) || row.Grade > union.Grade ||
            req.JoinLevel is < MinJoinLevel or > MaxJoinLevel || req.JoinType is < 0 or > 2 || req.Desc.Length > 500)
        { response.Result = SetGuildDescResult.Inappropriate; return response; }
        union.Desc = req.Desc;
        union.Emblem = req.Emblem;
        union.Locale = req.Locale;
        union.JoinType = req.JoinType;
        union.JoinLevel = req.JoinLevel;
        JsonDb.Save();
        return response;
    }

    public static ResDeleteGuild Delete(User user, long id)
    {
        if (user.Guild.Union == null || (id != 0 && id != user.Guild.guildId)) throw new BadHttpRequestException("Not the master of this union.", 400);
        long now = DateTime.UtcNow.Ticks;
        user.Guild = new GuildData { LeaveAt = now };
        JsonDb.Save();
        return new ResDeleteGuild { GuildLeaveAt = now };
    }

    /// <summary>Daily mission points also count for the union, up to 100 a day. The caller saves.</summary>
    public static void AddActivity(User user, int points)
    {
        if (user.Guild.Union is not { } union) return;
        int credit = Math.Min(points, DailyLimit - Today(user));
        if (credit <= 0) return;
        union.ActivityByDay[Day(0)] = Today(user) + credit;
        union.ActivityPoint += credit;
        union.Exp += credit;
        while (GameData.Instance.GuildTable.TryGetValue(union.Grade, out var level) && level.Exp > 0 && union.Exp >= level.Exp &&
               GameData.Instance.GuildTable.ContainsKey(union.Grade + 1))
        {
            union.Exp -= level.Exp;
            union.Grade++;
        }
    }
}

[GameRequest("/guild/create")]
public class GuildCreate : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqCreateGuild>();
        await WriteDataAsync(Unions.Create(GetUser(), req));
    }
}

[GameRequest("/guild/get")]
public class GuildGet : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqGetGuild>();
        await WriteDataAsync(Unions.Get(GetUser(), req));
    }
}

[GameRequest("/guild/publicinfo")]
public class GuildPublicinfo : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqGetGuildPublicInfo>();
        await WriteDataAsync(Unions.PublicInfo(req.Gsn));
    }
}

[GameRequest("/guild/recommendlist")]
public class GuildRecommendlist : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqRecommendGuildList>();
        await WriteDataAsync(Unions.Recommend());
    }
}

[GameRequest("/guild/search")]
public class GuildSearch : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqSearchGuildList>();
        await WriteDataAsync(Unions.Search(req.Search));
    }
}

[GameRequest("/guild/getlog")]
public class GuildGetlog : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqGetGuildLog>();
        await WriteDataAsync(Unions.Log(GetUser()));
    }
}

[GameRequest("/guild/chat/get")]
public class GuildChatGet : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqGetGuildChatList>();
        await WriteDataAsync(Unions.Chat(GetUser()));
    }
}

[GameRequest("/guild/joinrequestlist")]
public class GuildJoinrequestlist : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqGuildJoinRequestList>();
        await WriteDataAsync(new ResGuildJoinRequestList { Result = GetUser().Guild.Union == null ? GuildJoinRequestListResult.NotMember : GuildJoinRequestListResult.Ok });
    }
}

[GameRequest("/guild/updatenotice")]
public class GuildUpdatenotice : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqUpdateGuildNotice>();
        await WriteDataAsync(Unions.SetNotice(GetUser(), req));
    }
}

[GameRequest("/guild/updatesettings2")]
public class GuildUpdatesettings2 : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqUpdateGuildSettings2>();
        await WriteDataAsync(Unions.SetSettings(GetUser(), req));
    }
}

[GameRequest("/guild/leave")]
public class GuildLeave : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqLeaveGuild>();
        await WriteDataAsync(new ResLeaveGuild { Result = LeaveGuildResult.MasterCantLeave });
    }
}

[GameRequest("/guild/delete")]
public class GuildDelete : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqDeleteGuild>();
        await WriteDataAsync(Unions.Delete(GetUser(), req.Gsn));
    }
}

