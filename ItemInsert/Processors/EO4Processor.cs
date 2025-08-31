using LibEtrian;
using LibEtrian.Item;
using LibEtrian.Item.Equip;
using LibEtrian.Text.Types;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Shared;
using Z.Dapper.Plus;

namespace ItemInsert.Processors;

public class EO4Processor(string dbPath, Config gameConfig) : Processor(dbPath, gameConfig)
{
  private static readonly ILogger Logger = Program.LoggerFactory.CreateLogger<EO4Processor>();

  private readonly string DbPath = dbPath;

  private readonly List<UseItem> UseItems = TableBuilder.BuildTable<UseItem>(
    Path.Combine(gameConfig.GameDataRoot, "Item", "useitemtable.tbl"));

  private readonly List<EquipItemV2> EquipItems = TableBuilder.BuildTable<EquipItemV2>(
    Path.Combine(gameConfig.GameDataRoot, "Item", "equipitemtable.tbl"));

  private readonly Table PlayerSkillNameTable = new(
    Path.Combine(gameConfig.GameDataRoot, "Skill", "playerskillnametable.tbl"));

  private readonly Table UseItemNames = new(
    Path.Combine(gameConfig.GameDataRoot, "Item", "useitemnametable.tbl"));

  private readonly Table EquipItemNames = new(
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

  private static readonly Dictionary<S32, string> EquipmentTypeStrings = new()
  {
    { 0, "Null" },
    { 1, "Sword" },
    { 2, "Katana" },
    { 3, "Drive Blade" },
    { 4, "Dagger" },
    { 5, "Rapier" },
    { 6, "Bow" },
    { 8, "Mace" },
    { 9, "Staff" },
    { 11, "Heavy Armor" },
    { 12, "Light Armor" },
    { 13, "Cloth Armor" },
    { 14, "Shield" },
    { 15, "Helmet" },
    { 16, "Glove" },
    { 17, "Boot" },
    { 18, "Accessory" }
  };

  private const S32 EquipIsGoldBit = 5;
  private const S32 PotionIsGoldBit = 8;
  private const S32 BagIsGoldBit = 21;
  private const S32 UseForceBagIconBit = 25;

  public override void Process()
  {
    DapperPlusManager.Entity<Shared.Inserts.ItemInsert>()
      .Map(ii => ii.ItemId, "ItemId")
      .AutoMap();
    var useItemInserts = GetUseItemStrings();
    var equipItemInserts = GetEquipItemStrings();
    // Database manipulation.
    using var connection = new SqliteConnection($"Data Source={DbPath}");
    connection.Open();
    var command = connection.CreateCommand();
    command.CommandText = "BEGIN";
    command.ExecuteNonQuery();
    // Clear tables first.
    command = connection.CreateCommand();
    command.CommandText = "DELETE FROM EquipItems;";
    command.ExecuteNonQuery();
    command = connection.CreateCommand();
    command.CommandText = "DELETE FROM UseItems;";
    command.ExecuteNonQuery();
    // Writing equip items.
    Logger.LogInformation("Creating equip item insert operations.");
    foreach (var equipInsert in equipItemInserts)
    {
      command = connection.CreateCommand();
      command.CommandText = "INSERT INTO EquipItems VALUES($ItemId, $Name, $Icon, $Explain, $Money)";
      command.Parameters.AddWithValue("$ItemId", equipInsert.ItemId);
      command.Parameters.AddWithValue("$Name", equipInsert.Name);
      command.Parameters.AddWithValue("$Icon", equipInsert.Icon);
      command.Parameters.AddWithValue("$Explain", equipInsert.Explain);
      command.Parameters.AddWithValue("$Money", equipInsert.Money);
      command.ExecuteNonQuery();
    }
    // Writing use items.
    Logger.LogInformation("Creating use item insert operations.");
    DapperPlusManager.Entity<Shared.Inserts.ItemInsert>().Table("UseItems");
    foreach (var useInsert in useItemInserts)
    {
      command = connection.CreateCommand();
      command.CommandText = "INSERT INTO UseItems VALUES($ItemId, $Name, $Icon, $Explain, $Money)";
      command.Parameters.AddWithValue("$ItemId", useInsert.ItemId);
      command.Parameters.AddWithValue("$Name", useInsert.Name);
      command.Parameters.AddWithValue("$Icon", useInsert.Icon);
      command.Parameters.AddWithValue("$Explain", useInsert.Explain);
      command.Parameters.AddWithValue("$Money", useInsert.Money);
      command.ExecuteNonQuery();
    }
    command = connection.CreateCommand();
    command.CommandText = "END";
    command.ExecuteNonQuery();
    Logger.LogInformation("Wrote transaction to table.");
    connection.Close();
  }

  private List<Shared.Inserts.ItemInsert> GetUseItemStrings()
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
        let iconType = item.i <= 400 || item.ui.Flags.IsBitSet(UseForceBagIconBit)
          ? "Bag"
          : "Potion"
        let goldString = item.ui.Flags.IsBitSet(PotionIsGoldBit) || item.ui.Flags.IsBitSet(BagIsGoldBit)
          ? "Gold"
          : string.Empty
        let itemIcon = $"Eq{iconType}{goldString}"
        let isMaterial = item.i <= 400
        let moneyString = isMaterial
          ? $"Sells for {item.ui.SellPrice} en."
          : $"Costs {item.ui.BuyPrice} en."
        select new Shared.Inserts.ItemInsert(item.i, item.name, itemIcon, item.explain, moneyString))
      .ToList();
  }

  private List<Shared.Inserts.ItemInsert> GetEquipItemStrings()
  {
    return EquipItems
      .Select((ei, i) => (ei, i))
      .Select(eit =>
      {
        var name = eit.i < EquipItemNames.Count
          ? EquipItemNames[eit.i]
          : $"Item {eit.i}";
        return (eit.i, eit.ei, name);
      })
      .Select(eit => new Shared.Inserts.ItemInsert(
        eit.i,
        eit.name,
        GetEquipIcon(eit.ei),
        GetEquipItemEffect(eit.ei),
        $"Costs {eit.ei.BuyPrice} en."))
      .ToList();
  }

  private static string GetEquipIcon(EquipItemV2 item)
  {
    var gold = item.Flags.IsBitSet(EquipIsGoldBit)
      ? "Gold"
      : string.Empty;
    return $"Eq{EquipmentTypeStrings[item.Type].Replace(" ", string.Empty)}{gold}";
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
    // Base accuracy, if it's not the global value.
    if (isWeapon && item.BaseAccuracy != ExpectedBaseAccuracy)
    {
      components.Add($"{item.BaseAccuracy}% Base Accuracy");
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
      var slotString = openForgeSlots == 1
        ? "Slot"
        : "Slots";
      components.Add($"{openForgeSlots} {slotString}");
    }
    // Next, accumulating the count of each forge type.
    components.AddRange(item.PresetForges
      .GroupBy(f => f switch
      {
        // All of this pattern matching replaces an identical amount of instances of phys/elem forges with one hack
        // forge type, in order to collapse cut + stab + bash resist into phys resist and fire + ice + volt into
        // elem resist.
        0x0E => item.PresetForges.GroupBy(_ => 0x0E).Count() == item.PresetForges.GroupBy(_ => 0x0F).Count()
                && item.PresetForges.GroupBy(_ => 0x0E).Count() == item.PresetForges.GroupBy(_ => 0x10).Count()
          ? 0x23
          : 0x0E,
        0x0F => item.PresetForges.GroupBy(_ => 0x0E).Count() == item.PresetForges.GroupBy(_ => 0x0F).Count()
                && item.PresetForges.GroupBy(_ => 0x0E).Count() == item.PresetForges.GroupBy(_ => 0x10).Count()
          ? 0x00
          : 0x0F,
        0x10 => item.PresetForges.GroupBy(_ => 0x0E).Count() == item.PresetForges.GroupBy(_ => 0x0F).Count()
                && item.PresetForges.GroupBy(_ => 0x0E).Count() == item.PresetForges.GroupBy(_ => 0x10).Count()
          ? 0x00
          : 0x10,
        0x1F => item.PresetForges.GroupBy(_ => 0x1F).Count() == item.PresetForges.GroupBy(_ => 0x20).Count()
                && item.PresetForges.GroupBy(_ => 0x1F).Count() == item.PresetForges.GroupBy(_ => 0x21).Count()
          ? 0x22
          : 0x1F,
        0x20 => item.PresetForges.GroupBy(_ => 0x1F).Count() == item.PresetForges.GroupBy(_ => 0x20).Count()
                && item.PresetForges.GroupBy(_ => 0x1F).Count() == item.PresetForges.GroupBy(_ => 0x21).Count()
          ? 0x00
          : 0x20,
        0x21 => item.PresetForges.GroupBy(_ => 0x1F).Count() == item.PresetForges.GroupBy(_ => 0x20).Count()
                && item.PresetForges.GroupBy(_ => 0x1F).Count() == item.PresetForges.GroupBy(_ => 0x21).Count()
          ? 0x00
          : 0x21,
        _ => f
      })
      .Where(f => f.Key != 0x0)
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
      0x22 => $"{damageEffect}% Phys {imbueString}",
      0x23 => $"{damageEffect}% Elem {imbueString}",
      _    => $"!!! 0x{forgeType:X2} x{count} !!!"
    };
  }
}