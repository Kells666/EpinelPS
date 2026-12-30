using EpinelPS.Data;
using EpinelPS.Database;
using EpinelPS.Utils;
using Google.Protobuf.Collections;

namespace EpinelPS.LobbyServer.Guild;

/// <summary>
/// Union raid, normal difficulty. A season lasts seven days and starts when the raid is opened after the last one ended.
/// Five bosses form a level; defeating all of them raises the level, up to the highest one of the season.
/// Hard difficulty is not available.
/// </summary>
public static class UnionRaids
{
    public const int UnlockGrade = 3;           // ContentsOpen "UnionRaid"
    private const int EntriesPerDay = 3;        // UnionRaidEnterCount
    private const int SeasonDays = 7, MaxLogs = 200, MaxPracticeLogs = 20;
    private const int OldestSeason = 1000029;   // earlier seasons have bosses without usable data
    private const int MailDays = 30;

    private static IEnumerable<UnionRaidPresetRecord> Bosses(int raidId) => GameData.Instance.UnionRaidManagerTable.TryGetValue(raidId, out var manager)
        ? GameData.Instance.UnionRaidPresetTable.Values.Where(p => p.PresetGroupId == manager.MonsterPreset && p.DifficultyType == UnionRaidDifficultyType.Normal && !p.IsTrial)
        : [];

    private static UnionRaidPresetRecord? Boss(int raidId, int level, int step) => Bosses(raidId).FirstOrDefault(p => p.WaveChangeStep == level && p.WaveOrder == step);

    public static long BossHp(int raidId, int level, int step)
    {
        if (Boss(raidId, level, step) is not { } boss || !GameData.Instance.WaveIntercept001Table.TryGetValue(boss.Wave, out var wave)) return 0;
        long hp = 0;
        foreach (var target in wave.TargetList!)
            if (GameData.Instance.MonsterTable.TryGetValue(target, out var monster))
                hp += GameData.Instance.MonsterStatEnhanceTable.Values.FirstOrDefault(m => m.GroupId == monster.StatenhanceId && m.Lv == boss.MonsterStageLv)?.LevelHp ?? 0;
        return hp;
    }

    private static DateTime DayStart(DateTime now)
    {
        var start = now.Date.AddHours(JsonDb.Instance.ResetHourUtcTime);
        return start > now ? start.AddDays(-1) : start;
    }

    private static int DayOf(UnionRaidProgress raid, DateTime now) => (int)((now.Ticks - raid.StartAt) / TimeSpan.TicksPerDay) + 1;

    // The client counts clear days from 0, so 0 already means "normal cleared on day 1"; -1 means not cleared
    private static int ClearDayIndex(UnionRaidProgress? raid) => (raid?.ClearDay ?? 0) - 1;

    private static int NextSeason(int previous)
    {
        var seasons = GameData.Instance.UnionRaidManagerTable.Keys.Where(id => id >= OldestSeason && BossHp(id, 1, 1) > 0).Order().ToList();
        if (seasons.Count == 0) return 0;
        int at = seasons.IndexOf(previous);
        return at < 0 ? seasons[^1] : seasons[(at + 1) % seasons.Count];    // newest first, then all the others in turn
    }

    /// <summary>The running season, or null when the user has no union that can raid. Settles a season that has ended.</summary>
    private static UnionRaidProgress? Current(User user, DateTime now)
    {
        if (user.Guild.Union is not { } union || union.Grade < UnlockGrade) return null;
        var raid = union.Raid;
        if (raid == null || now.Ticks >= raid.StartAt + SeasonDays * TimeSpan.TicksPerDay)
        {
            int season = NextSeason(raid?.RaidId ?? 0);
            if (season == 0) return null;
            if (raid != null) Settle(user, raid);
            raid = union.Raid = new UnionRaidProgress { RaidId = season, StartAt = DayStart(now).Ticks, LeftHp = BossHp(season, 1, 1), PlayDay = 1 };
            JsonDb.Save();
        }
        int day = DayOf(raid, now);
        if (raid.PlayDay != day)
        {
            raid.PlayDay = day;
            raid.PlayCount = 0;
            raid.UsedCharacters.Clear();
            JsonDb.Save();
        }
        return raid;
    }

