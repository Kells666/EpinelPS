using EpinelPS.Data;
using EpinelPS.Database;
using EpinelPS.LobbyServer.Arena;

namespace EpinelPS.LobbyServer.Friend;

/// <summary>
/// A private server has no other players, so the friend list shows the game's own Rookie Arena rival teams.
/// They are built on the fly and are not accounts. Each one takes and gives one social point a day.
/// </summary>
public static class PretendFriends
{
    // Values of the untyped State and ReceiveState fields.
    private const int Accepted = 1;
    private const int Available = 1;
    private const int Claimed = 2;

    private static void NewDay(User user)
    {
        int day = user.GetDateDay();
        if (user.FriendGiftDay == day) return;
        user.FriendGiftDay = day;
        user.FriendGiftsSent.Clear();
        user.FriendGiftsClaimed.Clear();
    }

    public static ResGetFriendData Get(User user)
    {
        NewDay(user);
        ResGetFriendData response = new()
        {
            SendFriendshipCount = user.FriendGiftsSent.Count,
            ReceiveFriendshipCount = user.FriendGiftsClaimed.Count
        };
        foreach (long usn in RookieArena.RivalUsns)
        {
            response.Friend.Add(new NetUserFriendData
            {
                State = Accepted,
                User = RookieArena.RivalProfile(usn),
                IsSend = user.FriendGiftsSent.Contains(usn),
                ReceiveState = user.FriendGiftsClaimed.Contains(usn) ? Claimed : Available
            });
        }
        response.TodayFriendshipCount = response.Friend.Count(f => f.ReceiveState == Available);
        return response;
    }

    public static bool Send(User user, long usn)
    {
        NewDay(user);
        if (!RookieArena.IsRival(usn) || user.FriendGiftsSent.Contains(usn)) return false;
        user.FriendGiftsSent.Add(usn);
        user.AddTrigger(Trigger.SendFriendShipPoint, 1);
        return true;
    }

    public static bool Claim(User user, long usn)
    {
        NewDay(user);
        if (!RookieArena.IsRival(usn) || user.FriendGiftsClaimed.Contains(usn)) return false;
        user.FriendGiftsClaimed.Add(usn);
        user.AddCurrency(CurrencyType.FriendshipPoint, 1);
        user.AddTrigger(Trigger.GetFriendShipPoint, 1);
        return true;
    }
}

[GameRequest("/friend/sendfriendship")]
public class SendFriendship : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        ReqSendFriendshipPoint req = await ReadData<ReqSendFriendshipPoint>();
        bool ok = PretendFriends.Send(GetUser(), req.Fusn);
        JsonDb.Save();
        await WriteDataAsync(new ResSendFriendshipPoint { Result = ok ? FriendshipPointResult.Success : FriendshipPointResult.Expired });
    }
}

[GameRequest("/friend/obtainfriendship")]
public class ObtainFriendship : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        ReqObtainFriendshipPoint req = await ReadData<ReqObtainFriendshipPoint>();
        bool ok = PretendFriends.Claim(GetUser(), req.Fusn);
        JsonDb.Save();
        await WriteDataAsync(new ResObtainFriendshipPoint { Result = ok ? FriendshipPointResult.Success : FriendshipPointResult.Expired });
    }
}

[GameRequest("/friend/allfriendship")]
public class AllFriendship : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        _ = await ReadData<ReqAllFriendshipPoint>();
        User user = GetUser();
        ResAllFriendshipPoint response = new();
        foreach (long usn in RookieArena.RivalUsns)
        {
            if (PretendFriends.Send(user, usn)) response.SendCount++;
            if (PretendFriends.Claim(user, usn))
            {
                response.ReceiveCount++;
                response.Senders.Add(RookieArena.RivalProfile(usn));
            }
        }
        JsonDb.Save();
        await WriteDataAsync(response);
    }
}
