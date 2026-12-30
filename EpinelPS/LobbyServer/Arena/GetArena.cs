namespace EpinelPS.LobbyServer.Arena;

[GameRequest("/arena/get")]
public class GetArena : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqGetArena>();
        await WriteDataAsync(RookieArena.Get(GetUser()));
    }
}