    private static void Settle(User user, UnionRaidProgress raid)
    {
        if (raid.TotalDamage <= 0) return;
        var rewards = GameData.Instance.UnionRaidAllClearRewardTable.Values;
        var reward = (raid.ClearDay > 0 ? rewards.FirstOrDefault(r => r.ConditionType == UnionRaidNormalConditionType.AllClear && r.ConditionValue == raid.ClearDay) : null)
            ?? rewards.FirstOrDefault(r => r.ConditionType == UnionRaidNormalConditionType.Join);
        if (reward != null) Mail(user, reward.RewardId, "联盟突袭奖励", raid.ClearDay > 0 ? $"第{raid.ClearDay}天通关普通难度的奖励。" : "联盟突袭参加奖励。");
        // The only union on this server is always first in the world ranking.
        if (GameData.Instance.UnionRaidRankingTierTable.TryGetValue(FirstPlaceTierId, out var first)) Mail(user, first.RewardId, "联盟突袭排名奖励", "联盟突袭世界排名第1名的奖励。");
    }

    private static void Mail(User user, int rewardId, string title, string text)
    {
        if (!GameData.Instance.RewardDataRecords.TryGetValue(rewardId, out var reward) || reward.Rewards == null) return;
        var items = reward.Rewards.Where(r => r.RewardId != 0).Select(r => new MailAttachment { Type = (int)r.RewardType, Id = r.RewardId, Count = r.RewardValue }).ToList();
        AdminCommands.SendMail(user, 101, title, text, MailDays, items);
    }

    private static NetUnionRaidGuildInfo Info(User user, UnionRaidProgress? raid) => new()
    {
        Gsn = user.Guild.guildId ?? 0, AchieveLevel = raid?.Level ?? 0, AchieveStep = raid?.Step ?? 0, LeftHp = raid?.LeftHp ?? 0
    };

    private static NetUnionRaidJoinData Join(UnionRaidProgress? raid)
    {
        var join = new NetUnionRaidJoinData { PlayCount = raid?.PlayCount ?? 0 };
        if (raid != null) join.CsnList.AddRange(raid.UsedCharacters);
        return join;
    }

    private static NetUnionRaidRankInfo Rank(UnionRaidProgress? raid) => raid is not { TotalDamage: > 0 } ? new() { NormalClearDay = ClearDayIndex(raid) } : new()
    { Ranking = 1, TotalDamage = raid.TotalDamage, NormalClearDay = ClearDayIndex(raid) };

    // The union hall reads this when it opens, and the client needs CurrentStatus even when the raid is locked.
    public static ResGetUnionRaidData Status(User user, DateTime now)
    {
        var raid = Current(user, now);
        var data = new NetUnionRaidData
        {
            UnionRaidState = raid == null ? UnionRaidState.Disable : UnionRaidState.Open,
            PeriodData = new(), UnionRaidJoinData = Join(raid), CurrentStatus = Info(user, raid), UnionRaidRanking = Rank(raid), NormalClearDay = ClearDayIndex(raid)
        };
        if (raid != null)
        {
            data.UnionRaidManagerTid = raid.RaidId;
            data.TotalRank = raid.TotalDamage > 0 ? 1 : 0;
            var start = new DateTime(raid.StartAt, DateTimeKind.Utc);
            data.PeriodData = new()
            {
                VisibleDate = start.Ticks, StartDate = start.Ticks, EndDate = start.AddDays(SeasonDays).Ticks,
                SettleDate = start.AddDays(SeasonDays + 1).Ticks, DisableDate = start.AddDays(SeasonDays + 2).Ticks
            };
        }
        return new ResGetUnionRaidData { Data = data };
    }

