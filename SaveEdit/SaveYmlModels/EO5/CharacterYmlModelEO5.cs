using LibEtrian.Save.EO5;

namespace SaveEdit.SaveYmlModels.EO5;

public class CharacterYmlModelEO5
{
  public string Name { get; init; }
  public string ClassName { get; init; }
  public S32 Race { get; init; }
  public S32 Class { get; init; }
  public S32 Level { get; init; }
  public S32 Exp { get; init; }
  public S32 AvailableSp { get; init; }
  public S32 CurrentHp { get; init; }
  public S32 CurrentTp { get; init; }
  public List<EquipmentYmlModelEO5> Equipment { get; init; }
  public Dictionary<string, S32> ClassSkillLevels { get; init; }
  public Dictionary<string, S32> RaceSkillLevels { get; init; }

  public CharacterYmlModelEO5()
  {
  }

  public CharacterYmlModelEO5(
    CharacterEO5 character,
    List<string> playerSkillNames,
    List<string> raceSkillNames,
    List<string> equipItemNames)
  {
    Name = character.Name;
    ClassName = character.ClassName;
    Race = character.Race;
    Class = character.Class;
    Level = character.Level;
    Exp = character.Exp;
    AvailableSp = character.AvailableSp;
    CurrentHp = character.CurrentHp;
    CurrentTp = character.CurrentTp;
    Equipment = character.Equipment
      .Select(eq => new EquipmentYmlModelEO5(eq, equipItemNames))
      .ToList();
    ClassSkillLevels = GetClassSkillLevelsDict(character, playerSkillNames);
    RaceSkillLevels = GetRaceSkillLevelsDict(character, raceSkillNames);
  }

  private Dictionary<string, S32> GetClassSkillLevelsDict(CharacterEO5 character, List<string> playerSkillNames)
  {
    var classSkillTakeAmount = Class < 10
      ? 10
      : 20;
    return character.ClassSkillLevels
      .Take(classSkillTakeAmount)
      .Select((sl, i) =>
      {
        var skillOffset = S32.IsEvenInteger(Class) || i < 10 || Class < 10
          ? 0
          : 10;
        var baseClass = Class;
        if (Class >= 10)
        {
          baseClass = S32.IsEvenInteger(Class)
            ? (Class - 10) / 2
            : (Class - 11) / 2;
        }
        var skillIndex = 2 + (baseClass * 30) + skillOffset + i;
        return ($"{playerSkillNames[skillIndex]} ({skillIndex:D3})", sl);
      })
      .ToDictionary(slt => slt.Item1.Replace("’", "'"), slt => (S32)slt.sl);
  }

  private Dictionary<string, S32> GetRaceSkillLevelsDict(CharacterEO5 character, List<string> raceSkillNames)
  {
    return character.RaceSkillLevels
      .Take(24)
      .Select((sl, i) =>
      {
        var skillIndex = 1 + (character.Race * 24) + i;
        return ($"{raceSkillNames[skillIndex]} ({skillIndex:D3})", sl, i);
      })
      // Filter out the innately-known union skills.
      .Where(slt => slt.i is < 15 or > 18)
      .ToDictionary(slt => slt.Item1.Replace("’", "'"), slt => (S32)slt.sl);
  }
}