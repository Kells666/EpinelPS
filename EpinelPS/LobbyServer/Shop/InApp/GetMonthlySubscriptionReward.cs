using EpinelPS.Data;
using EpinelPS.Database;

namespace EpinelPS.LobbyServer.Shop.InApp;

/// <summary>
/// 30-day supply cards. They are turned on from the admin page, because real purchases do not work here.
/// Each card pays its daily package once per game day, for as many days as the card has.
/// </summary>
public static class MonthlyCards
{
    public static string? Activate(User user, int tid)
    {
        if (!GameData.Instance.MonthlyAmountTable.TryGetValue(tid, out var card)) return "Unknown card";
        if (user.MonthlyCards.TryGetValue(tid, out var current) && current.DaysLeft > 0)
            return $"This card is still active, {current.DaysLeft} days left";
        // Renewing on the day of the last payment must not pay that day twice.
        user.MonthlyCards[tid] = new MonthlyCardData { DaysLeft = card.Period, LastClaimedDay = current?.LastClaimedDay ?? 0 };
        NetRewardData bonus = new() { PassPoint = new() };
        InAppPurchaseHelper.GrantPackageGroup(user, card.BuyPackageGroupId, ref bonus, allowEmpty: true);
        return null;
    }

    public static ResGetMonthlySubscriptionReward Claim(User user)
    {
        ResGetMonthlySubscriptionReward response = new();
        int today = user.GetDateDay();
        foreach (var (tid, card) in user.MonthlyCards)
        {
            if (!GameData.Instance.MonthlyAmountTable.TryGetValue(tid, out var record)) continue;
            if (card.DaysLeft > 0 && card.LastClaimedDay != today)
            {
                NetRewardData reward = new() { PassPoint = new() };
                if (InAppPurchaseHelper.GrantPackageGroup(user, record.DailyPackageGroupId, ref reward))
                {
                    card.LastClaimedDay = today;
                    card.DaysLeft--;
                    response.RewardList.Add(new NetMonthlySubscriptionReward { Tid = tid, Reward = reward });
                }
            }
            if (card.DaysLeft > 0 || card.LastClaimedDay == today)
                response.DataList.Add(new NetMonthlySubscriptionData { Tid = tid, ExpiredAt = DateTime.UtcNow.AddDays(Math.Max(card.DaysLeft, 1)).Ticks });
        }
        return response;
    }
}

[GameRequest("/inappshop/getmonthlysubscriptionreward")]
public class GetMonthlySubscriptionReward : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        _ = await ReadData<ReqGetMonthlySubscriptionReward>();
        User user = GetUser();
        ResGetMonthlySubscriptionReward response = MonthlyCards.Claim(user);
        if (response.RewardList.Count > 0) JsonDb.Save();
        await WriteDataAsync(response);
    }
}
