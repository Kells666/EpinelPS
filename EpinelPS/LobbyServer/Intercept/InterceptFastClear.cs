using EpinelPS.Data;
using EpinelPS.Database;
using EpinelPS.Utils;

namespace EpinelPS.LobbyServer.Intercept;

/// <summary>
/// Quick battle: spends attempts on a boss that was already fought today and pays for the best damage of the day.
/// </summary>
[GameRequest("/intercept/fastclear")]
public class FastClearInterceptData : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        ReqFastClearIntercept req = await ReadData<ReqFastClearIntercept>();
        User user = GetUser();
        ResFastClearIntercept response = new() { MaxTicketCount = JsonDb.Instance.MaxInterceptionCount };

        if (user.ResetableData.InterceptionBestDamage.TryGetValue($"{req.Intercept}_{req.InterceptId}", out long damage))
        {
            int count = Math.Max(1, req.Count);
            if (count > user.ResetableData.InterceptionTickets)
                throw new BadHttpRequestException("Not enough interception attempts.", 400);

            for (int i = 0; i < count; i++)
            {
                InterceptionClearResult result = InterceptionHelper.Clear(user, req.Intercept, req.InterceptId, damage);
                response.RewardList.Add(new NetInterceptSingleBattleReward { Reward = result.NormalReward, BonusReward = result.BonusReward });
            }
            user.ResetableData.InterceptionTickets -= count;
            response.Damage = damage;
            user.AddTrigger(Trigger.InterceptStart, count);
            user.AddTrigger(Trigger.InterceptClear, count);
            JsonDb.Save();
        }
        else
        {
            response.Result = FastClearResult.NoRecordToday;
        }

        response.TicketCount = user.ResetableData.InterceptionTickets;
        await WriteDataAsync(response);
    }
}
