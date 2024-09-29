using Newtonsoft.Json;
using System.Runtime.Serialization;
using System.Text;
using System.Text.Json.Serialization;

namespace EOSSLPT.EO5GameData;

public class Save
{
  /// <summary>
  /// 0x0140, int32
  /// </summary>
  public int Ental { get; set; }

  /// <summary>
  /// Each Character is 0x150 in size
  /// Characters start at 0x144
  /// </summary>
  public Character[] Characters = new Character[30];

  public Save() { }

  /// <summary>
  /// Constructor for loading from save data.
  /// </summary>
  public Save(BinaryReader reader)
  {
    reader.BaseStream.Seek(0x140, SeekOrigin.Begin);
    Ental = reader.ReadInt32();
    reader.BaseStream.Seek(0x144, SeekOrigin.Begin);
    for (var ch = 0; ch < 30; ch += 1)
    {
      var characterData = reader.ReadBytes(0x150);
      using var characterReader = new BinaryReader(new MemoryStream(characterData));
      Characters[ch] = new Character(characterReader);
    }
    File.WriteAllText("C:/Users/redma/Desktop/Debug.json", JsonConvert.SerializeObject(this, Formatting.Indented));
  }

  public void ApplyToSaveData(BinaryWriter writer)
  {
    writer.BaseStream.Seek(0x140, SeekOrigin.Begin);
    writer.Write(Ental);
    foreach (var character in Characters)
    {
      character.WriteToSaveData(writer);
    }
  }

  public class Character
  {
    // 0x04: current level, byte
    // 0x06: skill points available, byte
    // 0x08: class
    // 0x10: equipment x4 (equip id, int16; forge level, int16)
    // 0xB0: EXP (int32)
    // 0xB4: name (9 SJIS chars + short null terminator; 0x14 in total)
    // 0xC9: race
    // 0xCA: Basic skills (10 bytes, one per skill rank)
    // 0xD4: Master skills (10 bytes, one per skill rank)
    // 0xDE: Race skills (10 bytes, one per skill rank)
    
    private static Dictionary<int, int> ClassToSkillStart = new()
    {
      { 0, 2 },    // Fencer
      { 1, 32 },   // Dragoon
      { 2, 62 },   // Warlock
      { 3, 92 },   // Rover
      { 4, 122 },  // Masurao
      { 5, 152 },  // Shaman
      { 6, 182 },  // Botanist
      { 7, 212 },  // Pugilist
      { 8, 242 },  // Harbinger
      { 9, 272 },  // Necromancer
      { 10, 12 },  // Fencer: Phantom Duelist
      { 11, 22 },  // Fencer: Chain Duelist
      { 12, 42 },  // Dragoon: Shield Bearer
      { 13, 52 },  // Dragoon: Cannon Bearer
      { 14, 72 },  // Warlock: Omnimancer
      { 15, 82 },  // Warlock: Elemancer
      { 16, 102 }, // Rover: Flying Falcon
      { 17, 112 }, // Rover: Hunting Hound
      { 18, 132 }, // Masurao: Blade Dancer
      { 19, 142 }, // Masurao: Blade Master
      { 20, 162 }, // Shaman: Divine Punisher
      { 21, 172 }, // Shaman: Divine Herald
      { 22, 192 }, // Botanist: Merciful Healer
      { 23, 202 }, // Botanist: Graced Poisoner
      { 24, 222 }, // Pugilist: Barrage Brawler
      { 25, 232 }, // Pugilist: Impact Brawler
      { 26, 252 }, // Harbinger: Deathbringer
      { 27, 262 }, // Harbinger: Deathguard
      { 28, 282 }, // Necromancer: Spirit Evoker
      { 29, 292 }, // Necromancer: Spirit Broker
    };

    private static Dictionary<int, int> RaceToSkillStart = new()
    {
      { 0, 1 },  // Earthlain
      { 1, 25 }, // Celestrian
      { 2, 49 }, // Therian
      { 3, 73 }, // Brouni
    };

    private static Dictionary<int, int> ClassToBaseClasses = new()
    {
      { 0, -1 }, // Fencer
      { 1, -1 }, // Dragoon
      { 2, -1 }, // Warlock
      { 3, -1 }, // Rover
      { 4, -1 }, // Masurao
      { 5, -1 }, // Shaman
      { 6, -1 }, // Botanist
      { 7, -1 }, // Pugilist
      { 8, -1 }, // Harbinger
      { 9, -1 }, // Necromancer
      { 10, 0 }, // Fencer: Phantom Duelist
      { 11, 0 }, // Fencer: Chain Duelist
      { 12, 1 }, // Dragoon: Shield Bearer
      { 13, 1 }, // Dragoon: Cannon Bearer
      { 14, 2 }, // Warlock: Omnimancer
      { 15, 2 }, // Warlock: Elemancer
      { 16, 3 }, // Rover: Flying Falcon
      { 17, 3 }, // Rover: Hunting Hound
      { 18, 4 }, // Masurao: Blade Dancer
      { 19, 4 }, // Masurao: Blade Master
      { 20, 5 }, // Shaman: Divine Punisher
      { 21, 5 }, // Shaman: Divine Herald
      { 22, 6 }, // Botanist: Merciful Healer
      { 23, 6 }, // Botanist: Graced Poisoner
      { 24, 7 }, // Pugilist: Barrage Brawler
      { 25, 7 }, // Pugilist: Impact Brawler
      { 26, 8 }, // Harbinger: Deathbringer
      { 27, 8 }, // Harbinger: Deathguard
      { 28, 9 }, // Necromancer: Spirit Evoker
      { 29, 9 }, // Necromancer: Spirit Broker
    };
    
