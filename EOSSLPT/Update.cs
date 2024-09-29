using System.Reflection.Metadata;
using System.Text;
using System.Text.RegularExpressions;
using EOSSLPT.EO5GameData;
namespace EOSSLPT;

public class Update
{
  private readonly ImageProcessor Processor = new();
  public DocumentHeaders Headers;
  public List<string> ProcessedImages = new();

  private static readonly string NextUpdateFormat = "<!-- <a href=\"../{0}\">Next Update</a><br> -->";
  private static readonly string UncommentedNextUpdateFormat = "<a href=\"../{0}\">Next Update</a><br>";
  private static readonly string PreviousUpdateFormat = "<a href=\"../{0}\">Previous Update</a><br>";
  private static readonly string BackToUpdateFormat = "<a href=\"../{0}\">Back to the Update</a><br>";
  private static readonly string ImageFormatRhematic = "<img src=\"img/{0}.webp\">";
  private static readonly string RhematicImageFormatRhematic = "<img src=\"../img/{0}\">";
  private static readonly string RhematicImageFormatLocal = "<img src=\"../rimg/{0}\">";

  private string DynamicPlaceholderRegex = @"\[[a-z]l?[a-z|A-Z|0-9| |'|\.|/|\-|\(|\)]*\]";
  private string DynamicPlaceholderTypeRegex = @"[a-z]l?";
  private string NumbersOnlyRegex = @"[0-9]*";

  private static readonly string OneItemUnlock = "Made from (iu){itemQuantity} {item}(/iu){itemSource}.";

  private static readonly string TwoItemUnlock =
    "Made from (iu){item1Quantity} {item1}(/iu){item1Source} and (iu){item2Quantity} {item2}(/iu){item2Source}.";

  private static readonly string ThreerItemUnlock =
    "Made from (iu){item1Quantity} {item1}(/iu){item1Source}, (iu){item2Quantity} {item2}(/iu){item2Source}, and (iu){item3Quantity} {item3}(/iu){item3Source}.";

  private List<string> RemoveBreaksBefore = new()
  {
    "<br><div class=\"quote rea\">",
    "<br><div class=\"quote basic\">",
    "<br><div class=\"quote enemy\">",
    "<br><div class=\"quote gather\">",
    "<br><ul>",
    "<ul>",
    "<br><li>",
    "<li>"
  };

  private List<string> RemoveBreaksAfter = new()
  {
    "<div class=\"quote rea\">",
    "<div class=\"quote kinu\">",
    "<div class=\"quote waylon\">",
    "<div class=\"quote basic\">",
    "<div class=\"quote enemy\">",
    "<div class=\"quote gather\">",
    "</ul><br>",
    "</ul>",
    "</li><br>",
    "</li>",
    "</div><br>",
    "</div>",
  };

  enum ImageTypes
  {
    TopScreen,
    BottomScreen,
    Uncropped,
    Special,
    SpecialLossless,
    Animated,
  }

  public Update(ReplaceOptions options)
  {
    var path = DetermineFilePath(options);
    var contents = GetUpdateContents(path);
    MutateUnlockLists(ref contents);
    ProcessHeaders(path);
    var dynamicPlaceholders = FindDynamicPlaceholders(contents);
    var requestedImages = FindRequestedImages(dynamicPlaceholders);
    PrepareRhematicVersion(path, contents, dynamicPlaceholders, options);
    if (options.ProcessImages)
    {
      PrepareImageProcessing(Path.GetDirectoryName(path), requestedImages, options.AllImages);
      Processor.Process();
    }
  }

  /// <summary>
  /// Skips through the update headers and just returns the actual update text.
  /// </summary>
  private string GetUpdateContents(string path)
  {
    using var reader = new StreamReader(new FileStream(path, FileMode.Open));
    var buffer = reader.ReadLine();
    while (buffer != "(HeadersEnd)") { buffer = reader.ReadLine(); }
    buffer = reader.ReadLine();
    var builder = new StringBuilder();
    if (buffer != string.Empty) { builder.AppendLine(buffer); }
    buffer = reader.ReadLine();
    while (buffer != null)
    {
      builder.AppendLine(buffer);
      buffer = reader.ReadLine();
    }
    return builder.ToString();
  }

