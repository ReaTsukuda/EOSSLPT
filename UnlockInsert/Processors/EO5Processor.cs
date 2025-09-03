using LibEtrian;
using LibEtrian.Item;
using LibEtrian.Item.Equip;
using LibEtrian.Text.Types;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Shared;

namespace UnlockInsert.Processors;

public class EO5Processor(string dbPath, Config gameConfig) : Processor(dbPath, gameConfig)
{
  private static ILogger Logger = Program.LoggerFactory.CreateLogger<EO5Processor>();
  
  private readonly string DbPath = dbPath;

  private readonly List<UnlockEntryV2> EquipUnlocks = TableBuilder.BuildTable<UnlockEntryV2>(
    Path.Combine(gameConfig.GameDataRoot, "Item", "equipitemcompound.tbl"));

  private readonly List<UnlockEntryV2> UseUnlocks = TableBuilder.BuildTable<UnlockEntryV2>(
    Path.Combine(gameConfig.GameDataRoot, "Item", "useitemcompound.tbl"));
  
  private readonly List<string> EquipItemSources = File.ReadAllLines(
    Path.Combine(gameConfig.SslptDataRoot, "EquipSources.txt")).ToList();

  private readonly List<string> UseItemSources = File.ReadAllLines(
    Path.Combine(gameConfig.SslptDataRoot, "DropSources.txt")).ToList();

  private readonly List<UseItem> UseItems = TableBuilder.BuildTable<UseItem>(
      Path.Combine(gameConfig.GameDataRoot, "Item", "useitemtable.tbl"))
    .Skip(1).ToList();
  
  private readonly List<EquipItemV5> EquipItems = TableBuilder.BuildTable<EquipItemV5>(
    Path.Combine(gameConfig.GameDataRoot, "Item", "equipitemtable.tbl"));
  
  private readonly Table EquipItemNames = new(
    Path.Combine(gameConfig.GameDataRoot, "Item", "equipitemnametable.tbl"));

  private readonly Table UseItemNames = new(
    Path.Combine(gameConfig.GameDataRoot, "Item", "useitemnametable.tbl"));

  private readonly Table UseItemPluralNames = new(
    Path.Combine(gameConfig.GameDataRoot, "Item", "useitemnametableplural.tbl"));


  private const string AllKey = "All";
  private const string SkipFirstKey = "SkipFirst";
  private const string SkipSecondKey = "SkipSecond";
  private const string SkipThirdKey = "SkipThird";
  private const string CostKey = "Cost";
  private const string DummyString = "";

  public override void Process()
  {
    using var connection = new SqliteConnection($"Data Source={DbPath}");
    connection.Open();
    // Clear tables first.
    var command = connection.CreateCommand();
    command.CommandText = "BEGIN";
    command.ExecuteNonQuery();
    command = connection.CreateCommand();
    command.CommandText = "DELETE FROM EquipUnlock;";
    command.ExecuteNonQuery();
    Logger.LogInformation("Cleared EquipUnlock successfully.");
    command = connection.CreateCommand();
    command.CommandText = "DELETE FROM UseUnlock;";
    command.ExecuteNonQuery();
    Logger.LogInformation("Cleared UseUnlock successfully.");
    // Write strings.
    var equipUnlocks = GetUnlockTableStrings(EquipUnlocks, EquipItemNames);
    foreach (var unlock in equipUnlocks)
    {
      command = connection.CreateCommand();
      command.CommandText = "INSERT INTO EquipUnlock VALUES($ItemId, $All, $SkipFirst, $SkipSecond, $SkipThird, $Cost);";
      command.Parameters.AddWithValue("$ItemId", unlock.ItemId);
      command.Parameters.AddWithValue("$All", unlock.Strings[AllKey]);
      command.Parameters.AddWithValue("$SkipFirst", unlock.Strings[SkipFirstKey]);
      command.Parameters.AddWithValue("$SkipSecond", unlock.Strings[SkipSecondKey]);
      command.Parameters.AddWithValue("$SkipThird", unlock.Strings[SkipThirdKey]);
      command.Parameters.AddWithValue("$Cost", unlock.Strings[CostKey]);
      command.ExecuteNonQuery();
    }
    Logger.LogInformation("Wrote equip unlock strings successfully.");
    var useUnlocks = GetUnlockTableStrings(UseUnlocks, UseItemNames, true);
    foreach (var unlock in useUnlocks)
    {
      command = connection.CreateCommand();
      command.CommandText = "INSERT INTO UseUnlock VALUES($ItemId, $All, $SkipFirst, $SkipSecond, $SkipThird, $Cost);";
      command.Parameters.AddWithValue("$ItemId", unlock.ItemId);
      command.Parameters.AddWithValue("$All", unlock.Strings[AllKey]);
      command.Parameters.AddWithValue("$SkipFirst", unlock.Strings[SkipFirstKey]);
      command.Parameters.AddWithValue("$SkipSecond", unlock.Strings[SkipSecondKey]);
      command.Parameters.AddWithValue("$SkipThird", unlock.Strings[SkipThirdKey]);
      command.Parameters.AddWithValue("$Cost", unlock.Strings[CostKey]);
      command.ExecuteNonQuery();
    }
    Logger.LogInformation("Wrote unlock unlock strings successfully.");
    command = connection.CreateCommand();
    command.CommandText = "END";
    command.ExecuteNonQuery();
    connection.Close();
  }

