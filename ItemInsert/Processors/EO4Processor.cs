using System.Collections;
using System.Data;
using System.Text;
using LibEtrian;
using LibEtrian.Item;
using LibEtrian.Item.Equip;
using LibEtrian.Text.Types;
using Shared;

namespace ItemInsert.Processors;

public class EO4Processor(string dbPath, Config gameConfig) : Processor(dbPath, gameConfig)
{
  private string DbPath = dbPath;
  private List<UseItem> UseItems = TableBuilder.BuildTable<UseItem>(
    Path.Combine(gameConfig.GameDataRoot, "Item", "useitemtable.tbl"));
  private List<EquipItemV2> EquipItems = TableBuilder.BuildTable<EquipItemV2>(
    Path.Combine(gameConfig.GameDataRoot, "Item", "equipitemtable.tbl"));

  private Table PlayerSkillNameTable = new(
    Path.Combine(gameConfig.GameDataRoot, "Skill", "playerskillnametable.tbl"));
  private Table UseItemNames = new(
    Path.Combine(gameConfig.GameDataRoot, "Item", "useitemnametable.tbl"));
  private Table EquipItemNames = new(
    Path.Combine(gameConfig.GameDataRoot, "Item", "equipitemnametable.tbl"));
  private readonly List<string> UseItemExplain = File.ReadAllLines(
    Path.Combine(gameConfig.SslptDataRoot, "UseItemExplain.txt")).ToList();

  private const S32 ExpectedBaseAccuracy = 98;

  private static readonly Dictionary<S32, string> StatNames = new()
  {
    { 0, "HP" },
    { 1, "TP" },
    { 2, "STR" },
    { 3, "VIT" },
    { 4, "AGI" },
    { 5, "LUC" },
    { 6, "TEC" }
  };

  private static readonly Dictionary<S32, string> ExclusiveEquipClassNames = new()
  {
    { (S32)Math.Pow(2, 0), "Landsknecht" },
    { (S32)Math.Pow(2, 1), "Nightseeker" },
    { (S32)Math.Pow(2, 2), "Fortress" },
    { (S32)Math.Pow(2, 3), "Sniper" },
    { (S32)Math.Pow(2, 4), "Medic" },
    { (S32)Math.Pow(2, 5), "Runemaster" },
    { (S32)Math.Pow(2, 6), "Dancer" },
    { (S32)Math.Pow(2, 7), "Arcanist" },
    { (S32)Math.Pow(2, 8), "Bushi" },
    { (S32)Math.Pow(2, 9), "Imperial" }
  };
  
  private const S32 IsGoldBit = 8;
  private const S32 ForceBagIconBit = 25;

  public override void Process()
  {
    var useItemStrings = GetUseItemStrings();
    var equipItemStrings = GetEquipItemStrings();
  }

  private List<string> GetUseItemStrings()
  {
    var useItemsWithMetadata = UseItems
      .Select((ui, i) => (ui, i))
      .Select(uit =>
      {
        var name = uit.i <= UseItemNames.Count
          ? UseItemNames[uit.i]
          : $"Item {uit.i}";
        var explain = uit.i <= UseItemExplain.Count && UseItemExplain[uit.i] != name
          ? UseItemExplain[uit.i]
          : string.Empty;
        return (uit.i, uit.ui, name, explain);
      });
    return (from item in useItemsWithMetadata
        let iconType = item.i <= 400 || item.ui.Flags.IsBitSet(ForceBagIconBit)
          ? "Bag"
          : "Potion"
        let goldString = item.ui.Flags.IsBitSet(IsGoldBit)
          ? "Gold"
          : string.Empty
        let itemIcon = $"[Eq{iconType}{goldString}]"
        select item.explain != string.Empty
          ? $"{itemIcon} (b){item.name}(/b) (u)({item.explain})(/u)"
          : $"{itemIcon} (b){item.name}(/b)")
      .ToList();
  }

  private List<string> GetEquipItemStrings()
  {
    var equipItemsWithMetadata = EquipItems
      .Select((ei, i) => (ei: ei, i))
      .Select(eit =>
      {
        var name = eit.i < EquipItemNames.Count
          ? EquipItemNames[eit.i]
          : $"Item {eit.i}";
        return (eit.i, eit.ei, name);
      });
    foreach (var test in equipItemsWithMetadata)
    {
      GetEquipItemEffect(test.ei);
    }
    var equipItemsWithStrings = equipItemsWithMetadata
      .Select(eit => (eit.i, eit.name, GetEquipItemEffect(eit.ei)));
    File.WriteAllLines("C:/Users/Realga/Desktop/Debug.txt", equipItemsWithStrings
      .Select(eit => $"{eit.name}\n  {eit.Item3}\n"));
    return null;
  }

