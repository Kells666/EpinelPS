using EpinelPS.Data;

namespace EpinelPS.LobbyServer.Outpost.Dispatch;

/// <summary>
/// Keeps the dispatch board (派遣公告栏) in the shape the client expects. The client throws while
/// drawing the board when it gets more entries of a type than its own limit, or entries of a type
/// that the tactics academy has not unlocked yet, so both have to match the game tables exactly.
/// </summary>
public static class DispatchHelper
{
    public static T? SelectItemByProbability<T>(List<T> items, Func<T, double> probabilitySelector)
    {
        double totalProb = items.Sum(probabilitySelector);
        if (totalProb <= 0)
            return default;

        double randomValue = Random.Shared.NextDouble() * totalProb;
        double cumulativeProb = 0;

        foreach (T item in items)
        {
            double prob = probabilitySelector(item);
            if (prob <= 0) continue;

            cumulativeProb += prob;
            if (randomValue <= cumulativeProb)
                return item;
        }

        return items.Last(x => probabilitySelector(x) > 0);
    }

    /// <summary>
    /// The board level of each type is the reward of the highest academy lesson finished for that type.
    /// Normal dispatches start at level 1, the other types are locked (0) until their first lesson.
    /// </summary>
    public static void SyncDispatchLevel(User user)
    {
        user.DispatchLv = Math.Max(1, GetLessonLevel(user, LessonType.Dispatch));
        user.DispatchCollectionLv = GetLessonLevel(user, LessonType.DispatchCollection);
        user.DispatchFavoriteLv = GetLessonLevel(user, LessonType.DispatchFavorite);
    }

    private static int GetLessonLevel(User user, LessonType type)
    {
        int level = 0;
        foreach (int id in user.CompletedTacticAcademyLessons)
        {
            if (GameData.Instance.TacticAcademyLessons.TryGetValue(id, out TacticAcademyFunctionRecord? lesson) && lesson.LessonType == type)
                level = Math.Max(level, lesson.LessonReward.Select(x => x.LessonRewardId).DefaultIfEmpty(0).Max());
        }
        return level;
    }

    private static DispatchBoardRecord? GetBoard(User user, DispatchType type)
    {
        int level = type == DispatchType.Dispatch ? user.DispatchLv : user.DispatchCollectionLv;
        return GameData.Instance.DispatchBoardTable.Values.FirstOrDefault(x => x.DispatchType == type && x.DispatchBoardLv == level);
    }

    /// <summary>How many entries of a type the board holds. Only normal dispatches get the infrastructure core bonus.</summary>
    public static int GetMax(User user, DispatchType type)
    {
        int max = GetBoard(user, type)?.DispatchMax ?? 0;
        if (type == DispatchType.Dispatch)
            max += GameData.Instance.GetInfracoreGrade(user.InfraCoreLvl)?.FunctionList[1].Function ?? 0;
        return max;
    }

    private static DispatchType? GetType(int tid)
        => GameData.Instance.DispatchTable.TryGetValue(tid, out DispatchRecord? record) ? record.DispatchType : null;

    /// <summary>Start of the current game day (20:00 UTC), matching <see cref="User.GetDateDay"/>.</summary>
    private static long GetDayStart() => DateTime.UtcNow.AddHours(4).Date.AddHours(-4).Ticks;

    /// <summary>A dispatch that was sent before today's reset and was not collected yet.</summary>
    public static bool IsCarriedOver(NetUserDispatchData data) => data.IsRun == 1 && data.StartAt < GetDayStart();

