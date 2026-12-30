using EpinelPS.Data;
using EpinelPS.Database;
using EpinelPS.Utils;

namespace EpinelPS.LobbyServer.Arena;

/// <summary>
/// Rookie Arena against the rival teams that ship in the game's BotCharacterTable (BotCategory.RookieArenaRival).
/// A rival's Usn is its GroupId. Rivals keep a fixed rating.
/// </summary>
public static class RookieArena
{
    public const int FreePlays = 5;
    private const int StartRating = 1000;
    private const int RivalsShown = 3;
    private const int MaxRecords = 20;
    private const int AttackTeamType = 4;
    private const int DefenseTeamType = 3;
    private static readonly DateTime SeasonAnchor = new(2026, 11, 5, 20, 0, 0, DateTimeKind.Utc);
    private const int SeasonDays = 14;

    private static int CurrentSeason => Math.Max(0, (int)((DateTime.UtcNow - SeasonAnchor).TotalDays / SeasonDays));

    private static List<BotCharacterRecord> Rival(long usn) => [.. GameData.Instance.BotCharacterTable.Values
        .Where(b => b.BotCategory == BotCategory.RookieArenaRival && b.GroupId == usn && GameData.Instance.CharacterTable.ContainsKey(b.CharacterId))
        .OrderBy(b => b.Slot)];

    private static List<int> RivalIds => [.. GameData.Instance.BotCharacterTable.Values
        .Where(b => b.BotCategory == BotCategory.RookieArenaRival).Select(b => b.GroupId).Distinct().Order()];

    public static IEnumerable<long> RivalUsns => RivalIds.Select(id => (long)id).Where(IsRival);

    public static bool IsRival(long usn) => usn is > 0 and <= int.MaxValue && Rival(usn).Count > 0;

    private static int Csn(BotCharacterRecord b) => b.GroupId * 100 + b.Slot;

    private static RookieArenaData State(User user)
    {
        if (user.RookieArena.Season != CurrentSeason)
        {
            user.RookieArena.Season = CurrentSeason;
            user.RookieArena.Rating = StartRating;
        }
        return user.RookieArena;
    }

    private static long Rank(int rating) => 1 + RivalIds.Count(_ => StartRating > rating);

    private static NetArenaData UserData(User user)
    {
        var state = State(user);
        return new NetArenaData { User = UserProfile(user), Rating = state.Rating, Rank = Rank(state.Rating) };
    }

    private static NetWholeUserData UserProfile(User user)
    {
        var profile = LobbyHandler.CreateWholeUserDataFromDbUser(user);
        profile.TeamCombat = DefenseTeam(user).Teams.SelectMany(t => t.Slots).Sum(s => FormulaUtils.CalculateCP(user, s.Value));
        return profile;
    }

    public static NetWholeUserData RivalProfile(long usn)
    {
        var team = Rival(usn);
        var leader = GameData.Instance.CharacterTable[team[0].CharacterId];
        return new NetWholeUserData
        {
            Usn = usn,
            Server = 1001,
            Lv = Math.Max(1, team[0].UserLevel),
            Nickname = AdminItemNames.Resolve(leader.NameLocalkey ?? "", "zh"),
            Icon = GameData.Instance.UserIconTable.Values.FirstOrDefault(i => i.NameCode == leader.NameCode && i.CostumeIndex == 0)?.Id ?? 30100,
            Frame = 1,
            UserTitleId = 1,
            UserTitleDisplayData = new(),
            LastActionAt = DateTimeOffset.UtcNow.Ticks,
            TeamCombat = RivalTeam(usn).TeamCombat
        };
    }

    private static NetArenaData RivalData(long usn, int rating) => new()
    {
        User = RivalProfile(usn),
        Rating = StartRating,
        Rank = 1 + (rating >= StartRating ? 1 : 0) + RivalIds.IndexOf((int)usn)
    };

