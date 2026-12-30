using EpinelPS.Data;
using EpinelPS.Database;

namespace EpinelPS.Utils;

/// <summary>State of one Lost Sector for the admin panel. Locked says why it cannot be cleared yet, or is empty.</summary>
public record LostSectorInfo(int Id, string Name, int Fights, int FightsDone, int Chests, int ChestsDone, bool Done, string Locked);

/// <summary>Clears a whole Lost Sector: every fight, every chest and the full exploration reward.</summary>
public static class LostSectorHelper
{
    // Object type the client uses for pickups
    private const int ItemObjectType = 1;

    public static List<LostSectorInfo> GetSectors(User user) => [.. GameData.Instance.LostSector.Values.OrderBy(s => s.Id).Select(s =>
    {
        var map = GameData.Instance.MapData[s.FieldId!];
        user.LostSectorData.TryGetValue(s.Id, out var data);
        int left = data == null ? map.ItemSpawner.Count : Remaining(map, data).Count;
        int fights = data == null ? 0 : map.StageSpawner.Count(x => data.ClearedStages.ContainsKey(x.PositionId!));
        return new LostSectorInfo(s.Id, $"迷失地区 {Label(s.Id)}", map.StageSpawner.Count, fights, map.ItemSpawner.Count, map.ItemSpawner.Count - left,
            data is { CompletedPerfectly: true } && left == 0 && fights == map.StageSpawner.Count, Locked(user, s));
    })];

    // Sector numbers shown in the game, by id. The tables only hold text keys for them.
    private static readonly string[] Labels = ["1", "2", "3", "4", "5", "EX-01", "6", "7", "8", "9", "10", "EX-02", "11", "12", "13", "EX-03", "14", "15", "EX-04", "EX-05", "16", "17", "18", "EX-06", "19", "20", "21", "EX-07", "22", "EX-08", "23", "24", "25", "EX-09", "26", "EX-10", "EX-11", "EX-12", "EX-13", "EX-14", "27", "EX-15", "28", "EX-16", "29", "EX-17", "30", "31"];
    private static string Label(int id) => id >= 1 && id <= Labels.Length ? Labels[id - 1] : $"#{id}";

    private static string Locked(User user, LostSectorRecord s)
    {
        if (s.OpenConditionType == ContentOpenType.Stage && !user.IsStageCompleted(s.OpenConditionValue))
            return $"主线第{s.OpenConditionValue / 1000 % 1000}章解锁";
        if (s.SectorClearCondition != 0 && !(user.LostSectorData.TryGetValue(s.SectorClearCondition, out var before) && before.ReceivedFinalReward))
            return $"先通关迷失地区 {Label(s.SectorClearCondition)}";
        return "";
    }

    private static List<ItemSpawnerData> Remaining(FieldMapRecord map, LostSectorData data) => [.. map.ItemSpawner.Where(i => !data.Objects.ContainsKey(i.PositionId!))];

    /// <summary>Returns the number of chests collected, or an error text.</summary>
    public static (int Chests, string? Error) ClearAll(User user, int sectorId)
    {
        if (!GameData.Instance.LostSector.TryGetValue(sectorId, out var sector)) return (0, "Unknown sector");
        string locked = Locked(user, sector);
        if (locked != "") return (0, locked);
        var map = GameData.Instance.MapData[sector.FieldId!];
        user.LostSectorData.TryGetValue(sectorId, out var data);
        data ??= new LostSectorData();

        // Resolve every reward first, so bad data cannot leave the sector half collected
        var chests = Remaining(map, data).Select(i => (i.PositionId, Item: GameData.Instance.FieldItems[i.ItemId],
            Reward: GameData.Instance.GetRewardTableEntry(GameData.Instance.FieldItems[i.ItemId].TypeValue) ?? throw new InvalidDataException($"no reward for item {i.ItemId}"))).ToList();
        var perfect = data.CompletedPerfectly || sector.ExplorationReward == 0 ? null
            : GameData.Instance.GetRewardTableEntry(sector.ExplorationReward) ?? throw new InvalidDataException($"no reward for sector {sectorId}");

        user.LostSectorData[sectorId] = data;
        data.IsOpen = true;
        foreach (var stage in map.StageSpawner) data.ClearedStages[stage.PositionId!] = stage.StageId;
        foreach (var (positionId, item, reward) in chests)
        {
            RewardUtils.RegisterRewardsForUser(user, reward);
            data.Objects[positionId!] = new NetLostSectorFieldObject { PositionId = positionId, Type = ItemObjectType, ActionAt = DateTime.UtcNow.Ticks };
            data.ObtainedRewards++;
            if (item.IsFinalReward && !data.ReceivedFinalReward)
            {
                data.ReceivedFinalReward = true;
                user.AddTrigger(Trigger.LostSectorClear, 1, sectorId);
            }
        }
        if (perfect != null) RewardUtils.RegisterRewardsForUser(user, perfect);
        data.CompletedPerfectly = true;
        data.IsPlaying = false;
        return (chests.Count, null);
    }
}