    public static ResGetUnionRaidJoinData JoinData(User user, DateTime now) => new() { UnionRaidJoinData = Join(Current(user, now)) };

    private static UnionRaidPeriodResult Period(UnionRaidProgress? raid) => raid == null ? UnionRaidPeriodResult.Failure : UnionRaidPeriodResult.Success;

    public static ResGetUnionRaidStepInfo StepInfo(User user, DateTime now)
    {
        var raid = Current(user, now);
        return new() { Info = Info(user, raid), PeriodResult = Period(raid), NormalClearDay = ClearDayIndex(raid) };
    }

    private static bool IsCurrent(UnionRaidProgress raid, int level, int step)
    {
        if (raid.ClearDay == 0 && raid.Level == level && raid.Step == step) return true;
        Logging.WriteLine($"[UnionRaid] client asked for level {level} boss {step}, current is level {raid.Level} boss {raid.Step}, clear day {raid.ClearDay}", LogType.Warning);
        return false;
    }

    public static ResEnterUnionRaid Enter(User user, ReqEnterUnionRaid req, DateTime now)
    {
        var raid = Current(user, now);
        var response = new ResEnterUnionRaid { Info = Info(user, raid), JoinData = Join(raid), PeriodResult = Period(raid), NormalClearDay = ClearDayIndex(raid) };
        if (raid == null) return response;
        if (!IsCurrent(raid, req.RaidLevel, req.RaidStep)) response.JoinResult = UnionRaidJoinResult.FailureAlreadyKilled;
        else if (raid.PlayCount >= EntriesPerDay) throw new BadHttpRequestException("No union raid entries left today.", 400);
        return response;
    }

    public static ResSetUnionRaidDamage SetDamage(User user, ReqSetUnionRaidDamage req, DateTime now)
    {
        if (req.Damage < 0) throw new BadHttpRequestException("Damage cannot be negative.", 400);
        var raid = Current(user, now);
        var response = new ResSetUnionRaidDamage { PeriodResult = Period(raid) };
        if (raid != null)
        {
            if (!IsCurrent(raid, req.RaidLevel, req.RaidStep)) response.Status = StepStatus.AlreadyKilled;
            else
            {
                if (raid.PlayCount >= EntriesPerDay) throw new BadHttpRequestException("No union raid entries left today.", 400);
                long damage = Math.Min(req.Damage, raid.LeftHp);
                bool kill = damage >= raid.LeftHp;
                var team = Team(user, req.AntiCheatBattleData?.Characters);
                raid.PlayCount++;
                raid.UsedCharacters.AddRange(team.Select(c => c.Csn).Where(c => c != 0).Except(raid.UsedCharacters).ToList());
                raid.TotalDamage += damage;
                raid.LeftHp -= damage;
                AddLog(raid.Logs, MaxLogs, new UnionRaidLog { Day = DayOf(raid, now), Level = raid.Level, Step = raid.Step, Damage = damage, LeftHp = raid.LeftHp, Kill = kill, At = now.Ticks, Team = team });
                if (kill)
                {
                    response.Status = StepStatus.Kill;
                    var boss = Boss(raid.RaidId, raid.Level, raid.Step)!;
                    Mail(user, boss.RewardId, "联盟突袭BOSS击破奖励", $"等级{raid.Level} 第{raid.Step}个BOSS的击破奖励。");
                    Advance(raid, now);
                }
                JsonDb.Save();
            }
        }
        response.Info = Info(user, raid);
        response.JoinData = Join(raid);
        response.NormalClearDay = ClearDayIndex(raid);
        return response;
    }

    private static void Advance(UnionRaidProgress raid, DateTime now)
    {
        var (level, step) = Boss(raid.RaidId, raid.Level, raid.Step + 1) != null ? (raid.Level, raid.Step + 1) : (raid.Level + 1, 1);
        if (Boss(raid.RaidId, level, step) == null) { raid.ClearDay = DayOf(raid, now); return; }
        (raid.Level, raid.Step, raid.LeftHp) = (level, step, BossHp(raid.RaidId, level, step));
    }

