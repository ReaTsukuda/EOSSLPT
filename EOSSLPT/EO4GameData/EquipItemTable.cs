namespace EOSSLPT.EO4GameData;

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
      string.Empty, "Sword", "Katana", "DriveBlade", "Dagger", "Rapier", "Bow", string.Empty, "Mace", "Staff", string.Empty, "HeavyArmor", "LightArmor", "ClothArmor", "Shield", "Helmet", "Glove", "Boot", "Accessory"
    };
    private static readonly string[] ForgeTypeStrings =
    {
      string.Empty, "Hp", "Tp", "Str", "Tec", "Vit", "Agi", "Luc", "Spd", "Brs", "Atk", "Elm", "Hit", "Cri", "Fire", "Ice", "Volt", "Splash", "Pierce", "Blind", "Sleep", "Poison", "Panic", "Paralysis", "Stun", "Petrify", "Death", "Curse", "Head", "Arm", "Leg", "Cut", "Bash", "Stab"
    };

    private int ItemType;
    private static readonly int ExpectedBaseAccuracy = 0x62;
    public int BaseAccuracy { get; }
    public int AttackType { get; }
    private int Unknown1 { get; }
    public int Atk { get; }
    public int Def { get; }
    private byte[] VulnBonusesBlock;
    public StatBonusesBlock StatBonuses { get; }
    public int SpeedModifier { get; }
    public CanEquipFlags CanEquip { get; }
    private int FlagsBitfield;
    public bool Gold => Util.IsBitSet(FlagsBitfield, 5);
    public int OpenForgeSlots { get; }
    public List<byte> Forges { get; } = new();
    public int BuyPrice { get; }

    private bool IsWeapon => ItemType <= 9;

    public Entry(int id, BinaryReader reader)
    {
      Id = id;
      ItemType = reader.ReadByte();
      BaseAccuracy = reader.ReadByte();
      AttackType = reader.ReadUInt16();
      Unknown1 = reader.ReadInt32();
      Atk = reader.ReadUInt16();
      Def = reader.ReadUInt16();
      VulnBonusesBlock = reader.ReadBytes(0x12);
      StatBonuses = new StatBonusesBlock(reader);
      reader.ReadByte();
      SpeedModifier = reader.ReadInt16();
      reader.ReadInt16(); // "Is weapon" flag.
      CanEquip = new CanEquipFlags(reader.ReadInt16());
      FlagsBitfield = reader.ReadUInt16();
      OpenForgeSlots = reader.ReadByte();
      for (int forgeIndex = 0; forgeIndex < 8; forgeIndex += 1)
      {
        var forgeId = reader.ReadByte();
        if (forgeId != 0)
        {
          Forges.Add(forgeId);
        }
      }
      reader.ReadByte();
      BuyPrice = reader.ReadInt32();
      reader.ReadInt32();
    }

    public class StatBonusesBlock
    {
      public int Hp { get; }
      public int Tp { get; }
      public int Str { get; }
      public int Tec { get; }
      public int Vit { get; }
      public int Agi { get; }
      public int Luc { get; }

      public StatBonusesBlock(BinaryReader reader)
      {
        Hp = reader.ReadByte();
        Tp = reader.ReadByte();
        Str = reader.ReadByte();
        Vit = reader.ReadByte();
        Agi = reader.ReadByte();
        Luc = reader.ReadByte();
        Tec = reader.ReadByte();
      }
    }

    public override string ToString()
    {
      var icon = Gold ? $"[Eq{EquipmentTypeStrings[ItemType]}Gold]" : $"[Eq{EquipmentTypeStrings[ItemType]}]";
      string name = Id < Program.Names.EquipItem.Count ? Program.Names.EquipItem[Id] : "Dummy";
      var descriptionComponents = new List<string>();
      var atkDef = IsWeapon ? Atk : Def;
      var atkDefString = IsWeapon ? "ATK" : "DEF";
      if (atkDef != 0)
      {
        descriptionComponents.Add($"{atkDef} {atkDefString}");
      }
      if (BaseAccuracy > 0 && BaseAccuracy != ExpectedBaseAccuracy)
      {
        descriptionComponents.Add($"{BaseAccuracy}% Accuracy");
      }
      if (OpenForgeSlots > 0)
      {
        descriptionComponents.Add(OpenForgeSlots == 1 ? "1 Slot" : $"{OpenForgeSlots} Slots");
      }
      #region Forges

      // HP.
      if (Forges.Contains(0x1))
      {
        descriptionComponents.Add($"+{GetInstancesOfForge(0x1) * 5}% Max HP");
      }
      // TP.
      if (Forges.Contains(0x2))
      {
        descriptionComponents.Add($"+{GetInstancesOfForge(0x2) * 5}% Max TP");
      }
      // STR.
      if (Forges.Contains(0x3))
      {
        descriptionComponents.Add($"+{GetInstancesOfForge(0x3)} STR");
      }
      // TEC.
      if (Forges.Contains(0x4))
      {
        descriptionComponents.Add($"+{GetInstancesOfForge(0x4)} TEC");
      }
      // VIT.
      if (Forges.Contains(0x5))
      {
        descriptionComponents.Add($"+{GetInstancesOfForge(0x5)} VIT");
      }
      // AGI.
      if (Forges.Contains(0x6))
      {
        descriptionComponents.Add($"+{GetInstancesOfForge(0x6)} AGI");
      }
      // LUC.
      if (Forges.Contains(0x7))
      {
        descriptionComponents.Add($"+{GetInstancesOfForge(0x7)} LUC");
      }
      // Speed.
      if (Forges.Contains(0x8))
      {
        descriptionComponents.Add($"+{GetInstancesOfForge(0x8) * 2} Speed");
      }
      // Burst.
      if (Forges.Contains(0x9))
      {
        descriptionComponents.Add($"+{GetInstancesOfForge(0x9)} Min Burst");
      }
      // ATK.
      if (Forges.Contains(0xA))
      {
        descriptionComponents.Add($"+{GetInstancesOfForge(0xA) * 3}% Phys Damage");
      }
      // ELM.
      if (Forges.Contains(0xB))
      {
        descriptionComponents.Add($"+{GetInstancesOfForge(0xB) * 3}% Elem Damage");
      }
      // HIT.
      if (Forges.Contains(0xC))
      {
        descriptionComponents.Add($"+{GetInstancesOfForge(0xC) * 3}% Accuracy");
      }
      // CRI.
      if (Forges.Contains(0xD))
      {
        descriptionComponents.Add($"+{GetInstancesOfForge(0xD) * 3}% Crit Chance");
      }
      var fireInstances = GetInstancesOfForge(0xE);
      if (Forges.Contains(0xE)
        && Forges.Contains(0xF)
        && Forges.Contains(0x10)
        && GetInstancesOfForge(0xF) == fireInstances
        && GetInstancesOfForge(0x10) == fireInstances)
      {
        descriptionComponents.Add($"+{fireInstances * 10}% Elem Resist");
      }
      else
      {
        // Fire.
        if (Forges.Contains(0xE))
        {
          descriptionComponents.Add(IsWeapon ? $"+{GetInstancesOfForge(0xE) * 7}% Fire Imbue" : $"+{GetInstancesOfForge(0xE) * 10}% Fire Resist");
        }
        // Ice.
        if (Forges.Contains(0xF))
        {
          descriptionComponents.Add(IsWeapon ? $"+{GetInstancesOfForge(0xF) * 7}% Ice Imbue" : $"+{GetInstancesOfForge(0xF) * 10}% Ice Resist");
        }
        // Volt.
        if (Forges.Contains(0x10))
        {
          descriptionComponents.Add(IsWeapon ? $"+{GetInstancesOfForge(0x10) * 7}% Volt Imbue" : $"+{GetInstancesOfForge(0x10) * 10}% Volt Resist");
        }
      }
      // Blind.
      if (Forges.Contains(0x13))
      {
        descriptionComponents.Add(IsWeapon ? $"{6 + (GetInstancesOfForge(0x13) - 1) * 3}% Blind Imbue" : $"+{GetInstancesOfForge(0x13) * 10}% Blind Resist");
      }
      // Sleep.
      if (Forges.Contains(0x14))
      {
        descriptionComponents.Add(IsWeapon ? $"{6 + (GetInstancesOfForge(0x14) - 1) * 3}% Sleep Imbue" : $"+{GetInstancesOfForge(0x14) * 10}% Sleep Resist");
      }
      // Poison.
      if (Forges.Contains(0x15))
      {
        descriptionComponents.Add(IsWeapon ? $"{6 + (GetInstancesOfForge(0x15) - 1) * 3}% Poison Imbue" : $"+{GetInstancesOfForge(0x15) * 10}% Poison Resist");
      }
      // Panic.
      if (Forges.Contains(0x16))
      {
        descriptionComponents.Add(IsWeapon ? $"{6 + (GetInstancesOfForge(0x16) - 1) * 3}% Panic Imbue" : $"+{GetInstancesOfForge(0x16) * 10}% Panic Resist");
      }
      // Paralysis.
      if (Forges.Contains(0x17))
      {
        descriptionComponents.Add(IsWeapon ? $"{6 + (GetInstancesOfForge(0x17) - 1) * 3}% Paralysis Imbue" : $"+{GetInstancesOfForge(0x17) * 10}% Paralysis Resist");
      }
      // Stun.
      if (Forges.Contains(0x18))
      {
        descriptionComponents.Add(IsWeapon ? $"{6 + (GetInstancesOfForge(0x18) - 1) * 3}% Stun Imbue" : $"+{GetInstancesOfForge(0x18) * 10}% Stun Resist");
      }
      // Petrify.
      if (Forges.Contains(0x19))
      {
        descriptionComponents.Add(IsWeapon ? $"{4 + (GetInstancesOfForge(0x19) - 1) * 2}% Petrify Imbue" : $"+{GetInstancesOfForge(0x19) * 10}% Petrify Resist");
      }
      // Death.
      if (Forges.Contains(0x1A))
      {
        descriptionComponents.Add(IsWeapon ? $"{4 + (GetInstancesOfForge(0x1A) - 1) * 2}% Death Imbue" : $"+{GetInstancesOfForge(0x1A) * 10}% Death Resist");
      }
      // Stun.
      if (Forges.Contains(0x1B))
      {
        descriptionComponents.Add(IsWeapon ? $"{6 + (GetInstancesOfForge(0x1B) - 1) * 3}% Curse Imbue" : $"+{GetInstancesOfForge(0x1B) * 10}% Curse Resist");
      }
      // Head.
      if (Forges.Contains(0x1C))
      {
        descriptionComponents.Add(IsWeapon ? $"{6 + (GetInstancesOfForge(0x1C) - 1) * 3}% Head Bind Imbue" : $"+{GetInstancesOfForge(0x1C) * 10}% Head Bind Resist");
      }
      // Arm.
      if (Forges.Contains(0x1D))
      {
        descriptionComponents.Add(IsWeapon ? $"{6 + (GetInstancesOfForge(0x1D) - 1) * 3}% Arm Bind Imbue" : $"+{GetInstancesOfForge(0x1D) * 10}% Arm Bind Resist");
      }
      // Leg.
      if (Forges.Contains(0x1E))
      {
        descriptionComponents.Add(IsWeapon ? $"{6 + (GetInstancesOfForge(0x1E) - 1) * 3}% Leg Bind Imbue" : $"+{GetInstancesOfForge(0x1E) * 10}% Leg Bind Resist");
      }
      // These only show up on defensive equipment, so no need to add a weapon version.
      var cutInstances = GetInstancesOfForge(0x1F);
      if (Forges.Contains(0x1F)
        && Forges.Contains(0x20)
        && Forges.Contains(0x21)
        && GetInstancesOfForge(0x20) == cutInstances
        && GetInstancesOfForge(0x21) == cutInstances)
      {
        descriptionComponents.Add($"+{cutInstances * 10}% Phys Resist");
      }
      else
      {
        // Cut.
        if (Forges.Contains(0x1F))
        {
          descriptionComponents.Add($"+{GetInstancesOfForge(0x1F) * 10}% Cut Resist");
        }
        // Bash.
        if (Forges.Contains(0x20))
        {
          descriptionComponents.Add($"+{GetInstancesOfForge(0x20) * 10}% Bash Resist");
        }
        // Stab.
        if (Forges.Contains(0x21))
        {
          descriptionComponents.Add($"+{GetInstancesOfForge(0x21) * 10}% Stab Resist");
        }
      }

      #endregion
      #region Stat bonuses

      if (StatBonuses.Hp > 0)
      {
        descriptionComponents.Add($"+{StatBonuses.Hp} Max HP");
      }
      if (StatBonuses.Tp > 0)
      {
        descriptionComponents.Add($"+{StatBonuses.Tp} Max TP");
      }
      // This is always the case in EO4.
      if (StatBonuses.Str > 0)
      {
        descriptionComponents.Add($"+{StatBonuses.Str} All Stats");
      }

      #endregion
      string exclusive = string.Empty;
      if (IsWeapon == false && CanEquip.IsExclusiveTo() != string.Empty)
      {
        exclusive = $"{CanEquip.IsExclusiveTo()} Only; ";
      }
      return $"{icon} (b){name}(/b) (u)({exclusive}{string.Join(", ", descriptionComponents)})(/u)";
    }

    int GetInstancesOfForge(int forge)
    {
      var result = 0;
      foreach (var entry in Forges)
      {
        if (forge == entry) { result += 1; }
      }
      return result;
    }

    public class CanEquipFlags
    {
      private readonly int Bitfield;
      public bool Landsknecht => Util.IsBitSet(Bitfield, 0);
      public bool Nightseeker => Util.IsBitSet(Bitfield, 1);
      public bool Fortress => Util.IsBitSet(Bitfield, 2);
      public bool Sniper => Util.IsBitSet(Bitfield, 3);
      public bool Medic => Util.IsBitSet(Bitfield, 4);
      public bool Runemaster => Util.IsBitSet(Bitfield, 5);
      public bool Dancer => Util.IsBitSet(Bitfield, 6);
      public bool Arcanist => Util.IsBitSet(Bitfield, 7);
      public bool Bushi => Util.IsBitSet(Bitfield, 8);
      public bool Imperial => Util.IsBitSet(Bitfield, 9);

      public CanEquipFlags(int bitfield)
      {
        Bitfield = bitfield;
      }

      public string IsExclusiveTo()
      {
        switch (Bitfield)
        {
          case 0x1:
            return "LND";
          case 0x2:
            return "NSK";
          case 0x4:
            return "FOR";
          case 0x8:
            return "SNI";
          case 0x10:
            return "MED";
          case 0x20:
            return "RNM";
          case 0x40:
            return "DNC";
          case 0x80:
            return "ACN";
          case 0x100:
            return "BSH";
          case 0x200:
            return "IMP";
          default:
            return string.Empty;
        }
      }
    }
  }
}
