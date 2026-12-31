namespace EpinelPS.Models.Admin;

/// <summary>One stack on the admin item page. Lock names why it cannot be changed, empty when it can.</summary>
public sealed record InventoryRow(long Isn, int ItemId, string Zh, string En, string Kind, int Level, int Count, string Lock);

public sealed record InventoryPage(ulong UserId, List<(int Id, string Zh, string En, long Amount)> Currencies, List<InventoryRow> Items);

public sealed class InventorySaveRequest
{
    /// <summary>New amount by item serial number, 0 removes the item.</summary>
    public Dictionary<long, int> Items { get; set; } = [];
    /// <summary>New amount by currency ID.</summary>
    public Dictionary<int, long> Currencies { get; set; } = [];
}
