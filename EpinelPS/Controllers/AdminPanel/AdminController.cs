using EpinelPS.Database;
using EpinelPS.Data;
using EpinelPS.Models.Admin;
using EpinelPS.Utils;
using Microsoft.AspNetCore.Mvc;
using Paseto;
using Paseto.Builder;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace EpinelPS.Controllers.AdminPanel;

[Route("admin")]
public class AdminController(ILogger<AdminController> logger) : Controller
{
    private readonly ILogger<AdminController> _logger = logger;

    public static bool CheckAuth(HttpContext context) => CurrentUserId(context) != 0;

    /// <summary>The signed-in administrator, or 0.</summary>
    public static ulong CurrentUserId(HttpContext context)
    {
        var db = context.RequestServices.GetRequiredService<GameContext>();
        string? token = context.Request.Cookies["token"] ?? context.Request.Headers.Authorization.ToString().Replace("Bearer ", "");

        try
        {
            PasetoTokenValidationResult encryptionToken = new PasetoBuilder().Use(ProtocolVersion.V4, Purpose.Local)
        .WithKey(JsonDb.Instance.LauncherTokenKey, Encryption.SymmetricKey)
        .Decode(token, new PasetoTokenValidationParameters() { ValidateLifetime = true });

            if (encryptionToken.IsValid)
            {
                var id = ((System.Text.Json.JsonElement)encryptionToken.Paseto.Payload["userId"]).GetUInt64();

                if (id == 0) return 0;

                var user = db.SdkUsers.FirstOrDefault(x => x.ID == id && x.IsAdmin);
                if (user != null
                    && encryptionToken.Paseto.Payload.TryGetValue("panel", out var stamp)
                    && stamp?.ToString() == PasswordStamp(user))
                    return id;
            }
        }
        catch { }
        return 0;
    }

    // Part of every sign-in, so changing the password ends the sign-ins made with the old one
    private static string PasswordStamp(SdkUser user) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(user.ID + ":" + user.PasswordHash)))[..32];

    /// <summary>Signs the browser in until the user signs out, for at most a year.</summary>
    public static string SignIn(HttpContext context, SdkUser user)
    {
        var lifetime = TimeSpan.FromDays(365);
        string token = new PasetoBuilder().Use(ProtocolVersion.V4, Purpose.Local)
            .WithKey(JsonDb.Instance.LauncherTokenKey, Encryption.SymmetricKey)
            .AddClaim("userId", user.ID)
            .AddClaim("panel", PasswordStamp(user))
            .IssuedAt(DateTime.UtcNow)
            .Expiration(DateTime.UtcNow.Add(lifetime))
            .Encode();
        context.Response.Cookies.Append("token", token, new CookieOptions
        {
            MaxAge = lifetime,
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = context.Request.IsHttps
        });
        return token;
    }

    [Route("dashboard")]
    public IActionResult Dashboard()
    {
        if (!CheckAuth(HttpContext)) return Redirect("/admin/");

        // The nickname is kept in the account database, not in the save
        var players = JsonDb.Instance.Users;
        if (players.Count == 1)
        {
            var player = players[0];
            // The team picked for the campaign, in its own order
            var team = player.UserTeams.TryGetValue(1, out var campaign)
                ? campaign.Teams.FirstOrDefault(t => t.TeamNumber == campaign.LastContentsTeamNumber) ?? campaign.Teams.FirstOrDefault() : null;
            ViewData["Team"] = (team?.Slots.OrderBy(t => t.Slot).Select(t => player.Characters.FirstOrDefault(c => c.Csn == t.Value)) ?? [])
                .OfType<CharacterModel>().Select(c => UsersController.BuildCharacterRow(player, c)).ToList();
            ViewData["Nickname"] = HttpContext.RequestServices.GetRequiredService<GameContext>().Users.Find(player.ID)?.Nickname;
        }
        return View();
    }

    /// <summary>The launcher's background, so a new banner there also shows in the panel. Also used by the sign-in page.</summary>
    [Route("art/banner.{kind}")]
    public IActionResult Banner(string kind)
    {
        string? file = kind switch { "jpg" => "still.jpg", "mp4" => "loop.mp4", _ => null };
        if (file == null) return NotFound();
        string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "EpinelPSLauncher", "background", file));
        if (!System.IO.File.Exists(path)) return NotFound();
        Response.Headers.CacheControl = "no-cache";
        return PhysicalFile(path, kind == "jpg" ? "image/jpeg" : "video/mp4", System.IO.File.GetLastWriteTimeUtc(path),
            new Microsoft.Net.Http.Headers.EntityTagHeaderValue($"\"{System.IO.File.GetLastWriteTimeUtc(path).Ticks:x}\""), enableRangeProcessing: true);
    }

    [Route("Events")]
    public IActionResult Events()
    {
        if (!CheckAuth(HttpContext)) return Redirect("/admin/");

        return View(JsonDb.Instance.ActiveEventBannerIds);
    }

    [Route("Events"), ActionName("Events")]
    [HttpPost]
    public IActionResult EventsSave([FromForm] List<int>? activeBannerIds)
    {
        if (!CheckAuth(HttpContext)) return Redirect("/admin/");

        JsonDb.Instance.ActiveEventBannerIds = activeBannerIds ?? [];
        JsonDb.Save();

        TempData["MessageKey"] = "events.config.saved";
        return View(JsonDb.Instance.ActiveEventBannerIds);
    }

    [Route("Events/ActivateLatest")]
    [HttpPost]
    public IActionResult ActivateLatestEvent()
    {
        if (!CheckAuth(HttpContext)) return Redirect("/admin/");

        var latest = GameData.Instance.LobbyPrivateBannerTable.Values.LastOrDefault();
        if (latest != null)
        {
            JsonDb.Instance.ActiveEventBannerIds = [latest.Id];
            JsonDb.Save();
        }

        return Redirect("/admin/Events");
    }

    [Route("Configuration")]
    public IActionResult Configuration()
    {
        if (!CheckAuth(HttpContext)) return Redirect("/admin/");

        ServerConfiguration model = new()
        {
            LogType = JsonDb.Instance.LogLevel
        };

        return View(model);
    }

    [Route("Configuration"), ActionName("Configuration")]
    [HttpPost]
    public IActionResult ConfigurationSave([FromForm] ServerConfiguration cfg)
    {
        if (!CheckAuth(HttpContext)) return Redirect("/admin/");

        if (!ModelState.IsValid)
            return View();

        JsonDb.Instance.LogLevel = cfg.LogType;
        JsonDb.Save();
        return View(new ServerConfiguration() { LogType = cfg.LogType });
    }

    [Route("Mail")]
    public IActionResult Mail()
    {
        if (!CheckAuth(HttpContext)) return Redirect("/admin/");

        return View();
    }
    [Route("Search")]
    public IActionResult Search()
    {
        if (!CheckAuth(HttpContext)) return Redirect("/admin/");

        return View();
    }
    [Route("Database")]
    public IActionResult Database()
    {
        if (!CheckAuth(HttpContext)) return Redirect("/admin/");

        return View();
    }

    [Route("SoloRaid")]
    public IActionResult SoloRaid()
    {
        if (!CheckAuth(HttpContext)) return Redirect("/admin/");
        return View();
    }

    [Route("SoloRaidMuseum")]
    public IActionResult SoloRaidMuseum()
    {
        if (!CheckAuth(HttpContext)) return Redirect("/admin/");
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
