using EpinelPS.Data;

namespace EpinelPS.Models.Admin;

public class ModUserModel
{
    public string Username { get; set; } = "";
    public string Nickname { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsAdmin { get; set; }
    public bool sickpulls { get; set; }
    public bool IsBanned { get; set; }
    public ulong ID { get; set; }
    public List<ModUserCharacterModel> Characters { get; set; } = [];
}

public class ModUserCurrencyModel
{
    public ulong ID { get; set; }
    public CurrencyType ToModify { get; set; }
    public long Amount { get; set; }
    public Dictionary<CurrencyType, long> Current { get; set; }
}

public class ModUserCharacterModel
{
    public int Csn { get; set; }
    public int Tid { get; set; }
    public string Name { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string Manufacturer { get; set; } = "";
    public string Element { get; set; } = "";
    public int ElementId { get; set; }
    public string Weapon { get; set; } = "";
    public string Rarity { get; set; } = "";
    public int Level { get; set; }
    public bool IsSynchro { get; set; }
    public int Skill1 { get; set; }
    public int Skill2 { get; set; }
    public int BurstSkill { get; set; }
    public int MaxSkill { get; set; }
    public int LimitBreak { get; set; }
    public int Core { get; set; }
    public int GearCount { get; set; }
}

public class ModUserCharacterDetailModel
{
    public ulong UserId { get; set; }
    public ModUserCharacterModel Character { get; set; } = new();
    public List<GearModel> Gears { get; set; } = [];
    public List<OverloadOptionModel> Options { get; set; } = [];
}

public record OverloadOptionModel(int Id, string Category, string Text);

public class GearModel
{
    public long GearIsn { get; set; }
    public string GearType { get; set; } = "";
    public int GearLevel { get; set; }
    public int Option1Id { get; set; }
    public int Option2Id { get; set; }
    public int Option3Id { get; set; }
}

public class GearUpdateModel
{
    public long GearId { get; set; }
    public int Level { get; set; }
    public int Option1 { get; set; }
    public int Option2 { get; set; }
    public int Option3 { get; set; }
}