    public static ResSetUnionRaidPracticeDamage SetPracticeDamage(User user, ReqSetUnionRaidPracticeDamage req, DateTime now)
    {
        var raid = Current(user, now);
        if (raid != null)
        {
            long damage = Math.Max(0, req.Damage);
            AddLog(raid.PracticeLogs, MaxPracticeLogs, new UnionRaidLog
            {
                Day = DayOf(raid, now), Level = req.RaidLevel, Step = req.RaidStep, Damage = damage, At = now.Ticks,
                Kill = req.InitialHp > 0 && damage >= req.InitialHp, Team = Team(user, req.AntiCheatBattleData?.Characters)
            });
            JsonDb.Save();
        }
        return new() { PeriodResult = Period(raid) };
    }

    private static void AddLog(List<UnionRaidLog> logs, int max, UnionRaidLog log)
    {
        logs.Add(log);
        if (logs.Count > max) logs.RemoveRange(0, logs.Count - max);
    }

    private static List<TeamCharacterData> Team(User user, RepeatedField<NetAntiCheatCharacter>? characters) => characters == null ? [] : characters.Select(c => new TeamCharacterData
    {
        Slot = c.Slot, Tid = c.Tid, Csn = c.Csn, Lv = c.CharacterSpec?.Level ?? 0, Combat = (int)(c.CharacterSpec?.Combat ?? 0),
        CostumeId = user.Characters.FirstOrDefault(x => x.Csn == c.Csn)?.CostumeId ?? 0
    }).ToList();

    private static IEnumerable<NetUnionRaidTeamCharacter> Net(IEnumerable<TeamCharacterData> team) => team.Select(c => new NetUnionRaidTeamCharacter
    { Slot = c.Slot, Tid = c.Tid, Lv = c.Lv, Combat = c.Combat, CostumeId = c.CostumeId });

    private static string Name(User user) => LobbyHandler.CreateWholeUserDataFromDbUser(user).Nickname;
    private const int Normal = (int)UnionRaidDifficultyType.Normal;

    private static IEnumerable<NetUnionRaidDetailLog> Details(User user, IEnumerable<UnionRaidLog> logs)
    {
        string name = Name(user);
        return logs.Reverse().Select(l => new NetUnionRaidDetailLog
        { Usn = (long)user.ID, Nickname = name, RaidLevel = l.Level, Damage = l.Damage, DamageAt = l.At, Kill = l.Kill, Difficulty = Normal, Team = { Net(l.Team) } });
    }

    public static ResGetUnionRaidWholeBattleLog WholeLog(User user, DateTime now)
    {
        var raid = Current(user, now);
        string name = Name(user);
        var response = new ResGetUnionRaidWholeBattleLog { PeriodResult = Period(raid) };
        if (raid != null) response.Log.AddRange(raid.Logs.AsEnumerable().Reverse().Select(l => new NetUnionRaidSimpleLog
        { Usn = (long)user.ID, Nickname = name, RaidLevel = l.Level, Step = l.Step, Damage = l.Damage, LeftHp = l.LeftHp, Kill = l.Kill, DamageAt = l.At, Day = l.Day, Difficulty = Normal }));
        return response;
    }

    public static ResGetUnionRaidStepBattleLog StepLog(User user, int step, DateTime now)
    {
        var raid = Current(user, now);
        var response = new ResGetUnionRaidStepBattleLog { PeriodResult = Period(raid) };
        if (raid != null) response.Log.AddRange(Details(user, raid.Logs.Where(l => step == 0 || l.Step == step)));
        return response;
    }

