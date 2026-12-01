using AdimiDuel_Server.Duel;
using TaleWorlds.Core;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static EquipmentElement Weapon(string id, WeaponClass weaponClass) => new(new ItemObject
{
    StringId = id,
    Weapons = new[] { new WeaponComponentData { WeaponClass = weaponClass } },
});

static EquipmentElement Shield(string id, short hp, int armor, int length) => new(new ItemObject
{
    StringId = id,
    ItemType = ItemObject.ItemTypeEnum.Shield,
    PrimaryWeapon = new WeaponComponentData { MaxDataValue = hp, BodyArmor = armor, WeaponLength = length },
});

var spearRolls = Enumerable.Range(0, 2).Select(AdimiToolsAiArenaLoadoutEquipment.KeepSpearFromRoll).ToArray();
Assert(spearRolls.Count(x => x) == 1 && spearRolls.Count(x => !x) == 1, "50% spear probability");
var rolls = Enumerable.Range(0, 8).Select(AdimiToolsAiArenaLoadoutEquipment.HardWeaponFromRoll).ToArray();
Assert(rolls.Count(x => x == AdimiToolsAiHardWeapon.BattanianHammer) == 1, "Battanian hammer probability");
Assert(rolls.Count(x => x == AdimiToolsAiHardWeapon.SturgianHammer) == 1, "Sturgian hammer probability");
Assert(rolls.Count(x => x == AdimiToolsAiHardWeapon.GreatSword) == 2, "greatsword probability");
Assert(rolls.Count(x => x == AdimiToolsAiHardWeapon.SwordAndShield) == 2, "sword and shield probability");
Assert(rolls.Count(x => x == AdimiToolsAiHardWeapon.HammerAndShield) == 2, "hammer and shield probability");

var battanian = Weapon("battanian", WeaponClass.TwoHandedMace);
var sturgian = Weapon("sturgian", WeaponClass.TwoHandedMace);
var greatSword = Weapon("greatsword", WeaponClass.TwoHandedSword);
var sword = Weapon("sword", WeaponClass.OneHandedSword);
var hammer = Weapon("hammer", WeaponClass.Mace);
var shield = Shield("best", 240, 20, 90);
var sidearm = Weapon("sidearm", WeaponClass.OneHandedSword);
var spear = Weapon("spear", WeaponClass.OneHandedPolearm);
var javelin = Weapon("javelin", WeaponClass.Javelin);
var horse = Weapon("horse", WeaponClass.Mace);
var armor = Weapon("body armor", WeaponClass.Mace);
var source = new Equipment
{
    [EquipmentIndex.Weapon0] = spear,
    [EquipmentIndex.Weapon1] = shield,
    [EquipmentIndex.Weapon2] = sidearm,
    [EquipmentIndex.Weapon3] = javelin,
    [EquipmentIndex.Horse] = horse,
    [EquipmentIndex.HorseHarness] = horse,
    [EquipmentIndex.Body] = armor,
};

foreach (var (kind, expected, withShield) in new[]
{
    (AdimiToolsAiHardWeapon.BattanianHammer, "battanian", false),
    (AdimiToolsAiHardWeapon.SturgianHammer, "sturgian", false),
    (AdimiToolsAiHardWeapon.GreatSword, "greatsword", false),
    (AdimiToolsAiHardWeapon.SwordAndShield, "sword", true),
    (AdimiToolsAiHardWeapon.HammerAndShield, "hammer", true),
})
{
    var result = AdimiToolsAiArenaLoadoutEquipment.CreateHardEquipment(source, kind, battanian, sturgian, greatSword, sword, hammer, shield);
    Assert(result[EquipmentIndex.Weapon0].Item?.StringId == expected, $"{kind}: correct weapon");
    Assert((result[EquipmentIndex.Weapon1].Item?.StringId == "best") == withShield, $"{kind}: shield");
    Assert(result[EquipmentIndex.Weapon2].IsEmpty && result[EquipmentIndex.Weapon3].IsEmpty, $"{kind}: no extra weapons");
    Assert(result[EquipmentIndex.ExtraWeaponSlot].IsEmpty, $"{kind}: no extra slot weapon");
    Assert(result[EquipmentIndex.Horse].IsEmpty && result[EquipmentIndex.HorseHarness].IsEmpty, $"{kind}: no mount");
    Assert(result[EquipmentIndex.Body].Item?.StringId == "body armor", $"{kind}: preserved armor");
}
Assert(source[EquipmentIndex.Weapon0].Item?.StringId == "spear", "original kit is unchanged");

var withSpear = AdimiToolsAiArenaLoadoutEquipment.CreateSpearEquipment(source, source, true);
Assert(withSpear[EquipmentIndex.Weapon0].Item?.StringId == "spear", "spear retained");
Assert(withSpear[EquipmentIndex.Weapon3].Item?.StringId == "javelin", "javelin retained");
var withoutSpear = AdimiToolsAiArenaLoadoutEquipment.CreateSpearEquipment(source, source, false);
Assert(withoutSpear[EquipmentIndex.Weapon0].IsEmpty && withoutSpear[EquipmentIndex.Weapon3].IsEmpty, "all spears removed");
Assert(withoutSpear[EquipmentIndex.Weapon1].Item?.StringId == "best", "shield retained without spear");
Assert(withoutSpear[EquipmentIndex.Weapon2].Item?.StringId == "sidearm", "sidearm retained without spear");

var missingShield = source.Clone();
missingShield[EquipmentIndex.Weapon1] = EquipmentElement.Invalid;
var restored = AdimiToolsAiArenaLoadoutEquipment.CreateSpearEquipment(missingShield, source, true);
Assert(restored[EquipmentIndex.Weapon1].Item?.StringId == "best", "shield restored from native profile");

var fullPrimarySlots = missingShield.Clone();
fullPrimarySlots[EquipmentIndex.Weapon1] = sidearm;
bool rejectedExtraSlot = false;
try
{
    AdimiToolsAiArenaLoadoutEquipment.CreateSpearEquipment(fullPrimarySlots, source, true);
}
catch (InvalidOperationException)
{
    rejectedExtraSlot = true;
}
Assert(rejectedExtraSlot, "shield is never placed in the unusable extra weapon slot");

var selected = AdimiToolsAiArenaLoadoutEquipment.StrongestShield(new[]
{
    Shield("less durability", 239, 99, 200),
    Shield("less armor", 240, 19, 200),
    Shield("smaller", 240, 20, 89),
    shield,
    Weapon("not a shield", WeaponClass.Mace),
});
Assert(selected.Item?.StringId == "best", "strongest faction shield ordered by hp, armor, size");
Console.WriteLine("AI equipment tests passed.");