    /// <summary>
    /// Brings the saved board up to date: handles the daily reset, drops entries the board has no room for
    /// and fills the free places. Dispatches that are under way are never dropped by the daily reset.
    /// </summary>
    public static List<NetUserDispatchData> Refresh(User user)
    {
        SyncDispatchLevel(user);

        List<NetUserDispatchData> list = user.UserDispatchData.dispatchDatas ??= [];
        int today = user.GetDateDay();
        if (user.UserDispatchData.Today != today)
        {
            user.UserDispatchData.Today = today;
            user.DispatchClearList = [];
            user.SelectableDispatchData = [];
            user.DispatchResetCount = 0;
            list.RemoveAll(x => x.IsRun != 1);
        }

        List<NetUserDispatchData> result = [];
        // DispatchFavorite uses a separate "pick one" list that is not implemented, so it is left out.
        foreach (DispatchType type in new[] { DispatchType.Dispatch, DispatchType.DispatchCollection })
        {
            int max = GetMax(user, type);
            int left = Math.Max(0, max - user.DispatchClearList.Count(x => GetType(x) == type));

            List<NetUserDispatchData> entries = [.. list.Where(x => GetType(x.Tid) == type)];
            List<NetUserDispatchData> kept = [.. entries.Where(IsCarriedOver).Take(max)];
            int room = Math.Min(left, max - kept.Count);
            kept.AddRange(entries.Where(x => !IsCarriedOver(x)).OrderByDescending(x => x.IsRun).Take(room));

            int missing = room - kept.Count(x => !IsCarriedOver(x));
            result.AddRange(kept);
            for (int i = 0; i < missing; i++)
            {
                NetUserDispatchData? entry = Roll(user, type, result);
                if (entry == null) break;
                result.Add(entry);
            }
        }

        user.UserDispatchData.dispatchDatas = result;
        return result;
    }

    /// <summary>Replaces every dispatch that was not sent yet.</summary>
    public static void Reroll(User user)
    {
        List<NetUserDispatchData> list = user.UserDispatchData.dispatchDatas;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].IsRun == 1 || GetType(list[i].Tid) is not DispatchType type) continue;
            list[i] = Roll(user, type, list) ?? list[i];
        }
    }

    private static NetUserDispatchData? Roll(User user, DispatchType type, List<NetUserDispatchData> current)
    {
        List<DispatchBoardData>? groups = GetBoard(user, type)?.DispatchList;
        if (groups == null) return null;

        HashSet<int> used = [.. current.Select(x => x.Tid)];
        List<DispatchBoardData> open = [.. groups.Where(x => x.DispatchProb > 0)];
        while (open.Count > 0)
        {
            DispatchBoardData group = SelectItemByProbability(open, x => x.DispatchProb)!;
            List<DispatchRecord> pool = [.. GameData.Instance.DispatchTable.Values
                .Where(x => x.DispatchType == type && x.DispatchGroup == group.DispatchGroup && !used.Contains(x.Id))];
            List<DispatchRecord> fresh = [.. pool.Where(x => !user.DispatchClearList.Contains(x.Id))];
            if (fresh.Count > 0) pool = fresh;

            if (pool.Count > 0)
            {
                DispatchRecord record = pool[Random.Shared.Next(pool.Count)];
                DateTime now = DateTime.UtcNow;
                return new NetUserDispatchData
                {
                    Tid = record.Id,
                    IsRun = 0,
                    StartAt = now.Ticks,
                    EndAt = now.AddMinutes(record.TimeMin).Ticks
                };
            }
            open.Remove(group);
        }
        return null;
    }

    /// <summary>Sends a dispatch on the board. A repeated request must not restart the timer.</summary>
    public static NetUserDispatchData? Start(User user, int tid)
    {
        NetUserDispatchData? data = user.UserDispatchData.dispatchDatas?.FirstOrDefault(x => x.Tid == tid);
        if (data == null || !GameData.Instance.DispatchTable.TryGetValue(tid, out DispatchRecord? record)) return null;

        if (data.IsRun != 1)
        {
            DateTime now = DateTime.UtcNow;
            data.IsRun = 1;
            data.StartAt = now.Ticks;
            data.EndAt = now.AddMinutes(record.TimeMin).Ticks;
        }
        return data;
    }
}
