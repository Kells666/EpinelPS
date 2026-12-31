using EpinelPS.Controllers.AdminPanel;
using EpinelPS.Data;
using EpinelPS.Database;
using EpinelPS.LobbyServer.Soloraid;
using EpinelPS.LobbyServer.SoloraidMuseum;
using EpinelPS.Models.Admin;
using EpinelPS.Services;
using EpinelPS.Utils;
using EpinelPS.Commands.Core;
using EpinelPS.Commands.Services;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using Paseto;
using Paseto.Builder;
using System.Security.Cryptography;
using System.Text;

namespace EpinelPS.Controllers;

[Route("adminapi")]
[ApiController]
public class AdminApiController(GameContext DbContext) : ControllerBase
{
    private static readonly AsyncLocal<string?> RequestLanguage = new();
    private readonly GameContext dbContext = DbContext;
    private readonly CommandRegistry registry = new();
    private static readonly MD5 md5 = MD5.Create();

    [HttpPost]
    [Route("login")]
    public LoginApiResponse Login([FromBody] LoginApiBody b)
    {
        SdkUser? user = null;
        bool nullusernames = false;
        if (b.Username != null && b.Password != null)
        {
            string passwordHash = Convert.ToHexString(md5.ComputeHash(Encoding.ASCII.GetBytes(b.Password))).ToLower();
            foreach (var item in dbContext.SdkUsers)
            {
                if (item.Email == b.Username && item.PasswordHash != null)
                {
                    if (item.PasswordHash.Equals(passwordHash, StringComparison.OrdinalIgnoreCase))
                    {
                        user = item;
                    }
                }
            }
        }
        else
        {
            nullusernames = true;
        }

        if (user == null)
        {
            return nullusernames
                ? new LoginApiResponse() { Message = "Please enter a username and password" }
                : new LoginApiResponse() { Message = "Username or password is incorrect" };
        }
        else
        {
            if (user.IsAdmin)
            {
                return new LoginApiResponse() { OK = true, Token = AdminController.SignIn(HttpContext, user) };
            }
            else
            {
                return new LoginApiResponse() { Message = "User is not an administrator." };
            }
        }
    }

