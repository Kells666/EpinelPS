using EpinelPS.Data;

namespace EpinelPS.LobbyServer.FavoriteItem;

public static class FavoriteItemHelper
{
    // Going past one of these phases throws away the leftover experience
    private const int PhaseStep = 5;

    public static FavoriteItemProbabilityRecord? GetStep(FavoriteItemRecord record, int level, int materialId) =>
        GameData.Instance.FavoriteItemProbabilityTable.Values.FirstOrDefault(x =>
            x.ProbabilityGroup == record.ProbabilityGroup && x.NeedItemId == materialId &&
            level >= x.LevelMin && level <= x.LevelMax);

    /// <summary>Experience needed to go from this level to the next one, 0 at the highest level.</summary>
    public static int GetNeedExp(FavoriteItemRare rare, int level) =>
        GameData.Instance.FavoriteItemExpTable.Values.FirstOrDefault(x => x.FavoriteRare == rare && x.Level == level)?.NeedExp ?? 0;

    /// <summary>Adds experience and levels up. Returns true when phase 5, 10 or 15 was reached.</summary>
    public static bool AddExp(FavoriteItemRecord record, NetUserFavoriteItemData item, int exp)
    {
        item.Exp += exp;

        while (item.Lv < record.MaxLevel)
        {
            int need = GetNeedExp(record.FavoriteRare, item.Lv);
            if (need <= 0 || item.Exp < need) return false;

            item.Exp -= need;
            item.Lv++;

            if (item.Lv % PhaseStep == 0 || item.Lv >= record.MaxLevel)
            {
                item.Exp = 0;
                return true;
            }
        }

        item.Exp = 0;
        return true;
    }

    /// <summary>All experience put into an item so far.</summary>
    public static int GetTotalExp(FavoriteItemRecord record, NetUserFavoriteItemData item)
    {
        int total = item.Exp;
        for (int level = 0; level < item.Lv; level++) total += GetNeedExp(record.FavoriteRare, level);
        return total;
    }
}