  private List<(S32 ItemId, Dictionary<string, string> Strings)> GetUnlockTableStrings(
    List<UnlockEntryV2> unlocks, 
    List<string> names,
    bool useTable = false)
  {
    // Fixes an inconsistency between game logic and reasonable logic where the game skips over the first dummy use
    // item in the use unlock table.
    var unlockIdOffset = useTable
      ? 1
      : 0;
    // This resolves the unlock table into an enumerable of (ItemId, Name, Unlocks).
    var unlockReqs = unlocks
      .Select((ue, i) =>
      {
        var name = i < names.Count
          ? names[i]
          : $"Item {i}";
        return (i, name, ue.ItemIds
          .Select((id, j) => (id, j))
          .Where(idt => idt.id != 0)
          .Select(idt => (idt.id, ue.ItemAmounts[idt.j]))
          .ToList());
      })
      .ToList();
    var result = unlockReqs
      .Where(ur => ur.Item3.Count == 1)
      .Select(ur => (ur.i + unlockIdOffset, GetSingleUnlockString(ur, useTable))).ToList();
    result.AddRange(unlockReqs
      .Where(ur => ur.Item3.Count == 2)
      .Select(ur => (ur.i + unlockIdOffset, GetDoubleUnlockString(ur, useTable))));
    result.AddRange(unlockReqs
      .Where(ur => ur.Item3.Count == 3)
      .Select(ur => (ur.i + unlockIdOffset, GetTripleUnlockString(ur, useTable))));
    result.AddRange(unlockReqs
      .Where(ur => ur.Item3.Count == 0 
                   && !useTable
                   && EquipItemSources[ur.i].Replace("’", "'") != ur.name.Trim().Replace("’", "'"))
      .Select(ur => (ur.i + unlockIdOffset, GetEquipSourcesString(ur, useTable))));
    result.AddRange(unlockReqs
      .Where(ur => ur.Item3.Count == 0 
                   && useTable)
      .Select(ur => (ur.i + unlockIdOffset, GetAvailableFromStartOfGameString(ur, useTable))));
    return result;
  }

  private Dictionary<string, string> GetAvailableFromStartOfGameString(
    (S32 i, string name, List<(U16 id, U8)>) unlockReq,
    bool useTable)
  {
    var cost = useTable
      ? UseItems[unlockReq.i].BuyPrice
      : EquipItems[unlockReq.i].BuyPrice;
    var all = "Available from the start of the game.";
    var first = "Available from the start of the game.";
    var unlockReqResult = new Dictionary<string, string>
    {
      { AllKey, all },
      { SkipFirstKey, first },
      { SkipSecondKey, DummyString },
      { SkipThirdKey, DummyString },
      { CostKey, $"Costs {cost}en." }
    };
    return unlockReqResult;
  }

  private Dictionary<string, string> GetEquipSourcesString(
    (S32 i, string name, List<(U16 id, U8)>) unlockReq,
    bool useTable)
  {
    var cost = useTable
      ? UseItems[unlockReq.i].BuyPrice
      : EquipItems[unlockReq.i].BuyPrice;
    var all = EquipItemSources[unlockReq.i];
    var first = EquipItemSources[unlockReq.i];
    var unlockReqResult = new Dictionary<string, string>
    {
      { AllKey, all },
      { SkipFirstKey, first },
      { SkipSecondKey, DummyString },
      { SkipThirdKey, DummyString },
      { CostKey, $"Costs {cost}en." }
    };
    return unlockReqResult;
  }

  private Dictionary<string, string> GetSingleUnlockString(
    (S32 i, string name, List<(U16 id, U8)>) unlockReq,
    bool useTable)
  {
    var cost = useTable
      ? UseItems[unlockReq.i].BuyPrice
      : EquipItems[unlockReq.i].BuyPrice;
    var all = $"Made from (iu)" +
              $"{GetUnlockComponentString(unlockReq.Item3[0].id, unlockReq.Item3[0].Item2)}(/iu) " +
              $"({UseItemSources[unlockReq.Item3[0].id]}).";
    var first = $"Made from (iu)" +
                $"{GetUnlockComponentString(unlockReq.Item3[0].id, unlockReq.Item3[0].Item2)}(/iu).";
    var unlockReqResult = new Dictionary<string, string>
    {
      { AllKey, all },
      { SkipFirstKey, first },
      { SkipSecondKey, DummyString },
      { SkipThirdKey, DummyString },
      { CostKey, $"Costs {cost}en." }
    };
    return unlockReqResult;
  }

