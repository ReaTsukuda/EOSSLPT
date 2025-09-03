using LibEtrian;
using LibEtrian.Item;
using LibEtrian.Item.Equip;
using LibEtrian.Text.Types;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Shared;
using Z.Dapper.Plus;

namespace ItemInsert.Processors;

public class EO5Processor(string dbPath, Config gameConfig) : Processor(dbPath, gameConfig)
{
  private static readonly ILogger Logger = Program.LoggerFactory.CreateLogger<EO5Processor>();

  private readonly string DbPath = dbPath;

  private readonly List<UseItem> UseItems = TableBuilder.BuildTable<UseItem>(
    Path.Combine(gameConfig.GameDataRoot, "Item", "useitemtable.tbl"));

  private readonly List<EquipItemV5> EquipItems = TableBuilder.BuildTable<EquipItemV5>(
    Path.Combine(gameConfig.GameDataRoot, "Item", "equipitemtable.tbl"));

  private readonly Table PlayerSkillNameTable = new(
    Path.Combine(gameConfig.GameDataRoot, "Skill", "playerskillnametable.tbl"));

  private readonly Table UseItemNames = new(
    Path.Combine(gameConfig.GameDataRoot, "Item", "useitemnametable.tbl"));

  private readonly Table EquipItemNames = new(
    Path.Combine(gameConfig.GameDataRoot, "Item", "equipitemnametable.tbl"));

  private readonly List<string> UseItemExplain = File.ReadAllLines(
    Path.Combine(gameConfig.SslptDataRoot, "UseItemExplain.txt")).ToList();

  private static readonly Dictionary<S32, string> EquipmentTypeStrings = new()
  {
    { 1, "Sword" },
    { 2, "Katana" },
    { 3, "Scythe" },
    { 4, "Cestus" },
    { 5, "Coffin" },
    { 6, "Bow" },
    { 7, "Cannon" },
    { 8, "Staff" },
    { 10, "Heavy Armor" },
    { 11, "Light Armor" },
    { 12, "Cloth Armor" },
    { 13, "Shield" },
    { 14, "Helmet" },
    { 15, "Glove" },
    { 16, "Boot" },
    { 19, "Accessory" },
    { 27, "Null" }
  };

  private static readonly Dictionary<S32, S32> ExpectedBaseAccuracies = new()
  {
    { 1, 99 },
    { 2, 96 },
    { 3, 98 },
    { 4, 97 },
    { 5, 97 },
    { 6, 97 },
    { 7, 92 },
    { 8, 97 },
    { 27, 99 }
  };

  private static readonly Dictionary<S32, S32> ExpectedSpeedModifiers = new()
  {
    { 1, 0 },
    { 2, -5 },
    { 3, 5 },
    { 4, -5 },
    { 5, 5 },
    { 6, 10 },
    { 7, -15 },
    { 8, -5 },
    { 10, -10 },
    { 11, 0 },
    { 12, 5 },
    { 13, -5 },
    { 14, 0 },
    { 15, 5 },
    { 16, 10 },
    { 19, 0 },
    { 27, 0 }
  };

  private static readonly Dictionary<S32, string> StatNames = new()
  {
    { 0, "HP" },
    { 1, "TP" },
    { 2, "STR" },
    { 3, "VIT" },
    { 4, "AGI" },
    { 5, "LUC" },
    { 6, "INT" },
    { 7, "WIS" },
  };

  private static readonly Dictionary<S32, string> ExclusiveEquipClassNames = new()
  {
    { (S32)Math.Pow(2, 0), "Fencer" },
    { (S32)Math.Pow(2, 1), "Dragoon" },
    { (S32)Math.Pow(2, 2), "Warlock" },
    { (S32)Math.Pow(2, 3), "Rover" },
    { (S32)Math.Pow(2, 4), "Masurao" },
    { (S32)Math.Pow(2, 5), "Shaman" },
    { (S32)Math.Pow(2, 6), "Botanist" },
    { (S32)Math.Pow(2, 7), "Pugilist" },
    { (S32)Math.Pow(2, 8), "Harbinger" },
    { (S32)Math.Pow(2, 9), "Necromancer" }
  };