  private string GetEquipItemEffect(EquipItemV2 item)
  {
    var components = new List<string>();
    // ATK and DEF.
    var isWeapon = item.Atk != 0;
    if (isWeapon)
    {
      components.Add($"{item.Atk} ATK");
    }
    else if (item.Def != 0)
    {
      components.Add($"{item.Def} DEF");
    }
    // No need to deal with vuln modifiers for EO4. The only equipment with non-zero values for any of those is
    // debug stuff.
    // Stat modifiers. These are always positive in EO3 and EO4.
    var statModifierStrings = new List<string>();
    for (var i = 0; i < 2; i += 1)
    {
      if (item.StatModifiers[i] != 0)
      {
        statModifierStrings.Add($"+{item.StatModifiers[i]} {StatNames[i]}");
      }
    }
    var allCoreStatBonusesEqual = item.StatModifiers
      .Skip(2)
      .Take(5) // Need to skip the padding.
      .All(s => s > 0 && s == item.StatModifiers[2]);
    if (allCoreStatBonusesEqual)
    {
      statModifierStrings.Add($"+{item.StatModifiers[2]} All Stats");
    }
    else
    {
      for (var i = 2; i < 7; i += 1)
      {
        if (item.StatModifiers[i] != 0)
        {
          statModifierStrings.Add($"+{item.StatModifiers[i]} {StatNames[i]}");
        }
      }
    }
    // Forge stuff, starting with open forge slots.
    var openForgeSlots = item.ForgeCount;
    if (openForgeSlots > 0)
    {
      components.Add($"{openForgeSlots} Slots");
    }
    // Next, accumulating the count of each forge type.
    components.AddRange(item.PresetForges
      .Where(f => f != 0)
      .GroupBy(f => f)
      .Select(ft => GetForgeEffectString(ft.Key, ft.Count(), item.Atk > 0)));
    components.Add(string.Join(", ", statModifierStrings));
    // Skill.
    if (item.SkillId != 0 && item.SkillId < PlayerSkillNameTable.Count)
    {
      components.Add($"Skill: {PlayerSkillNameTable[item.SkillId]}");
    }
    // Class-exclusive gear.
    var isExclusive = item.CanEquip > 0 && (item.CanEquip & (item.CanEquip - 1)) == 0;
    // Clear out any empty components before joining everything.
    components.RemoveAll(string.IsNullOrWhiteSpace);
    return !isWeapon && isExclusive
     ? $"{ExclusiveEquipClassNames[item.CanEquip]} Only; {string.Join(", ", components)}"
     : string.Join(", ", components);
  }

  private static string GetForgeEffectString(S32 forgeType, S32 count, bool isWeapon)
  {
    var imbueString = isWeapon
      ? "Imbue"
      : "Resist";
    var damageEffect = isWeapon
      ? count * 7
      : count * 10;
    var buggedEffect = isWeapon
      ? (count * 3)
      : count * 10;
    var disableEffect = isWeapon
      ? (6 + ((count - 1) * 3))
      : count * 10;
    var deathEffect = isWeapon
      ? count * 2
      : count * 10;
    return forgeType switch
    {
      0x01 => $"+{count * 5}% Max HP",
      0x02 => $"+{count * 5}% Max TP",
      0x03 => $"+{count} STR",
      0x04 => $"+{count} TEC",
      0x05 => $"+{count} VIT",
      0x06 => $"+{count} AGI",
      0x07 => $"+{count} LUC",
      0x08 => $"+{count * 2} Speed",
      0x09 => $"+{count * 2} Min Burst",
      0x0A => $"+{count * 3}% Phys Damage",
      0x0B => $"+{count * 3}% Elem Damage",
      0x0C => $"+{count * 3}% Base Accuracy",
      0x0D => $"+{count * 3}% Crit Chance",
      0x0E => $"{damageEffect}% Fire {imbueString}",
      0x0F => $"{damageEffect}% Ice {imbueString}",
      0x10 => $"{damageEffect}% Volt {imbueString}",
      0x13 => $"{disableEffect}% Blind {imbueString}",
      0x14 => $"{disableEffect}% Sleep {imbueString}",
      0x15 => $"{disableEffect}% Poison {imbueString}",
      0x16 => $"{disableEffect}% Panic {imbueString}",
      0x17 => $"{disableEffect}% Paralysis {imbueString}",
      0x18 => $"{disableEffect}% Stun {imbueString}",
      0x19 => $"{deathEffect}% Petrify {imbueString}", // Bugged, doesn't apply the bonus on the first forge.
      0x1A => $"{deathEffect}% Death {imbueString}", // Bugged, doesn't apply the bonus on the first forge.
      0x1B => $"{disableEffect}% Curse {imbueString}",
      0x1C => $"{disableEffect}% Head Bind {imbueString}",
      0x1D => $"{disableEffect}% Arm Bind {imbueString}",
      0x1E => $"{buggedEffect}% Leg Bind {imbueString}", // Bugged, doesn't apply the bonus on the first forge.
      0x1F => $"{damageEffect}% Cut {imbueString}",
      0x20 => $"{damageEffect}% Bash {imbueString}",
      0x21 => $"{damageEffect}% Stab {imbueString}",
      _    => $"!!! 0x{forgeType:X2} x{count} !!!"
    };
  }
}