  private void MutateUnlockLists(ref string text)
  {
    bool inUnlockList = false;
    foreach (var line in text.Split("\r\n"))
    {
      if (line == "(UnlockStart)")
      {
        inUnlockList = true;
      }
      else if (inUnlockList && line == "(UnlockEnd)")
      {
        inUnlockList = false;
      }
      else if (inUnlockList)
      {
        text = text.Replace(line, $"(li){line}(/li)");
      }
    }
    text = text.Replace("(UnlockStart)", "(UnlockStart)\r\nBerund Atelier has the following new items in stock:\r\n\r\n\r\n\r\n(ul)");
    text = text.Replace("(UnlockEnd)", "(/ul)(UnlockEnd)");
  }

  /// <summary>
  /// Searches the raw update contents to find all dynamic placeholders.
  /// </summary>
  private HashSet<string> FindDynamicPlaceholders(string text)
  {
    var dynamicPlaceholders = new HashSet<string>();
    var matches = Regex.Matches(text, DynamicPlaceholderRegex);
    foreach (Match match in matches)
    {
      dynamicPlaceholders.Add(match.Value);
    }
    return dynamicPlaceholders;
  }

  /// <summary>
  /// Searches the raw update for image dynamic placeholders, so we know what to feed into the image processor if that runs.
  /// </summary>
  private Dictionary<string, ImageTypes> FindRequestedImages(IEnumerable<string> dynamicPlaceholders)
  {
    var requestedImages = new Dictionary<string, ImageTypes>();
    foreach (var placeholder in dynamicPlaceholders)
    {
      var bracketless = placeholder
        .Replace("[", string.Empty)
        .Replace("]", string.Empty);
      var dynamicType = Regex.Match(bracketless, DynamicPlaceholderTypeRegex).Value;
      switch (dynamicType)
      {
        case "t":
          requestedImages.Add(bracketless, ImageTypes.TopScreen);
          break;
        case "b":
          requestedImages.Add(bracketless, ImageTypes.BottomScreen);
          break;
        case "u":
          requestedImages.Add(bracketless, ImageTypes.Uncropped);
          break;
        case "s":
          requestedImages.Add(bracketless, ImageTypes.Special);
          break;
        case "sl":
          requestedImages.Add(bracketless, ImageTypes.SpecialLossless);
          break;
        case "a":
          requestedImages.Add(bracketless, ImageTypes.Animated);
          break;
      }
    }
    return requestedImages;
  }

  private void PrepareRhematicVersion(string path, string text, IEnumerable<string> dynamicPlaceholders, ReplaceOptions options)
  {
    var rhematicTemplate = Headers.Next == string.Empty && Headers.Previous == string.Empty
      ? File.ReadAllText(Path.Combine(Program.Config.UpdateRoot, "RhematicTemplateNonStandard.txt"))
      : File.ReadAllText(Path.Combine(Program.Config.UpdateRoot, "RhematicTemplate.txt"));
    string rhematicPath = Path.Combine(Path.GetDirectoryName(path), options.FileOverride != null ? $"{Path.GetFileNameWithoutExtension(path)}Rhematic.html" : "index.html");
    var rhematicTextBuffer = text;
    // Processing functions start.
    Hat(ref rhematicTextBuffer);
    HandleDynamicPlaceholdersRhematic(dynamicPlaceholders, ref rhematicTextBuffer);
    ReplaceStaticPlaceholdersRhematic(ref rhematicTextBuffer);
    ReplaceMusicPlaceholdersRhematic(ref rhematicTextBuffer);
    rhematicTextBuffer = rhematicTextBuffer.Replace("\r\n", "<br>");
    rhematicTextBuffer = rhematicTextBuffer.Replace("\n", "<br>");
    HandleFormattingTagsRhematic(ref rhematicTextBuffer);
    ReplaceCommentaryTagsRhematic(ref rhematicTextBuffer);
    RemoveUnncessaryBreaksRhematic(ref rhematicTextBuffer);
    var nextUpdateFormat = Headers.UncommentNextUpdate ? UncommentedNextUpdateFormat : NextUpdateFormat; 
    // Processing functions end.
    var rhematicResult = rhematicTemplate
      .Replace("{DocumentTitle}", Headers.Title)
      .Replace("{UpdateName}", Headers.UpdateName)
      .Replace("{Contents}", rhematicTextBuffer)
      .Replace("{NextUpdate}", string.Format(nextUpdateFormat, Headers.Next))
      .Replace("{BackToUpdate}", Headers.IsClassOverview ? string.Empty : string.Format(BackToUpdateFormat, Headers.Directory))
      .Replace("{PreviousUpdate}", Headers.Previous == string.Empty ? string.Empty : string.Format(PreviousUpdateFormat, Headers.Previous));
    if (options.Local)
    {
      rhematicResult = rhematicResult.Replace("../img", "../rimg");
    }
    File.WriteAllText(rhematicPath, rhematicResult);
  }

