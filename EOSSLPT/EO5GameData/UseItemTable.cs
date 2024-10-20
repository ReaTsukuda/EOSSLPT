namespace EOSSLPT.EO5GameData;

public class UseItemTable : List<UseItemTable.Entry>
{
  public UseItemTable(string path)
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
    private int SkillId { get; }
    private int Level { get; }
    private int UnknownByte1 { get; }
    private int UnknownByte2 { get; }
    private int UnknownByte3 { get; }
    private int Flags { get; }
    public bool Gold => Util.IsBitSet(Flags, 5);
    public bool BagIcon => Util.IsBitSet(Flags, 6);
    public int BuyPrice { get; }
    public int SellPrice { get; }

    public Entry(int id, BinaryReader reader)
    {
      Id = id;
      SkillId = reader.ReadUInt16();
      Level = reader.ReadByte();
      UnknownByte1 = reader.ReadByte();
      UnknownByte2 = reader.ReadByte();
      UnknownByte3 = reader.ReadByte();
      Flags = reader.ReadUInt16();
      BuyPrice = reader.ReadInt32();
      SellPrice = reader.ReadInt32();
    }

    public override string ToString()
    {
      var iconType = BagIcon ? "Material" : "Consumable";
      var gold = Gold ? "Gold" : string.Empty;
      var useItemExplain = Program.UseItemExplain[Id];
      if (useItemExplain == Program.Names.UseItem[Id])
      {
        return $"[Eq{iconType}{gold}] (b){Program.Names.UseItem[Id]}(/b)";
      }
      return $"[Eq{iconType}{gold}] (b){Program.Names.UseItem[Id]}(/b) (u)({Program.UseItemExplain[Id]})(/u)";
    }
  }
}
