using EpinelPS.Data;
using EpinelPS.Database;

namespace EpinelPS.LobbyServer.Guild;

/// <summary>
/// Union shooting range. The union page needs one ranking for every element and battle length, and cannot open
/// without them. Fixed-spec stages share those keys, so they are left out of the rankings.
/// </summary>
public static class ShootingRange
{
    private static IEnumerable<ShootingRangeRecord> Ranked => GameData.Instance.ShootingRangeTable.Values.Where(s => !s.SpecActiveSpot).OrderBy(s => s.Id);

    public static ResGetShootingRangeRankingV2 Rankings(User user)
    {
        if (user.Guild.Union is not { } union) return new() { Result = ShootingRangeRankingResult.GetShootingRangeRankingResultNotMember };
        var response = new ResGetShootingRangeRankingV2();
        var profile = LobbyHandler.CreateWholeUserDataFromDbUser(user);
        foreach (var stage in Ranked)
        {
            long score = union.ShootingRangeScores.GetValueOrDefault(stage.Id);
            var own = new NetShootingRangeRankingData { Rank = score > 0 ? 1 : 0, Score = score, User = profile.Clone() };
            var board = new NetShootingRangeRankingTotalData { ShootingRangeId = stage.Id, UserGuildRanking = own };
            if (score > 0) board.GuildRankingList.Add(own.Clone());
            response.RankingList.Add(board);
        }
        return response;
    }

    public static ResSetShootingRangeScoreV2 SetScore(User user, ReqSetShootingRangeScoreV2 req)
    {
        if (user.Guild.Union is not { } union) return new() { Result = ShootingRangeRankingResult.GetShootingRangeRankingResultNotMember };
        if (!GameData.Instance.ShootingRangeTable.TryGetValue(req.ShootingRangeId, out var stage) || req.Score < 0)
            throw new BadHttpRequestException("Invalid shooting range result.", 400);

        int id = Ranked.First(s => s.ShootingRangeType == stage.ShootingRangeType && s.ShootingRangeBattleLengthType == stage.ShootingRangeBattleLengthType).Id;
        long best = union.ShootingRangeScores.GetValueOrDefault(id);
        bool isNew = !stage.SpecActiveSpot && req.Score > best; // fixed-spec runs are practice and are not ranked
        if (isNew)
        {
            union.ShootingRangeScores[id] = req.Score;
            JsonDb.Save();
        }
        return new() { IsNewRecord = isNew, PrevRanking = best > 0 ? 1 : 0, NextRanking = best > 0 || isNew ? 1 : 0, HighestScore = isNew ? req.Score : best };
    }
}

[GameRequest("/shootingrange/v2/get")]
public class GetShootingRangeRanking : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqGetShootingRangeRankingV2>();
        await WriteDataAsync(ShootingRange.Rankings(GetUser()));
    }
}

[GameRequest("/shootingrange/v2/set")]
public class SetShootingRangeScore : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqSetShootingRangeScoreV2>();
        await WriteDataAsync(ShootingRange.SetScore(GetUser(), req));
    }
}

[GameRequest("/shootingrange/getbattlelog")]
public class GetShootingRangeBattleLog : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqGetShootingRangeBattleLog>();
        await WriteDataAsync(new ResGetShootingRangeBattleLog());
    }
}
