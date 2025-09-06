using LibEtrian;
using LibEtrian.Item;
using LibEtrian.Save.EO5;
using LibEtrian.Text.Types;
using Shared;

namespace SaveEdit.SaveYmlModels.EO5;

public class SaveYmlModelEO5
{
  public GlobalNamesYmlModelEO5 GlobalNames;
  public S32 Ental;
  public S32 Day;
  public S32 Hour;
  public S32 Minute;
  public List<CharacterYmlModelEO5> Characters;
  public Dictionary<string, S32> ShopStock;

  private readonly List<UseItem> UseItems;
  private readonly Table EquipItemNames;
  private readonly Table UseItemNames;
  private readonly Table PlayerSkillNames;
  private readonly Table RaceSkillNames;

  private const S32 CharacterExistsBit = 0;
  private const S32 UseItemIsMaterialBit = 18;
  
  public SaveYmlModelEO5() { }

  public SaveYmlModelEO5(Config gameConfig, SaveEO5 save)
  {
    // Loading tables and names.
    UseItems = TableBuilder.BuildTable<UseItem>(
      Path.Combine(gameConfig.GameDataRoot, "Item", "useitemtable.tbl"));
    EquipItemNames = new Table(
      Path.Combine(gameConfig.GameDataRoot, "Item", "equipitemnametable.tbl"));
    UseItemNames = new Table(
      Path.Combine(gameConfig.GameDataRoot, "Item", "useitemnametable.tbl"));
    PlayerSkillNames = new Table(
      Path.Combine(gameConfig.GameDataRoot, "Skill", "playerskillnametable.tbl"));
    RaceSkillNames = new Table(
      Path.Combine(gameConfig.GameDataRoot, "Skill", "raceskillnametable.tbl"));
    // Actually processing data from the save.
    GlobalNames = new GlobalNamesYmlModelEO5(save);
    Ental = save.Ental;
    Day = save.Day;
    Hour = save.Hour;
    Minute = save.Minute;
    Characters = save.Characters
      .Where(ch => ch.Status.IsBitSet(CharacterExistsBit))
      .Select(ch => new CharacterYmlModelEO5(ch, PlayerSkillNames, RaceSkillNames, EquipItemNames))
      .ToList();
    ShopStock = UseItems
      .Select((ui, i) => (UseItemNames[i], i, ui))
      .Where(uit => uit.ui.Flags.IsBitSet(UseItemIsMaterialBit))
      .ToDictionary(uit => $"{uit.Item1} ({uit.i:D3})", uit => (S32)save.ShopStock[uit.i]);
  }
}