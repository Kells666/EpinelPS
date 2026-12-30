namespace EpinelPS.LobbyServer.Intercept;

[GameRequest("/intercept/check")]
public class CheckClearInterceptToday : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        ReqCheckClearInterceptToday req = await ReadData<ReqCheckClearInterceptToday>();

        bool cleared = GetUser().ResetableData.InterceptionBestDamage.TryGetValue($"{req.InterceptType}_{req.InterceptId}", out long damage);
        ResCheckClearInterceptToday response = new()
        {
            Clear = cleared,
            Damage = damage
        };

        await WriteDataAsync(response);
    }
}
