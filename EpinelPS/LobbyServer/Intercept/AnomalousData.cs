using EpinelPS.Data;

namespace EpinelPS.LobbyServer.Intercept;

[GameRequest("/intercept/Anomalous/Data")]
public class GetAnomalousData : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        _ = await ReadData<ReqInterceptAnomalousData>();
        User user = GetUser();

        ResInterceptAnomalousData response = new()
        {
            InterceptAnomalousManagerId = GameData.Instance.InterceptAnomalousManager.Keys.DefaultIfEmpty(101).First(),
            TodayRemainingTickets = user.ResetableData.InterceptionTickets
        };
        // Bosses beaten this week can be quick battled.
        foreach (var (id, damage) in user.WeeklyResetableData.InterceptAnomalousClearData)
            response.ThisWeekClearData.Add(new ResInterceptAnomalousData.Types.ClearData { InterceptAnomalousId = id, MaxDamageDealt = damage });

        await WriteDataAsync(response);
    }
}
