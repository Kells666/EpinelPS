using EpinelPS.Database;
using EpinelPS.Models.Admin;
using Microsoft.AspNetCore.Mvc;
using System.Security.Cryptography;
using System.Text;
using EpinelPS.Data;
using EpinelPS.Services;

namespace EpinelPS.Controllers.AdminPanel;

[Route("admin/Users")]
public class UsersController(ILogger<UsersController> logger, GameContext dbContext, MessengerAdminService messengerAdminService) : Controller
{
    private readonly ILogger<UsersController> _logger = logger;
    private readonly GameContext _db = dbContext;
    private readonly MessengerAdminService _messengerAdmin = messengerAdminService;
    private static readonly MD5 sha = MD5.Create();
    private readonly Dictionary<string, Dictionary<int, double>> _overloadOptions = new Dictionary<string, Dictionary<int, double>>
    {
        ["EleDmg"] = new Dictionary<int, double>
        {
            { 7000501, 9.54 }, { 7000502, 10.94 }, { 7000503, 12.34 },
            { 7000504, 13.75 }, { 7000505, 15.15 }, { 7000506, 16.55 },
            { 7000507, 17.95 }, { 7000508, 19.35 }, { 7000509, 20.75 },
            { 7000510, 22.15 }, { 7000511, 23.56 }, { 7000512, 24.96 },
            { 7000513, 26.36 }, { 7000514, 27.76 }, { 7000515, 29.16 }
        },
        ["Hit"] = new Dictionary<int, double>
        {
            { 7000601, 4.77 }, { 7000602, 5.47 }, { 7000603, 6.18 },
            { 7000604, 6.88 }, { 7000605, 7.59 }, { 7000606, 8.29 },
            { 7000607, 9.00 }, { 7000608, 9.70 }, { 7000609, 10.40 },
            { 7000610, 11.11 }, { 7000611, 11.81 }, { 7000612, 12.52 },
            { 7000613, 13.22 }, { 7000614, 13.93 }, { 7000615, 14.63 }
        },
        ["Ammo"] = new Dictionary<int, double>
        {
            { 7000701, 27.84 }, { 7000702, 31.95 }, { 7000703, 36.06 },
            { 7000704, 40.17 }, { 7000705, 44.28 }, { 7000706, 48.39 },
            { 7000707, 52.50 }, { 7000708, 56.60 }, { 7000709, 60.71 },
            { 7000710, 64.82 }, { 7000711, 68.93 }, { 7000712, 73.04 },
            { 7000713, 77.15 }, { 7000714, 81.26 }, { 7000715, 85.37 }
        },
        ["Atk"] = new Dictionary<int, double>
        {
            { 7000801, 4.77 }, { 7000802, 5.47 }, { 7000803, 6.18 },
            { 7000804, 6.88 }, { 7000805, 7.59 }, { 7000806, 8.29 },
            { 7000807, 9.00 }, { 7000808, 9.70 }, { 7000809, 10.40 },
            { 7000810, 11.11 }, { 7000811, 11.81 }, { 7000812, 12.52 },
            { 7000813, 13.22 }, { 7000814, 13.93 }, { 7000815, 14.63 }
        },
        ["ChgDmg"] = new Dictionary<int, double>
        {
            { 7000901, 4.77 }, { 7000902, 5.47 }, { 7000903, 6.18 },
            { 7000904, 6.88 }, { 7000905, 7.59 }, { 7000906, 8.29 },
            { 7000907, 9.00 }, { 7000908, 9.70 }, { 7000909, 10.40 },
            { 7000910, 11.11 }, { 7000911, 11.81 }, { 7000912, 12.52 },
            { 7000913, 13.22 }, { 7000914, 13.93 }, { 7000915, 14.63 }
        },
        ["ChgSpd"] = new Dictionary<int, double>
        {
            { 7001001, 1.98 }, { 7001002, 2.28 }, { 7001003, 2.57 },
            { 7001004, 2.86 }, { 7001005, 3.16 }, { 7001006, 3.45 },
            { 7001007, 3.75 }, { 7001008, 4.04 }, { 7001009, 4.33 },
            { 7001010, 4.63 }, { 7001011, 4.92 }, { 7001012, 5.21 },
            { 7001013, 5.51 }, { 7001014, 5.80 }, { 7001015, 6.09 }
        },
        ["CritDmg"] = new Dictionary<int, double>
        {
            { 7001201, 6.64 }, { 7001202, 7.62 }, { 7001203, 8.60 },
            { 7001204, 9.58 }, { 7001205, 10.56 }, { 7001206, 11.54 },
            { 7001207, 12.52 }, { 7001208, 13.50 }, { 7001209, 14.48 },
            { 7001210, 15.46 }, { 7001211, 16.44 }, { 7001212, 17.42 },
            { 7001213, 18.40 }, { 7001214, 19.38 }, { 7001215, 20.36 }
        },
        ["Crit"] = new Dictionary<int, double>
        {
            { 7001101, 2.30 }, { 7001102, 2.64 }, { 7001103, 2.98 },
            { 7001104, 3.32 }, { 7001105, 3.66 }, { 7001106, 4.00 },
            { 7001107, 4.35 }, { 7001108, 4.69 }, { 7001109, 5.03 },
            { 7001110, 5.37 }, { 7001111, 5.71 }, { 7001112, 6.05 },
            { 7001113, 6.39 }, { 7001114, 6.73 }, { 7001115, 7.07 }
        },
        ["Def"] = new Dictionary<int, double>
        {
            { 7001301, 4.77 }, { 7001302, 5.47 }, { 7001303, 6.18 },
            { 7001304, 6.88 }, { 7001305, 7.59 }, { 7001306, 8.29 },
            { 7001307, 9.00 }, { 7001308, 9.70 }, { 7001309, 10.40 },
            { 7001310, 11.11 }, { 7001311, 11.81 }, { 7001312, 12.52 },
            { 7001313, 13.22 }, { 7001314, 13.93 }, { 7001315, 14.63 }
        }
    };

