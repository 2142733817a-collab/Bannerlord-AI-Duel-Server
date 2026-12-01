namespace TaleWorlds.Core;

internal enum EquipmentIndex
{
    WeaponItemBeginSlot = 0,
    Weapon0 = 0,
    Weapon1 = 1,
    Weapon2 = 2,
    Weapon3 = 3,
    ExtraWeaponSlot = 4,
    NumPrimaryWeaponSlots = 4,
    NumAllWeaponSlots = 5,
    Body = 6,
    Horse = 10,
    HorseHarness = 11,
}

internal enum WeaponClass
{
    OneHandedPolearm, TwoHandedPolearm, LowGripPolearm, Javelin, OneHandedSword, TwoHandedSword, Mace, TwoHandedMace,
}

internal sealed class WeaponComponentData
{
    public WeaponClass WeaponClass { get; init; }
    public short MaxDataValue { get; init; }
    public int BodyArmor { get; init; }
    public int WeaponLength { get; init; }
}

internal sealed class ItemObject
{
    public enum ItemTypeEnum { Other, Shield }
    public string StringId { get; init; } = string.Empty;
    public ItemTypeEnum ItemType { get; init; }
    public WeaponComponentData? PrimaryWeapon { get; init; }
    public WeaponComponentData[] Weapons { get; init; } = Array.Empty<WeaponComponentData>();
}

internal readonly struct EquipmentElement
{
    public static EquipmentElement Invalid => default;
    public EquipmentElement(ItemObject? item) => Item = item;
    public ItemObject? Item { get; }
    public bool IsEmpty => Item == null;
}

internal sealed class Equipment
{
    private readonly EquipmentElement[] _items = new EquipmentElement[12];
    public EquipmentElement this[EquipmentIndex slot]
    {
        get => _items[(int)slot];
        set => _items[(int)slot] = value;
    }

    public Equipment Clone()
    {
        var copy = new Equipment();
        Array.Copy(_items, copy._items, _items.Length);
        return copy;
    }
}
