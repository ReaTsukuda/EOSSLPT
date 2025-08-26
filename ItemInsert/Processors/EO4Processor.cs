using System.Collections;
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

  private Table UseItemNames = new Table(
    Path.Combine(gameConfig.GameDataRoot, "Item", "useitemnametable.tbl"));
  private Table EquipItemNames = new Table(
    Path.Combine(gameConfig.GameDataRoot, "Item", "equipitemnametable.tbl"));
  private List<string> UseItemExplain = File.ReadAllLines(
    Path.Combine(gameConfig.SslptDataRoot, "UseItemExplain.txt")).ToList();

  private const S32 IsGoldBit = 8;
  private const S32 ForceBagIconBit = 25;

  public override void Process()
  {
    var itemsWithMetadata = UseItems
      .Select((ui, i) => (ui, i))
      // .Where(uit => uit.ui.Unk1 != 0x00)
      .Select(uit =>
      {
        var name = uit.i <= UseItemNames.Count
          ? UseItemNames[uit.i]
          : $"Item {uit.i}";
        var explain = uit.i <= UseItemExplain.Count && UseItemExplain[uit.i] != name
          ? UseItemExplain[uit.i]
          : string.Empty;
        return (name, uit.ui, explain);
      });
    
    var nop = 0;
  }
}