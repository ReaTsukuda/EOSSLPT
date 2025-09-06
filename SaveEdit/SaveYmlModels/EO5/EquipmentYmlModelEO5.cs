using LibEtrian.Save.EO5;

namespace SaveEdit.SaveYmlModels.EO5;

public class EquipmentYmlModelEO5
{
  public string Id { get; init; }
  public S32 Rank { get; init; }
  
  public EquipmentYmlModelEO5() { }

  public EquipmentYmlModelEO5(ItemEO5 equipment, List<string> equipItemNames)
  {
    Id = $"{equipItemNames[equipment.ItemId]} ({equipment.ItemId:D3})";
    Rank = equipment.Rank;
  }
}