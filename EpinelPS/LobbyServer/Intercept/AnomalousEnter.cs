namespace EpinelPS.LobbyServer.Intercept;

[GameRequest("/intercept/Anomalous/Enter")]
public class EnterAnomalousIntercept : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        ReqEnterInterceptAnomalous req = await ReadData<ReqEnterInterceptAnomalous>();

        ResEnterInterceptAnomalous response = new();
        GetUser().AddTrigger(Data.Trigger.InterceptStart, 1);

        await WriteDataAsync(response);
    }
}
