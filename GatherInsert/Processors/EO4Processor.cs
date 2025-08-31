using Dapper;
using LibEtrian;
using LibEtrian.Common;
using LibEtrian.Dungeon.Gather;
using LibEtrian.Item;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Shared;
using Shared.Inserts;

namespace GatherInsert.Processors;

public class EO4Processor(string dbPath, Config gameConfig) : Processor(dbPath, gameConfig)
{
  private static readonly ILogger Logger = Program.LoggerFactory.CreateLogger<EO4Processor>();

  private readonly string DbPath = dbPath;

  private readonly Config GameConfig = gameConfig;

  private readonly List<GatherPointV2> GatherPoints = TableBuilder.BuildTable<GatherPointV2>(
    Path.Combine(gameConfig.GameDataRoot, "Dungeon", "itemPoint.tbl"));

  private readonly List<UnlockEntryV2> EquipUnlocks = TableBuilder.BuildTable<UnlockEntryV2>(
    Path.Combine(gameConfig.GameDataRoot, "Item", "equipitemcompound.tbl"));

  private readonly List<UnlockEntryV2> UseUnlocks = TableBuilder.BuildTable<UnlockEntryV2>(
    Path.Combine(gameConfig.GameDataRoot, "Item", "useitemcompound.tbl"));

  private Dictionary<S32, ItemInsert> EquipInserts = null!;
  private Dictionary<S32, UnlockInsert> EquipUnlockInserts = null!;
  private Dictionary<S32, ItemInsert> UseInserts = null!;
  private Dictionary<S32, UnlockInsert> UseUnlockInserts = null!;

  public override void Process()
  {
    // Database setup.
    using var connection = new SqliteConnection($"Data Source={DbPath}");
    connection.Open();
    LoadCachedInserts(connection);
    var debug = GatherPoints
      .Select(GetGatherPointStrings);
    using var output = new StreamWriter(new FileStream("C:/Users/Realga/Desktop/Debug.txt", FileMode.Create));
    foreach (var point in debug)
    {
      foreach (var set in point)
      {
        output.WriteLine($"<div class=\"quote gather\">{set}</div>");
      }
    }
    connection.Close();
  }

  private void LoadCachedInserts(SqliteConnection connection)
  {
    var sqlQuery = "SELECT * FROM EquipItems";
    EquipInserts = connection.Query<ItemInsert>(sqlQuery)
      .Select(ii => new { ii.ItemId, ii })
      .ToDictionary(ii => ii.ItemId, ii => ii.ii);
    sqlQuery = "SELECT * FROM EquipUnlock";
    EquipUnlockInserts = connection.Query<UnlockInsert>(sqlQuery)
      .Select(ui => new { ui.ItemId, ui })
      .ToDictionary(ui => ui.ItemId, ui => ui.ui);
    sqlQuery = "SELECT * FROM UseItems";
    UseInserts = connection.Query<ItemInsert>(sqlQuery)
      .Select(ii => new { ii.ItemId, ii })
      .ToDictionary(ii => ii.ItemId, ii => ii.ii);
    sqlQuery = "SELECT * FROM UseUnlock";
    UseUnlockInserts = connection.Query<UnlockInsert>(sqlQuery)
      .Select(ui => new { ui.ItemId, ui })
      .ToDictionary(ui => ui.ItemId, ui => ui.ui);
  }

  private List<Shared.Inserts.GatherInsert> GetGatherPointStrings(GatherPointV2 gatherPoint)
  {
    return gatherPoint.Sets
      .Select((s, i) =>
        new Shared.Inserts.GatherInsert(gatherPoint.InternalId,
          gatherPoint.X.ToString(),
          gatherPoint.Y.ToString(),
          i,
          $"(ul)" +
          $"(li)Attempts Per Day: {gatherPoint.AttemptsPerDay}(/li)" +
          $"{GetGatherPointSetString(s)}" +
          $"(/ul)"))
      .ToList();
  }

  private string GetGatherPointSetString(GatherPointV2Set set)
  {
    List<Drop> drops =
    [
      new()
      {
        ItemId = (U16)set.ItemIds[0],
        Chance = (U16)set.Item1Chance
      },
      new()
      {
        ItemId = (U16)set.ItemIds[1],
        Chance = (U16)set.Item2Chance
      }
    ];
    return DropWriteupFormatter.GetDropWriteups(
      drops.Where(d => d.Chance != 0),
      EquipUnlocks,
      UseUnlocks,
      EquipInserts,
      UseInserts,
      EquipUnlockInserts,
      UseUnlockInserts,
      null);
  }
}