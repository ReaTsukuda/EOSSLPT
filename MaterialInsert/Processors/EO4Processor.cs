using LibEtrian;
using LibEtrian.Common;
using LibEtrian.Dungeon.Gather;
using LibEtrian.Enemy.EnemyData;
using Microsoft.Extensions.Logging;
using Shared;
using UnlockInsert.Processors;

namespace MaterialInsert.Processors;

public class EO4Processor(string dbPath, Config gameConfig) : Processor(dbPath, gameConfig)
{
  private static ILogger Logger = Program.LoggerFactory.CreateLogger<EO4Processor>();
  
  private string DbPath = dbPath;

  private List<EnemyDataV1> Enemies = TableBuilder.BuildTable<EnemyDataV1>(
    Path.Combine(gameConfig.GameDataRoot, "Monster", "Table", "enemydata.tbl"));

  private List<GatherPointV2> GatherPoints = TableBuilder.BuildTable<GatherPointV2>(
    Path.Combine(gameConfig.GameDataRoot, "Dungeon", "itemPoint.tbl"));

  public override void Process()
  {
    GetMaterialInserts();
  }

  private List<(S32 ItemId, List<string> WriteupLines)> GetMaterialInserts()
  {
    List<Drop> enemyDrops = [];
    Enemies.ForEach(e => enemyDrops.AddRange(
      e.Drops.Where(d => d.ItemId != 0 && d.Chance != 0)));
    List<(S32 ItemId, S32 Chance)> gatherMaterials = [];
  }
}