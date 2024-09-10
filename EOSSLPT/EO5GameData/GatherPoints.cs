using System.Text;
using Microsoft.CodeAnalysis;

namespace EOSSLPT.EO5GameData;

public class GatherPoints : List<GatherPoints.Entry>
{
  public static readonly Dictionary<int, string> FloorNames = new()
  {
    {1, "Lush Woodlands B1F"},
    {2, "Lush Woodlands B2F"},
    {3, "Lush Woodlands B3F"},
    {4, "Misty Ravine B1F"},
    {5, "Misty Ravine B2F"},
    {6, "Misty Ravine B3F"},
    {7, "Golden Lair B1F"},
    {8, "Golden Lair B2F"},
    {9, "Golden Lair B3F"},
    {10, "Echoing Library B1F"},
    {11, "Echoing Library B2F"},
    {12, "Echoing Library B3F"},
    {13, "Forgotten Capital"},
    {14, "Hall of Darkness B1F"},
    {15, "Hall of Darkness B2F"},
    {16, "Hall of Darkness B3F"},
    {21, "THIS FLOOR DOES NOT EXIST"},
    {31, "Windy Plains"},
    {32, "Scarlet Pillars"},
    {33, "Sacred Mountain"},
    {34, "Cloudy Stronghold"},
    {41, "Old Forest Mine"},
    {42, "Small Orchard"},
    {43, "Valley Spring"},
    {44, "Dense Bushland"},
    {51, "Moth's Garden"},
    {52, "Miasma Forest"},
    {53, "Noisy Marsh"},
    {54, "THIS FLOOR DOES NOT EXIST"},
    {61, "Cramped Nest"},
    {62, "Toxic Cave"},
    {63, "Underground Lake"},
    {71, "South Sanctuary"},
    {72, "Windy Archive"},
    {73, "Golden Deer Keep"},
  };

  public static readonly List<string> GatherTypes = new()
  {
    "Chop",
    "Mine",
    "Take"
  };

  public static readonly Dictionary<Tuple<int, bool>, string> ItemSetFlagDescriptions = new()
  {
    {new Tuple<int, bool>(0x151A, false), "the Culantro quest has not been completed"},
    {new Tuple<int, bool>(0x151A, true), "the Culantro quest has been completed"},
    {new Tuple<int, bool>(0x0300, false), "Golden Lair B1F is heated"},
    {new Tuple<int, bool>(0x0300, true), "Golden Lair B1F is cooled"},
    {new Tuple<int, bool>(0x0301, false), "Golden Lair B2F is heated"},
    {new Tuple<int, bool>(0x0301, true), "Golden Lair B2F is cooled"},
    {new Tuple<int, bool>(0x0302, false), "Golden Lair B3F is heated"},
    {new Tuple<int, bool>(0x0302, true), "Golden Lair B3F is cooled"},
    {new Tuple<int, bool>(0x151B, false), "the Culantro quest has not been completed"},
    {new Tuple<int, bool>(0x151B, true), "the Culantro quest has been completed"},
    {new Tuple<int, bool>(0x179D, false), "the game has not decided to give Iridescent Ore yet"},
    {new Tuple<int, bool>(0x179D, true), "the game has decided to give Iridescent Ore"},
    {new Tuple<int, bool>(0x1845, false), "Night Shard has not been gathered yet"},
    {new Tuple<int, bool>(0x1845, true), "Night Shard has been gathered at least once"},
    {new Tuple<int, bool>(0x0411, false), "the intro mission has not been completed"},
    {new Tuple<int, bool>(0x0411, true), "the intro mission has been completed"},
    {new Tuple<int, bool>(0x1846, false), "Night Shard has not been gathered yet"},
    {new Tuple<int, bool>(0x1846, true), "Night Shard has been gathered at least once"},
    {new Tuple<int, bool>(0x18E0, false), "gather point is not covered in toxic goop"},
    {new Tuple<int, bool>(0x18E0, true), "gather point is covered in toxic goop"},
    {new Tuple<int, bool>(0x18E1, false), "gather point is not covered in toxic goop"},
    {new Tuple<int, bool>(0x18E1, true), "gather point is covered in toxic goop"},
    {new Tuple<int, bool>(0x0303, false), "the Underground Lake is heated"},
    {new Tuple<int, bool>(0x0303, true), "the Underground Lake is cooled"},
  };

  private static readonly string OneItemUnlock = "Made from (iu){itemQuantity} {item}(/iu).";

  private static readonly string TwoItemUnlock =
    "Made from (iu){item1Quantity} {item1}(/iu){item1Source} and (iu){item2Quantity} {item2}(/iu){item2Source}.";

  public GatherPoints(string path)
  {
    return; // TODO
    using var reader = new BinaryReader(new FileStream(path, FileMode.Open));
    while (reader.BaseStream.Position < reader.BaseStream.Length)
    {
      Add(new Entry(reader));
    }
  }

