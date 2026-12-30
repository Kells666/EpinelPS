using EpinelPS.Database;
using EpinelPS.Utils;

namespace EpinelPS.LobbyServer.Outpost.Dispatch;

[GameRequest("/outpost/dispatch/get")]
public class GetDispatchList : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqGetDispatchList>();
        User user = GetUser();

        ResGetDispatchList response = new();
        response.DispatchList.AddRange(DispatchHelper.Refresh(user));
        response.DispatchResetCount = user.DispatchResetCount;

        JsonDb.Save();
        await WriteDataAsync(response);
    }
}
