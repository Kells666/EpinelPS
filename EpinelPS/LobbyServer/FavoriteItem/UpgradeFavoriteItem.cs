using EpinelPS.Data;
using EpinelPS.Database;

namespace EpinelPS.LobbyServer.FavoriteItem;

/// <summary>Replaces an equipped R Collection Item with an SR one and moves its experience over.</summary>
[GameRequest("/favoriteitem/exchange")]
public class UpgradeFavoriteItem : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        ReqExchangeFavoriteItem req = await ReadData<ReqExchangeFavoriteItem>();
        User user = GetUser();

        NetUserFavoriteItemData rItem = user.FavoriteItems.FirstOrDefault(f => f.FavoriteItemId == req.RFavoriteItemId)
            ?? throw new BadHttpRequestException("R favorite item not found", 400);
        NetUserFavoriteItemData srItem = user.FavoriteItems.FirstOrDefault(f => f.FavoriteItemId == req.SRFavoriteItemId)
            ?? throw new BadHttpRequestException("SR favorite item not found", 400);

        if (!GameData.Instance.FavoriteItemTable.TryGetValue(rItem.Tid, out FavoriteItemRecord? rRecord) ||
            !GameData.Instance.FavoriteItemTable.TryGetValue(srItem.Tid, out FavoriteItemRecord? srRecord) ||
            rRecord.FavoriteRare != FavoriteItemRare.R || srRecord.FavoriteRare != FavoriteItemRare.SR ||
            rRecord.WeaponType != srRecord.WeaponType || srItem.Csn != 0)
        {
            throw new BadHttpRequestException("These favorite items can't be exchanged", 400);
        }

        // Like maintenance, this costs no gold: the response has no currency field
        int exp = FavoriteItemHelper.GetTotalExp(rRecord, rItem);
        while (exp > 0 && srItem.Lv < srRecord.MaxLevel)
        {
            int part = Math.Min(exp, FavoriteItemHelper.GetNeedExp(srRecord.FavoriteRare, srItem.Lv) - srItem.Exp);
            if (part <= 0) break;
            FavoriteItemHelper.AddExp(srRecord, srItem, part);
            exp -= part;
        }

        srItem.Csn = rItem.Csn;
        user.FavoriteItems.Remove(rItem);

        JsonDb.Save();

        await WriteDataAsync(new ResExchangeFavoriteItem { FavoriteItem = srItem });
    }
}
