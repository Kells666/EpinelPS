using EpinelPS.Database;
using Google.Protobuf.WellKnownTypes;

namespace EpinelPS.LobbyServer.LobbyUser;

public static class BirthdayHelper
{
    // Game days start at 20:00 UTC on the previous calendar day.
    private static DateTime StartOf(int year, int month, int day) =>
        new DateTime(year, month, Math.Min(day, DateTime.DaysInMonth(year, month)), 0, 0, 0, DateTimeKind.Utc).AddHours(-4);

    // 2000 is a leap year, so February 29 is allowed.
    public static bool IsValid(int month, int day) => month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(2000, month);

    public static NetUserBirthdayData? ToNet(UserBirthday? birthday, DateTime now)
    {
        if (birthday == null) return null;
        var next = StartOf(now.Year, birthday.Month, birthday.Day);
        if (next.AddDays(1) <= now) next = StartOf(now.Year + 1, birthday.Month, birthday.Day);
        return new NetUserBirthdayData
        {
            Month = birthday.Month,
            Day = birthday.Day,
            NextBirthdayAt = Timestamp.FromDateTime(next),
            ChangeableAt = Timestamp.FromDateTime(now.AddMinutes(-1)), // can be corrected at any time on a private server
        };
    }
}

[GameRequest("/user/birthday/get")]
public class GetBirthday : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        await ReadData<ReqGetBirthday>();
        await WriteDataAsync(new ResGetBirthday { Birthday = BirthdayHelper.ToNet(GetUser().Birthday, DateTime.UtcNow) });
    }
}

[GameRequest("/user/birthday/set")]
public class SetBirthday : LobbyMessage
{
    protected override async Task HandleAsync()
    {
        var req = await ReadData<ReqSetBirthday>();
        User user = GetUser();
        if (!BirthdayHelper.IsValid(req.Month, req.Day)) throw new BadHttpRequestException("Invalid birthday.", 400);

        user.Birthday = new UserBirthday { Month = req.Month, Day = req.Day };
        JsonDb.Save();
        await WriteDataAsync(new ResSetBirthday { Birthday = BirthdayHelper.ToNet(user.Birthday, DateTime.UtcNow) });
    }
}