    public int CurrentLevel { get; init; }
    public int Class { get; init; }
    public int Race { get; init; }
    public int SkillPoints { get; init; }
    public Equipment[] CurrentEquipment = new Equipment[4];
    public int Exp { get; init; }
    public string Name { get; init; }

    public Dictionary<string, int> BasicSkillRanks { get; init; } = new();
    public Dictionary<string, int> MasterSkillRanks { get; init; } = new();
    public Dictionary<string, int> RaceSkillRanks { get; init; } = new();

    public override string ToString() => $"{Name} (Lv{CurrentLevel})";
    
    public Character() { }

    public void WriteToSaveData(BinaryWriter writer)
    {
      writer.BaseStream.Seek(0x4, SeekOrigin.Current);
      writer.Write((byte)CurrentLevel);
      writer.BaseStream.Seek(0x1, SeekOrigin.Current);
      writer.Write((byte)SkillPoints);
      writer.BaseStream.Seek(0x1, SeekOrigin.Current);
      writer.Write((byte)Class);
      writer.BaseStream.Seek(0x7, SeekOrigin.Current);
      foreach (var equipment in CurrentEquipment)
      {
        equipment.WriteToSaveData(writer);
      }
      writer.BaseStream.Seek(0x90, SeekOrigin.Current);
      writer.Write(Exp);
      writer.BaseStream.Seek(0x15, SeekOrigin.Current);
      writer.Write((byte)Race);
      foreach (var skill in BasicSkillRanks)
      {
        writer.Write((byte)skill.Value);
      }
      foreach (var skill in MasterSkillRanks)
      {
        writer.Write((byte)skill.Value);
      }
      foreach (var skill in RaceSkillRanks)
      {
        writer.Write((byte)skill.Value);
      }
      writer.BaseStream.Seek(0x5A, SeekOrigin.Current);
    }

    /// <summary>
    /// Constructor for loading from save data. Reader should be *only* the character's data.
    /// </summary>
    public Character(BinaryReader reader)
    {
      // Assume we're starting from 0x0 of the character block.
      reader.BaseStream.Seek(0x4, SeekOrigin.Begin);
      CurrentLevel = reader.ReadByte();
      reader.BaseStream.Seek(0x6, SeekOrigin.Begin);
      SkillPoints = reader.ReadByte();
      reader.BaseStream.Seek(0x8, SeekOrigin.Begin);
      Class = reader.ReadByte();
      reader.BaseStream.Seek(0x10, SeekOrigin.Begin);
      for (int eq = 0; eq < 4; eq += 1)
      {
        CurrentEquipment[eq] = new Equipment
        {
          Id = reader.ReadInt16(),
          ForgeRank = reader.ReadInt16()
        };
        CurrentEquipment[eq].Name = Program.Names.EquipItem[CurrentEquipment[eq].Id];
      }
      reader.BaseStream.Seek(0xB0, SeekOrigin.Begin);
      Exp = reader.ReadInt32();
      Name = Encoding.GetEncoding(932).GetString(reader.ReadBytes(0x12))
        .Normalize(NormalizationForm.FormKC)
        .Trim()
        .Replace("\0", "");
      reader.BaseStream.Seek(0xC9, SeekOrigin.Begin);
      Race = reader.ReadByte();
      reader.BaseStream.Seek(0xCA, SeekOrigin.Begin);
      var basicSkillRanks = reader.ReadBytes(10);
      reader.BaseStream.Seek(0xD4, SeekOrigin.Begin);
      var masterSkillRanks = reader.ReadBytes(10);
      reader.BaseStream.Seek(0xDE, SeekOrigin.Begin);
      var raceSkillRanks = reader.ReadBytes(24);
      var baseClass = Class > 9 ? ClassToBaseClasses[Class] : Class;
      var basicStart = ClassToSkillStart[baseClass];
      for (var skill = 0; skill < 10; skill += 1) 
      {
        BasicSkillRanks.Add(Program.Names.PlayerSkill[basicStart + skill], basicSkillRanks[skill]);
      }
      if (ClassToBaseClasses[Class] > -1)
      {
        var masterStart = ClassToSkillStart[Class];
        for (var skill = 0; skill < 10; skill += 1)
        {
          MasterSkillRanks.Add(Program.Names.PlayerSkill[masterStart + skill], masterSkillRanks[skill]);
        }
      }
      var raceStart = RaceToSkillStart[Race];
      for (var skill = 0; skill < 24; skill += 1) 
      {
        RaceSkillRanks.Add(Program.Names.RaceSkill[raceStart + skill], raceSkillRanks[skill]);
      }
    }
    
    public class Equipment
    {
      public int Id { get; init; }
      public String Name { get; set; }
      public int ForgeRank { get; init; }

      public void WriteToSaveData(BinaryWriter writer)
      {
        writer.Write((short)Id);
        writer.Write((short)ForgeRank);
      }
    }
  }
}