    [HttpGet("session")]
    public IActionResult Session()
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(new { ok = AdminController.CheckAuth(HttpContext) });
    }

    [HttpPost("logout")]
    public IActionResult Logout()
    {
        Response.Cookies.Delete("token");
        return Ok(new { ok = true });
    }

    [HttpPost("RegisterAccount")]
    public RunCmdResponse RegisterAccount([FromBody] RegisterAccountReg req)
    {
        if (JsonDb.Instance.Users.Count != 0 && !AdminController.CheckAuth(HttpContext)) return new RunCmdResponse() { error = "Cannot register an account as an account already exists" };

        if (dbContext.SdkUsers.Where(x => x.Email == req.Email).Count() != 0)
        {
            return new RunCmdResponse() { error = $"Email {req.Email} already exists" };
        }

        ulong uid = (ulong)new Random().Next(1, int.MaxValue);

        // Check if we havent generated a UID that exists
        foreach (User item in JsonDb.Instance.Users)
        {
            if (item.ID == uid)
            {
                uid -= (ulong)new Random().Next(1, 1221);
            }
        }

        bool admin = JsonDb.Instance.Users.Count == 0;

        JsonDb.Instance.Users.Add(new User()
        {
            ID = uid
        });

        dbContext.SdkUsers.Add(new SdkUser()
        {
            ID = uid,
            Email = req.Email,
            PasswordHash = Convert.ToHexString(md5.ComputeHash(Encoding.ASCII.GetBytes(req.Password))).ToLower(),
            RegisterTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            IsAdmin = admin,
            PlayerName = "Player_" + Rng.RandomString(8),
        });

        dbContext.Users.Add(new GameUser()
        {
            ID = uid // todo remove later
        });

        JsonDb.Save();
        dbContext.SaveChanges();

        return new RunCmdResponse() { ok = true };
    }

    [HttpPost("RunCmd")]
    public async Task<RunCmdResponse> RunCmd([FromBody] RunCmdRequest req)
    {
        if (!AdminController.CheckAuth(HttpContext)) return new RunCmdResponse() { error = "bad token" };

        // --- SendMail uses pipe-delimited format (title/content may contain spaces) ---
        if (req.cmdName.Equals("send-mail", StringComparison.OrdinalIgnoreCase))
        {
            if (!ulong.TryParse(req.p1, out ulong mailUserId))
                return new RunCmdResponse() { error = "Invalid user ID" };
            User? mailUser = JsonDb.Instance.Users.FirstOrDefault(x => x.ID == mailUserId);
            if (mailUser == null)
                return new RunCmdResponse() { error = "User not found" };

            // p2 is pipe-delimited: senderId|title|content|validDays|attachments
            string[] parts = (req.p2 ?? "").Split('|');

            var mailArgs = new[] { parts[0], parts[1], parts[2], parts[3] };
            if (parts.Length > 4 && !string.IsNullOrEmpty(parts[4]))
                mailArgs = [.. mailArgs, parts[4]];

            var mailCtx = new CliContext { SelectedUser = mailUser };
            var mailHandler = registry.CreateHandler("send-mail", mailCtx);
            if (mailHandler == null)
                return new RunCmdResponse() { error = "send-mail command not available via API" };

            var mailResult = await mailHandler.ExecuteAsync(mailArgs);
            mailCtx.Save();
            return mailResult.ToRunCmdResponse();
        }

        // --- Generic dispatch ---
        // Try to resolve user context from p1 (non-fatal for user-less commands like reload-db, update-server)
        User? user = null;
        if (ulong.TryParse(req.p1, out ulong userId))
        {
            user = JsonDb.Instance.Users.FirstOrDefault(x => x.ID == userId);
        }

        var ctx = new CliContext { SelectedUser = user };

        // Look up handler
        var handler = registry.CreateHandler(req.cmdName, ctx);
        if (handler == null)
        {
            // Check if the command exists at all (to give a better error message)
            var existing = registry.FindHandler(req.cmdName);
            if (existing != null)
                return new RunCmdResponse() { error = $"Command '{req.cmdName}' is not available via API" };

            return new RunCmdResponse() { error = $"Unknown command: {req.cmdName}" };
        }

        var args = req.ToArgs();
        var result = await handler.ExecuteAsync(args);

        ctx.Save();

        return result.ToRunCmdResponse();
    }

    [HttpGet("soloRaidMuseum")]
    public ActionResult<SoloRaidMuseumRecordModel> GetSoloRaidMuseum([FromQuery] ulong userId, [FromQuery] int stageId, [FromQuery] bool noLimit = false)
    {
        if (!AdminController.CheckAuth(HttpContext)) return Unauthorized();
        var user = JsonDb.Instance.Users.FirstOrDefault(x => x.ID == userId);
        if (user is null) return NotFound(new { error = "user not found" });
        var stage = SoloRaidMuseumHelper.GetStage(user, stageId);
        var mode = noLimit ? stage.NoLimit : stage.Challenge;
        return new SoloRaidMuseumRecordModel
        {
            UserId = userId,
            StageId = stageId,
            NoLimit = noLimit,
            StageJoinCount = mode.StageJoinCount,
            TotalDamage = mode.TotalDamage,
            TotalStep = mode.TotalStep,
            BestDamage = mode.BestDamage,
            BestStep = mode.BestStep,
            IsInProgress = mode.IsInProgress,
            DebugDamageMultiplier = stage.DebugDamageMultiplier,
            Logs = mode.Logs.Select(ToMuseumLogModel).ToList(),
            CurrentLogs = mode.CurrentLogs.Select(ToMuseumLogModel).ToList(),
        };
    }

    [HttpGet("soloRaidMuseum/stages")]
    public IActionResult GetSoloRaidMuseumStages()
    {
        if (!AdminController.CheckAuth(HttpContext)) return Unauthorized();
        var groups = GameData.Instance.MuseumGroupTable.Values.ToDictionary(x => x.Id, x => x.Order);
        return Ok(GameData.Instance.MuseumStageTable.Values
            .OrderBy(x => groups.GetValueOrDefault(x.GroupId, int.MaxValue))
            .ThenBy(x => x.Order)
            .Select(x => new { id = x.Id, groupId = x.GroupId, order = x.Order, name = string.IsNullOrEmpty(x.StageName) ? $"Stage {x.Id}" : AdminNames(x.StageName).Zh }));
    }

    [HttpPost("soloRaidMuseum")]
    public ActionResult<RunCmdResponse> UpdateSoloRaidMuseum([FromBody] SoloRaidMuseumRecordModel request)
    {
        if (!AdminController.CheckAuth(HttpContext)) return Unauthorized();
        var user = JsonDb.Instance.Users.FirstOrDefault(x => x.ID == request.UserId);
        if (user is null) return NotFound(new { error = "user not found" });
        if (request.StageId <= 0 || request.StageJoinCount is < 0 or > 5 ||
            request.TotalDamage < 0 || request.TotalStep < 0 || request.BestDamage < 0 || request.BestStep < 0)
            return BadRequest(new { error = "invalid museum values" });
        if (double.IsNaN(request.DebugDamageMultiplier) || double.IsInfinity(request.DebugDamageMultiplier) ||
            request.DebugDamageMultiplier < 1 || request.DebugDamageMultiplier > 1000)
            return BadRequest(new { error = "debug damage multiplier must be between 1 and 1000" });
        if (!GameData.Instance.MuseumStageTable.ContainsKey(request.StageId))
            return BadRequest(new { error = "unknown museum stage" });

        var stage = SoloRaidMuseumHelper.GetStage(user, request.StageId);
        var mode = request.NoLimit ? stage.NoLimit : stage.Challenge;
        mode.StageJoinCount = request.StageJoinCount;
        mode.TotalDamage = request.TotalDamage;
        mode.TotalStep = request.TotalStep;
        mode.BestDamage = request.BestDamage;
        mode.BestStep = request.BestStep;
        mode.IsInProgress = request.IsInProgress;
        stage.DebugDamageMultiplier = request.DebugDamageMultiplier;
        mode.Logs = ToMuseumLogs(request.Logs, mode.Logs);
        mode.CurrentLogs = ToMuseumLogs(request.CurrentLogs, mode.CurrentLogs);
        mode.OpenTeams = mode.CurrentLogs.Select(x => x.TeamNumber).Distinct().ToList();
        var noLimitUnlocked = SoloRaidMuseumHelper.RefreshNoLimitUnlock(stage);
        JsonDb.Save();
        Logging.WriteLine($"[Admin] solo raid museum updated user={request.UserId}, stage={request.StageId}, noLimit={request.NoLimit}, logs={mode.Logs.Count}, currentLogs={mode.CurrentLogs.Count}, noLimitUnlocked={noLimitUnlocked}", LogType.Info);
        return RunCmdResponse.OK;
    }

    [HttpPost("soloRaidMuseum/reset")]
    public ActionResult<RunCmdResponse> ResetSoloRaidMuseumSeason([FromBody] SoloRaidMuseumResetModel request)
    {
        if (!AdminController.CheckAuth(HttpContext)) return Unauthorized();
        var user = JsonDb.Instance.Users.FirstOrDefault(x => x.ID == request.UserId);
        if (user is null) return NotFound(new { error = "user not found" });
        if (!GameData.Instance.MuseumStageTable.ContainsKey(request.StageId))
            return BadRequest(new { error = "unknown museum stage" });

        var stage = SoloRaidMuseumHelper.GetStage(user, request.StageId);
        var multiplier = stage.DebugDamageMultiplier;
        var teams = stage.Teams;
        stage.Challenge = new();
        stage.NoLimit = new();
        stage.ReceivedChallengeMissions.Clear();
        stage.ReceivedNoLimitMissions.Clear();
        stage.IsNoLimitUnlocked = false;
        stage.StageMode = SoloRaidMuseumStageMode.Challenge;
        stage.DebugDamageMultiplier = multiplier;
        stage.Teams = teams;
        JsonDb.Save();
        Logging.WriteLine($"[Admin] solo raid museum season reset user={request.UserId}, stage={request.StageId}", LogType.Info);
        return RunCmdResponse.OK;
    }

    private static SoloRaidMuseumLogModel ToMuseumLogModel(SoloRaidMuseumLogData log) => new()
    {
        TeamNumber = log.TeamNumber,
        Damage = log.Damage,
        Step = log.Step,
    };

    private static List<SoloRaidMuseumLogData> ToMuseumLogs(IEnumerable<SoloRaidMuseumLogModel>? logs, IEnumerable<SoloRaidMuseumLogData> existing) =>
        (logs ?? []).Where(x => x.TeamNumber is >= 1 and <= 5 && x.Damage >= 0 && x.Step >= 0)
            .GroupBy(x => x.TeamNumber).Select(x => x.Last())
            .OrderBy(x => x.TeamNumber)
            .Select(x => new SoloRaidMuseumLogData
            {
                TeamNumber = x.TeamNumber,
                Damage = x.Damage,
                Step = x.Step,
                Team = existing.FirstOrDefault(old => old.TeamNumber == x.TeamNumber)?.Team
                    .Select(character => new TeamCharacterData
                    {
                        Slot = character.Slot, Csn = character.Csn, Tid = character.Tid,
                        Lv = character.Lv, Combat = character.Combat, CostumeId = character.CostumeId,
                    }).ToList() ?? [],
            })
            .ToList();

    public static string LookupRealName(string nameLocalkey)
    {
        var localized = LocaleNameResolver.Resolve(nameLocalkey, RequestLanguage.Value);
        if (!string.Equals(localized, nameLocalkey, StringComparison.Ordinal)) return localized;
        return RealNameOrCleaned(nameLocalkey ?? "");
    }

    [HttpGet]
    [Route("searchGameData")]
    public IActionResult SearchGameData([FromQuery] int type, [FromQuery] string? q, [FromQuery] string? lang)
    {
        RequestLanguage.Value = lang;
        var results = new List<object>();
        var query = q?.Trim().ToLowerInvariant() ?? "";

        switch (type)
        {
            case 3: // Currency
                foreach (var record in GameData.Instance.CurrencyTable.Values.Where(x => !string.IsNullOrEmpty(x.NameLocalkey)))
                {
                    // Paid and free gems share one name in the game
                    var paid = record.Id == CurrencyType.ChargeCash ? "（付费 / paid）" : "";
                    AddResult((int)record.Id, record.NameLocalkey, DisplayName(record.NameLocalkey) + paid,
                        AdminItemNames.ChineseNames(record.NameLocalkey!).Select(n => n + paid), query, results);
                }
                break;
            case 4: // Character
                SearchCharacters(query, results);
                break;
            case 5: // Item
                SearchItems(GameData.Instance.itemMaterialTable, r => r.NameLocalkey, query, results);
                SearchItems(GameData.Instance.ItemEquipTable, r => r.NameLocalkey, query, results);
                SearchItems(GameData.Instance.ConsumableItems, r => r.NameLocalkey, query, results);
                SearchItems(GameData.Instance.PieceItems, r => r.NameLocalkey, query, results);
                SearchItems(GameData.Instance.ItemHarmonyCubeTable, r => r.NameLocalkey, query, results);
                break;
            case 6: // Frame
                SearchDict(GameData.Instance.userFrameTable, r => r.NameLocalkey, query, results);
                break;
            case 8: // BGM / Jukebox theme
                // Songs only: a theme ID sent as BGM fails when the mail is claimed. Themes are type 48.
                foreach (var song in GameData.Instance.jukeboxListDataRecords.Values)
                {
                    var name = song.Name ?? song.Bgm ?? song.Id.ToString();
                    var theme = GameData.Instance.jukeboxThemeDataRecords.GetValueOrDefault(song.Theme)?.NameLocalkey ?? "";
                    AddResult(song.Id, song.Bgm, name, AdminItemNames.ChineseNames(theme).Select(t => $"{t} - {name}"), query, results);
                }
                break;
            case 10: // LiveWallpaper
                SearchDict(GameData.Instance.LiveWallpaperTable, r => r.NameLocalkey, query, results);
                break;
            case 12: // Costume
                foreach (var costume in GameData.Instance.CharacterCostumeTable.Values)
                {
                    var key = costume.CostumeNameLocale ?? "";
                    var owner = GameData.Instance.CharacterTable.Values.FirstOrDefault(c => c.ResourceId == costume.ResourceId)?.NameLocalkey ?? "";
                    var name = string.Join(" - ", new[] { DisplayName(owner), DisplayName(key) }.Where(n => !string.IsNullOrWhiteSpace(n)));
                    var aliases = AdminItemNames.ChineseNames(owner).Zip(AdminItemNames.ChineseNames(key), (o, n) => $"{o} - {n}");
                    AddResult(costume.Id, key, name.Length == 0 ? costume.Id.ToString() : name, aliases, query, results);
                }
                break;
            case 43: // FavoriteItem
                SearchDict(GameData.Instance.FavoriteItemTable, r => r.NameLocalkey, query, results);
                break;
            case 44: // ProfileCardObject
                SearchDict(GameData.Instance.ProfileCardObjectTable, r => r.NameLocalkey, query, results);
                break;
            case 46: // UserTitle
                SearchDict(GameData.Instance.userTitleRecords, r => r.NameLocaleKey, query, results);
                break;
            case 15: // ItemRandomBox: opened as soon as the mail is claimed
                SearchItems(GameData.Instance.ConsumableItems.Where(x => x.Value.ItemSubType == ItemSubType.ItemRandomBoxList)
                    .ToDictionary(x => x.Key, x => x.Value), r => r.NameLocalkey, query, results);
                break;
            case 47: // LobbyDecoBackground
                SearchDict(GameData.Instance.LobbyDecoBackgroundTable, r => r.NameLocalkey, query, results);
                break;
            case 48: // Album: rewards of this type are jukebox themes
                SearchDict(GameData.Instance.jukeboxThemeDataRecords, r => r.NameLocalkey, query, results);
                break;
        }

        return Ok(results.Take(5000));
    }

    // Items also match their Chinese names, whatever language the panel is set to.
    private static void SearchItems<T>(Dictionary<int, T> items, Func<T, string?> keyOf, string query, List<object> results)
    {
        foreach (var (id, item) in items)
        {
            var key = keyOf(item) ?? "";
            var suffix = item is ItemConsumeRecord { UseType: ItemUseType.CurrencyTimeReward, UseValue: > 0 } box
                ? $" {box.UseValue / 3600.0:0.##}h" : "";
            AddResult(id, key, DisplayName(key) + suffix, AdminItemNames.ChineseNames(key).Select(n => n + suffix), query, results);
        }
    }

    private static void SearchDict<T>(Dictionary<int, T> dict, Func<T, string?> nameSelector, string query, List<object> results) where T : class
    {
        foreach (var (id, record) in dict)
        {
            var key = nameSelector(record) ?? "";
            AddResult(id, key, key.Length == 0 ? id.ToString() : DisplayName(key), AdminItemNames.ChineseNames(key), query, results);
        }
    }

    /// <summary>Chinese and English display names of a locale key, for pages rendered on the server.</summary>
    internal static (string Zh, string En) AdminNames(string? key)
    {
        if (string.IsNullOrEmpty(key)) return ("", "");
        string Name(string lang)
        {
            var name = AdminItemNames.Resolve(key, lang);
            return string.IsNullOrWhiteSpace(name) || name == key ? RealNameOrCleaned(key) : name;
        }
        return (Name("zh"), Name("en"));
    }

    [HttpPost("inventory/{id}")]
    public IActionResult SaveInventory(ulong id, [FromBody] InventorySaveRequest req)
    {
        if (!AdminController.CheckAuth(HttpContext)) return Unauthorized();

        var user = JsonDb.Instance.Users.FirstOrDefault(x => x.ID == id);
        if (user == null) return NotFound();
        string? error = InventoryEditor.Save(user, req);
        return Ok(new { ok = error == null, error });
    }

    [HttpGet("soloRaid")]
    public IActionResult GetSoloRaid()
    {
        if (!AdminController.CheckAuth(HttpContext)) return Unauthorized();

        int activeId = SoloRaidHelper.GetRaidId();
        var bosses = SoloRaidHelper.GetValidRaidIds().Select(id =>
        {
            var (zh, en) = AdminNames(SoloRaidHelper.GetBossNameKey(id));
            return new { id, zh, en, active = id == activeId };
        }).Reverse().ToList();
        return Ok(new { mode = GameConfig.Root.SoloRaidMode, activeId, bosses });
    }

    [HttpPost("soloRaid")]
    public IActionResult SaveSoloRaid([FromBody] SoloRaidSaveRequest req)
    {
        if (!AdminController.CheckAuth(HttpContext)) return Unauthorized();

        if (req.Mode is not ("Latest" or "Fixed" or "AutoCycle"))
            return BadRequest(new { error = "未知模式 / Unknown mode" });
        if (req.Mode == "Fixed")
        {
            if (!SoloRaidHelper.GetValidRaidIds().Contains(req.FixedId))
                return BadRequest(new { error = "请先选择一个 Boss / Pick a boss first" });
            GameConfig.Root.SoloRaidFixedId = req.FixedId;
        }
        GameConfig.Root.SoloRaidMode = req.Mode;
        GameConfig.Save();
        return Ok(new { ok = true, activeId = SoloRaidHelper.GetRaidId() });
    }

    private static string DisplayName(string? key)
    {
        if (string.IsNullOrEmpty(key)) return "";
        var localized = AdminItemNames.Resolve(key, RequestLanguage.Value);
        return localized == key ? RealNameOrCleaned(key) : localized;
    }

    // Aliases are the Chinese names, so Chinese works whatever language the panel is in
    private static void AddResult(int id, string? key, string name, IEnumerable<string> chinese, string query, List<object> results)
    {
        var aliases = chinese.Where(n => !string.IsNullOrWhiteSpace(n) && n != name).Distinct().ToArray();
        if (query.Length == 0 || id.ToString().Contains(query) ||
            (key ?? "").Contains(query, StringComparison.OrdinalIgnoreCase) ||
            name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            aliases.Any(n => n.Contains(query, StringComparison.OrdinalIgnoreCase)))
            results.Add(new { id, name, aliases });
    }

    private static void SearchCharacters(string query, List<object> results)
    {
        var records = GameData.Instance.CharacterTable;
        var predecessor = records.Values.Where(r => r.GrowGrade > 0)
            .ToDictionary(r => r.GrowGrade, r => r.Id);
        foreach (var kv in records)
        {
            var stage = 1;
            var current = kv.Key;
            var visited = new HashSet<int>();
            while (predecessor.TryGetValue(current, out var previous) && visited.Add(current))
            {
                stage++;
                current = previous;
            }
            var key = kv.Value.NameLocalkey ?? "";
            AddResult(kv.Key, key, $"{(key.Length == 0 ? kv.Key.ToString() : DisplayName(key))}（stage {stage}）", AdminItemNames.ChineseNames(key), query, results);
        }
    }

    private static string RealNameOrCleaned(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";

        // Handle "Locale_XXX:###_name" or "Locale XXX:###" formats
        if (raw.StartsWith("Locale_", StringComparison.OrdinalIgnoreCase) || raw.StartsWith("Locale ", StringComparison.OrdinalIgnoreCase))
        {
            var result = raw.StartsWith("Locale_") ? raw.Substring(7) : raw.Substring(7);
            foreach (var suf in new[] { "_Name", "_Desc", "_Locale", "_NameLocale", "_name", "_desc", "_locale" })
            {
                if (result.EndsWith(suf, StringComparison.OrdinalIgnoreCase))
                {
                    result = result.Substring(0, result.Length - suf.Length);
                    break;
                }
            }
            return result;
        }

        // Clean up raw localization key
        var s = raw;
        if (s.StartsWith("Local_", StringComparison.OrdinalIgnoreCase))
            s = s.Substring(6);
        var prefixes = new[] { "Character_", "Item_", "Equip_", "Costume_", "Material_",
            "Consume_", "Piece_", "HarmonyCube_", "Frame_", "Wallpaper_", "Title_",
            "FavoriteItem_", "ProfileCard_", "Album_", "Bgm_", "Jukebox_" };
        foreach (var prefix in prefixes)
        {
            if (s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring(prefix.Length);
                break;
            }
        }
        var suffixes = new[] { "_Name", "_Desc", "_Description", "_Locale", "_Localkey", "_Localekey", "_Text" };
        foreach (var suf in suffixes)
        {
            if (s.EndsWith(suf, StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring(0, s.Length - suf.Length);
                break;
            }
        }
        s = s.Replace("_", " ");
        return s.Trim();
    }

}
