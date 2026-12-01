using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Core;

namespace AdimiDuel_Server.Duel;

internal enum AdimiToolsAiHardWeapon
{
    BattanianHammer,
    SturgianHammer,
    GreatSword,
    SwordAndShield,
    HammerAndShield,
}

internal static class AdimiToolsAiArenaLoadoutEquipment
{
    public static bool KeepSpearFromRoll(int roll) => roll switch
    {
        0 => true,
        1 => false,
        _ => throw new ArgumentOutOfRangeException(nameof(roll)),
    };

    // Eight equally likely rolls give each kit 25%; the two mauls share one kit.
    public static AdimiToolsAiHardWeapon HardWeaponFromRoll(int roll) => roll switch
    {
        0 => AdimiToolsAiHardWeapon.BattanianHammer,
        1 => AdimiToolsAiHardWeapon.SturgianHammer,
        2 or 3 => AdimiToolsAiHardWeapon.GreatSword,
        4 or 5 => AdimiToolsAiHardWeapon.SwordAndShield,
        6 or 7 => AdimiToolsAiHardWeapon.HammerAndShield,
        _ => throw new ArgumentOutOfRangeException(nameof(roll)),
    };

    public static EquipmentElement StrongestShield(IEnumerable<EquipmentElement> candidates)
    {
        // Hit points are the primary strength measure; armor and size break ties.
        return candidates.Where(element => element.Item?.ItemType == ItemObject.ItemTypeEnum.Shield
                && element.Item.PrimaryWeapon != null && element.Item.PrimaryWeapon.MaxDataValue > 0)
            .OrderByDescending(element => element.Item!.PrimaryWeapon!.MaxDataValue)
            .ThenByDescending(element => element.Item!.PrimaryWeapon!.BodyArmor)
            .ThenByDescending(element => element.Item!.PrimaryWeapon!.WeaponLength)
            .ThenBy(element => element.Item!.StringId, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    public static Equipment CreateHardEquipment(Equipment source, AdimiToolsAiHardWeapon weapon,
        EquipmentElement battanianHammer, EquipmentElement sturgianHammer, EquipmentElement greatSword,
        EquipmentElement sword, EquipmentElement hammer, EquipmentElement shield)
    {
        Equipment equipment = source.Clone();
        for (EquipmentIndex slot = EquipmentIndex.WeaponItemBeginSlot; slot < EquipmentIndex.NumAllWeaponSlots; slot++)
        {
            equipment[slot] = EquipmentElement.Invalid;
        }

        equipment[EquipmentIndex.Weapon0] = weapon switch
        {
            AdimiToolsAiHardWeapon.BattanianHammer => battanianHammer,
            AdimiToolsAiHardWeapon.SturgianHammer => sturgianHammer,
            AdimiToolsAiHardWeapon.GreatSword => greatSword,
            AdimiToolsAiHardWeapon.SwordAndShield => sword,
            AdimiToolsAiHardWeapon.HammerAndShield => hammer,
            _ => throw new ArgumentOutOfRangeException(nameof(weapon)),
        };
        if (weapon is AdimiToolsAiHardWeapon.SwordAndShield or AdimiToolsAiHardWeapon.HammerAndShield)
        {
            equipment[EquipmentIndex.Weapon1] = shield;
        }

        equipment[EquipmentIndex.Horse] = EquipmentElement.Invalid;
        equipment[EquipmentIndex.HorseHarness] = EquipmentElement.Invalid;
        return equipment;
    }

    public static Equipment CreateSpearEquipment(Equipment source, Equipment fallback, bool keepSpear)
    {
        Equipment equipment = source.Clone();
        EquipmentElement fallbackShield = default;
        bool hasShield = false;
        EquipmentIndex freeSlot = EquipmentIndex.NumAllWeaponSlots;
        for (EquipmentIndex slot = EquipmentIndex.WeaponItemBeginSlot; slot < EquipmentIndex.NumAllWeaponSlots; slot++)
        {
            bool primarySlot = slot < EquipmentIndex.NumPrimaryWeaponSlots;
            if (primarySlot && fallback[slot].Item?.ItemType == ItemObject.ItemTypeEnum.Shield)
            {
                fallbackShield = fallback[slot];
            }

            ItemObject? item = equipment[slot].Item;
            if (!keepSpear && item?.Weapons.Any(usage => usage.WeaponClass is WeaponClass.OneHandedPolearm
                or WeaponClass.TwoHandedPolearm or WeaponClass.LowGripPolearm or WeaponClass.Javelin) == true)
            {
                equipment[slot] = EquipmentElement.Invalid;
                item = null;
            }

            hasShield |= primarySlot && item?.ItemType == ItemObject.ItemTypeEnum.Shield;
            if (primarySlot && item == null && freeSlot == EquipmentIndex.NumAllWeaponSlots)
            {
                freeSlot = slot;
            }
        }

        if (!hasShield)
        {
            if (fallbackShield.IsEmpty)
            {
                throw new InvalidOperationException("The native spear infantry has no shield.");
            }

            // Native spear kits have a free slot when they need this fallback.
            // Never silently remove a spear or sidearm to make room.
            if (freeSlot == EquipmentIndex.NumAllWeaponSlots)
            {
                throw new InvalidOperationException("The spear infantry has no free slot for its shield.");
            }

            equipment[freeSlot] = fallbackShield;
        }

        return equipment;
    }
}
