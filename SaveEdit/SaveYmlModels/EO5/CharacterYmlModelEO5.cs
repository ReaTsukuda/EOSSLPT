using LibEtrian.Save.EO5;
using Microsoft.Extensions.Logging;
using SaveEdit.Processors;

namespace SaveEdit.SaveYmlModels.EO5;

public class CharacterYmlModelEO5
{
  private static ILogger Logger = Program.LoggerFactory.CreateLogger<CharacterYmlModelEO5>();
  
  public S32 Index { get; init; }
  public string Name { get; init; }
  public bool InParty { get; init; }
  public string ClassName { get; init; }
  public S32 Race { get; init; }
  public S32 Class { get; init; }
  public S32 Level { get; set; }
  public S32 Exp { get; set; }
  public S32 AvailableSp { get; set; }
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
    S32 index,
    List<string> playerSkillNames,
    List<string> raceSkillNames,
    List<string> equipItemNames,
    bool maxVitals)
  {
    Index = index;
    Name = character.Name;
    InParty = (character.Status & 2) == 2;
    ClassName = character.ClassName;
    Race = character.Race;
    Class = character.Class;
    Level = character.Level;
    Exp = character.Exp;
    AvailableSp = character.AvailableSp;
    if (maxVitals)
    {
      CurrentHp = character.StatBlocks[5].MaxHp;
      CurrentTp = character.StatBlocks[5].MaxTp;
    }
    else
    {
      CurrentHp = character.CurrentHp;
      CurrentTp = character.CurrentTp;
    }
    Equipment = character.Equipment
      .Select(eq => new EquipmentYmlModelEO5(eq, equipItemNames))
      .ToList();
    ClassSkillLevels = GetClassSkillLevelsDict(character, playerSkillNames);
    RaceSkillLevels = GetRaceSkillLevelsDict(character, raceSkillNames);
  }

  public void ApplyToCharacter(CharacterEO5 character, List<string> equipItemNames, bool maxVitals)
  {
    character.Name = Name;
    character.ClassName = ClassName;
    character.Race = (U8)Race;
    character.Class = (U8)Class;
    character.Level = (U8)Level;
    character.Exp = Exp;
    character.AvailableSp = (U8)AvailableSp;
    if (maxVitals)
    {
      character.CurrentHp = (S16)character.StatBlocks[5].MaxHp;
      character.CurrentTp = (S16)character.StatBlocks[5].MaxTp;
    }
    else
    {
      character.CurrentHp = (S16)CurrentHp;
      character.CurrentTp = (S16)CurrentTp;
    }
    character.Equipment.Clear();
    character.Equipment.AddRange(Equipment
      .Select(eqm => eqm.ToItemEO5(equipItemNames)));
    ClassSkillLevels
      .Select(((kvp, i) => (kvp, i)))
      .ToList()
      .ForEach(kvpt => character.ClassSkillLevels[kvpt.i] = (U8)kvpt.kvp.Value);
    RaceSkillLevels
      .Select(((kvp, i) => (kvp, i)))
      .ToList()
      .ForEach(kvpt =>
      {
        // Account for skipping over the universal union skills.
        var realSkillIndex = kvpt.i > 14
          ? kvpt.i + 4
          : kvpt.i;
        character.RaceSkillLevels[realSkillIndex] = (U8)kvpt.kvp.Value;
      });
  }

  private Dictionary<string, S32> GetClassSkillLevelsDict(CharacterEO5 character, List<string> playerSkillNames)
  {
    // Base classes only have 10 skills, so account for that.
    var classSkillTakeAmount = Class < 10
      ? 10
      : 20;
    return character.ClassSkillLevels
      .Take(classSkillTakeAmount)
      .Select((sl, i) =>
      {
        // The below math is for figuring out at what offset a given class's skills start at. If we're dealing with a
        // class's second specialization, then the spec's skills start at 20 after the base class's skills. If we're
        // dealing with a class's first specialization, then the offset is just 10.
        var skillOffset = S32.IsEvenInteger(Class) || i < 10 || Class < 10
          ? 0
          : 10;
        var baseClass = Class;
        // Classes with an ID over 10 are specializations, so we have to actually perform logic to figure out what the
        // base class for the spec class is.
        if (Class >= 10)
        {
          baseClass = S32.IsEvenInteger(Class)
            ? (Class - 10) / 2
            : (Class - 11) / 2;
        }
        // There's an initial offset of 2 to skip over the dummy skill, followed by Attack.
        var skillIndex = 2 + (baseClass * 30) + skillOffset + i;
        return ($"{playerSkillNames[skillIndex]}", sl);
      })
      .ToDictionary(slt => slt.Item1, slt => (S32)slt.sl);
  }

  private Dictionary<string, S32> GetRaceSkillLevelsDict(CharacterEO5 character, List<string> raceSkillNames)
  {
    // The logic for setting race skills is much simpler than class skills, since race skills 
    return character.RaceSkillLevels
      .Take(24)
      .Select((sl, i) =>
      {
        var skillIndex = 1 + (character.Race * 24) + i;
        return ($"{raceSkillNames[skillIndex]}", sl, i);
      })
      // Filter out the innately-known union skills.
      .Where(slt => slt.i is < 15 or > 18)
      .ToDictionary(slt => slt.Item1, slt => (S32)slt.sl);
  }
}