  private Dictionary<string, string> GetDoubleUnlockString(
    (S32 i, string name, List<(U16 id, U8)>) unlockReq,
    bool useTable)
  {
    var cost = useTable
      ? UseItems[unlockReq.i].BuyPrice
      : EquipItems[unlockReq.i].BuyPrice;
    var all = $"Made from (iu)" +
              $"{GetUnlockComponentString(unlockReq.Item3[0].id, unlockReq.Item3[0].Item2)}(/iu) " +
              $"({UseItemSources[unlockReq.Item3[0].id]}) and (iu)" +
              $"{GetUnlockComponentString(unlockReq.Item3[1].id, unlockReq.Item3[1].Item2)}(/iu) " +
              $"({UseItemSources[unlockReq.Item3[1].id]}).";
    var first = $"Made from (iu)" +
                $"{GetUnlockComponentString(unlockReq.Item3[0].id, unlockReq.Item3[0].Item2)}(/iu) " +
                $"and (iu)" +
                $"{GetUnlockComponentString(unlockReq.Item3[1].id, unlockReq.Item3[1].Item2)}(/iu) " +
                $"({UseItemSources[unlockReq.Item3[1].id]}).";
    var second = $"Made from (iu)" +
                 $"{GetUnlockComponentString(unlockReq.Item3[0].id, unlockReq.Item3[0].Item2)}(/iu) " +
                 $"({UseItemSources[unlockReq.Item3[0].id]}) and (iu)" +
                 $"{GetUnlockComponentString(unlockReq.Item3[1].id, unlockReq.Item3[1].Item2)}(/iu).";
    var unlockReqResult = new Dictionary<string, string>
    {
      { AllKey, all },
      { SkipFirstKey, first },
      { SkipSecondKey, second },
      { SkipThirdKey, DummyString },
      { CostKey, $"Costs {cost} en." } 
    };
    return unlockReqResult;
  }

  private Dictionary<string, string> GetTripleUnlockString(
    (S32 i, string name, List<(U16 id, U8)>) unlockReq,
    bool useTable)
  {
    var cost = useTable
      ? UseItems[unlockReq.i].BuyPrice
      : EquipItems[unlockReq.i].BuyPrice;
    var all = $"Made from (iu)" +
              $"{GetUnlockComponentString(unlockReq.Item3[0].id, unlockReq.Item3[0].Item2)}(/iu) " +
              $"({UseItemSources[unlockReq.Item3[0].id]}) and (iu)" +
              $"{GetUnlockComponentString(unlockReq.Item3[1].id, unlockReq.Item3[1].Item2)}(/iu) " +
              $"({UseItemSources[unlockReq.Item3[1].id]}) and (iu)" +
              $"{GetUnlockComponentString(unlockReq.Item3[2].id, unlockReq.Item3[2].Item2)}(/iu) " +
              $"({UseItemSources[unlockReq.Item3[2].id]}).";
    var first = $"Made from (iu)" +
                $"{GetUnlockComponentString(unlockReq.Item3[0].id, unlockReq.Item3[0].Item2)}(/iu) " +
                $"and (iu)" +
                $"{GetUnlockComponentString(unlockReq.Item3[1].id, unlockReq.Item3[1].Item2)}(/iu) " +
                $"({UseItemSources[unlockReq.Item3[1].id]}) and (iu)" +
                $"{GetUnlockComponentString(unlockReq.Item3[2].id, unlockReq.Item3[2].Item2)}(/iu) " +
                $"({UseItemSources[unlockReq.Item3[2].id]}).";
    var second = $"Made from (iu)" +
                 $"{GetUnlockComponentString(unlockReq.Item3[0].id, unlockReq.Item3[0].Item2)}(/iu) " +
                 $"({UseItemSources[unlockReq.Item3[0].id]}) and (iu)" +
                 $"{GetUnlockComponentString(unlockReq.Item3[1].id, unlockReq.Item3[1].Item2)}(/iu) " +
                 $"and (iu)" +
                 $"{GetUnlockComponentString(unlockReq.Item3[2].id, unlockReq.Item3[2].Item2)}(/iu) " +
                 $"({UseItemSources[unlockReq.Item3[2].id]}).";
    var third = $"Made from (iu)" +
                $"{GetUnlockComponentString(unlockReq.Item3[0].id, unlockReq.Item3[0].Item2)}(/iu) " +
                $"({UseItemSources[unlockReq.Item3[0].id]}) and (iu)" +
                $"{GetUnlockComponentString(unlockReq.Item3[1].id, unlockReq.Item3[1].Item2)}(/iu) " +
                $"({UseItemSources[unlockReq.Item3[1].id]}) and (iu)" +
                $"{GetUnlockComponentString(unlockReq.Item3[2].id, unlockReq.Item3[2].Item2)}(/iu).";
    var unlockReqResult = new Dictionary<string, string>
    {
      { AllKey, all },
      { SkipFirstKey, first },
      { SkipSecondKey, second },
      { SkipThirdKey, third },
      { CostKey, $"Costs {cost}en." }
    };
    return unlockReqResult;
  }

  private string GetUnlockComponentString(S32 itemId, S32 itemAmount)
  {
    var itemName = itemAmount > 1
      ? UseItemPluralNames[itemId]
      : UseItemNames[itemId];
    return $"{itemAmount} {itemName}";
  }
}