  private static readonly Dictionary<S32, string> ForgeRecycleTypes = new()
  {
    { (S32)Math.Pow(2, 4), "Bronze x3" },
    { (S32)Math.Pow(2, 5), "Bronze x4" },
    { (S32)Math.Pow(2, 6), "Silver x3" },
    { (S32)Math.Pow(2, 7), "Silver x4" },
    { (S32)Math.Pow(2, 8), "Gold x3" },
    { (S32)Math.Pow(2, 9), "Gold x4" },
    { (S32)Math.Pow(2, 10), "Gold x6" }
  };

  private const S32 RestockBit = 0;
  private const S32 EquipIsGoldBit = 5;
  private const S32 PotionIsGoldBit = 8;
  private const S32 BagIsGoldBit = 21;
  private const S32 UseForceBagIconBit = 25;

  private const S32 CutVulnModifierIndex = 0x00;
  private const S32 BashVulnModifierIndex = 0x01;
  private const S32 StabVulnModifierIndex = 0x02;
  private const S32 FireVulnModifierIndex = 0x03;
  private const S32 IceVulnModifierIndex = 0x04;
  private const S32 VoltVulnModifierIndex = 0x05;
  private const S32 DeathVulnModifierIndex = 0x06;
  private const S32 PetrifyVulnModifierIndex = 0x07;
  private const S32 SleepVulnModifierIndex = 0x08;
  private const S32 PanicVulnModifierIndex = 0x09;
  private const S32 PoisonVulnModifierIndex = 0x0B;
  private const S32 BlindVulnModifierIndex = 0x0C;
  private const S32 CurseVulnModifierIndex = 0x0D;
  private const S32 ParalysisVulnModifierIndex = 0x0E;
  private const S32 StunVulnModifierIndex = 0x0F;
  private const S32 HeadVulnModifierIndex = 0x10;
  private const S32 ArmVulnModifierIndex = 0x11;
  private const S32 LegVulnModifierIndex = 0x12;
  private const S32 PhysHackVulnModifierIndex = 0x70;
  private const S32 ElemHackVulnModifierIndex = 0x71;
  private const S32 AilmentHackVulnModifierIndex = 0x72;
  private const S32 BindHackVulnModifierIndex = 0x73;

  public override void Process()
  {
    DapperPlusManager.Entity<Shared.Inserts.ItemInsert>()
      .Map(ii => ii.ItemId, "ItemId")
      .AutoMap();
    var useItemInserts = GetUseItemStrings();
    var equipItemInserts = GetEquipItemStrings();
    WriteToDatabase(equipItemInserts, useItemInserts);
  }

