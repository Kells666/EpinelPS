using EpinelPS.Data;
using EpinelPS.Database;
using EpinelPS.Utils;

namespace EpinelPS.LobbyServer.FavoriteItem;

[GameRequest("/favoriteitem/increaseexp")]
public class IncreaseExpFavoriteItem : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        ReqIncreaseExpFavoriteItem req = await ReadData<ReqIncreaseExpFavoriteItem>();
        User user = GetUser();

        NetUserFavoriteItemData favoriteItem = user.FavoriteItems.FirstOrDefault(f => f.FavoriteItemId == req.FavoriteItemId)
            ?? throw new BadHttpRequestException($"FavoriteItem with ID {req.FavoriteItemId} not found", 404);

        if (req.ItemData == null)
            throw new BadHttpRequestException("No material item provided", 400);

        DbItemData material = user.Items.FirstOrDefault(x => x.Isn == req.ItemData.Isn)
            ?? throw new BadHttpRequestException($"Material item with ISN {req.ItemData.Isn} not found", 404);

        if (!GameData.Instance.FavoriteItemTable.TryGetValue(favoriteItem.Tid, out FavoriteItemRecord? record))
            throw new BadHttpRequestException($"FavoriteItem {favoriteItem.Tid} is not in the game data", 400);

        int loops = Math.Max(1, req.LoopCount);
        int loopsUsed = 0;
        bool greatSuccess = false;

        // Each loop uses the material count from the table. Maintenance costs no gold: the response has no currency field.
        while (loopsUsed < loops && favoriteItem.Lv < record.MaxLevel)
        {
            FavoriteItemProbabilityRecord? step = FavoriteItemHelper.GetStep(record, favoriteItem.Lv, material.ItemType);
            if (step == null || material.Count < step.NeedItemCount) break;

            material.Count -= step.NeedItemCount;
            loopsUsed++;

            greatSuccess = Random.Shared.Next(10000) < step.GreatSuccessRate;
            if (greatSuccess)
            {
                favoriteItem.Lv = step.GreatSuccessLevel;
                favoriteItem.Exp = 0;
                break;
            }

            // Favorite Items (SSR) gain one level per loop, Collection Items gain experience
            if (record.FavoriteRare == FavoriteItemRare.SSR)
            {
                favoriteItem.Lv++;
                favoriteItem.Exp = 0;
            }
            else if (FavoriteItemHelper.AddExp(record, favoriteItem, step.Exp))
            {
                // Phases 5, 10 and 15 end the run, because experience can't carry over them
                break;
            }
        }

        if (loopsUsed == 0)
            throw new BadHttpRequestException("Cannot upgrade: not enough material, wrong material or already at the highest level", 400);

        if (material.Count <= 0) user.Items.Remove(material);

        JsonDb.Save();

        await WriteDataAsync(new ResIncreaseExpFavoriteItem
        {
            FavoriteItem = favoriteItem,
            Result = greatSuccess ? FavoriteItemGreatSuccessResult.GreatSuccess : FavoriteItemGreatSuccessResult.Success,
            ItemData = NetUtils.ToNet(material),
            LoopCount = loopsUsed
        });
    }
}
