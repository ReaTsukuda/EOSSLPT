using LibEtrian.Save.EO5;

namespace SaveEdit.SaveYmlModels.EO5;

public class GlobalNamesYmlModelEO5
{
  public string GuildName { get; init; }
  public string HoundName { get; init; }
  public string HawkName { get; init; }

  public GlobalNamesYmlModelEO5()
  {
  }

  public GlobalNamesYmlModelEO5(SaveEO5 save)
  {
    GuildName = save.GuildName;
    HoundName = save.HoundName;
    HawkName = save.HawkName;
  }
}