    public static ResGetUnionRaidUserBattleLog UserLog(User user, int step, DateTime now)
    {
        var raid = Current(user, now);
        var response = new ResGetUnionRaidUserBattleLog { PeriodResult = Period(raid) };
        if (raid == null) return response;
        response.Log.AddRange(Details(user, raid.Logs.Where(l => step == 0 || l.Step == step)));
        response.PracticeLog.AddRange(Details(user, raid.PracticeLogs.Where(l => step == 0 || l.Step == step)));
        return response;
    }

    public static ResGetUnionRaidMemberLog MemberLog(User user, long usn, DateTime now)
    {
        var raid = Current(user, now);
        string name = Name(user);
        var response = new ResGetUnionRaidMemberLog { PeriodResult = Period(raid) };
        if (raid != null && (usn == 0 || usn == (long)user.ID)) response.Log.AddRange(raid.Logs.AsEnumerable().Reverse().Select(l => new NetUnionRaidMemberLog
        { Usn = (long)user.ID, Nickname = name, Level = l.Level, Step = l.Step, Damage = l.Damage, DamageAt = l.At, Kill = l.Kill, Day = l.Day, Difficulty = Normal, Team = { Net(l.Team) } }));
        return response;
    }

    private const int FirstPlaceTierId = 101001;

    public static ResListUnionRaidWorldRanking WorldRanking(User user, DateTime now)
    {
        var raid = Current(user, now);
        var response = new ResListUnionRaidWorldRanking { PeriodResult = Period(raid) };
        if (raid is { TotalDamage: > 0 } && Unions.Summary(user) is { } guild)
        {
            // The guild data carries the tier type and number, the row itself the Id from UnionRaidRankingTierTable
            guild.UnionRaidTier = (int)UnionRaidRankingTier.Challenger;
            guild.UnionRaidTierNumber = 1;
            response.Rankings.Add(new NetUnionRaidRankingData { GuildData = guild, Tier = FirstPlaceTierId, RankInfo = Rank(raid) });
        }
        return response;
    }

    public static ResGetUnionRaidBossPopupData Popups(User user, DateTime now)
    {
        var raid = Current(user, now);
        var response = new ResGetUnionRaidBossPopupData { PeriodResult = Period(raid) };
        if (raid != null) response.PopupData.AddRange(raid.Popups.Select(p => new NetUnionRaidBossPopupData { Level = p.Level, Step = p.Step, Difficulty = p.Difficulty }));
        return response;
    }

    public static ResSetUnionRaidBossPopupData SetPopups(User user, ReqSetUnionRaidBossPopupData req, DateTime now)
    {
        var raid = Current(user, now);
        if (raid != null)
        {
            raid.Popups = req.PopupData.Take(200).Select(p => new UnionRaidPopup { Level = p.Level, Step = p.Step, Difficulty = p.Difficulty }).ToList();
            JsonDb.Save();
        }
        return new() { PeriodResult = Period(raid) };
    }
}

[GameRequest("/guild/unionraid/get")]
public class UnionRaidGet : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqGetUnionRaidData>();
        await WriteDataAsync(UnionRaids.Status(GetUser(), DateTime.UtcNow));
    }
}

[GameRequest("/guild/unionraid/getjoindata")]
public class UnionRaidJoinData : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqGetUnionRaidJoinData>();
        await WriteDataAsync(UnionRaids.JoinData(GetUser(), DateTime.UtcNow));
    }
}

[GameRequest("/guild/unionraid/getstepinfo")]
public class UnionRaidStepInfo : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqGetUnionRaidStepInfo>();
        await WriteDataAsync(UnionRaids.StepInfo(GetUser(), DateTime.UtcNow));
    }
}

[GameRequest("/guild/unionraid/get/nowplaying")]
public class UnionRaidNowPlaying : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqGetUnionRaidNowPlaying>();
        await WriteDataAsync(new ResGetUnionRaidNowPlaying());
    }
}

[GameRequest("/guild/unionraid/enter")]
public class UnionRaidEnter : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqEnterUnionRaid>();
        await WriteDataAsync(UnionRaids.Enter(GetUser(), req, DateTime.UtcNow));
    }
}

