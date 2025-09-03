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

public class EO5Processor(string dbPath, Config gameConfig) : Processor(dbPath, gameConfig)
{
  private static readonly ILogger Logger = Program.LoggerFactory.CreateLogger<EO5Processor>();

  private readonly string DbPath = dbPath;

  private readonly Config GameConfig = gameConfig;

  private readonly List<GatherPointV5> GatherPoints = TableBuilder.BuildTable<GatherPointV5>(
    Path.Combine(gameConfig.GameDataRoot, "Dungeon", "itemPoint.tbl"));

  private readonly List<UnlockEntryV2> EquipUnlocks = TableBuilder.BuildTable<UnlockEntryV2>(
    Path.Combine(gameConfig.GameDataRoot, "Item", "equipitemcompound.tbl"));

  private readonly List<UnlockEntryV2> UseUnlocks = TableBuilder.BuildTable<UnlockEntryV2>(
    Path.Combine(gameConfig.GameDataRoot, "Item", "useitemcompound.tbl"));

  private Dictionary<S32, ItemInsert> EquipInserts = null!;
  private Dictionary<S32, UnlockInsert> EquipUnlockInserts = null!;
  private Dictionary<S32, ItemInsert> UseInserts = null!;
  private Dictionary<S32, UnlockInsert> UseUnlockInserts = null!;

  private static readonly Dictionary<S32, string> GatherPointTypeStrings = new()
  {
    { 0, "Chop" },
    { 1, "Mine" },
    { 2, "Take"}
  };

  public override void Process()
  {
    // Database setup.
    using var connection = new SqliteConnection($"Data Source={DbPath}");
    connection.Open();
    Logger.LogInformation("Loading inserts from database.");
    LoadCachedInserts(connection);
    var gatherInsertsByPoint = GatherPoints
      .Where(gp => gp.Type <= 2)
      .Select(GetGatherPointStrings);
    // Enemy insert transaction. Clear tables first.
    Logger.LogInformation("Creating gather insert transaction.");
    var command = connection.CreateCommand();
    command.CommandText = "DELETE FROM GatherInserts;";
    command.ExecuteNonQuery();
    command = connection.CreateCommand();
    command.CommandText = "BEGIN";
    command.ExecuteNonQuery();
    foreach (var point in gatherInsertsByPoint)
    {
      foreach (var set in point)
      {
        command = connection.CreateCommand();
        command.CommandText = "INSERT INTO GatherInserts Values ($PointId, $Floor, $XSector, $YSector, $SetId, $Text)";
        command.Parameters.AddWithValue("$PointId", set.PointId);
        command.Parameters.AddWithValue("$Floor", set.Floor);
        command.Parameters.AddWithValue("$XSector", set.XSector);
        command.Parameters.AddWithValue("$YSector", set.YSector);
        command.Parameters.AddWithValue("$SetId", set.SetId);
        command.Parameters.AddWithValue("$Text", set.Text);
        command.ExecuteNonQuery();
      }
    }
    command = connection.CreateCommand();
    command.CommandText = "END";
    command.ExecuteNonQuery();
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

  private List<Shared.Inserts.GatherInsert> GetGatherPointStrings(GatherPointV5 gatherPoint)
  {
    return gatherPoint.Sets
      .Select((s, i) =>
        new Shared.Inserts.GatherInsert(
          gatherPoint.InternalId,
          gatherPoint.Floor,
          CoordToSector.X(gatherPoint.X),
          CoordToSector.Y(gatherPoint.Y),
          i,
          $"(b)(u){gatherPoint.Floor}F {CoordToSector.Y(gatherPoint.Y)}{CoordToSector.X(gatherPoint.X)} " +
          $"{GatherPointTypeStrings[gatherPoint.Type]} Point(/u)(/b)\n" +
          $"(ul)" +
          $"(li)Ambush Chance: {s.AmbushChance}%(/li)" +
          $"{GetGatherPointSetString(s)}" +
          $"(/ul)"))
      .ToList();
  }

  private string GetGatherPointSetString(GatherPointV5Set set)
  {
    List<Drop> drops =
    [
      new()
      {
        ItemId = (U16)set.ItemIds[2],
        Chance = (U16)set.Item3Chance
      },
      new()
      {
        ItemId = (U16)set.ItemIds[1],
        Chance = (U16)set.Item2Chance
      },
      new()
      {
        ItemId = (U16)set.ItemIds[0],
        Chance = (U16)set.Item1Chance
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