    public IActionResult Index()
    {
        if (!AdminController.CheckAuth(HttpContext)) return Redirect("/admin/");

        return View(_db.SdkUsers);
    }

    [Route("Delete/{id}")]
    public IActionResult Delete(ulong id)
    {
        if (!AdminController.CheckAuth(HttpContext)) return Redirect("/admin/");

        SdkUser? sdkUser = _db.SdkUsers.Find(id);
        GameUser? gameUser = _db.Users.Find(id);
        User? user = JsonDb.Instance.Users.FirstOrDefault(x => x.ID == id);
        if (sdkUser == null || gameUser == null || user == null)
            return NotFound();

        return View(new DeleteUserModel
        {
            ID = id,
            Email = sdkUser.Email,
            Password = sdkUser.PasswordHash,
            IsAdmin = sdkUser.IsAdmin,
            PlayerName = sdkUser.PlayerName,
            Nickname = gameUser.Nickname,
            IsBanned = user.IsBanned
        });
    }

    [Route("Delete/{id}"), ActionName("Delete")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult DeleteConfirmed(ulong id)
    {
        if (!AdminController.CheckAuth(HttpContext)) return Redirect("/admin/");

        SdkUser? sdkUser = _db.SdkUsers.Find(id);
        GameUser? gameUser = _db.Users.Find(id);
        User? user = JsonDb.Instance.Users.FirstOrDefault(x => x.ID == id);
        if (sdkUser == null || gameUser == null || user == null)
            return NotFound();

        // Remove the trigger rows explicitly before deleting the GameUser row.
        // This works regardless of the database provider's cascade configuration.
        List<TriggerModelNew> triggerRows = _db.Triggers.Where(trigger => trigger.UserId == id).ToList();
        _db.Triggers.RemoveRange(triggerRows);
        _db.Users.Remove(gameUser);
        _db.SdkUsers.Remove(sdkUser);
        _db.SaveChanges();

        JsonDb.Instance.Users.Remove(user);
        JsonDb.Save();

        return RedirectToAction(nameof(Index));
    }

    [Route("Modify/{id}")]
    public IActionResult Modify(ulong id)
    {
        if (!AdminController.CheckAuth(HttpContext)) return Redirect("/admin/");

        var user = JsonDb.Instance.Users.FirstOrDefault(x => x.ID == id);
        if (user == null)
        {
            return NotFound();
        }
        var sdkUser = _db.SdkUsers.Find(id);
        if (sdkUser == null) return NotFound();

        var gameUser = _db.Users.Find(id);
        if (gameUser == null) return NotFound();

        return View(
            new ModUserModel()
            {
                IsAdmin = sdkUser.IsAdmin,
                IsBanned = user.IsBanned,
                Nickname = gameUser.Nickname ?? "Unknown nickname",
                sickpulls = user.sickpulls,
                Username = sdkUser.Email ?? "Unknown username",
                ID = user.ID,
                Characters = [.. user.Characters.Select(c => BuildCharacterRow(user, c)).OrderBy(c => c.Manufacturer).ThenBy(c => c.Name)]
            }
        );
    }

    // The unreleased Dorothy only has data for five skill levels, a higher one points at nothing
    private static int MaxSkillLevel(int tid) => tid == 2500601 ? 5 : 10;

    internal static ModUserCharacterModel BuildCharacterRow(User user, CharacterModel character)
    {
        GameData.Instance.CharacterTable.TryGetValue(character.Tid, out var record);
        var (name, nameEn) = AdminApiController.AdminNames(record?.NameLocalkey);
        string element = "";
        if (record?.ElementId is { Length: > 0 } elements && GameData.Instance.ElementTable.TryGetValue(elements[0], out var elementRecord))
            element = AdminApiController.AdminNames(elementRecord.ElementNameLocalekey).Zh;
        string weapon = record != null && GameData.Instance.CharacterShotTable.TryGetValue(record.ShotId, out var shot) && shot.WeaponType != WeaponType.None
            ? shot.WeaponType.ToString() : "";
        // GradeCoreId: SSR 1-4 are limit breaks 0-3 and 5-11 are cores 1-7, SR 101-103 are limit breaks 0-2
        int grade = character.Grade;
        var overloaded = user.EquipmentAwakenings.Where(a => !a.IsNewData).Select(a => a.Isn).ToHashSet();

        return new ModUserCharacterModel
        {
            Csn = character.Csn,
            Tid = character.Tid,
            Name = name.Length == 0 ? character.Tid.ToString() : name,
            NameEn = nameEn,
            Manufacturer = record == null ? "" : AdminApiController.AdminNames("Locale_System:COMPANY_" + record.Corporation).Zh,
            Element = element,
            ElementId = record?.ElementId is { Length: > 0 } ids ? ids[0] : 0,
            Weapon = weapon,
            Rarity = record?.OriginalRare.ToString() ?? "",
            Level = user.GetCharacterLevel(character.Csn, character.Level),
            IsSynchro = user.GetSynchro(character.Csn),
            Skill1 = character.Skill1Lvl,
            Skill2 = character.Skill2Lvl,
            BurstSkill = character.UltimateLevel,
            MaxSkill = MaxSkillLevel(character.Tid),
            LimitBreak = grade > 100 ? Math.Clamp(grade - 101, 0, 2) : Math.Clamp(grade - 1, 0, 3),
            Core = grade is > 4 and < 100 ? grade - 4 : 0,
            GearCount = user.Items.Count(i => i.Csn == character.Csn && overloaded.Contains(i.Isn))
        };
    }

    private static readonly Dictionary<string, string> _overloadNames = new()
    {
        ["EleDmg"] = "优越代码伤害", ["Hit"] = "命中率", ["Ammo"] = "最大装弹数", ["Atk"] = "攻击力", ["ChgDmg"] = "蓄力伤害",
        ["ChgSpd"] = "蓄力速度", ["Crit"] = "暴击率", ["CritDmg"] = "暴击伤害", ["Def"] = "防御力"
    };

    private IEnumerable<OverloadOptionModel> OverloadChoices => _overloadOptions.SelectMany(g => g.Value.OrderBy(v => v.Key)
        .Select(v => new OverloadOptionModel(v.Key, g.Key, $"{_overloadNames[g.Key]} {v.Value:0.##}%")));

    [Route("CharacterDetail/{id}")]
    public IActionResult CharacterDetail(ulong id, int csn)
    {
        if (!AdminController.CheckAuth(HttpContext)) return Redirect("/admin/");
        var user = JsonDb.Instance.Users.FirstOrDefault(x => x.ID == id);
        var character = user?.Characters.FirstOrDefault(c => c.Csn == csn);
        if (user == null || character == null) return NotFound();

        List<GearModel> gears = [];
        foreach (var item in user.Items.Where(i => i.Csn == csn))
        {
            // A reroll that has not been accepted yet is a second row with IsNewData, leave that one alone
            var awakening = user.EquipmentAwakenings.FirstOrDefault(a => a.Isn == item.Isn && !a.IsNewData);
            if (awakening == null || !GameData.Instance.ItemEquipTable.TryGetValue(item.ItemType, out var equip)) continue;
            gears.Add(new GearModel
            {
                GearIsn = item.Isn,
                GearType = AdminApiController.AdminNames(equip.NameLocalkey).Zh,
                GearLevel = item.Level,
                Option1Id = awakening.Option.Option1Id,
                Option2Id = awakening.Option.Option2Id,
                Option3Id = awakening.Option.Option3Id
            });
        }
        return PartialView("_CharacterDetail", new ModUserCharacterDetailModel
        {
            UserId = id,
            Character = BuildCharacterRow(user, character),
            Gears = gears,
            Options = [.. OverloadChoices]
        });
    }

    [Route("CharacterDetail/{id}")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult SaveCharacter(ulong id, [FromForm] int csn, [FromForm] int skill1, [FromForm] int skill2,
        [FromForm] int burstSkill, [FromForm] List<GearUpdateModel>? gears)
    {
        if (!AdminController.CheckAuth(HttpContext)) return Unauthorized();
        var user = JsonDb.Instance.Users.FirstOrDefault(x => x.ID == id);
        var character = user?.Characters.FirstOrDefault(c => c.Csn == csn);
        if (user == null || character == null) return NotFound();

        int maxSkill = MaxSkillLevel(character.Tid);
        if (new[] { skill1, skill2, burstSkill }.Any(l => l < 1 || l > maxSkill))
            return Json(new { ok = false, error = $"技能等级必须是 1 到 {maxSkill} / Skill levels go from 1 to {maxSkill}" });

        var category = OverloadChoices.ToDictionary(o => o.Id, o => o.Category);
        List<(DbItemData Item, NetEquipmentAwakeningOption Option, GearUpdateModel Update)> changes = [];
        foreach (var gear in gears ?? [])
        {
            var item = user.Items.FirstOrDefault(i => i.Isn == gear.GearId && i.Csn == csn);
            var option = user.EquipmentAwakenings.FirstOrDefault(a => a.Isn == gear.GearId && !a.IsNewData)?.Option;
            if (item == null || option == null)
                return Json(new { ok = false, error = "装备已变动，请刷新页面 / The gear changed, reload the page" });
            if (gear.Level is < 0 or > 5)
                return Json(new { ok = false, error = "装备等级必须是 0 到 5 / Gear levels go from 0 to 5" });

            int[] now = [option.Option1Id, option.Option2Id, option.Option3Id];
            int[] ids = [gear.Option1, gear.Option2, gear.Option3];
            if (ids.Where((o, i) => o != 0 && o != now[i] && !category.ContainsKey(o)).Any())
                return Json(new { ok = false, error = "未知词条 / Unknown option" });
            var kinds = ids.Where(category.ContainsKey).Select(o => category[o]).ToList();
            if (kinds.Distinct().Count() != kinds.Count)
                return Json(new { ok = false, error = "同一件装备不能有两条相同词条 / One gear cannot have the same option twice" });
            changes.Add((item, option, gear));
        }

        character.Skill1Lvl = skill1;
        character.Skill2Lvl = skill2;
        character.UltimateLevel = burstSkill;
        foreach (var (item, option, update) in changes)
        {
            item.Level = update.Level;
            option.Option1Id = update.Option1;
            option.Option2Id = update.Option2;
            option.Option3Id = update.Option3;
            if (update.Option1 == 0) option.Option1Lock = false;
            if (update.Option2 == 0) option.Option2Lock = false;
            if (update.Option3 == 0) option.Option3Lock = false;
        }
        JsonDb.Save();
        return Json(new { ok = true });
    }

    [Route("Modify/{id}"), ActionName("Modify")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult DoModifyUser(ulong id, [FromForm] ModUserModel toSet)
    {
        if (!AdminController.CheckAuth(HttpContext)) return Redirect("/admin/");

        if (!ModelState.IsValid) throw new Exception("model state invalid");

        User? user = JsonDb.Instance.Users.Where(x => x.ID == id).FirstOrDefault();
        if (user == null)
        {
            return NotFound();
        }

        if (string.IsNullOrEmpty(toSet.Username))
            throw new Exception("username cannot be empty");

        var sdkUser = _db.SdkUsers.Find(id);
        if (sdkUser == null) return NotFound();
        var gameUser = _db.Users.Find(id);
        if (gameUser == null) return NotFound();
        sdkUser.Email = toSet.Username;
        sdkUser.IsAdmin = toSet.IsAdmin;
        gameUser.Nickname = toSet.Nickname;
        gameUser.Description = toSet.Description;
        _db.SaveChanges();

        user.sickpulls = toSet.sickpulls;
        user.IsBanned = toSet.IsBanned;
        JsonDb.Save();

        return RedirectToAction(nameof(Modify), new { id });
    }

    [HttpGet("Items/{id}")]
    public IActionResult Items(ulong id)
    {
        if (!AdminController.CheckAuth(HttpContext)) return Redirect("/admin/");

        User? user = JsonDb.Instance.Users.FirstOrDefault(x => x.ID == id);
        return user == null ? NotFound() : View(InventoryEditor.Describe(user));
    }

    [Route("Currency/{id}")]
    public IActionResult Currency(ulong id)
    {
        if (!AdminController.CheckAuth(HttpContext)) return Redirect("/admin/");

        User? user = JsonDb.Instance.Users.Where(x => x.ID == id).FirstOrDefault();
        if (user == null)
        {
            return NotFound();
        }

        return View(
            new ModUserCurrencyModel()
            {
                ID = user.ID,
                Current = user.Currency
            }
        );
    }

    [Route("Currency/{id}"), ActionName("Currency")]
    [HttpPost]
    public IActionResult CurrencyModify(ulong id, [FromForm] ModUserCurrencyModel model)
    {
        if (!AdminController.CheckAuth(HttpContext)) return Redirect("/admin/");

        User? user = JsonDb.Instance.Users.Where(x => x.ID == id).FirstOrDefault();
        if (user == null)
        {
            return NotFound();
        }

        user.AddCurrency(model.ToModify, model.Amount);
        JsonDb.Save();

        return View(
            new ModUserCurrencyModel()
            {
                ID = user.ID,
                Current = user.Currency
            }
        );
    }

    [Route("Messenger/{id}")]
    public IActionResult Messenger(ulong id)
    {
        if (!AdminController.CheckAuth(HttpContext)) return Redirect("/admin/");

        User? user = JsonDb.Instance.Users.FirstOrDefault(user => user.ID == id);
        if (user == null) return NotFound();

        return View(_messengerAdmin.BuildModel(user));
    }

    [Route("Messenger/{id}/Create")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult CreateMessengerMessage(ulong id, [FromForm] CreateMessengerMessageModel model)
    {
        if (!AdminController.CheckAuth(HttpContext)) return Redirect("/admin/");
        User? user = JsonDb.Instance.Users.FirstOrDefault(user => user.ID == id);
        if (user == null) return NotFound();

        if (_messengerAdmin.TryCreate(user, model, out string error))
        {
            JsonDb.Save();
            TempData["MessengerSuccess"] = "Message created. No trigger was added.";
        }
        else
        {
            TempData["MessengerError"] = error;
        }

        return RedirectToAction(nameof(Messenger), new { id });
    }

    [Route("Messenger/{id}/Update")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult UpdateMessengerMessage(ulong id, [FromForm] UpdateMessengerMessageModel model)
    {
        if (!AdminController.CheckAuth(HttpContext)) return Redirect("/admin/");
        User? user = JsonDb.Instance.Users.FirstOrDefault(user => user.ID == id);
        if (user == null) return NotFound();

        if (_messengerAdmin.TryUpdateState(user, model, out string error))
        {
            JsonDb.Save();
            TempData["MessengerSuccess"] = "Message state updated. No trigger was changed.";
        }
        else
        {
            TempData["MessengerError"] = error;
        }

        return RedirectToAction(nameof(Messenger), new { id });
    }

    [Route("Messenger/{id}/Delete")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult DeleteMessengerMessage(ulong id, [FromForm] long seq)
    {
        if (!AdminController.CheckAuth(HttpContext)) return Redirect("/admin/");
        User? user = JsonDb.Instance.Users.FirstOrDefault(user => user.ID == id);
        if (user == null) return NotFound();

        if (_messengerAdmin.TryDelete(user, seq, out string error))
        {
            JsonDb.Save();
            TempData["MessengerSuccess"] = "Erroneous opener removed. A restore snapshot was saved.";
        }
        else
        {
            TempData["MessengerError"] = error;
        }

        return RedirectToAction(nameof(Messenger), new { id });
    }

    [Route("Messenger/{id}/Restore")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult RestoreMessengerMessage(ulong id, [FromForm] string auditId)
    {
        if (!AdminController.CheckAuth(HttpContext)) return Redirect("/admin/");
        User? user = JsonDb.Instance.Users.FirstOrDefault(user => user.ID == id);
        if (user == null) return NotFound();

        if (_messengerAdmin.TryRestore(user, auditId, out string error))
        {
            JsonDb.Save();
            TempData["MessengerSuccess"] = "Deleted message restored.";
        }
        else
        {
            TempData["MessengerError"] = error;
        }

        return RedirectToAction(nameof(Messenger), new { id });
    }

    [Route("SetPassword/{id}")]
    [HttpGet]
    public IActionResult SetPassword(ulong id)
    {
        if (!AdminController.CheckAuth(HttpContext)) return Redirect("/admin/");

        SdkUser? user = _db.SdkUsers.Find(id);
        if (user == null) return NotFound();

        return View(new ChangeUserPasswordModel()
        {
            Email = user.Email,
            ID = user.ID
        });
    }


    // To protect from overposting attacks, please enable the specific properties you want to bind to, for 
    // more details see http://go.microsoft.com/fwlink/?LinkId=317598.
    [Route("SetPassword/{id?}")]
    [HttpPost, ActionName("SetPassword")]
    [ValidateAntiForgeryToken]
    public IActionResult SetPasswordConfirm(ulong? id)
    {
        if (!AdminController.CheckAuth(HttpContext)) return Redirect("/admin/");

        if (id == null)
        {
            return NotFound();
        }

        string? newPw = Request.Form["Password"];
        if (string.IsNullOrEmpty(newPw))
        {
            return BadRequest();
        }

        // TODO: use bcrypt
        SdkUser? user = _db.SdkUsers.Find(id);
        if (user == null) return NotFound();
        bool ownAccount = AdminController.CurrentUserId(HttpContext) == user.ID;
        user.PasswordHash = Convert.ToHexString(sha.ComputeHash(Encoding.ASCII.GetBytes(newPw))).ToLower();
        _db.SaveChanges();
        // Other browsers are signed out by the change; keep this one signed in when it is the user's own password
        if (ownAccount) AdminController.SignIn(HttpContext, user);

        return View(new ChangeUserPasswordModel()
        {
            Email = user.Email,
            ID = user.ID
        });
    }
    [Route("GetUsersList")]
    public IActionResult GetUsersList()
    {
        if (!AdminController.CheckAuth(HttpContext)) return Unauthorized();
        var users = _db.Users
            .Select(u => new { u.ID, u.Nickname })
            .ToList();
        return Ok(users);
    }
}
