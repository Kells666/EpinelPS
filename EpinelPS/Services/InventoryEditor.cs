using EpinelPS.Controllers;
using EpinelPS.Data;
using EpinelPS.Database;
using EpinelPS.Models;
using EpinelPS.Models.Admin;

namespace EpinelPS.Services;

/// <summary>Lets an administrator lower, set or remove what a player owns.</summary>
public static class InventoryEditor
{
    public static InventoryPage Describe(User user)
    {
        var data = GameData.Instance;
        // The game uses one name for both kinds of gems
        static (string, string) Money(CurrencyType type)
        {
            var (zh, en) = AdminApiController.AdminNames(GameData.Instance.CurrencyTable.GetValueOrDefault(type)?.NameLocalkey);
            return type switch
            {
                CurrencyType.FreeCash => ("免费" + zh, "Free " + en),
                CurrencyType.ChargeCash => ("付费" + zh, "Paid " + en),
                _ => zh == "" ? (type.ToString(), type.ToString()) : (zh, en)
            };
        }
        var currencies = user.Currency.OrderBy(c => c.Key is not (CurrencyType.FreeCash or CurrencyType.ChargeCash)).ThenBy(c => (int)c.Key)
            .Select(c => { var (zh, en) = Money(c.Key); return ((int)c.Key, zh, en, c.Value); }).ToList();

        var overloaded = user.EquipmentAwakenings.Select(a => a.Isn).ToHashSet();
        string[] order = ["box", "material", "piece", "equip", "cube", "other"];
        var items = user.Items.Select(item =>
        {
            var (kind, key) =
                data.ConsumableItems.TryGetValue(item.ItemType, out var box) ? ("box", box.NameLocalkey) :
                data.itemMaterialTable.TryGetValue(item.ItemType, out var material) ? ("material", material.NameLocalkey) :
                data.PieceItems.TryGetValue(item.ItemType, out var piece) ? ("piece", piece.NameLocalkey) :
                data.ItemEquipTable.TryGetValue(item.ItemType, out var equip) ? ("equip", equip.NameLocalkey) :
                data.ItemHarmonyCubeTable.TryGetValue(item.ItemType, out var cube) ? ("cube", cube.NameLocalkey) : ("other", null);
            var (zh, en) = AdminApiController.AdminNames(key);
            string id = item.ItemType.ToString();
            return new InventoryRow(item.Isn, item.ItemType, zh == "" ? id : zh, en == "" ? id : en, kind, item.Level, item.Count, LockOf(item, overloaded));
        }).OrderBy(r => Array.IndexOf(order, r.Kind)).ThenBy(r => r.ItemId).ThenByDescending(r => r.Level).ToList();
        return new(user.ID, currencies, items);
    }

    // Characters and overload options point at these items, so removing one would leave a broken link in the save
    private static string LockOf(DbItemData item, HashSet<long> overloaded) =>
        GameData.Instance.ItemHarmonyCubeTable.ContainsKey(item.ItemType) ? "cube"
        : item.Csn != 0 || item.CsnList.Count > 0 ? "worn"
        : overloaded.Contains(item.Isn) ? "overload" : "";

    /// <summary>Applies all changes, or none and returns why.</summary>
    public static string? Save(User user, InventorySaveRequest req)
    {
        var overloaded = user.EquipmentAwakenings.Select(a => a.Isn).ToHashSet();
        var changes = new List<(DbItemData Item, int Count)>();
        foreach (var (isn, count) in req.Items)
        {
            var found = user.Items.Where(i => i.Isn == isn).ToList();
            if (found.Count != 1) return $"Item {isn} is no longer there, reload the page";
            if (LockOf(found[0], overloaded) != "") return $"Item {found[0].ItemType} is in use, reload the page";
            if (count is < 0 or > 999_999_999) return "Amount out of range";
            changes.Add((found[0], count));
        }
        foreach (var (type, amount) in req.Currencies)
        {
            if (!user.Currency.ContainsKey((CurrencyType)type)) return $"Unknown currency {type}";
            if (amount is < 0 or > 999_999_999_999) return "Amount out of range";
        }

        foreach (var (item, count) in changes) item.Count = count;
        var removed = changes.Where(c => c.Count == 0).Select(c => c.Item).ToHashSet();
        user.Items.RemoveAll(removed.Contains);
        foreach (var (type, amount) in req.Currencies) user.Currency[(CurrencyType)type] = amount;
        JsonDb.Save();
        return null;
    }
}