  private void HandleDynamicPlaceholdersRhematic(IEnumerable<string> dynamicPlaceholders, ref string text)
  {
    int enemyCounter = 0;
    foreach (var entry in dynamicPlaceholders)
    {
      var bracketless = entry
        .Replace("[", string.Empty)
        .Replace("]", string.Empty);
      var dynamicType = Regex.Match(bracketless, DynamicPlaceholderTypeRegex).Value;
      switch (dynamicType)
      {
        // All of the image types are handled in basically the same way.
        case "t":
        case "b":
        case "u":
        case "s":
        case "sl":
        case "a":
          text = text.Replace(entry, string.Format(ImageFormatRhematic, bracketless));
          break;
        case "e":
          ReplaceEnemyPlaceholdersRhematic(entry, enemyCounter, bracketless.Remove(0, 1), ref text);
          enemyCounter += 1;
          break;
        case "g":
          ReplaceGatherPlaceholdersRhematic(entry, bracketless, ref text);
          break;
        case "i":
          ReplaceItemPlaceholders(entry, bracketless.Remove(0, 1), ref text);
          break;
        case "r":
          ReplaceRhematicImageRhematic(entry, bracketless.Remove(0, 1), ref text);
          break;
        default:
          throw new InvalidDataException($"Unknown dynamic placeholder type: {dynamicType}");
      }
    }
  }

  /// <summary>
  /// I can never escape Team Fortress 2.
  /// </summary>
  private void Hat(ref string text)
  {
    var realgaPorts = Program.Config.StaticPlaceholders.Where(entry => entry.Key.StartsWith("[Realga")).Select(entry => entry.Key).ToList();
    var randomHat = realgaPorts[new Random().Next() % realgaPorts.Count];
    text = text.Replace("[Realga]", randomHat);
  }

  private void ReplaceCommentaryTagsRhematic(ref string text)
  {
    text = text.Replace("(RealgaStart)", "<div class=\"quote rea\">");
    text = text.Replace("(UnlockStart)", "<div class=\"quote basic\">");
    text = text.Replace("(BasicStart)", "<div class=\"quote basic\">");
    text = text.Replace("(GatherStart)", "<div class=\"quote gather\">");
    text = text.Replace("(EnemyStart)", "<div class=\"quote enemy\">");
    text = text.Replace("(End)", "</div>");
    text = text.Replace("(UnlockEnd)", "</div>");
  }

  private void ReplaceStaticPlaceholdersRhematic(ref string text)
  {
    foreach (var entry in Program.Config.StaticPlaceholders)
    {
      text = text.Replace(entry.Key, $"<img src=\"../img/{entry.Value}\">");
    }
  }

  private void ReplaceMusicPlaceholdersRhematic(ref string text)
  {
    foreach (var entry in Program.Config.MusicPlaceholders)
    {
      var imagePath = $"<a href=\"{entry.Value.StandardMusicPath}\"><img src=\"../img/{entry.Value.StandardImagePath}\"></a><a href=\"{entry.Value.FmMusicPath}\"><img src=\"../img/{entry.Value.FmImagePath}\"></a>";
      text = text.Replace(entry.Key, imagePath);
    }
  }

  private void RemoveUnncessaryBreaksRhematic(ref string text)
  {
    foreach (var entry in RemoveBreaksBefore)
    {
      text = text.Replace($"<br>{entry}", entry);
    }
    foreach (var entry in RemoveBreaksAfter)
    {
      text = text.Replace($"{entry}<br>", entry);
    }
  }

  private void ReplaceGatherPlaceholdersRhematic(string placeholder, string bracketless, ref string text)
  {
    var split = bracketless.Replace("g", string.Empty).Split("-");
    var floor = int.Parse(split[0]);
    var ySector = split[1].Substring(0, 1);
    var xSector = split[1].Substring(1, 1);
    text = text.Replace(placeholder, Program.GatherPoints.GetWriteupForGatherPoint(floor, xSector, ySector));
  }

  private void ReplaceEnemyPlaceholdersRhematic(string placeholder, int enemyCounter, string enemyName, ref string text)
  {
    string toReplaceWith = EnemyWriteup.GenerateEnemyWriteupRhematic(enemyName, enemyCounter, 1);
    text = text.Replace(placeholder, toReplaceWith);
  }

