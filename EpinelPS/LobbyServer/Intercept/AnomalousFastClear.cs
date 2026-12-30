using EpinelPS.Data;
using EpinelPS.Database;
using EpinelPS.Utils;

namespace EpinelPS.LobbyServer.Intercept;

/// <summary>Quick battle: only for a boss already fought this week, and pays for the best damage of the week.</summary>
[GameRequest("/intercept/Anomalous/FastClear")]
public class AnomalousFastClear : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        ReqFastClearInterceptAnomalous req = await ReadData<ReqFastClearInterceptAnomalous>();
        User user = GetUser();
        int count = Math.Max(1, req.Count);

        if (!user.WeeklyResetableData.InterceptAnomalousClearData.TryGetValue(req.InterceptAnomalousId, out long damage))
            throw new BadHttpRequestException("This boss has not been fought this week.", 400);
        if (count > user.ResetableData.InterceptionTickets)
            throw new BadHttpRequestException("Not enough interception attempts.", 400);

        ResFastClearInterceptAnomalous response = new() { DamageDealt = damage, MaxTicketCount = JsonDb.Instance.MaxInterceptionCount };
        for (int i = 0; i < count; i++)
        {
            InterceptionClearResult result = InterceptionHelper.ClearAnomalous(user, req.InterceptAnomalousId, damage);
            response.RewardList.Add(new NetInterceptSingleBattleReward { Reward = result.NormalReward, BonusReward = result.BonusReward });
        }
        user.ResetableData.InterceptionTickets -= count;
        response.TodayRemainingTickets = user.ResetableData.InterceptionTickets;
        user.AddTrigger(Trigger.InterceptStart, count);
        user.AddTrigger(Trigger.InterceptClear, count);
        JsonDb.Save();
        await WriteDataAsync(response);
    }
}