  public void WriteToFile(string path)
  {
    using var writer = new StreamWriter(new FileStream(path, FileMode.Create));
    foreach (var entry in this)
    {
      foreach (var set in entry.ItemSets)
      {
        writer.WriteLine(
          $"{GatherTypes[entry.Type]}: {FloorNames[entry.Floor]}, Sector {entry.YSector}{entry.XSector}");
        if (set.TrueFlag != -1)
        {
          writer.WriteLine($"If {ItemSetFlagDescriptions[new Tuple<int, bool>(set.TrueFlag, true)]}");
        }
        if (set.FalseFlag != -1)
        {
          writer.WriteLine($"If {ItemSetFlagDescriptions[new Tuple<int, bool>(set.FalseFlag, false)]}");
        }
        writer.Write("(GatherStart)");
        writer.Write("(ul)");
        writer.Write($"(li)Gathers Per Day: {entry.AttemptsPerDay}(/li)");
        if (set.Item1Chance is > 0 and < 100)
        {
          writer.Write($"(li){Program.UseItems[set.Item1Id]}: {set.Item1Chance}% chance. Sells for {Program.UseItems[set.Item1Id].SellPrice} en.(/li)");
          writer.Write(AddDropsSection(set.Item1Id));
          writer.Write($"(li){Program.UseItems[set.Item2Id]}: {100 - set.Item1Chance}% chance. Sells for {Program.UseItems[set.Item2Id].SellPrice} en.(/li)");
          writer.Write(AddDropsSection(set.Item2Id));
        }
        else if (set.Item1Chance == 100)
        {
          writer.Write($"(li){Program.UseItems[set.Item1Id]}: Sells for {Program.UseItems[set.Item1Id].SellPrice} en.(/li)");
          writer.Write(AddDropsSection(set.Item1Id));
        }
        else if (set.Item1Chance == 0)
        {
          writer.Write($"(li){Program.UseItems[set.Item2Id]}: Sells for {Program.UseItems[set.Item2Id].SellPrice} en.(/li)");
          writer.Write(AddDropsSection(set.Item2Id));
        }
        writer.Write("(/ul)");
        writer.Write("(End)");
        writer.WriteLine();
        writer.WriteLine();
      }
    }
  }

  static string AddDropsSection(int itemId)
  {
    var builder = new StringBuilder();
    builder.Append("(ul)");
    var equipItemsMadeFromThis = Util.GetEquipItemIdsMadeFromItem(itemId);
    var useItemsMadeFromThis = Util.GetUseItemIdsMadeFromItem(itemId);
    if (equipItemsMadeFromThis.Count == 0 && useItemsMadeFromThis.Count == 0)
    {
      builder.Append("(li)Makes nothing.(/li)");
    }
    else
    {
      if (equipItemsMadeFromThis.Count > 0)
      {
        foreach (var equipId in equipItemsMadeFromThis)
        {
          var equipData = Program.EquipItems[equipId];
          var unlock = Program.EquipItemUnlock[equipId];
          string madeFrom = String.Empty;
          if (unlock.Items.Count == 1)
          {
            var item = unlock.Items[0].Quantity > 1
              ? Program.Names.UseItemPlural[unlock.Items[0].Id]
              : Program.Names.UseItem[unlock.Items[0].Id];
            madeFrom = OneItemUnlock
              .Replace("{itemQuantity}", unlock.Items[0].Quantity.ToString())
              .Replace("{item}", item);
          }
          else if (unlock.Items.Count == 2)
          {
            var item1 = unlock.Items[0].Quantity > 1
              ? Program.Names.UseItemPlural[unlock.Items[0].Id]
              : Program.Names.UseItem[unlock.Items[0].Id];
            var item2 = unlock.Items[1].Quantity > 1
              ? Program.Names.UseItemPlural[unlock.Items[1].Id]
              : Program.Names.UseItem[unlock.Items[1].Id];
            var item1Source = unlock.Items[0].Id == itemId
              ? string.Empty
              : $" ({Program.DropSources[unlock.Items[0].Id]}) ";
            var item2Source = unlock.Items[1].Id == itemId
              ? string.Empty
              : $" ({Program.DropSources[unlock.Items[1].Id]})";
            madeFrom = TwoItemUnlock
              .Replace("{item1Quantity}", unlock.Items[0].Quantity.ToString())
              .Replace("{item1}", item1)
              .Replace("{item1Source}", item1Source)
              .Replace("{item2Quantity}", unlock.Items[1].Quantity.ToString())
              .Replace("{item2}", item2)
              .Replace("{item2Source}", item2Source);
          }

          if (equipData.ToString().Contains("Gold] (b)Ancient") == false)
          {
            builder.Append($"(li){equipData.ToString()}: {madeFrom} Costs {equipData.BuyPrice} en.(/li)");
          }
        }
      }

      if (useItemsMadeFromThis.Count > 0)
      {
        foreach (var useId in useItemsMadeFromThis)
        {
          var useData = Program.UseItems[useId + 1];
          var unlock = Program.UseItemUnlock[useId];
          string madeFrom = String.Empty;
          if (unlock.Items.Count == 1)
          {
            var item = unlock.Items[0].Quantity > 1
              ? Program.Names.UseItemPlural[unlock.Items[0].Id]
              : Program.Names.UseItem[unlock.Items[0].Id];
            madeFrom = OneItemUnlock
              .Replace("{itemQuantity}", unlock.Items[0].Quantity.ToString())
              .Replace("{item}", item);
          }
          else if (unlock.Items.Count == 2)
          {
            var item1 = unlock.Items[0].Quantity > 1
              ? Program.Names.UseItemPlural[unlock.Items[0].Id]
              : Program.Names.UseItem[unlock.Items[0].Id];
            var item2 = unlock.Items[1].Quantity > 1
              ? Program.Names.UseItemPlural[unlock.Items[1].Id]
              : Program.Names.UseItem[unlock.Items[1].Id];
            var item1Source = unlock.Items[0].Id == itemId
              ? string.Empty
              : $" ({Program.DropSources[unlock.Items[0].Id]}) ";
            var item2Source = unlock.Items[1].Id == itemId
              ? string.Empty
              : $" ({Program.DropSources[unlock.Items[1].Id]})";
            madeFrom = TwoItemUnlock
              .Replace("{item1Quantity}", unlock.Items[0].Quantity.ToString())
              .Replace("{item1}", item1)
              .Replace("{item1Source}", item1Source)
              .Replace("{item2Quantity}", unlock.Items[1].Quantity.ToString())
              .Replace("{item2}", item2)
              .Replace("{item2Source}", item2Source);
          }

          builder.Append($"(li){useData.ToString()}: {madeFrom} Costs {useData.BuyPrice} en.(/li)");
        }
      }
      builder.Append("(/ul)");
    }
    return builder.ToString();
  }

