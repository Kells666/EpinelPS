using EpinelPS.Data;
using EpinelPS.Database;
using EpinelPS.Models;
using EpinelPS.Utils;

namespace EpinelPS.LobbyServer.Shop.InApp;

// Free packages of the package shop. Based on the approach in muaddib1201/EpinelPS.
public static class FreePackageHelper
{
    public static bool TryClaim(User user, ReqGetFreePackage req, out NetRewardData reward)
    {
        reward = new NetRewardData { PassPoint = new NetPassPointData() };

        if ((ProductType)req.ProductType != ProductType.PackageShop ||
            !GameData.Instance.PackageShopTable.TryGetValue(req.PackageShopTid, out var package) || !package.IsFree)
            return false;

        PackageListRecord? list = FindList(req.PackageShopTid, req.PackageListTid);
        if (list == null)
            return false;

        if (!TryGrant(user, list, req.ProductType, ref reward))
            return false;

        JsonDb.Save();
        return true;
    }

    /// <summary>Pays a package if its limit for the current period allows it, and records it as bought.</summary>
    internal static bool TryGrant(User user, PackageListRecord list, int productType, ref NetRewardData reward)
    {
        if (!GameData.Instance.PackageShopTable.TryGetValue(list.ProductId, out var package))
            return false;

        InAppShopBuyRecord? record = user.InAppShopBuyRecords.FirstOrDefault(x =>
            x.ProductType == productType && x.ListTid == list.Id);
        int count = record == null ? 0 : GetCurrentBuyCount(record, list, DateTime.UtcNow);
        if (list.IsLimit && count >= list.BuyLimitCount)
            return false;

        if (!InAppPurchaseHelper.GrantPackageGroup(user, package.PackageGroupId, ref reward))
            return false;

        if (record == null)
        {
            record = new InAppShopBuyRecord { ProductType = productType, ShopTid = list.ProductId, ListTid = list.Id };
            user.InAppShopBuyRecords.Add(record);
        }
        record.BuyCount = count + 1;
        record.LastBuyAt = DateTime.UtcNow;
        return true;
    }

    public static IEnumerable<NetInAppShopBuyData> GetBuyDataList(User user)
    {
        foreach (var record in user.InAppShopBuyRecords)
        {
            if (!GameData.Instance.PackageListTable.TryGetValue(record.ListTid, out var list))
                continue;
            int count = GetCurrentBuyCount(record, list, DateTime.UtcNow);
            if (count > 0)
                yield return new NetInAppShopBuyData { ProductType = record.ProductType, ShopTid = record.ShopTid, ListTid = record.ListTid, BuyCount = count };
        }
    }

    private static PackageListRecord? FindList(int shopTid, int listTid)
    {
        if (listTid != 0)
            return GameData.Instance.PackageListTable.TryGetValue(listTid, out var exact) && exact.ProductId == shopTid ? exact : null;
        return GameData.Instance.PackageListTable.Values.Where(x => x.ProductId == shopTid).OrderByDescending(x => x.IsActive).FirstOrDefault();
    }

    // 0 once the daily, weekly or monthly period has rolled over
    public static int GetCurrentBuyCount(InAppShopBuyRecord record, PackageListRecord list, DateTime now)
    {
        return GetPeriodStart(list.BuyLimitType, record.LastBuyAt.ToUniversalTime()) == GetPeriodStart(list.BuyLimitType, now)
            ? record.BuyCount : 0;
    }

    private static DateTime GetPeriodStart(ShopBuyLimitType type, DateTime utc)
    {
        // A game day is named after the date it ends on, as in User.GetDateDay. Counted that way, weeks start on
        // Tuesday (Monday 20:00 UTC) and months on the 1st, which is what the countdowns in the client show.
        DateTime day = utc.AddHours(24 - JsonDb.Instance.ResetHourUtcTime).Date;
        return type switch
        {
            ShopBuyLimitType.Daily => day,
            ShopBuyLimitType.Weekly => day.AddDays(-(((int)day.DayOfWeek - (int)DayOfWeek.Tuesday + 7) % 7)),
            ShopBuyLimitType.Monthly => new DateTime(day.Year, day.Month, 1),
            _ => DateTime.MinValue,
        };
    }
}