  private void ReplaceRhematicImageRhematic(string placeholder, string bracketless, ref string text)
  {
    text = text.Replace(placeholder, string.Format(RhematicImageFormatRhematic, bracketless));
  }

  private void ReplaceItemPlaceholders(string placeholder, string itemName, ref string text)
  {
    // Check the equipment table first.
    if (Program.Names.EquipItem.Contains(itemName))
    {
      var equipIndex = Program.Names.EquipItem.IndexOf(itemName);
      var builder = new StringBuilder();
      var equipData = Program.EquipItems[equipIndex];
      var unlock = Program.EquipItemUnlock[equipIndex];
      string madeFrom = String.Empty;
      if (unlock.Items.Count == 1)
      {
        var item = unlock.Items[0].Quantity > 1 ? Program.Names.UseItemPlural[unlock.Items[0].Id] : Program.Names.UseItem[unlock.Items[0].Id];
        var itemSource = $" ({Program.DropSources[unlock.Items[0].Id]})";
        madeFrom = OneItemUnlock
          .Replace("{itemQuantity}", unlock.Items[0].Quantity.ToString())
          .Replace("{item}", item)
          .Replace("{itemSource}", itemSource);
      }
      else if (unlock.Items.Count == 2)
      {
        var item1 = unlock.Items[0].Quantity > 1 ? Program.Names.UseItemPlural[unlock.Items[0].Id] : Program.Names.UseItem[unlock.Items[0].Id];
        var item2 = unlock.Items[1].Quantity > 1 ? Program.Names.UseItemPlural[unlock.Items[1].Id] : Program.Names.UseItem[unlock.Items[1].Id];
        var item1Source = $" ({Program.DropSources[unlock.Items[0].Id]}) ";
        var item2Source = $" ({Program.DropSources[unlock.Items[1].Id]})";
        madeFrom = TwoItemUnlock
          .Replace("{item1Quantity}", unlock.Items[0].Quantity.ToString())
          .Replace("{item1}", item1)
          .Replace("{item1Source}", item1Source)
          .Replace("{item2Quantity}", unlock.Items[1].Quantity.ToString())
          .Replace("{item2}", item2)
          .Replace("{item2Source}", item2Source);
      }
      else if (unlock.Items.Count == 3)
      {
        var item1 = unlock.Items[0].Quantity > 1 ? Program.Names.UseItemPlural[unlock.Items[0].Id] : Program.Names.UseItem[unlock.Items[0].Id];
        var item2 = unlock.Items[1].Quantity > 1 ? Program.Names.UseItemPlural[unlock.Items[1].Id] : Program.Names.UseItem[unlock.Items[1].Id];
        var item3 = unlock.Items[2].Quantity > 1 ? Program.Names.UseItemPlural[unlock.Items[2].Id] : Program.Names.UseItem[unlock.Items[2].Id];
        var item1Source = $" ({Program.DropSources[unlock.Items[0].Id]}) ";
        var item2Source = $" ({Program.DropSources[unlock.Items[1].Id]})";
        var item3Source = $" ({Program.DropSources[unlock.Items[2].Id]})";
        madeFrom = ThreerItemUnlock
          .Replace("{item1Quantity}", unlock.Items[0].Quantity.ToString())
          .Replace("{item1}", item1)
          .Replace("{item1Source}", item1Source)
          .Replace("{item2Quantity}", unlock.Items[1].Quantity.ToString())
          .Replace("{item2}", item2)
          .Replace("{item2Source}", item2Source)
          .Replace("{item3Quantity}", unlock.Items[2].Quantity.ToString())
          .Replace("{item3}", item3)
          .Replace("{item3Source}", item3Source);
      }
      builder.Append($"{equipData.ToString()}: {madeFrom} Costs {equipData.BuyPrice} en.");
      text = text.Replace(placeholder, builder.ToString());
    }
    // Failing that, check the use item table.
    else if (Program.Names.UseItem.Contains(itemName))
    {
      var useIndex = Program.Names.UseItem.IndexOf(itemName);
      var builder = new StringBuilder();
      var useData = Program.UseItems[useIndex];
      var unlock = Program.UseItemUnlock[useIndex - 1];
      string madeFrom = String.Empty;
      if (unlock.Items.Count == 1)
      {
        var item = unlock.Items[0].Quantity > 1 ? Program.Names.UseItemPlural[unlock.Items[0].Id] : Program.Names.UseItem[unlock.Items[0].Id];
        var itemSource = $" ({Program.DropSources[unlock.Items[0].Id]})";
        madeFrom = OneItemUnlock
          .Replace("{itemQuantity}", unlock.Items[0].Quantity.ToString())
          .Replace("{item}", item)
          .Replace("{itemSource}", itemSource);
      }
      else if (unlock.Items.Count == 2)
      {
        var item1 = unlock.Items[0].Quantity > 1 ? Program.Names.UseItemPlural[unlock.Items[0].Id] : Program.Names.UseItem[unlock.Items[0].Id];
        var item2 = unlock.Items[1].Quantity > 1 ? Program.Names.UseItemPlural[unlock.Items[1].Id] : Program.Names.UseItem[unlock.Items[1].Id];
        var item1Source = $" ({Program.DropSources[unlock.Items[0].Id]}) ";
        var item2Source = $" ({Program.DropSources[unlock.Items[1].Id]})";
        madeFrom = TwoItemUnlock
          .Replace("{item1Quantity}", unlock.Items[0].Quantity.ToString())
          .Replace("{item1}", item1)
          .Replace("{item1Source}", item1Source)
          .Replace("{item2Quantity}", unlock.Items[1].Quantity.ToString())
          .Replace("{item2}", item2)
          .Replace("{item2Source}", item2Source);
      }
      builder.Append($"{useData.ToString()}: {madeFrom} Costs {useData.BuyPrice} en.");
      text = text.Replace(placeholder, builder.ToString());
    }
    // If neither contains the requested item, then throw an error.
    else
    {
      throw new InvalidDataException($"Item name {itemName} does not exist");
    }
  }

