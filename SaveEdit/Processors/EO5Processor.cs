using LibEtrian.Text.Types;
using Microsoft.Extensions.Logging;
using Shared;
using UnlockInsert.Processors;

namespace SaveEdit.Processors;

public class EO5Processor(Config gameConfig) : Processor(gameConfig)
{
  private static ILogger Logger = Program.LoggerFactory.CreateLogger<EO5Processor>();
  
  private readonly Table EquipItemNames = new(
    Path.Combine(gameConfig.GameDataRoot, "Item", "equipitemnametable.tbl"));

  private readonly Table UseItemNames = new(
    Path.Combine(gameConfig.GameDataRoot, "Item", "useitemnametable.tbl"));

  public override void Save(string saveName)
  {
  }

  public override void Restore(string saveName)
  {
  }
}