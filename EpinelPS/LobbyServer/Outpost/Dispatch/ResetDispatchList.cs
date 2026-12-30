using EpinelPS.Data;
using EpinelPS.Database;
using EpinelPS.Utils;

namespace EpinelPS.LobbyServer.Outpost.Dispatch;

[GameRequest("/Outpost/ResetDispatchList")]
public class ResetDispatchList : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqResetDispatchList>();
        User user = GetUser();
        ResResetDispatchList response = new();

        List<NetUserDispatchData> list = DispatchHelper.Refresh(user);

        var resets = GameData.Instance.DispatchResetTable;
        if (!resets.TryGetValue(user.DispatchResetCount + 1, out DispatchResetRecord? reset))
            reset = resets.Values.MaxBy(x => x.Id)!;

        if (list.Any(x => x.IsRun != 1) && user.SubtractCurrency(reset.CurrencyType, reset.CurrencyValue))
        {
            user.DispatchResetCount++;
            DispatchHelper.Reroll(user);
        }

        // The client replaces its balance with this value, so it has to be what is left, not the price.
        response.Currencies.Add(new NetUserCurrencyData { Type = (int)reset.CurrencyType, Value = user.GetCurrencyVal(reset.CurrencyType) });
        if (reset.CurrencyType == CurrencyType.FreeCash) // paid gems cover the rest when free ones run out
            response.Currencies.Add(new NetUserCurrencyData { Type = (int)CurrencyType.ChargeCash, Value = user.GetCurrencyVal(CurrencyType.ChargeCash) });
        response.DispatchList.AddRange(user.UserDispatchData.dispatchDatas);
        response.DispatchResetCount = user.DispatchResetCount;

        JsonDb.Save();
        await WriteDataAsync(response);
    }
}
