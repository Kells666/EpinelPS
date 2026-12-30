using EpinelPS.Data;
using EpinelPS.Database;
using EpinelPS.LobbyServer.Pass;
using EpinelPS.Utils;

namespace EpinelPS.LobbyServer.Outpost.Dispatch;

[GameRequest("/outpost/obtaindispatchreward")]
public class ObtainDispatchReward : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        ReqObtainDispatchReward req = await ReadData<ReqObtainDispatchReward>();
        User user = GetUser();

        ResObtainDispatchReward response = new();
        NetRewardData reward = new();
        long now = DateTime.UtcNow.AddSeconds(5).Ticks; // the client's countdown can finish slightly early

        foreach (int tid in req.TidList)
        {
            // Only finished dispatches that are still on the board pay, so a repeated request pays nothing.
            NetUserDispatchData? data = user.UserDispatchData.dispatchDatas?.FirstOrDefault(x => x.Tid == tid);
            if (data == null || data.IsRun != 1 || data.EndAt > now) continue;
            if (!GameData.Instance.DispatchTable.TryGetValue(tid, out DispatchRecord? record)) continue;

            PassHelper.RewardsForUser(user, ref reward, record.RewardId);
            user.UserDispatchData.dispatchDatas!.Remove(data);

            // A dispatch from before the daily reset does not use up one of today's.
            if (!DispatchHelper.IsCarriedOver(data))
                user.AddUnique(user.DispatchClearList, tid);

            user.AddTrigger(Trigger.SendDispatch, 1, 0);
            user.AddTrigger(Trigger.SendDispatchGrade, 1, record.DispatchGradeId);
        }

        response.Reward = reward;
        response.DispatchList.AddRange(DispatchHelper.Refresh(user));

        JsonDb.Save();
        await WriteDataAsync(response);
    }
}