  private void HandleFormattingTagsRhematic(ref string text)
  {
    text = text
      .Replace("(b)", "<b>")
      .Replace("(/b)", "</b>")
      .Replace("(iu)", "<iu>")
      .Replace("(/iu)", "</iu>")
      .Replace("(i)", "<i>")
      .Replace("(/i)", "</i>")
      .Replace("(u)", "<u>")
      .Replace("(/u)", "</u>")
      .Replace("(ul)", "<ul>")
      .Replace("(/ul)", "</ul>")
      .Replace("(li)", "<li>")
      .Replace("(/li)", "</li>");
  }

  /// <summary>
  /// Using the update name, and the optional file override, determines the path to the update file this replacer will be working on.
  /// </summary>
  private string DetermineFilePath(ReplaceOptions options)
  {
    string filename = null == options.FileOverride ? Path.ChangeExtension(options.UpdateName, "txt") : options.FileOverride;
    return Path.Combine(Program.Config.UpdateRoot, options.UpdateName, filename);
  }

  /// <summary>
  /// Gets headers from the opening block in the file.
  /// </summary>
  private void ProcessHeaders(string path)
  {
    using var reader = new StreamReader(new FileStream(path, FileMode.Open));
    var buffer = reader.ReadLine();
    if (buffer != "(HeadersStart)")
    {
      throw new InvalidDataException("You need to add headers to your update file.");
    }
    var title = string.Empty;
    var updateName = string.Empty;
    var directory = string.Empty;
    var previous = string.Empty;
    var next = string.Empty;
    var isClassOverview = false;
    var uncommentNextUpdate = true;
    buffer = reader.ReadLine();
    while (buffer != "(HeadersEnd)")
    {
      var split = buffer.Split(':');
      var configToken = split[0];
      var value = split[1];
      if (value.StartsWith(' ')) { value = value.Remove(0, 1); } // Remove preceding whitespace.
      switch (configToken)
      {
        case "Title":
          title = value;
          break;
        case "UpdateName":
          updateName = string.Join(":", split.Skip(1));
          break;
        case "Directory":
          directory = value;
          break;
        case "Previous":
          previous = value;
          break;
        case "Next":
          next = value;
          break;
        case "IsClassOverview":
          isClassOverview = bool.Parse(value);
          break;
        case "UncommentNextUpdate":
          uncommentNextUpdate = bool.Parse(value);
          break;
        default:
          throw new InvalidDataException($"Unknown update header: {configToken}");
      }
      buffer = reader.ReadLine();
    }
    Headers = new DocumentHeaders()
    {
      Title = title,
      UpdateName = updateName,
      Directory = directory,
      Previous = previous,
      Next = next,
      IsClassOverview = isClassOverview,
      UncommentNextUpdate = uncommentNextUpdate
    };
  }