  private void WriteToDatabase(
    List<Shared.Inserts.ItemInsert> equipItemInserts,
    List<Shared.Inserts.ItemInsert> useItemInserts)
  {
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
      command.Parameters.AddWithValue("$Name", equipInsert.Name.Replace("’", "'"));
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
      command.Parameters.AddWithValue("$Name", useInsert.Name.Replace("’", "'"));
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
        GetEquipItemEffect(eit.ei, eit.name),
        $"Costs {eit.ei.BuyPrice} en."))
      .ToList();
  }

  private static string GetEquipIcon(EquipItemV5 item)
  {
    if (item.Flags.IsBitSet(EquipIsGoldBit))
    {
      return $"Eq{EquipmentTypeStrings[item.Type].Replace(" ", string.Empty)}Gold";
    }
    var type = !item.Flags.IsBitSet(RestockBit)
      ? "Starter"
      : "Standard";
    // No need for starter/standard when dealing with non-weapons.
    if (item.Atk == 0)
    {
      type = string.Empty;
    }
    return $"Eq{EquipmentTypeStrings[item.Type].Replace(" ", string.Empty)}{type}";
  }

  private string GetEquipItemEffect(EquipItemV5 item, string name)
  {
    var components = new List<string>();
    // ATK/MAT and DEF/MDF.
    var isWeapon = item.Atk != 0;
    if (isWeapon)
    {
      components.Add($"{item.Atk} ATK");
      components.Add($"{item.Mat} MAT");
    }
    else if (item.Def != 0)
    {
      components.Add($"{item.Def} DEF");
      components.Add($"{item.Mdf} MDF");
    }
    // Skill + recycling.
    if (item.SkillId != 0)
    {
      var skillName = PlayerSkillNameTable[item.SkillId]
        .Replace("TEC", "INT");
      var levelString = skillName.Contains(" Up")
        ? item.SkillLevel.ToString()
        : string.Empty;
      components.Add($"{skillName} {levelString}".Trim());
    }
    if (item.ForgeFlags.IsBitSet(0))
    {
      components.Add(ForgeRecycleTypes[item.ForgeFlags & ~1]);
    }
    HandleVulnModifiers(item, components, isWeapon);
    HandleStatModifiers(item, components);
    // DLC equipment. I hate doing this, but nothing in the item data actually indicates what these things do.
    switch (name)
    {
      case "Growth Badge":
        components.Add("3x EXP Gain");
        break;
      case "Drop Brooch":
        components.Add("100% Drop Chances");
        break;
    }
    // Class-exclusive gear.  I'm not sure why some class-exclusive gear is flagged with excess class bits
    // (EO2U leftover?) as well, but we need to clear it in order to get clear results here. ANDing it by 0x3FF should
    // do the trick.
    var canEquipValue = item.CanEquip & 0x3FF;
    var isExclusive = canEquipValue > 0 && (canEquipValue & (canEquipValue - 1)) == 0;
    // Clear out any empty components before joining everything.
    components.RemoveAll(string.IsNullOrWhiteSpace);
    return !isWeapon && isExclusive
      ? $"{ExclusiveEquipClassNames[canEquipValue]} Only; {string.Join(", ", components)}"
      : string.Join(", ", components);
  }

  private static void HandleStatModifiers(EquipItemV5 item, List<string> components)
  {
    var statModifierStrings = new List<string>();
    // HP/TP.
    for (var i = 0; i < 2; i += 1)
    {
      if (item.StatModifiers[i] != 0)
      {
        statModifierStrings.Add($"+{item.StatModifiers[i]} {StatNames[i]}");
      }
    }
    // Core stats.
    var allCoreStatBonusesEqual = item.StatModifiers
      .Skip(2)
      .Take(6)
      .All(s => s > 0 && s == item.StatModifiers[2]);
    if (allCoreStatBonusesEqual)
    {
      statModifierStrings.Add($"+{item.StatModifiers[2]} All Stats");
    }
    else
    {
      for (var i = 2; i < 8; i += 1)
      {
        if (item.StatModifiers[i] != 0)
        {
          statModifierStrings.Add($"+{item.StatModifiers[i]} {StatNames[i]}");
        }
      }
    }
    components.Add(string.Join(", ", statModifierStrings));
  }

  private static void HandleVulnModifiers(EquipItemV5 item, List<string> components, bool isWeapon)
  {
    var physVms = item.VulnerabilityModifiers
      .Take(3)
      .ToList();
    var allPhysVmsAreNonZero = physVms
      .All(vm => vm != 0);
    var allPhysVmsAreSame = !physVms
      .Distinct()
      .Skip(1)
      .Any();
    var elemVms = item.VulnerabilityModifiers
      .Skip(FireVulnModifierIndex)
      .Take(3)
      .ToList();
    var allElemVmsAreNonZero = elemVms
      .All(vm => vm != 0);
    var allElemVmsAreSame = !elemVms
      .Distinct()
      .Skip(1)
      .Any();
    var ailmentVms = item.VulnerabilityModifiers
      .Skip(PetrifyVulnModifierIndex)
      .Take(8)
      .ToList();
    var allAilmentVmsAreNonZero = ailmentVms
      .All(vm => vm != 0);
    var allAilmentVmsAreSame = !ailmentVms
      .Distinct()
      .Skip(1)
      .Any();
    var bindVms = item.VulnerabilityModifiers
      .Skip(HeadVulnModifierIndex)
      .Take(3)
      .ToList();
    var allBindVmsAreNonZero = bindVms
      .All(vm => vm != 0);
    var allBindVmsAreSame = !bindVms
      .Distinct()
      .Skip(1)
      .Any();
    item.VulnerabilityModifiers
      .Select((vm, i) => (vm, i))
      .ToList()
      .ForEach(vmt =>
      {
        var vmIndex = vmt.i;
        if (allPhysVmsAreNonZero && allPhysVmsAreSame && vmt.i == CutVulnModifierIndex)
        {
          vmIndex = PhysHackVulnModifierIndex;
        }
        else if (allPhysVmsAreNonZero && allPhysVmsAreSame
                                      && vmt.i is BashVulnModifierIndex or StabVulnModifierIndex)
        {
          vmIndex = -1;
        }
        else if (allElemVmsAreNonZero && allElemVmsAreSame && vmt.i == FireVulnModifierIndex)
        {
          vmIndex = ElemHackVulnModifierIndex;
        }
        else if (allElemVmsAreNonZero && allElemVmsAreSame
                                      && vmt.i is IceVulnModifierIndex or VoltVulnModifierIndex)
        {
          vmIndex = -1;
        }
        else if (allAilmentVmsAreNonZero && allAilmentVmsAreSame && vmt.i == PetrifyVulnModifierIndex)
        {
          vmIndex = AilmentHackVulnModifierIndex;
        }
        else if (allAilmentVmsAreNonZero && allAilmentVmsAreSame
                                         && vmt.i is >= PetrifyVulnModifierIndex and <= ParalysisVulnModifierIndex)
        {
          vmIndex = -1;
        }
        else if (allBindVmsAreNonZero && allBindVmsAreSame && vmt.i == HeadVulnModifierIndex)
        {
          vmIndex = BindHackVulnModifierIndex;
        }
        else if (allBindVmsAreNonZero && allBindVmsAreSame
                                      && vmt.i is ArmVulnModifierIndex or LegVulnModifierIndex)
        {
          vmIndex = -1;
        }
        components.Add(GetVulnerabilityModifierString(vmIndex, vmt.vm, isWeapon).Trim());
      });
  }

  private static string GetVulnerabilityModifierString(S32 index, S32 value, bool isWeapon)
  {
    if (value == 0 || index == -1)
    {
      return string.Empty;
    }
    var valueString = value >= 100
      ? string.Empty
      : $"{value}%";
    var imbueString = isWeapon
      ? "Imbue"
      : "Resist";
    if (value >= 100)
    {
      imbueString = "Immunity";
    }
    return index switch
    {
      CutVulnModifierIndex         => $"{valueString} Cut {imbueString}",
      BashVulnModifierIndex        => $"{valueString} Bash {imbueString}",
      StabVulnModifierIndex        => $"{valueString} Stab {imbueString}",
      FireVulnModifierIndex        => $"{valueString} Fire {imbueString}",
      IceVulnModifierIndex         => $"{valueString} Ice {imbueString}",
      VoltVulnModifierIndex        => $"{valueString} Volt {imbueString}",
      DeathVulnModifierIndex       => $"{valueString} Instant Death {imbueString}",
      PetrifyVulnModifierIndex     => $"{valueString} Petrification {imbueString}",
      SleepVulnModifierIndex       => $"{valueString} Sleep {imbueString}",
      PanicVulnModifierIndex       => $"{valueString} Panic {imbueString}",
      PoisonVulnModifierIndex      => $"{valueString} Poison {imbueString}",
      BlindVulnModifierIndex       => $"{valueString} Blind {imbueString}",
      CurseVulnModifierIndex       => $"{valueString} Curse {imbueString}",
      ParalysisVulnModifierIndex   => $"{valueString} Paralysis {imbueString}",
      StunVulnModifierIndex        => $"{valueString} Stun {imbueString}",
      HeadVulnModifierIndex        => $"{valueString} Head Bind {imbueString}",
      ArmVulnModifierIndex         => $"{valueString} Arm Bind {imbueString}",
      LegVulnModifierIndex         => $"{valueString} Leg Bind {imbueString}",
      PhysHackVulnModifierIndex    => $"{valueString} Physical {imbueString}",
      ElemHackVulnModifierIndex    => $"{valueString} Elemental {imbueString}",
      AilmentHackVulnModifierIndex => $"{valueString} Ailment {imbueString}",
      BindHackVulnModifierIndex    => $"{valueString} Bind {imbueString}",
      0x14                         => string.Empty,
      _                            => $"!!! 0x{index:X2} {value} !!!"
    };
  }
}