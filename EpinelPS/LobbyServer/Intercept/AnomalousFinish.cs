using EpinelPS.Data;
using EpinelPS.Database;
using EpinelPS.Utils;

namespace EpinelPS.LobbyServer.Intercept;

[GameRequest("/intercept/Anomalous/Finish")]
public class FinishAnomalousIntercept : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        ReqFinishInterceptAnomalous req = await ReadData<ReqFinishInterceptAnomalous>();
        User user = GetUser();
        if (user.ResetableData.InterceptionTickets <= 0)
            throw new BadHttpRequestException("Not enough interception attempts.", 400);

        var best = user.WeeklyResetableData.InterceptAnomalousClearData;
        best[req.InterceptAnomalousId] = Math.Max(best.GetValueOrDefault(req.InterceptAnomalousId), req.DamageDealt);

        InterceptionClearResult result = InterceptionHelper.ClearAnomalous(user, req.InterceptAnomalousId, req.DamageDealt);
        user.ResetableData.InterceptionTickets--;
        user.AddTrigger(Trigger.InterceptClear, 1);
        JsonDb.Save();

        await WriteDataAsync(new ResFinishInterceptAnomalous
        {
            TodayRemainingTickets = user.ResetableData.InterceptionTickets,
            MaxTicketCount = JsonDb.Instance.MaxInterceptionCount,
            Reward = new NetInterceptSingleBattleReward { Reward = result.NormalReward, BonusReward = result.BonusReward }
        });
    }
}