  public class Entry
  {
    public int Floor { get; }
    public int NodeId { get; }
    public int XCoord { get; }

    public string XSector => XCoord switch
    {
      >= 0 and <= 4 => "1",
      >= 5 and <= 9 => "2",
      >= 10 and <= 14 => "3",
      >= 15 and <= 19 => "4",
      >= 20 and <= 24 => "5",
      >= 25 and <= 29 => "6",
      >= 30 and <= 34 => "7",
      _ => throw new ArgumentException("XCoord was beyond what should be possible")
    };

    public int YCoord { get; }

    public string YSector => YCoord switch
    {
      >= 0 and <= 4 => "A",
      >= 5 and <= 9 => "B",
      >= 10 and <= 14 => "C",
      >= 15 and <= 19 => "D",
      >= 20 and <= 24 => "E",
      >= 25 and <= 29 => "F",
      _ => throw new ArgumentException("YCoord was beyond what should be possible")
    };

    public int Type { get; }
    public int AttemptsPerDay { get; }
    public int Unknown { get; }
    public List<ItemSet> ItemSets { get; } = new();

    public Entry(BinaryReader reader)
    {
      return; // TODO
      Floor = reader.ReadInt32();
      NodeId = reader.ReadInt32();
      XCoord = reader.ReadInt32();
      YCoord = reader.ReadInt32();
      reader.ReadInt32(); // Always 0.
      Type = reader.ReadInt32();
      AttemptsPerDay = reader.ReadInt32();
      Unknown = reader.ReadInt32();
      reader.ReadInt32(); // Always 0.
      for (int i = 0; i < 4; i += 1)
      {
        var setCandidate = new ItemSet(reader);
        if (ItemSets.All(set => set.TrueFlag != setCandidate.TrueFlag && set.FalseFlag != setCandidate.FalseFlag))
        {
          ItemSets.Add(setCandidate);
        }
        if (i < 3)
        {
          reader.ReadInt32(); // Always 0;
        }
      }
    }

    public class ItemSet
    {
      public int TrueFlag { get; }
      public int FalseFlag { get; }
      public int Item1Chance { get; }
      public int Item1Id { get; }
      public int Item2Id { get; }

      public ItemSet(BinaryReader reader)
      {
        reader.ReadInt32(); // Always 0x18
        TrueFlag = reader.ReadInt16();
        FalseFlag = reader.ReadInt16();
        Item1Chance = reader.ReadInt32();
        Item1Id = reader.ReadInt32() - 924;
        Item2Id = reader.ReadInt32() - 924;
      }
    }
  }
}
