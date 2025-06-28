namespace EOSSLPT.EO5GameData;

public class EquipItemTable : List<EquipItemTable.Entry>
{
  public EquipItemTable(string path)
  {
    using var reader = new BinaryReader(new FileStream(path, FileMode.Open));
    var counter = 0;
    while (reader.BaseStream.Position < reader.BaseStream.Length)
    {
      Add(new Entry(counter, reader));
      counter += 1;
    }
  }

  public class Entry
  {
    private int Id;
    private static readonly string[] EquipmentTypeStrings =
    {
      string.Empty, "Sword", "Katana", "Scythe", "Cestus", "Coffin", "Bow", "Cannon", "Staff", "Staff", "HeavyArmor", "LightArmor", "ClothArmor", "Shield", "Helmet", "Glove", "Boot", "Shield", "Accessory", "Accessory", "Accessory", "Accessory", "Accessory", "Accessory"
    };
    private static readonly string[] EquipmentBonusTypes =
    {
      "Cut Resist", "Bash Resist", "Stab Resist", "Fire Resist", "Ice Resist", "Volt Resist", "Death Resist", "Petrify Resist", "Sleep Resist", "Panic Resist", "Bad!", "Poison Resist", "Blind Resist", "Curse Resist", "Paralysis Resist", "Stun Resist", "Head Bind Resist", "Arm Bind Resist", "Leg Bind Resist"
    };

  private int ItemType;
    public int BaseAccuracy { get; }
    public int AttackType { get; }
    public int SkillId { get; }
    public int BaseSkillLevel { get; }
    public int Atk { get; }
    public int Def { get; }
    public int Mat { get; }
    public int Mdf { get; }
    public byte[] VulnBonusesBlock;
    public StatBonusesBlock StatBonuses { get; }
    public int SpeedModifier { get; }
    public CanEquipFlags CanEquip { get; }
    private int FlagsBitfield;
    public bool Gold => Util.IsBitSet(FlagsBitfield, 5);
    public int OpenForgeSlots { get; }
    public List<byte> Forges { get; } = new();
    public int BuyPrice { get; }
    private static readonly Dictionary<int, string> RecycleTypeStrings = new()
    {
      { 0x00440, "Bronze x3" },
      { 0x00840, "Bronze x4" },
      { 0x01040, "Silver x3" },
      { 0x02040, "Silver x4" },
      { 0x04040, "Gold x3" },
      { 0x08040, "Gold x4" },
      { 0x10040, "Gold x6" },
    };
    private int RecycleType => FlagsBitfield >> 10;
    public string RecycleTypeString => RecycleTypeStrings[RecycleType]; 

    private bool IsWeapon => ItemType <= 9;

    public Entry(int id, BinaryReader reader)
    {
      var name = Program.Names.EquipItem[id];
      Id = id;
      ItemType = reader.ReadByte();
      BaseAccuracy = reader.ReadByte();
      AttackType = reader.ReadUInt16();
      SkillId = reader.ReadInt16();
      BaseSkillLevel = reader.ReadInt16();
      Atk = reader.ReadUInt16();
      Def = reader.ReadUInt16();
      Mat = reader.ReadUInt16();
      Mdf = reader.ReadUInt16();
      VulnBonusesBlock = reader.ReadBytes(0x16);
      StatBonuses = new StatBonusesBlock(reader);
      reader.ReadUInt16();
      SpeedModifier = reader.ReadInt16();
      reader.ReadInt16(); // "Is weapon" flag.
      CanEquip = new CanEquipFlags(reader.ReadInt32());
      FlagsBitfield = reader.ReadInt32();
      BuyPrice = reader.ReadInt32();
      reader.ReadInt32();
    }

    public class StatBonusesBlock
    {
      public int Hp { get; }
      public int Tp { get; }
      public int Str { get; }
      public int Int { get; }
      public int Vit { get; }
      public int Wis { get; }
      public int Agi { get; }
      public int Luc { get; }
      public bool AllStats => Str > 0 && Str == Int && Int == Vit && Vit == Wis && Wis == Agi && Agi == Luc;