    public static NetWholeUserTeamData RivalTeam(long usn)
    {
        var rows = Rival(usn);
        // Combat power uses the same formula as the player's own teams.
        var stats = new User { Characters = [.. rows.Select(b => new CharacterModel { Csn = Csn(b), Tid = b.CharacterId, Level = b.CharacterLevel,
            Skill1Lvl = b.SkillLevel1, Skill2Lvl = b.SkillLevel2, UltimateLevel = b.SkillLevel3 })] };
        var team = new NetWholeUserTeamData { TeamNumber = 1, Type = DefenseTeamType };
        foreach (var b in rows)
        {
            team.Slots.Add(new NetWholeTeamSlot { Slot = b.Slot, Csn = Csn(b), Tid = b.CharacterId, Lv = b.CharacterLevel });
            team.TeamCombat += FormulaUtils.CalculateCP(stats, Csn(b));
        }
        return team;
    }

    private static NetArenaEnemyData RivalSnapshot(long usn)
    {
        var data = new NetArenaEnemyData();
        foreach (var b in Rival(usn))
        {
            data.Character.Add(new NetArenaUserCharacter
            {
                Round = 1,
                Slot = b.Slot,
                Character = new NetUserCharacterData
                {
                    Default = new NetUserCharacterDefaultData { Csn = Csn(b), Tid = b.CharacterId, Lv = b.CharacterLevel,
                        Skill1Lv = b.SkillLevel1, Skill2Lv = b.SkillLevel2, UltiSkillLv = b.SkillLevel3 }
                }
            });
            data.Attractives.Add(new NetUserAttractiveData { NameCode = GameData.Instance.CharacterTable[b.CharacterId].NameCode, Lv = Math.Max(1, b.AttractiveLevel) });
        }
        return data;
    }

    /// <summary>The saved defense team, or the last used campaign team when none was saved yet.</summary>
    private static NetUserTeamData DefenseTeam(User user)
    {
        if (user.UserTeams.TryGetValue(DefenseTeamType, out var saved) && saved.Teams.Count > 0) return saved.Clone();

        var result = new NetUserTeamData { Type = DefenseTeamType, LastContentsTeamNumber = 1 };
        if (user.UserTeams.TryGetValue(1, out var campaign))
        {
            var source = campaign.Teams.FirstOrDefault(t => t.TeamNumber == campaign.LastContentsTeamNumber) ?? campaign.Teams.FirstOrDefault();
            if (source != null)
            {
                var team = source.Clone();
                team.TeamNumber = 1;
                result.Teams.Add(team);
            }
        }
        return result;
    }

    public static ResGetArena Get(User user) => new()
    {
        Server = 1001,
        User = UserData(user),
        DefenseTeam = DefenseTeam(user),
        ArenaCount = user.ResetableData.RookieArenaCount,
        Schedules =
        {
            new NetSchedule { OnlyOnce = new NetOnlyOnceSchedule
            {
                StartAt = SeasonAnchor.AddDays(SeasonDays * CurrentSeason).Ticks,
                EndAt = SeasonAnchor.AddDays(SeasonDays * (CurrentSeason + 1)).Ticks
            } }
        }
    };

    public static ResGetArenaEnemyList Enemies(User user)
    {
        int rating = State(user).Rating;
        var ids = RivalIds.ToArray();
        Random.Shared.Shuffle(ids);
        var response = new ResGetArenaEnemyList();
        foreach (int id in ids.Take(RivalsShown).Order())
            response.List2.Add(new NetArenaRivalData { User = RivalData(id, rating), Team = RivalTeam(id) });
        return response;
    }

    public static ResGetArenaTopRank TopRank(User user)
    {
        var own = UserData(user);
        var response = new ResGetArenaTopRank { User = own };
        response.RankList.AddRange(RivalIds.Select(id => RivalData(id, own.Rating)).Append(own.Clone()).OrderBy(d => d.Rank));
        return response;
    }

    public static ResGetArenaRecordList Records(User user)
    {
        var response = new ResGetArenaRecordList();
        response.List.AddRange(user.RookieArena.Records.Where(r => IsRival(r.Rival)).Select(r => new NetRookieArenaRecordData
        {
            User = RivalProfile(r.Rival), IsAttack = true, IsWin = r.IsWin, BeforeRating = r.BeforeRating, AfterRating = r.AfterRating,
            Season = r.Season, ArenaAt = r.At, MatchId = r.MatchId
        }));
        return response;
    }

