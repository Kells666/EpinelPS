using EpinelPS.Data;
using EpinelPS.Database;
using EpinelPS.Models;
using EpinelPS.Utils;

namespace EpinelPS.LobbyServer.Event.Mission;

// Day by Day style events. Based on the handler in muaddib1201/EpinelPS.
[GameRequest("/event/dailymission/obtainreward")]
public class ObtainDailyEventReward : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        // { "eventId": 20001, "dailyEventId": [ 200010105 ] }
        ReqObtainDailyEventReward req = await ReadData<ReqObtainDailyEventReward>();
        User user = GetUser();

        if (!user.EventMissionInfo.TryGetValue(req.EventId, out var userEvent))
        {
            userEvent = new EventMissionData();
            user.EventMissionInfo.Add(req.EventId, userEvent);
        }

        // Claimed ids go in MissionIdList, which is not reset daily and is reported by /event/mission/getclearlist
        var records = GameData.Instance.DailyEventTable.Values.Where(x => x.EventId == req.EventId
            && req.DailyEventId.Contains(x.Id) && !userEvent.MissionIdList.Contains(x.Id)).ToList();

        NetRewardData reward = new();
        foreach (var record in records)
        {
            userEvent.MissionIdList.Add(record.Id);
            userEvent.LastDate = DateTime.UtcNow.Ticks;

            foreach (var item in GameData.Instance.GetRewardTableEntry(record.RewardId)?.Rewards ?? [])
            {
                if (item.RewardType != RewardType.None)
                    RewardUtils.AddSingleObject(user, ref reward, item.RewardId, item.RewardType, item.RewardValue);
            }

            // The "all missions of the day" entry counts these per day, the final reward counts points per event
            if (!record.IsMain)
                user.AddTrigger(Trigger.DailyEventClear, 1, record.EventPhaseGroupId);
            if (record.PointValue > 0)
                user.AddTrigger(Trigger.EventPoint, record.PointValue, record.EventId);
        }

        if (records.Count > 0)
            JsonDb.Save();

        await WriteDataAsync(new ResObtainDailyEventReward { Reward = reward });
    }
}
