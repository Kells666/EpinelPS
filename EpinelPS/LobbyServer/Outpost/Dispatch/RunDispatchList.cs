using EpinelPS.Database;
using EpinelPS.LobbyServer.Outpost.Dispatch;
using EpinelPS.Utils;

namespace EpinelPS.LobbyServer.Outpost;

[GameRequest("/outpost/rundispatchlist")]
public class RunDispatchList : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        ReqRunDispatchList req = await ReadData<ReqRunDispatchList>();
        User user = GetUser();

        ResRunDispatchList response = new();
        foreach (var item in req.DispatchData)
        {
            if (DispatchHelper.Start(user, item.Tid) != null)
                response.SuccessTidList.Add(item.Tid);
        }

        JsonDb.Save();
        await WriteDataAsync(response);
    }
}
