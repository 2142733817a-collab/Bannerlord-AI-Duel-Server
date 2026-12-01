using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;

namespace AdimiDuel_Server.Duel;

internal sealed class AdimiToolsAiArenaHardProfile
{
    private const string GreatSwordId = "mp_vlandian_two_handed_sword";
    private static readonly string[] StandardCultures = { "vlandia", "empire", "khuzait", "aserai", "sturgia", "battania" };
    private static readonly IReadOnlyDictionary<string, (string sword, string hammer)> FactionWeapons =
        new Dictionary<string, (string, string)>
        {
            ["vlandia"] = ("mp_vlandian_long_sword", "mp_vlandian_hammer"),
            ["empire"] = ("mp_empire_spatha", "mp_empire_mace"),
            ["khuzait"] = ("mp_khuzait_sabre", "mp_khuzait_mace"),
            ["aserai"] = ("mp_aserai_sword", "mp_aserai_mace"),
            ["sturgia"] = ("mp_sturgia_sword", "mp_sturgia_mace"),
            ["battania"] = ("mp_battania_long_sword", "mp_battania_mace"),
        };
    private readonly EquipmentElement _greatSword;
    private readonly EquipmentElement _battanianHammer;
    private readonly EquipmentElement _sturgianHammer;
    private readonly EquipmentElement _sword;
    private readonly EquipmentElement _hammer;
    private readonly EquipmentElement _shield;

    private AdimiToolsAiArenaHardProfile(MultiplayerClassDivisions.MPHeroClass heroClass, IReadOnlyPerkObject selectedPerk,
        bool usesMoloch, ItemObject greatSword, ItemObject battanianHammer, ItemObject sturgianHammer,
        ItemObject sword, ItemObject hammer, EquipmentElement shield)
    {
        Culture = heroClass.Culture;
        Character = heroClass.HeroCharacter;
        _greatSword = new EquipmentElement(greatSword);
        _battanianHammer = new EquipmentElement(battanianHammer);
        _sturgianHammer = new EquipmentElement(sturgianHammer);
        _sword = new EquipmentElement(sword);
        _hammer = new EquipmentElement(hammer);
        _shield = shield;
        Equipment equipment = Character.Equipment.Clone();
        List<(EquipmentIndex, EquipmentElement)>? alternatives = selectedPerk.GetAlternativeEquipments(false, true, null!);
        if (alternatives != null)
        {
            foreach ((EquipmentIndex index, EquipmentElement item) in alternatives)
            {
                equipment[index] = item;
            }
        }

        Equipment = CreateSpawnEquipment(equipment, AdimiToolsAiHardWeapon.GreatSword);
        BaseHealthLimit = heroClass.Health * 2f;
        HealthLimit = (heroClass.Health + selectedPerk.GetHitpoints(false, true)) * 2f;
        ArmorHead = ArmorAfterBonus(heroClass, selectedPerk, DrivenProperty.ArmorHead);
        ArmorTorso = ArmorAfterBonus(heroClass, selectedPerk, DrivenProperty.ArmorTorso);
        ArmorArms = ArmorAfterBonus(heroClass, selectedPerk, DrivenProperty.ArmorArms);
        ArmorLegs = ArmorAfterBonus(heroClass, selectedPerk, DrivenProperty.ArmorLegs);
        var troopName = Character.Name;
        TroopName = AdimiToolsMessageLanguage.NativeName(troopName.Value, troopName.ToString());
        TroopCost = heroClass.TroopCost;
        UsesMoloch = usesMoloch;
    }

    public BasicCultureObject Culture { get; }

    public BasicCharacterObject Character { get; }

    public Equipment Equipment { get; }

    // Both values already include the difficulty's one-time health multiplier.
    public float HealthLimit { get; }

    public float BaseHealthLimit { get; }

    public float ArmorHead { get; }

    public float ArmorTorso { get; }

    public float ArmorArms { get; }

    public float ArmorLegs { get; }

    public string TroopName { get; }

    public int TroopCost { get; }

    public bool UsesMoloch { get; }

