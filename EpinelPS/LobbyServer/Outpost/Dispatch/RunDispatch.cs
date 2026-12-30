using EpinelPS.Database;
using EpinelPS.LobbyServer.Outpost.Dispatch;
using EpinelPS.Utils;

namespace EpinelPS.LobbyServer.Outpost;

[GameRequest("/outpost/rundispatch")]
public class RunDispatch : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        ReqRunDispatch req = await ReadData<ReqRunDispatch>();
        User user = GetUser();

        ResRunDispatch response = new();
        NetUserDispatchData? data = DispatchHelper.Start(user, req.Tid);
        if (data != null)
            response.DispatchData = data;

        JsonDb.Save();
        await WriteDataAsync(response);
    }
}