      public StatBonusesBlock(BinaryReader reader)
      {
        Hp = reader.ReadInt16();
        Tp = reader.ReadInt16();
        Str = reader.ReadInt16();
        Vit = reader.ReadInt16();
        Agi = reader.ReadInt16();
        Luc = reader.ReadInt16();
        Int = reader.ReadInt16();
        Wis = reader.ReadInt16();
      }
    }

    public override string ToString()
    {
      if (EquipmentTypeStrings.Length < ItemType - 1)
      {
        return "Weird item type!";
      }
      var icon = Gold ? $"[Eq{EquipmentTypeStrings[ItemType]}Gold]" : $"[Eq{EquipmentTypeStrings[ItemType]}Standard]";
      if (ItemType > 9)
      {
        icon = icon.Replace("Standard", string.Empty);
      }
      string name = Id < Program.Names.EquipItem.Count ? Program.Names.EquipItem[Id] : "Dummy";
      var descriptionComponents = new List<string>();
      var atkDef = IsWeapon ? Atk : Def;
      var matMdf = IsWeapon ? Mat : Mdf;
      var atkDefString = IsWeapon ? "ATK" : "DEF";
      var matMdfString = IsWeapon ? "MAT" : "MDF";
      if (atkDef != 0)
      {
        descriptionComponents.Add($"{atkDef} {atkDefString}, {matMdf} {matMdfString}");
      }
      var skillName = Program.Names.PlayerSkill[SkillId];
      if (SkillId != 0 && (Program.Names.PlayerSkill[SkillId].Contains(" Up") == false || skillName.Contains("Rare Breed")))
      {
        descriptionComponents.Add($"{Program.Names.PlayerSkill[SkillId]}");
      }
      else if (SkillId != 0)
      {
        skillName = skillName.Contains("TEC Up")
          ? "INT Up"
          : skillName;
        descriptionComponents.Add($"{skillName} {BaseSkillLevel}");
      }
      #region Stat bonuses
      if (StatBonuses.Hp > 0)
      {
        descriptionComponents.Add($"+{StatBonuses.Hp} Max HP");
      }
      if (StatBonuses.Tp > 0)
      {
        descriptionComponents.Add($"+{StatBonuses.Tp} Max TP");
      }
      if (StatBonuses.AllStats)
      {
        descriptionComponents.Add($"+{StatBonuses.Str} All Stats");
      }
      else
      {
        if (StatBonuses.Str > 0)
        {
          descriptionComponents.Add($"+{StatBonuses.Str} STR");
        }
        if (StatBonuses.Int > 0)
        {
          descriptionComponents.Add($"+{StatBonuses.Int} INT");
        }
        if (StatBonuses.Vit > 0)
        {
          descriptionComponents.Add($"+{StatBonuses.Vit} VIT");
        }
        if (StatBonuses.Wis > 0)
        {
          descriptionComponents.Add($"+{StatBonuses.Wis} WIS");
        }
        if (StatBonuses.Agi > 0)
        {
          descriptionComponents.Add($"+{StatBonuses.Agi} AGI");
        }
        if (StatBonuses.Luc > 0)
        {
          descriptionComponents.Add($"+{StatBonuses.Luc} LUC");
        }
      }
      #endregion
      #region Vuln bonuses
      var compositeDamageResistWritten = false;
      if (VulnBonusesBlock[0] > 0 && VulnBonusesBlock[0] == VulnBonusesBlock[1] && VulnBonusesBlock[1] == VulnBonusesBlock[2])
      {
        descriptionComponents.Add($"{VulnBonusesBlock[0]}% Phys Resist");
        compositeDamageResistWritten = true;
      }
      else if (VulnBonusesBlock[3] > 0 && VulnBonusesBlock[3] == VulnBonusesBlock[4] && VulnBonusesBlock[4] == VulnBonusesBlock[5])
      {
        descriptionComponents.Add($"{VulnBonusesBlock[3]}% Elem Resist");
        compositeDamageResistWritten = true;
      }
      var compositeDisableResistWritten = false;
      // Fuck me, man, I'm taking the cheap way out of this.
      if (VulnBonusesBlock[7] > 0 && VulnBonusesBlock[7] == VulnBonusesBlock[8])
      {
        descriptionComponents.Add($"{VulnBonusesBlock[7]}% Ailment Resist");
        compositeDisableResistWritten = true;
      }
      if (VulnBonusesBlock[16] > 0 && VulnBonusesBlock[16] == VulnBonusesBlock[17])
      {
        descriptionComponents.Add($"{VulnBonusesBlock[16]}% Bind Resist");
        compositeDisableResistWritten = true;
      }
      for (var bonusIndex = 0; bonusIndex < 22; bonusIndex += 1)
      {
        if (bonusIndex <= 5 && compositeDamageResistWritten)
        {
          continue;
        }
        if (bonusIndex >= 7 && compositeDisableResistWritten)
        {
          continue;
        }
        if (VulnBonusesBlock[bonusIndex] != 0)
        {
          if (VulnBonusesBlock[bonusIndex] == 100)
          {
            descriptionComponents.Add($"{EquipmentBonusTypes[bonusIndex].Replace("Resist", "Immunity")}");
          }
          else
          {
            descriptionComponents.Add($"{VulnBonusesBlock[bonusIndex]}% {EquipmentBonusTypes[bonusIndex]}");
          }
        }
      }
      #endregion
      if (RecycleType != 0 && RecycleType is < 0x20000 and > 0x0008)
      {
        if (RecycleTypeStrings.ContainsKey(RecycleType) == false)
        {
          throw new InvalidOperationException($"Item {name} has recycle type {RecycleType:x4}.");
        }
        descriptionComponents.Add(RecycleTypeString);
      }
      string exclusive = string.Empty;
      if (IsWeapon == false && CanEquip.IsExclusiveTo() != string.Empty)
      {
        exclusive = $"{CanEquip.IsExclusiveTo()} Only; ";
      }
      return $"{icon} (b){name}(/b) (u)({exclusive}{string.Join(", ", descriptionComponents)})(/u)";
    }