  private void PrepareImageProcessing(string updatePath, Dictionary<string, ImageTypes> requestedImages, bool allImages)
  {
    var rawImages = Directory.GetFiles(Path.Combine(updatePath, "RawImages"));
    var destDirectory = Path.Combine(updatePath, "img");
    if (Directory.Exists(destDirectory) == false)
    {
      Directory.CreateDirectory(destDirectory);
    }
    foreach (var entry in requestedImages)
    {
      ImageProcessor.Request request = null;
      int imageIndex;
      string actualName;
      // Why do I need to use Matches[1] for this very simple regex on this very simple string? I wish I knew.
      switch (entry.Value)
      {
        case ImageTypes.TopScreen:
          imageIndex = int.Parse(Regex.Matches(entry.Key, NumbersOnlyRegex)[1].Value) - 1;
          request = new ImageProcessor.Request()
          {
            Crop = ImageProcessor.Request.CropType.TopScreen,
            SourceImagePath = rawImages[imageIndex],
            DestinationImagePath = Path.Combine(destDirectory, $"{entry.Key}.webp")
          };
          break;
        case ImageTypes.BottomScreen:
          imageIndex = int.Parse(Regex.Matches(entry.Key, NumbersOnlyRegex)[1].Value) - 1;
          request = new ImageProcessor.Request()
          {
            Crop = ImageProcessor.Request.CropType.BottomScreen,
            SourceImagePath = rawImages[imageIndex],
            DestinationImagePath = Path.Combine(destDirectory, $"{entry.Key}.webp")
          };
          break;
        case ImageTypes.Uncropped:
          imageIndex = int.Parse(Regex.Matches(entry.Key, NumbersOnlyRegex)[1].Value) - 1;
          request = new ImageProcessor.Request()
          {
            Crop = ImageProcessor.Request.CropType.Uncropped,
            SourceImagePath = rawImages[imageIndex],
            DestinationImagePath = Path.Combine(destDirectory, $"{entry.Key}.webp")
          };
          break;
        case ImageTypes.Special:
          actualName = entry.Key.Remove(0, 1);
          request = new ImageProcessor.Request()
          {
            Crop = ImageProcessor.Request.CropType.Uncropped,
            SourceImagePath = rawImages.First(imagePath => imagePath.StartsWith(Path.Combine(updatePath, "RawImages", actualName))),
            DestinationImagePath = Path.Combine(destDirectory, $"{entry.Key}.webp")
          };
          break;
        case ImageTypes.SpecialLossless:
          actualName = entry.Key.Remove(0, 2);
          request = new ImageProcessor.Request()
          {
            Crop = ImageProcessor.Request.CropType.Uncropped,
            SourceImagePath = rawImages.First(imagePath => imagePath.StartsWith(Path.Combine(updatePath, "RawImages", actualName))),
            DestinationImagePath = Path.Combine(destDirectory, $"{entry.Key}.webp"),
            Lossy = false
          };
          break;
        case ImageTypes.Animated:
          actualName = entry.Key.Remove(0, 1);
          request = new ImageProcessor.Request()
          {
            SourceImagePath = rawImages.First(imagePath => imagePath.StartsWith(Path.Combine(updatePath, "RawImages", actualName))),
            DestinationImagePath = Path.Combine(destDirectory, $"{entry.Key}.webp"),
            NoOp = true
          };
          break;
      }
      if (File.Exists(request.DestinationImagePath) == false || allImages)
      {
        Processor.AddRequest(request);
        ProcessedImages.Add(request.DestinationImagePath);
      }
    }
  }

  public class DocumentHeaders
  {
    /// <summary>
    /// The HTML title for the page, i.e. the one that shows up in the tab.
    /// </summary>
    public string Title { get; init; } = "No Title Provided";

    /// <summary>
    /// The title for the update, the thing that goes at the very start of the page.
    /// </summary>
    public string UpdateName { get; init; } = "No Update Name Provided";

    /// <summary>
    /// What directory this update resides in.
    /// </summary>
    public string Directory { get; init; } = "noDirectory";

    /// <summary>
    /// The name of the update that comes before this one.
    /// </summary>
    public string Previous { get; init; } = "noPrevious";

    /// <summary>
    /// The name of the update that will come after this one.
    /// </summary>
    public string Next { get; init; } = "noNext";

    /// <summary>
    /// Whether or not this update is a class overview, which disables the next and previous update links.
    /// </summary>
    public bool IsClassOverview { get; init; } = false;

    /// <summary>
    /// Whether or not the Next Update link should be commented out. Use for the most recent update, when there's
    /// nothing to link to.
    /// </summary>
    public bool UncommentNextUpdate { get; init; } = true;
  }
}