    public static ResArenaStart Start(User user, long usn)
    {
        if (!IsRival(usn)) throw new BadHttpRequestException("Unknown arena opponent.", 404);
        if (user.ResetableData.RookieArenaCount >= FreePlays)
        {
            if (user.GetCurrencyVal(CurrencyType.ArenaTicket) < 1) throw new BadHttpRequestException("No arena attempts or tickets left.", 400);
            user.AddCurrency(CurrencyType.ArenaTicket, -1);
        }
        user.ResetableData.RookieArenaCount++;
        State(user).PendingRival = usn;
        user.AddTrigger(Trigger.RookieArenaPlayCount, 1);
        JsonDb.Save();
        return new ResArenaStart { Enemy = RivalSnapshot(usn), Nonce = Random.Shared.Next(1, int.MaxValue) };
    }

    public static ResArenaResult Result(User user, ReqArenaResult req)
    {
        if (!IsRival(req.EnemyUsn)) throw new BadHttpRequestException("Unknown arena opponent.", 404);
        var state = State(user);
        int before = state.Rating;
        var reward = new NetRewardData();

        // Only a started battle counts, so a repeated result changes nothing.
        if (state.PendingRival == req.EnemyUsn)
        {
            state.PendingRival = 0;
            double expected = 1 / (1 + Math.Pow(10, (StartRating - before) / 400d));
            int change = Math.Max(1, (int)Math.Round(40 * (req.IsWin ? 1 - expected : expected)));
            state.Rating = Math.Max(0, before + (req.IsWin ? change : -change));
            if (req.IsWin)
            {
                long rank = Rank(state.Rating);
                int chips = GameData.Instance.ArenaRewardTable.Values.FirstOrDefault(r => rank >= r.MinRank && rank <= r.MaxRank)?.WinRewardValue ?? 0;
                if (chips > 0) RewardUtils.AddSingleCurrencyObject(user, ref reward, CurrencyType.ArenaChip, chips);
                user.AddTrigger(Trigger.WinArena, 1);
            }
            state.Records.Insert(0, new RookieArenaRecord { Rival = req.EnemyUsn, IsWin = req.IsWin, BeforeRating = before, AfterRating = state.Rating,
                Season = state.Season, At = DateTime.UtcNow.Ticks, MatchId = Guid.NewGuid().ToString("N") });
            if (state.Records.Count > MaxRecords) state.Records.RemoveRange(MaxRecords, state.Records.Count - MaxRecords);
            JsonDb.Save();
        }

        return new ResArenaResult
        {
            ArenaCount = user.ResetableData.RookieArenaCount,
            ArenaResult = new NetArenaResult
            {
                User = new NetArenaRankData { BeforeRating = before, AfterRating = state.Rating, BeforeRank = Rank(before), AfterRank = Rank(state.Rating) },
                Enemy = new NetArenaRankData { BeforeRating = StartRating, AfterRating = StartRating,
                    BeforeRank = RivalData(req.EnemyUsn, before).Rank, AfterRank = RivalData(req.EnemyUsn, state.Rating).Rank }
            },
            Reward = reward,
            Currency = new NetUserCurrencyData { Type = (int)CurrencyType.ArenaChip, Value = user.GetCurrencyVal(CurrencyType.ArenaChip) },
            User = UserProfile(user),
            Enemy = RivalProfile(req.EnemyUsn)
        };
    }
}

[GameRequest("/arena/getenemylist")]
public class GetArenaEnemyList : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqGetArenaEnemyList>();
        await WriteDataAsync(RookieArena.Enemies(GetUser()));
    }
}

[GameRequest("/arena/getenemydata")]
public class GetArenaEnemyData : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqGetArenaEnemyData>();
        GetUser();
        await WriteDataAsync(new ResGetArenaEnemyData { Team = RookieArena.RivalTeam(req.EnemyUsn) });
    }
}

[GameRequest("/arena/toprank")]
public class GetArenaTopRank : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqGetArenaTopRank>();
        await WriteDataAsync(RookieArena.TopRank(GetUser()));
    }
}

[GameRequest("/arena/getrecordlist")]
public class GetArenaRecordList : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqGetArenaRecordList>();
        await WriteDataAsync(RookieArena.Records(GetUser()));
    }
}

[GameRequest("/arena/start")]
public class ArenaStart : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqArenaStart>();
        await WriteDataAsync(RookieArena.Start(GetUser(), req.EnemyUsn));
    }
}

[GameRequest("/arena/result")]
public class ArenaResult : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqArenaResult>();
        await WriteDataAsync(RookieArena.Result(GetUser(), req));
    }
}
