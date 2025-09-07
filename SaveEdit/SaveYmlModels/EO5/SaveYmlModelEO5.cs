using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using LibEtrian;
using LibEtrian.Item;
using LibEtrian.Save.EO5;
using LibEtrian.Text.Types;
using Microsoft.Extensions.Logging;
using Shared;

namespace SaveEdit.SaveYmlModels.EO5;

public partial class SaveYmlModelEO5
{
  private static ILogger Logger = Program.LoggerFactory.CreateLogger<SaveYmlModelEO5>();
  
  [GeneratedRegex(@"\([0-9]*?\)")]
  public static partial Regex IdInParenthesesRegex(); 
  
  public GlobalNamesYmlModelEO5 GlobalNames { get; init; }
  public S32 Ental { get; init; }
  public S32 Day { get; init; }
  public S32 Hour { get; init; }
  public S32 Minute { get; init; }
  public List<CharacterYmlModelEO5> Characters { get; init; }
  public List<string> Inventory { get; init; }
  public Dictionary<string, S32> ShopStock { get; init; }

  private List<UseItem> UseItems;
  private Table EquipItemNames;
  private Table UseItemNames;
  private List<string> GlobalItemNames;
  private Table PlayerSkillNames;
  private Table RaceSkillNames;

  private const S32 CharacterExistsBit = 0;
  private const S32 UseItemIsMaterialBit = 18;
  
  public SaveYmlModelEO5() { }

  public SaveYmlModelEO5(Config gameConfig, SaveEO5 save)
  {
    LoadGameData(gameConfig);
    // Actually processing data from the save.
    GlobalNames = new GlobalNamesYmlModelEO5(save);
    Ental = save.Ental;
    Day = save.Day;
    Hour = save.Hour;
    Minute = save.Minute;
    Characters = save.Characters
      .Select((ch, i) => (ch, i))
      .Where(cht => cht.ch.Status.IsBitSet(CharacterExistsBit))
      .Select(cht => new CharacterYmlModelEO5(
        cht.ch, 
        cht.i, 
        PlayerSkillNames, 
        RaceSkillNames, 
        EquipItemNames))
      .ToList();
    Inventory = save.Inventory
      .Where(it => it.ItemId != 0)
      .Select(it => $"{GlobalItemNames[it.ItemId]}")
      .ToList();
    ShopStock = UseItems
      .Select((ui, i) => (UseItemNames[i], i, ui))
      .Where(uit => uit.ui.Flags.IsBitSet(UseItemIsMaterialBit))
      .ToDictionary(uit => $"{uit.Item1}", uit => (S32)save.ShopStock[uit.i]);
  }

  private void LoadGameData(Config gameConfig)
  {
    UseItems = TableBuilder.BuildTable<UseItem>(
      Path.Combine(gameConfig.GameDataRoot, "Item", "useitemtable.tbl"));
    EquipItemNames = new Table(
      Path.Combine(gameConfig.GameDataRoot, "Item", "equipitemnametable.tbl"));
    UseItemNames = new Table(
      Path.Combine(gameConfig.GameDataRoot, "Item", "useitemnametable.tbl"));
    GlobalItemNames = new GlobalNameTable(new Dictionary<string, string>
    {
      { GlobalNameTable.EquipItemNameKey, Path.Combine(gameConfig.GameDataRoot, "Item", "equipitemnametable.tbl") },
      { GlobalNameTable.UseItemNameKey, Path.Combine(gameConfig.GameDataRoot, "Item", "useitemnametable.tbl") },
      { GlobalNameTable.FoodItemNameKey, Path.Combine(gameConfig.GameDataRoot, "Item", "fooditemname.tbl") },
    }, Games.EO5);
    PlayerSkillNames = new Table(
      Path.Combine(gameConfig.GameDataRoot, "Skill", "playerskillnametable.tbl"));
    RaceSkillNames = new Table(
      Path.Combine(gameConfig.GameDataRoot, "Skill", "raceskillnametable.tbl"));
  }

  public void ApplyToSave(Config gameConfig, SaveEO5 save)
  {
    LoadGameData(gameConfig);
    save.Ental = Ental;
    save.Day = Day;
    save.Hour = (U8)Hour;
    save.Minute = (U8)Minute;
    Characters.ForEach(ch => ch.ApplyToCharacter(save.Characters[ch.Index], EquipItemNames));
    for (var i = 0; i < save.Inventory.Length; i += 1)
    {
      if (i >= Inventory.Count)
      {
        save.Inventory[i] = new ItemEO5([0, 0, 0, 0]);
        continue;
      }
      var itemId = GlobalItemNames.IndexOf(Inventory.ElementAtOrDefault(i)!) == -1
        ? 0
        : GlobalItemNames.IndexOf(Inventory.ElementAtOrDefault(i)!);
      if (itemId == 0)
      {
        Logger.LogWarning($"Couldn't match {Inventory.ElementAtOrDefault(i)!} to an item name, ignoring.");
      }
      save.Inventory[i] = new ItemEO5(
        BitConverter.GetBytes((U16)itemId).Concat([(U8)0, (U8)0]).ToArray());
    }
    ShopStock
      .ToList()
      .ForEach(kvp =>
      {
        var useItemId = UseItemNames.IndexOf(kvp.Key);
        save.ShopStock[useItemId] = (U8)kvp.Value;
      });
    save.GuildName = GlobalNames.GuildName;
    save.HoundName = GlobalNames.HoundName;
    save.HawkName = GlobalNames.HawkName;
  }
}