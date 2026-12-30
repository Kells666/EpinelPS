using EpinelPS.Utils;

namespace EpinelPS.LobbyServer.Shop.InApp;

[GameRequest("/inappshop/getfreepackage")]
public class GetFreePackage : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        ReqGetFreePackage req = await ReadData<ReqGetFreePackage>();
        User user = GetUser();

        // The client throws if Reward is missing, so a refused claim still sends an empty one.
        if (!FreePackageHelper.TryClaim(user, req, out NetRewardData reward))
        {
            Logging.WriteLine($"[InAppShop] Free package not claimable: type {req.ProductType}, shop {req.PackageShopTid}, list {req.PackageListTid}", LogType.Warning);
            reward = new NetRewardData { IsEmptyReward = true, PassPoint = new NetPassPointData() };
        }

        await WriteDataAsync(new ResGetFreePackage { Reward = reward });
    }
}
