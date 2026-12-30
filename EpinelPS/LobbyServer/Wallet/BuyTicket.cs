using EpinelPS.Data;
using EpinelPS.Database;
using EpinelPS.Utils;

namespace EpinelPS.LobbyServer.Wallet;

/// <summary>Buys Rookie Arena tickets with gems, free gems first.</summary>
[GameRequest("/wallet/buyticket")]
public class BuyTicket : LobbyMessage
{
    private const long Price = 100; // ConfigGameTable: ArenaTicketBuyCurrencyType 99, ArenaTicketBuyCurrencyValue 100

    protected override async Task HandleAsync()
    {
        ReqBuyTicket req = await ReadData<ReqBuyTicket>();
        User user = GetUser();

        if (req.CurrencyType != (int)CurrencyType.ArenaTicket || req.Count is < 1 or > 1000)
            throw new BadHttpRequestException("Unsupported ticket type or amount.", 400);

        long cost = Price * req.Count;
        long free = Math.Max(0, user.GetCurrencyVal(CurrencyType.FreeCash));
        long fromFree = Math.Min(free, cost);
        long fromPaid = cost - fromFree;
        if (user.GetCurrencyVal(CurrencyType.ChargeCash) < fromPaid)
            throw new BadHttpRequestException("Not enough gems.", 400);

        if (fromFree > 0) user.AddCurrency(CurrencyType.FreeCash, -fromFree);
        if (fromPaid > 0) user.AddCurrency(CurrencyType.ChargeCash, -fromPaid);
        user.AddCurrency(CurrencyType.ArenaTicket, req.Count);
        JsonDb.Save();

        ResBuyTicket response = new();
        foreach (CurrencyType type in new[] { CurrencyType.FreeCash, CurrencyType.ChargeCash, CurrencyType.ArenaTicket })
            response.Currencies.Add(new NetUserCurrencyData { Type = (int)type, Value = user.GetCurrencyVal(type) });
        await WriteDataAsync(response);
    }
}
