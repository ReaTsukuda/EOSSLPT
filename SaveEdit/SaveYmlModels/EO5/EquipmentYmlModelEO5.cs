using LibEtrian.Save.EO5;
using Microsoft.Extensions.Logging;

namespace SaveEdit.SaveYmlModels.EO5;

public class EquipmentYmlModelEO5
{
  private static ILogger Logger = Program.LoggerFactory.CreateLogger<EquipmentYmlModelEO5>();
  
  public string Id { get; init; }
  public S32 Rank { get; init; }
  
  public EquipmentYmlModelEO5() { }

  public EquipmentYmlModelEO5(ItemEO5 equipment, List<string> equipItemNames)
  {
    Id = $"{equipItemNames[equipment.ItemId]} ({equipment.ItemId:D3})";
    Rank = equipment.Rank;
  }

  public ItemEO5 ToItemEO5(List<string> equipItemNames)
  {
    // Gets the item name without the ID.
    var cleanItemName = Id.Split(" (")[0].Replace(" (", string.Empty);
    // Checks to see which items have that name. Ambiguities and failed matches will fall back to the ID in the 
    // property name.
    var matchingNames = equipItemNames.Select((ein, i) => (ein, i))
      .Where(eint => eint.ein == cleanItemName)
      .ToList();
    if (matchingNames.Count > 1 && cleanItemName != "Dummy")
    {
      Logger.LogWarning($"Ambiguous item name {cleanItemName}, falling back to numeric ID in YML definition.");
    }
    else if (matchingNames.Count == 0)
    {
      Logger.LogWarning($"Unable to match {cleanItemName} to any known equipment, " + $"falling back to numeric ID in YML definition.");
    }
    var equipItemId = matchingNames.Count > 1
      ? U16.Parse(SaveYmlModelEO5.IdInParenthesesRegex()
        .Match(Id)
        .Value.Replace("(", string.Empty)
        .Replace(")", string.Empty))
      : matchingNames[0].i;
    return new ItemEO5(BitConverter.GetBytes((U16)equipItemId)
      .Concat(BitConverter.GetBytes((U16)Rank))
      .ToArray());
  }
}