    public static bool TryCreate(MissionPeer owner, out AdimiToolsAiArenaHardProfile? profile, out string reason)
    {
        try
        {
            string selected = StandardCultures[MBRandom.RandomInt(StandardCultures.Length)];
            BasicCultureObject? culture = MultiplayerClassDivisions.GetMPHeroClasses()
                .Select(x => x.Culture).FirstOrDefault(x => x?.StringId == selected);
            if (culture == null)
            {
                profile = null;
                reason = AdimiToolsMessageLanguage.Select("随机选择的原版阵营数据不可用，无法生成困难 AI。",
                    "The randomly selected native faction is unavailable; hard AI cannot be spawned.");
                return false;
            }

            return TryCreateForCulture(culture, out profile, out reason);
        }
        catch (System.Exception exception)
        {
            Debug.Print($"[Adimi Tools]: Hard AI profile could not be created: {exception}");
            profile = null;
            reason = AdimiToolsMessageLanguage.Select("困难 AI 的原版兵种数据读取失败，本次挑战未开始。",
                "Could not read native troop data for hard AI. The challenge was not started.");
            return false;
        }
    }

    internal static bool TryCreateForCulture(BasicCultureObject culture, out AdimiToolsAiArenaHardProfile? profile, out string reason)
    {
        profile = null;
        bool aserai = culture.StringId == "aserai";
        // Native Aserai has no Infantry_Heavy entry; its explicit original Guard
        // override uses Moloch, while the other five use their armor perk.
        IEnumerable<MultiplayerClassDivisions.MPHeroClass> classes = MultiplayerClassDivisions.GetMPHeroClasses(culture)
            .Where(x => x.HeroCharacter != null && x.HeroCharacter.IsInfantry)
            .OrderByDescending(x => x.IconType == TargetIconType.Infantry_Heavy)
            .ThenByDescending(x => x.ArmorValue)
            .ThenBy(x => x.StringId, System.StringComparer.Ordinal);
        MultiplayerClassDivisions.MPHeroClass? heroClass = aserai
            ? classes.FirstOrDefault(x => x.HeroCharacter.StringId == "mp_shock_infantry_aserai_hero")
            : classes.FirstOrDefault();
        if (heroClass == null)
        {
            reason = AdimiToolsMessageLanguage.Select("所选阵营没有可用的原版近战步兵，无法生成困难 AI。",
                "The selected faction has no available native melee infantry; hard AI cannot be spawned.");
            return false;
        }

        IReadOnlyPerkObject? selectedPerk = aserai
            ? Enumerable.Range(0, 3).SelectMany(i => heroClass.GetAllAvailablePerksForListIndex(i, "Duel"))
                .FirstOrDefault(x => x.IconId == "PerkFightingMadness")
            : FindArmorPerk(heroClass);
        if (selectedPerk == null)
        {
            reason = aserai
                ? AdimiToolsMessageLanguage.Select("阿塞莱宫廷卫士的战场魔神技能不可用，无法生成困难 AI。",
                    "The Aserai Guard's Moloch perk is unavailable; hard AI cannot be spawned.")
                : AdimiToolsMessageLanguage.Select("所选阵营的原版步兵没有可用的加强护甲技能，无法生成困难 AI。",
                    "The selected faction's native infantry has no available armor perk; hard AI cannot be spawned.");
            return false;
        }

        ItemObject? greatSword = MBObjectManager.Instance.GetObject<ItemObject>(GreatSwordId);
        ItemObject? battanianHammer = MBObjectManager.Instance.GetObject<ItemObject>("mp_battania_twohanded_hammer");
        ItemObject? sturgianHammer = MBObjectManager.Instance.GetObject<ItemObject>("mp_sturgia_twohanded_hammer");
        if (!FactionWeapons.TryGetValue(culture.StringId, out var factionWeapons))
        {
            reason = AdimiToolsMessageLanguage.Select("所选阵营没有困难 AI 武器配置。", "The selected faction has no hard AI weapon configuration.");
            return false;
        }

        ItemObject? sword = MBObjectManager.Instance.GetObject<ItemObject>(factionWeapons.sword);
        ItemObject? hammer = MBObjectManager.Instance.GetObject<ItemObject>(factionWeapons.hammer);
        EquipmentElement shield = AdimiToolsAiArenaLoadoutEquipment.StrongestShield(EnumerateFactionShields(culture));
        if (greatSword?.PrimaryWeapon?.WeaponClass != WeaponClass.TwoHandedSword
            || battanianHammer?.PrimaryWeapon?.WeaponClass != WeaponClass.TwoHandedMace
            || sturgianHammer?.PrimaryWeapon?.WeaponClass != WeaponClass.TwoHandedMace
            || sword?.PrimaryWeapon?.WeaponClass != WeaponClass.OneHandedSword
            || hammer?.PrimaryWeapon?.WeaponClass != WeaponClass.Mace || shield.IsEmpty)
        {
            reason = AdimiToolsMessageLanguage.Select("所选阵营的原版困难 AI 武器或盾牌不可用，本次挑战未开始。",
                "A native hard AI weapon or faction shield is unavailable. The challenge was not started.");
            return false;
        }

        profile = new AdimiToolsAiArenaHardProfile(heroClass, selectedPerk, aserai,
            greatSword, battanianHammer, sturgianHammer, sword, hammer, shield);
        reason = string.Empty;
        return true;
    }

