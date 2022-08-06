namespace EOSSLPT.EO5GameData;

public class EnemyData
{
  private static readonly int UseItemOffset = 924;
  
  public int Level { get; }
  private int InternalId { get; }
  public int Exp { get; }
  private int Flags { get; }
  public bool BindAccumulativeResistanceDisabled => Util.IsBitSet(Flags, 5);
  public bool StartsBattleAsleep => Util.IsBitSet(Flags, 10);
  public bool EndsBattleWhenKilled => Util.IsBitSet(Flags, 13);
  private int LocationId { get; }
  public int Hp { get; }
  private int Unknown { get; }
  public int Str { get; }
  public int Vit { get; }
  public int Agi { get; }
  public int Luc { get; }
  public int Int { get; }
  public int Wis { get; }
  private int AttackType { get; }
  private int BaseAccuracy { get; }
  public int Cut { get; }
  public int Bash { get; }
  public int Stab { get; }
  public int Fire { get; }
  public int Ice { get; }
  public int Volt { get; }
  public int Death { get; }
  public int Petrify { get; }
  public int Sleep { get; }
  public int Panic { get; }
  // Plague omitted.
  public int Poison { get; }
  public int Blind { get; }
  public int Curse { get; }
  public int Paralysis { get; }
  public int Stun { get; }
  public int Head { get; }
  public int Arms { get; }
  public int Legs { get; }
  public int Almighty { get; }
  public List<Drop> Drops { get; } = new List<Drop>();

  public int LethalResistanceLevel
  {
    get
    {
      if (Util.IsBitSet(Death, 12)) { return 1; }
      if (Util.IsBitSet(Death, 13)) { return 2; }
      if (Util.IsBitSet(Death, 14)) { return 3; }
      if (Util.IsBitSet(Death, 15)) { return 4; }
      return 0;
    }
  }

  public EnemyData(BinaryReader reader)
  {
    Level = reader.ReadUInt16();
    InternalId = reader.ReadUInt16();
    Exp = reader.ReadInt32();
    Flags = reader.ReadInt32();
    LocationId = reader.ReadInt32();
    Hp = reader.ReadInt32();
    Unknown = reader.ReadInt32();
    Str = reader.ReadUInt16();
    Vit = reader.ReadUInt16();
    Agi = reader.ReadUInt16();
    Luc = reader.ReadUInt16();
    Int = reader.ReadUInt16();
    Wis = reader.ReadUInt16();
    AttackType = reader.ReadUInt16();
    BaseAccuracy = reader.ReadUInt16();
    Cut = reader.ReadUInt16();
    Bash = reader.ReadUInt16();
    Stab = reader.ReadUInt16();
    Fire = reader.ReadUInt16();
    Ice = reader.ReadUInt16();
    Volt = reader.ReadUInt16();
    Death = reader.ReadUInt16();
    Petrify = reader.ReadUInt16();
    Sleep = reader.ReadUInt16();
    Panic = reader.ReadUInt16();
    reader.ReadUInt16();
    Poison = reader.ReadUInt16();
    Blind = reader.ReadUInt16();
    Curse = reader.ReadUInt16();
    Paralysis = reader.ReadUInt16();
    Stun = reader.ReadUInt16();
    Head = reader.ReadUInt16();
    Arms = reader.ReadUInt16();
    Legs = reader.ReadUInt16();
    Almighty = reader.ReadUInt16();
    reader.ReadUInt16(); // Fear
    for (int i = 0; i < 2; i += 1)
    {
      var dropCandidate = new Drop(reader, false);
      if (dropCandidate.UseItemId >= 0)
      {
        Drops.Add(dropCandidate);
      }
    }
    var drop3Candidate = new Drop(reader, true);
    if (drop3Candidate.UseItemId >= 0)
    {
      Drops.Add(drop3Candidate);
    }
    reader.ReadUInt16();
  }

  public class Drop
  {
    public int UseItemId { get; }
    public int Chance { get; }
    private uint ConditionBitfield;
    public bool IsConditional => ConditionBitfield != 0;
    public string DropCondition => DropConditionStrings[ConditionBitfield];

    private static readonly Dictionary<uint, string> DropConditionStrings = new()
    {
      { 0x0400, "Obtained by killing the enemy with (u)non-elemental damage(/u)." },
      { 0x0800, "Obtained by killing the enemy with (u)cut damage(/u)." },
      { 0x0A00, "Obtained by killing the enemy with (u)stab damage(/u)." },
      { 0x0C00, "Obtained by killing the enemy with (u)bash damage(/u)." },
      { 0x0E00, "Obtained by killing the enemy with (u)fire damage(/u)." },
      { 0x1000, "Obtained by killing the enemy with (u)ice damage(/u)." },
      { 0x1200, "Obtained by killing the enemy with (u)volt damage(/u)." },
      { 0x1400, "Obtained by killing the enemy while they are (u)afflicted with poison(/u)." },
      { 0x1600, "Obtained by killing the enemy with (u)poison damage(/u)." },
      { 0x1800, "Obtained by killing the enemy while they are (u)afflicted with paralysis(/u)." },
      { 0x1A00, "Obtained by killing the enemy while they are (u)afflicted with blind(/u)." },
      { 0x1C00, "Obtained by killing the enemy while they are (u)afflicted with panic(/u)." },
      { 0x2000, "Obtained by killing the enemy with (u)curse damage(/u)." },
      { 0x2200, "Obtained by killing the enemy while they are (u)afflicted with sleep(/u)." },
      { 0x2600, "Obtained by killing the enemy while they are (u)afflicted with petrification(/u)." },
      { 0x2800, "Obtained by (u)instantly killing(/u) the enemy." },
      { 0x2A00, "Obtained by killing the enemy while their (u)head is bound(/u)." },
      { 0x2C00, "Obtained by killing the enemy while their (u)arms are bound(/u)." },
      { 0x2E00, "Obtained by killing the enemy while their (u)legs are bound(/u)." },
      { 0x3000, "Obtained by killing the enemy while they are (u)fully bound(/u)." },
      { 0x3201, "Obtained by killing the enemy (u)on the first turn(/u)." },
      { 0x3205, "Obtained by killing the enemy (u)within the first five turns(/u)." },
      { 0x3C00, "Obtained if the conditional drop was not obtained." },
      { 0x5000, "Obtained by killing the enemy (u)with physical damage(/u)." },
      { 0x5200, "Obtained by killing the enemy with (u)elemental damage(/u)." },
      { 0x5400, "Obtained by killing the enemy while (u)any of their body parts are bound(/u)." },
      { 0x5600, "Obtained if Zombie Dragon kills itself with (u)Explosion(/u)." },
    };

    public Drop(BinaryReader reader, bool longDrop3Condition)
    {
      UseItemId = reader.ReadUInt16() - UseItemOffset;
      Chance = reader.ReadUInt16();
      ConditionBitfield = longDrop3Condition ? reader.ReadUInt32() : reader.ReadUInt16();
    }
  }
}