    public class CanEquipFlags
    {
      private readonly int Bitfield;
      public bool Fencer => Util.IsBitSet(Bitfield, 0);
      public bool Dragoon => Util.IsBitSet(Bitfield, 1);
      public bool Warlock => Util.IsBitSet(Bitfield, 2);
      public bool Rover => Util.IsBitSet(Bitfield, 3);
      public bool Masurao => Util.IsBitSet(Bitfield, 4);
      public bool Shaman => Util.IsBitSet(Bitfield, 5);
      public bool Botanist => Util.IsBitSet(Bitfield, 6);
      public bool Pugilist => Util.IsBitSet(Bitfield, 7);
      public bool Harbinger => Util.IsBitSet(Bitfield, 8);
      public bool Necromancer => Util.IsBitSet(Bitfield, 9);

      public CanEquipFlags(int bitfield)
      {
        Bitfield = bitfield;
      }

      public string IsExclusiveTo()
      {
        switch (Bitfield & 0x3FF)
        {
          case 0x1:
            return "Fencer";
          case 0x2:
            return "Dragoon";
          case 0x4:
            return "Warlock";
          case 0x8:
            return "Rover";
          case 0x10:
            return "Masurao";
          case 0x20:
            return "Shaman";
          case 0x40:
            return "Botanist";
          case 0x80:
            return "Pugilist";
          case 0x100:
            return "Harbinger";
          case 0x200:
            return "Necromancer";
          default:
            return string.Empty;
        }
      }
    }
  }
}
