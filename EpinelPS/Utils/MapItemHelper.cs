using EpinelPS.Data;
using EpinelPS.Database;

namespace EpinelPS.Utils;

public record MapItemInfo(string MapId, string Name, int Total, int Remaining)
{
    public int Collected => Total - Remaining;
}

/// <summary>Collects the pickups (magnifying glass) placed on campaign and event maps.</summary>
public static class MapItemHelper
{
    // Object type the client uses for pickups; other types are stage gimmicks and must not be touched
    private const int ItemObjectType = 1;

    /// <summary>Maps the user has already entered that have pickups on them.</summary>
    public static List<MapItemInfo> GetMaps(User user)
    {
        List<MapItemInfo> maps = [];
        foreach (string mapId in user.FieldInfoNew.Keys)
        {
            if (!GameData.Instance.MapData.TryGetValue(mapId, out var map) || map.ItemSpawner == null || map.ItemSpawner.Count == 0) continue;
            // One event map has scoring objects instead of rewards; those cannot be collected this way
            if (map.ItemSpawner.Any(i => !GameData.Instance.FieldItems.TryGetValue(i.ItemId, out var f) || GameData.Instance.GetRewardTableEntry(f.TypeValue) == null)) continue;
            string? name = GetName(mapId);
            if (name == null) continue;
            int total = GetSpawned(user, mapId).Count;
            if (total > 0) maps.Add(new(mapId, name, total, GetRemaining(user, mapId).Count));
        }
        return [.. maps.OrderBy(m => m.Name, StringComparer.Ordinal)];
    }

    /// <summary>Same result as picking each remaining item up in game. Returns how many were collected.</summary>
    public static int CollectAll(User user, string mapId)
    {
        var remaining = GetRemaining(user, mapId);

        // Resolve every reward first, so bad data cannot leave the map half collected
        var rewards = remaining.Select(x => (x.PositionId, Reward: GameData.Instance.GetRewardTableEntry(GameData.Instance.FieldItems[x.ItemId].TypeValue)
            ?? throw new InvalidDataException($"no reward for item {x.ItemId}"))).ToList();

        foreach (var (positionId, reward) in rewards)
        {
            RewardUtils.RegisterRewardsForUser(user, reward);
            user.FieldInfoNew[mapId].CompletedObjects.Add(new NetFieldObject() { PositionId = positionId, Type = ItemObjectType });
        }
        return rewards.Count;
    }

    private static List<ItemSpawnerData> GetRemaining(User user, string mapId)
    {
        var done = user.FieldInfoNew[mapId].CompletedObjects.Select(o => o.PositionId).ToHashSet();
        return GetSpawned(user, mapId).Where(i => !done.Contains(i.PositionId)).ToList();
    }

    // Some items (chapter 0 has one) only appear in the game after an event stage is cleared
    private static List<ItemSpawnerData> GetSpawned(User user, string mapId) =>
        GameData.Instance.MapData[mapId].ItemSpawner.Where(i => !string.IsNullOrEmpty(i.PositionId)
            && (GameData.Instance.FieldItems[i.ItemId].SpawnConditionEventStage is var stage
                && (stage == 0 || user.EventInfo.Values.Any(e => e.ClearedStages.Contains(stage))))).ToList();

    private static string? GetName(string mapId)
    {
        foreach (var chapter in GameData.Instance.ChapterCampaignData.Values)
        {
            if (chapter.FieldId == mapId) return $"主线 第{chapter.Chapter:00}章 普通";
            if (chapter.HardFieldId == mapId) return $"主线 第{chapter.Chapter:00}章 困难";
        }
        var ev = GameData.Instance.EventFieldTable.Values.FirstOrDefault(e => e.FieldDesignMap == mapId);
        return ev == null ? null : $"活动 {ev.EventId} ({mapId})";
    }
}
