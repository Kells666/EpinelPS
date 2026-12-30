using EpinelPS.Data;
using EpinelPS.Database;
using EpinelPS.Utils;

namespace EpinelPS.LobbyServer.Shop.InApp;

/// <summary>
/// Hands out the paid daily, weekly and monthly packages and the 30-day cards without a purchase, because
/// real purchases do not work here. Turned on per user from the admin page and paid while logging in, before
/// the client loads its inventory. Each package pays once per period and then shows as sold out in the shop.
/// </summary>
public static class CashPacks
{
    public static IEnumerable<PackageListRecord> GetRenewingPacks()
    {
        HashSet<int> shops = [.. GameData.Instance.InAppShopManagerTable.Values
            .Where(x => x.ShopCategory == InAppShopCategory.RenewPackageShop && !x.IsHideIfNotValid)
            .Select(x => x.PackageShopId)];
        return GameData.Instance.PackageListTable.Values.Where(x => x.IsActive && shops.Contains(x.PackageShopId) &&
            GameData.Instance.PackageShopTable.TryGetValue(x.ProductId, out var package) && !package.IsFree);
    }

    /// <summary>Pays everything that was not paid in its current period yet. Returns the number of packages and cards paid.</summary>
    public static int GrantDue(User user)
    {
        if (!user.AutoCashPacks) return 0;

        int paid = 0;
        foreach (PackageListRecord pack in GetRenewingPacks())
        {
            NetRewardData reward = new() { PassPoint = new() };
            if (FreePackageHelper.TryGrant(user, pack, (int)ProductType.PackageShop, ref reward)) paid++;
        }
        foreach (int card in GameData.Instance.MonthlyAmountTable.Keys)
        {
            if (MonthlyCards.Activate(user, card) == null) paid++;
        }

        if (paid > 0)
        {
            Logging.WriteLine($"[InAppShop] {paid} paid packages and 30-day cards handed out", LogType.Info);
            JsonDb.Save();
        }
        return paid;
    }
}