[GameRequest("/guild/unionraid/setdamage")]
public class UnionRaidSetDamage : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqSetUnionRaidDamage>();
        await WriteDataAsync(UnionRaids.SetDamage(GetUser(), req, DateTime.UtcNow));
    }
}

[GameRequest("/guild/unionraid/practice/enter")]
public class UnionRaidPracticeEnter : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqEnterUnionRaidPractice>();
        await WriteDataAsync(new ResEnterUnionRaidPractice());
    }
}

[GameRequest("/guild/unionraid/pratice/setdamage")]
public class UnionRaidPracticeSetDamage : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqSetUnionRaidPracticeDamage>();
        await WriteDataAsync(UnionRaids.SetPracticeDamage(GetUser(), req, DateTime.UtcNow));
    }
}

[GameRequest("/guild/unionraid/practice/setdamage")]
public class UnionRaidPracticeSetDamageAlias : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqSetUnionRaidPracticeDamage>();
        await WriteDataAsync(UnionRaids.SetPracticeDamage(GetUser(), req, DateTime.UtcNow));
    }
}

[GameRequest("/guild/unionraid/bosspopup/get")]
public class UnionRaidBossPopupGet : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqGetUnionRaidBossPopupData>();
        await WriteDataAsync(UnionRaids.Popups(GetUser(), DateTime.UtcNow));
    }
}

[GameRequest("/guild/unionraid/bosspopup/set")]
public class UnionRaidBossPopupSet : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqSetUnionRaidBossPopupData>();
        await WriteDataAsync(UnionRaids.SetPopups(GetUser(), req, DateTime.UtcNow));
    }
}

[GameRequest("/guild/unionraid/memberlog")]
public class UnionRaidMemberLogGet : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqGetUnionRaidMemberLog>();
        await WriteDataAsync(UnionRaids.MemberLog(GetUser(), req.Usn, DateTime.UtcNow));
    }
}

[GameRequest("/guild/unionraid/log/step")]
public class UnionRaidStepLog : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqGetUnionRaidStepBattleLog>();
        await WriteDataAsync(UnionRaids.StepLog(GetUser(), req.Step, DateTime.UtcNow));
    }
}

[GameRequest("/guild/unionraid/log/user")]
public class UnionRaidUserLog : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqGetUnionRaidUserBattleLog>();
        await WriteDataAsync(UnionRaids.UserLog(GetUser(), req.Step, DateTime.UtcNow));
    }
}

[GameRequest("/guild/unionraid/log/whole")]
public class UnionRaidWholeLog : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqGetUnionRaidWholeBattleLog>();
        await WriteDataAsync(UnionRaids.WholeLog(GetUser(), DateTime.UtcNow));
    }
}

[GameRequest("/guild/unionraid/ranking/world")]
public class UnionRaidWorldRanking : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqListUnionRaidWorldRanking>();
        await WriteDataAsync(UnionRaids.WorldRanking(GetUser(), DateTime.UtcNow));
    }
}

[GameRequest("/guild/unionraid/hard/getstepinfo")]
public class UnionRaidHardStepInfo : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqGetUnionRaidHardStepInfo>();
        await WriteDataAsync(new ResGetUnionRaidHardStepInfo { PeriodResult = UnionRaidPeriodResult.FailureHard });
    }
}

[GameRequest("/guild/unionraid/hard/get/nowplaying")]
public class UnionRaidHardNowPlaying : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqGetUnionRaidHardNowPlaying>();
        await WriteDataAsync(new ResGetUnionRaidHardNowPlaying { PeriodResult = UnionRaidPeriodResult.FailureHard });
    }
}

[GameRequest("/guild/unionraid/hard/enter")]
public class UnionRaidHardEnter : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqEnterUnionRaidHard>();
        await WriteDataAsync(new ResEnterUnionRaidHard { JoinData = new(), PeriodResult = UnionRaidPeriodResult.FailureHard });
    }
}
