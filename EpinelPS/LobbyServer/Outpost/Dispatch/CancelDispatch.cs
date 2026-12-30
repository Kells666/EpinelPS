using EpinelPS.Data;
using EpinelPS.Database;
using EpinelPS.Utils;

namespace EpinelPS.LobbyServer.Outpost.Dispatch;

[GameRequest("/outpost/canceldispatch")]
public class CancelDispatch : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        ReqCancelDispatch req = await ReadData<ReqCancelDispatch>();
        User user = GetUser();

        NetUserDispatchData? data = user.UserDispatchData.dispatchDatas?.FirstOrDefault(x => x.Tid == req.Tid);
        if (data != null && GameData.Instance.DispatchTable.TryGetValue(req.Tid, out DispatchRecord? record))
        {
            DateTime now = DateTime.UtcNow;
            data.IsRun = 0;
            data.StartAt = now.Ticks;
            data.EndAt = now.AddMinutes(record.TimeMin).Ticks;
        }

        JsonDb.Save();
        await WriteDataAsync(new ResCancelDispatch());
    }
}
