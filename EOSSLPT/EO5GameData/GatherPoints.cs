using System.Text;
using Microsoft.CodeAnalysis;

namespace EOSSLPT.EO5GameData;

public class GatherPoints : List<GatherPoints.Entry>
{
  public static readonly Dictionary<int, string> FloorNames = new()
  {
    // S1
    {1, "Tutelary Forest 1F"},
    {2, "Tutelary Forest 2F"},
    {3, "Tutelary Forest 3F"},
    {4, "Tutelary Forest 4F"},
    {5, "Tutelary Forest 5F"},
    // S2
    {6, "Jagged Reach 6F"},
    {7, "Jagged Reach 7F"},
    {8, "Jagged Reach 8F"},
    {9, "Jagged Reach 9F"},
    {10, "Jagged Reach 10F"},
    // S3
    {11, "Fetid Necropolis 11F"},
    {12, "Fetid Necropolis 12F"},
    {13, "Fetid Necropolis 13F"},
    {14, "Fetid Necropolis 14F"},
    {15, "Fetid Necropolis 15F"},
    // S4
    {16, "Lucent Hollows 16F"},
    {17, "Lucent Hollows 17F"},
    {18, "Lucent Hollows 18F"},
    {19, "Lucent Hollows 19F"},
    {20, "Lucent Hollows 20F"},
    // S5
    {21, "Untamed Garden 21F"},
    {22, "Untamed Garden 22F"},
    {23, "Untamed Garden 23F"},
    {24, "Untamed Garden 24F"},
    {25, "Untamed Garden 25F"},
    // S6
    {26, "Empyreal Bridge 26F"},
    {27, "Empyreal Bridge 27F"},
    {28, "Empyreal Bridge 28F"},
    {29, "Empyreal Bridge 29F"},
    {30, "Empyreal Bridge 30F"},
  };

  public static readonly List<string> GatherTypes = new()
  {
    "Chop",
    "Mine",
    "Take",
    "Fish",
    "Forage"
  };

  private static readonly string OneItemUnlock = "Made from (iu){itemQuantity} {item}(/iu).";

  private static readonly string TwoItemUnlock =
    "Made from (iu){item1Quantity} {item1}(/iu){item1Source} and (iu){item2Quantity} {item2}(/iu){item2Source}.";

  public GatherPoints(string path)
  {
    using var reader = new BinaryReader(new FileStream(path, FileMode.Open));
    while (reader.BaseStream.Position < reader.BaseStream.Length)
    {
      Add(new Entry(reader));
    }
  }

  public string GetWriteupForGatherPoint(int floor, string xSector, string ySector)
  {
    var targetEntry = this.FirstOrDefault(entry => entry.Floor == floor && entry.XSector == xSector && entry.YSector == ySector);
    if (targetEntry == null)
    {
      throw new InvalidOperationException($"Unable to find any gathering point for floor {floor} in sector {ySector}{xSector}");
    }
    return targetEntry.Writeup;
  }

  public void WriteToFile(string path)
  {
    using var writer = new StreamWriter(new FileStream(path, FileMode.Create));
    foreach (var entry in this)
    {
      writer.Write(entry.Writeup);
      writer.WriteLine();
      writer.WriteLine();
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
    public ItemSet Items;
    public String Writeup
    {
      get
      {
        StringBuilder builder = new StringBuilder();
        var set = Items;
        // builder.AppendLine(
        //   $"{GatherTypes[Type]}: {FloorNames[Floor]}, Sector {YSector}{XSector}");
        builder.Append("(GatherStart)");
        builder.Append("(ul)");
        if (Type <= 2)
        {
          builder.Append(
            $"(li)(b)Ambush Chance(/b): {set.AmbushChance}%(/li)");
          builder.Append(
            $"(li){Program.UseItems[set.Item3Id]}: {set.Item3Chance}% chance. Sells for {Program.UseItems[set.Item3Id].SellPrice} en.(/li)");
          builder.Append(AddDropsSection(set.Item3Id));
          builder.Append(
            $"(li){Program.UseItems[set.Item2Id]}: {set.Item2Chance}% chance. Sells for {Program.UseItems[set.Item2Id].SellPrice} en.(/li)");
          builder.Append(AddDropsSection(set.Item2Id));
          builder.Append(
            $"(li){Program.UseItems[set.Item1Id]}: {set.Item1Chance}% chance. Sells for {Program.UseItems[set.Item1Id].SellPrice} en.(/li)");
          builder.Append(AddDropsSection(set.Item1Id));
        }
        else
        {
          var foodItemId = set.Item2Id - 851;
          builder.Append(
            $"(li){Program.Names.FoodItem[foodItemId]}.(/li)");
        }
        builder.Append("(/ul)");
        builder.Append("(End)");
        return builder.ToString();
      }
    }

    public Entry(BinaryReader reader)
    {
      Floor = reader.ReadInt32();
      NodeId = reader.ReadInt32();
      XCoord = reader.ReadInt32();
      YCoord = reader.ReadInt32();
      reader.ReadInt32(); // Always 0.
      Type = reader.ReadInt32();
      AttemptsPerDay = reader.ReadInt32();
      Unknown = reader.ReadInt32();
      reader.ReadInt32(); // Always 0.
      Items = new ItemSet(reader);
      reader.ReadBytes(0x38); // Irrelevant, as far as I know right now (9/17/2024)
    }

    public class ItemSet
    {
      public int Item1Chance { get; }
      private int _Item2Chance { get; }
      public int Item2Chance => (int)((_Item2Chance / 100.0) * (1 - (Item1Chance / 100.0)) * 100);
      public int Item3Chance => 100 - Item1Chance - Item2Chance;
      public int Item1Id { get; }
      public int Item2Id { get; }
      public int Item3Id { get; }
      public int AmbushChance { get; }

      public ItemSet(BinaryReader reader)
      {
        reader.ReadInt32(); // Always 0x18
        reader.ReadInt16(); // Unused in EO5
        reader.ReadInt16(); // Unused in EO5
        Item1Chance = reader.ReadInt32();
        _Item2Chance = reader.ReadInt32();
        Item1Id = reader.ReadInt16() - 924;
        Item2Id = reader.ReadInt16() - 924;
        Item3Id = reader.ReadInt16() - 924;
        reader.ReadInt16(); // Always 0
        AmbushChance = reader.ReadInt32();
      }
    }
  }
}
