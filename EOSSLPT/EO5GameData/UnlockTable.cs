namespace EOSSLPT.EO5GameData;

public class UnlockTable : List<UnlockTable.Entry>
{
  public UnlockTable(string path)
  {
    using var reader = new BinaryReader(new FileStream(path, FileMode.Open));
    while (reader.BaseStream.Position < reader.BaseStream.Length)
    {
      Add(new Entry(reader));
    }
  }
  
  public class Entry
  {
    public List<Item> Items = new();

    public Entry(BinaryReader reader)
    {
      reader.ReadUInt16();
      var item1Id = reader.ReadUInt16();
      var item2Id = reader.ReadUInt16();
      var item3Id = reader.ReadUInt16();
      var item1Quantity = reader.ReadByte();
      var item2Quantity = reader.ReadByte();
      var item3Quantity = reader.ReadByte();
      reader.ReadByte();

      if (item1Id != 0) { Items.Add(new Item { Id = item1Id, Quantity = item1Quantity }); }
      if (item2Id != 0) { Items.Add(new Item { Id = item2Id, Quantity = item2Quantity }); }
      if (item3Id != 0) { Items.Add(new Item { Id = item3Id, Quantity = item3Quantity }); }
    }

    public class Item
    {
      public int Id { get; init; }
      public int Quantity { get; init; }
    }
  }
}