    internal Equipment CreateSpawnEquipment(Equipment source, AdimiToolsAiHardWeapon weapon)
    {
        // Called after the shared preset/perk/variant pipeline so none of its
        // weapon or mount overrides can replace the hard challenge's kit.
        return AdimiToolsAiArenaLoadoutEquipment.CreateHardEquipment(source, weapon, _battanianHammer,
            _sturgianHammer, _greatSword, _sword, _hammer, _shield);
    }

    private static IEnumerable<EquipmentElement> EnumerateFactionShields(BasicCultureObject culture)
    {
        // Multiplayer shield items often have no culture on the item itself.
        // Use this faction's own class and Duel perk equipment as the catalog.
        foreach (MultiplayerClassDivisions.MPHeroClass hero in MultiplayerClassDivisions.GetMPHeroClasses(culture))
        {
            foreach (BasicCharacterObject? character in new[] { hero.HeroCharacter, hero.TroopCharacter })
            {
                if (character?.Equipment == null)
                {
                    continue;
                }

                for (EquipmentIndex slot = EquipmentIndex.WeaponItemBeginSlot; slot < EquipmentIndex.NumAllWeaponSlots; slot++)
                {
                    yield return character.Equipment[slot];
                }
            }

            for (int list = 0; list < 3; list++)
            {
                foreach (IReadOnlyPerkObject perk in hero.GetAllAvailablePerksForListIndex(list, "Duel"))
                {
                    foreach (bool isPlayer in new[] { true, false })
                    {
                        List<(EquipmentIndex, EquipmentElement)>? alternatives = perk.GetAlternativeEquipments(false, isPlayer, null!, getAllEquipments: true);
                        if (alternatives != null)
                        {
                            foreach (var alternative in alternatives)
                            {
                                yield return alternative.Item2;
                            }
                        }
                    }
                }
            }
        }
    }

    private static IReadOnlyPerkObject? FindArmorPerk(MultiplayerClassDivisions.MPHeroClass heroClass)
    {
        IReadOnlyPerkObject? best = null;
        float bestBonus = 0f;
        for (int list = 0; list < 3; list++)
        {
            foreach (IReadOnlyPerkObject perk in heroClass.GetAllAvailablePerksForListIndex(list, "Duel"))
            {
                float bonus = perk.GetDrivenPropertyBonusOnSpawn(false, true, DrivenProperty.ArmorHead, 0f)
                    + perk.GetDrivenPropertyBonusOnSpawn(false, true, DrivenProperty.ArmorTorso, 0f)
                    + perk.GetDrivenPropertyBonusOnSpawn(false, true, DrivenProperty.ArmorArms, 0f)
                    + perk.GetDrivenPropertyBonusOnSpawn(false, true, DrivenProperty.ArmorLegs, 0f);
                if (bonus > bestBonus)
                {
                    best = perk;
                    bestBonus = bonus;
                }
            }
        }

        return best;
    }

    private static float ArmorAfterBonus(MultiplayerClassDivisions.MPHeroClass heroClass, IReadOnlyPerkObject armorPerk, DrivenProperty property)
    {
        // The native MP model starts these properties at zero, then adds class
        // armor and the selected spawn perk. Equipment armor is cosmetic in MP.
        float original = heroClass.ArmorValue + armorPerk.GetDrivenPropertyBonusOnSpawn(false, true, property, 0f);
        return original + (original > 50f ? 15f : 30f);
    }
}
