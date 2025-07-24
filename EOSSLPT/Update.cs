using System.Text;
using System.Text.RegularExpressions;

namespace EOSSLPT;

public partial class Update
{
  private string TextBuffer;
  private readonly ImageProcessor Processor = new();
  private readonly EnemyWriteup EnemyWriteup = new();
  public readonly DocumentHeaders Headers;
  public readonly List<string> ProcessedImages = [];

  private const string NextUpdateFormat = "<!-- <a href=\"../{0}\">Next Update</a><br> -->";
  private const string UncommentedNextUpdateFormat = "<a href=\"../{0}\">Next Update</a><br>";
  private const string PreviousUpdateFormat = "<a href=\"../{0}\">Previous Update</a><br>";
  private const string BackToUpdateFormat = "<a href=\"../{0}\">Back to the Update</a><br>";
  private const string ImageFormatRhematic = "<img src=\"img/{0}.webp\">";
  private const string RhematicImageFormatRhematic = "<img src=\"../img/{0}\">";

  private const string SceneTemplatePath = "{AssemblyPath}/Resources/SceneTemplateRhematic.txt";

  private const string DynamicPlaceholderRegexPattern = @"\[[a-z]l?[a-z|A-Z|0-9| |'|\.|/|\-|\(|\)]*\]";

  [GeneratedRegex(DynamicPlaceholderRegexPattern)]
  private static partial Regex DynamicPlaceholderRegex();

  private const string DynamicPlaceholderTypeRegexPattern = "[a-z]l?";

  [GeneratedRegex(DynamicPlaceholderTypeRegexPattern)]
  private static partial Regex DynamicPlaceholderTypeRegex();

  private const string NumbersOnlyRegexPattern = "[0-9]*";

  [GeneratedRegex(NumbersOnlyRegexPattern)]
  private static partial Regex NumbersOnlyRegex();

  private const string OneItemUnlock = "Made from (iu){itemQuantity} {item}(/iu){itemSource}.";

  private const string TwoItemUnlock =
    "Made from (iu){item1Quantity} {item1}(/iu){item1Source} and (iu){item2Quantity} {item2}(/iu){item2Source}.";

  private const string ThreeItemUnlock =
    "Made from (iu){item1Quantity} {item1}(/iu){item1Source}, (iu){item2Quantity} {item2}(/iu){item2Source}, and (iu){item3Quantity} {item3}(/iu){item3Source}.";

  private readonly List<string> RemoveBreaksBefore =
  [
    "<br><div class=\"quote rea\"",
    "<br><div class=\"quote basic\"",
    "<br><div class=\"quote enemy\"",
    "<br><div class=\"quote gather\"",
    "<br><div class=\"quote scene\"",
    "<br><ul>",
    "<ul>",
    "<br><li>",
    "<li>"
  ];

  private readonly List<string> RemoveBreaksAfter =
  [
    "rea\">",
    "basic\">",
    "enemy\">",
    "gather\">",
    "scene\">",
    "simple\">",   // Scene box
    "complete\">", // Also scene box
    "</ul><br>",
    "</ul>",
    "</li><br>",
    "</li>",
    "</div><br>",
    "</div>"
  ];

  private enum ImageTypes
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
    TextBuffer = GetUpdateContents(path);
    MutateUnlockLists();
    Headers = new DocumentHeaders(path);
    var dynamicPlaceholders = FindDynamicPlaceholders(TextBuffer);
    var requestedImages = FindRequestedImages(dynamicPlaceholders);
    PrepareRhematicVersion(path, dynamicPlaceholders, options);
    if (!options.ProcessImages) return;
    PrepareImageProcessing(GetDirectoryName(path), requestedImages, options.AllImages);
    Processor.Process();
  }

  private string GetDirectoryName(string path)
  {    
    var directoryName = Path.GetDirectoryName(path);
    if (directoryName == null)
    {
      throw new InvalidOperationException($"Somehow got null for the last directory leaf on this path: {path}");
    }
    return directoryName;
  }

  /// <summary>
  /// Skips through the update headers and just returns the actual update text.
  /// </summary>
  private string GetUpdateContents(string path)
  {
    using var reader = new StreamReader(new FileStream(path, FileMode.Open));
    var buffer = reader.ReadLine();
    while (buffer != "(HeadersEnd)")
    {
      buffer = reader.ReadLine();
    }
    buffer = reader.ReadLine();
    var builder = new StringBuilder();
    if (buffer != string.Empty)
    {
      builder.AppendLine(buffer);
    }
    buffer = reader.ReadLine();
    while (buffer != null)
    {
      builder.AppendLine(buffer);
      buffer = reader.ReadLine();
    }
    return builder.ToString();
  }

  /// <summary>
  /// Skips through the scene headers and just returns the actual scene text.
  /// </summary>
  private string GetSceneContents(string path)
  {
    var builder = new StringBuilder();
    using (var reader = new StreamReader(new FileStream(path, FileMode.Open)))
    {
      var buffer = reader.ReadLine();
      while (buffer != "(SceneHeadersEnd)")
      {
        buffer = reader.ReadLine();
      }
      buffer = reader.ReadLine();
      if (buffer != string.Empty)
      {
        builder.AppendLine(buffer);
      }
      buffer = reader.ReadLine();
      while (buffer != null)
      {
        builder.AppendLine(buffer);
        buffer = reader.ReadLine();
      }
    }
    return PrepareScene(builder.ToString(), FindDynamicPlaceholders(builder.ToString()));
  }

  private void MutateUnlockLists()
  {
    var inUnlockList = false;
    foreach (var line in TextBuffer.Split("\r\n"))
    {
      if (line == "(UnlockStart)")
      {
        inUnlockList = true;
      }
      else
        switch (inUnlockList)
        {
          case true when line == "(UnlockEnd)":
            inUnlockList = false;
            break;
          case true:
            TextBuffer = TextBuffer.Replace(line, $"(li){line}(/li)");
            break;
        }
    }
    TextBuffer = TextBuffer.Replace("(UnlockStart)",
      "(UnlockStart)\r\nSyrik has the following new items in stock:\r\n\r\n\r\n\r\n(ul)");
    TextBuffer = TextBuffer.Replace("(UnlockEnd)", "(/ul)(UnlockEnd)");
  }

  /// <summary>
  /// Searches the raw update contents to find all dynamic placeholders.
  /// </summary>
  private HashSet<string> FindDynamicPlaceholders(string text)
  {
    var dynamicPlaceholders = new HashSet<string>();
    var matches = DynamicPlaceholderRegex().Matches(text);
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
      var dynamicType = DynamicPlaceholderTypeRegex().Match(bracketless).Value;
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

  private void PrepareRhematicVersion(string path, IEnumerable<string> dynamicPlaceholders, ReplaceOptions options)
  {
    var rhematicTemplate = Headers is { Next: "", Previous: "" }
      ? File.ReadAllText(Path.Combine(Program.Config.UpdateRoot, "RhematicTemplateNonStandard.txt"))
      : File.ReadAllText(Path.Combine(Program.Config.UpdateRoot, "RhematicTemplate.txt"));
    var rhematicPath = Path.Combine(GetDirectoryName(path),
      options.FileOverride != null ? $"{Path.GetFileNameWithoutExtension(path)}Rhematic.html" : "index.html");
    // Processing functions start.
    TextBuffer = Hat(TextBuffer);
    TextBuffer = HandleDynamicPlaceholdersRhematic(dynamicPlaceholders, TextBuffer);
    TextBuffer = ReplaceStaticPlaceholdersRhematic(TextBuffer);
    TextBuffer = ReplaceMusicPlaceholdersRhematic(TextBuffer);
    TextBuffer = TextBuffer.Replace("\r\n", "<br>");
    TextBuffer = TextBuffer.Replace("\n", "<br>");
    TextBuffer = HandleFormattingTagsRhematic(TextBuffer);
    TextBuffer = ReplaceCommentaryTagsRhematic(TextBuffer);
    TextBuffer = RemoveUnnecessaryBreaksRhematic(TextBuffer);
    // Processing functions end.
    var rhematicResult = rhematicTemplate
      .Replace("{DocumentTitle}", Headers.Title)
      .Replace("{UpdateName}", Headers.UpdateName)
      .Replace("{Contents}", TextBuffer)
      .Replace("{NextUpdate}", 
        Headers.IsClassOverview ? string.Empty : string.Format(NextUpdateFormat, Headers.Directory))
      .Replace("{BackToUpdate}",
        Headers.IsClassOverview ? string.Empty : string.Format(BackToUpdateFormat, Headers.Directory))
      .Replace("{PreviousUpdate}",
        Headers.Previous == "noPrevious" ? string.Empty : string.Format(PreviousUpdateFormat, Headers.Previous));
    if (options.Local)
    {
      rhematicResult = rhematicResult.Replace("../img", "../rimg");
    }
    // Hack to fix unnecessary linebreaks when an update starts with a box.
    rhematicResult = RemoveUnnecessaryBreaksRhematic(rhematicResult);
    File.WriteAllText(rhematicPath, rhematicResult);
  }

  private string PrepareScene(string text, IEnumerable<string> dynamicPlaceholders)
  {
    var buffer = text;
    // Processing functions start.
    buffer = Hat(buffer);
    buffer = HandleDynamicPlaceholdersRhematic(dynamicPlaceholders, buffer);
    buffer = ReplaceStaticPlaceholdersRhematic(buffer);
    buffer = ReplaceMusicPlaceholdersRhematic(buffer);
    buffer = buffer.Replace("\r\n", "<br>");
    buffer = buffer.Replace("\n", "<br>");
    buffer = HandleFormattingTagsRhematic(buffer);
    buffer = ReplaceCommentaryTagsRhematic(buffer);
    buffer = RemoveUnnecessaryBreaksRhematic(buffer);
    return buffer;
  }

  private string HandleDynamicPlaceholdersRhematic(IEnumerable<string> dynamicPlaceholders, string text)
  {
    var result = text;
    var enemyCounter = 0;
    var sceneCounter = 0;
    foreach (var entry in dynamicPlaceholders)
    {
      var bracketless = entry
        .Replace("[", string.Empty)
        .Replace("]", string.Empty);
      var dynamicType = DynamicPlaceholderTypeRegex().Match(bracketless).Value;
      switch (dynamicType)
      {
        // All static image types are handled in basically the same way.
        case "t":
        case "b":
        case "u":
        case "s":
        case "sl":
          result = result.Replace(entry, string.Format(ImageFormatRhematic, bracketless));
          break;
        // Need to trim to just the filename for animated images.
        case "a":
          result = result.Replace(entry, string.Format(ImageFormatRhematic, bracketless.Split("-")[0]));
          break;
        case "e":
          ReplaceEnemyPlaceholdersRhematic(entry, enemyCounter, bracketless.Remove(0, 1), ref result);
          enemyCounter += 1;
          break;
        case "g":
          ReplaceGatherPlaceholdersRhematic(entry, bracketless, ref result);
          break;
        case "i":
          ReplaceItemPlaceholders(entry, bracketless.Remove(0, 1), ref result);
          break;
        case "r":
          ReplaceRhematicImageRhematic(entry, bracketless.Remove(0, 1), ref result);
          break;
        case "f":
          ReplaceFacilityEstablishingShotRhematic(entry, bracketless, ref result);
          break;
        // v for eVent. I initially tried to use sc, but that collided with the image detector. This is the path of
        // least resistance.
        case "v":
          ReplaceSceneRhematic(entry, sceneCounter, bracketless, ref result);
          // Hacky, but there's some order of operations wrongness that results in this not being done after scenes
          // are injected otherwise.
          result = RemoveUnnecessaryBreaksRhematic(result);
          sceneCounter += 1;
          break;
        default:
          throw new InvalidDataException($"Unknown dynamic placeholder type: {dynamicType}");
      }
    }
    return result;
  }

  private void ReplaceSceneRhematic(string entry, int sceneCounter, string bracketless, ref string text)
  {
    var sceneName = bracketless.Remove(0, 1);
    var scenePath = Path.Join(Program.Config.SceneRoot, $"{sceneName}.txt");
    var headers = new SceneHeaders(scenePath);
    var participantsString = string.Join(string.Empty, headers.Participants);
    var buffer = File.ReadAllText(Util.ApplyAssemblyPath(SceneTemplatePath));
    buffer = buffer.Replace("{SceneIndex}", sceneCounter.ToString());
    buffer = buffer.Replace("{Title}", headers.Title);
    buffer = buffer.Replace("{Date}", headers.Date);
    buffer = buffer.Replace("{Time}", headers.Time);
    buffer = buffer.Replace("{Participants}", participantsString);
    buffer = buffer.Replace("{SceneComplete}", GetSceneContents(scenePath));
    text = text.Replace(entry, buffer);
  }

  /// <summary>
  /// I can never escape Team Fortress 2.
  /// </summary>
  private string Hat(string text)
  {
    var result = text;
    var realgaPorts = Program.Config.StaticPlaceholders.Where(
        entry => entry.Key.StartsWith("[Realga"))
      .Select(entry => entry.Key)
      .ToList();
    var randomHat = realgaPorts[new Random().Next() % realgaPorts.Count];
    result = result.Replace("[Realga]", randomHat);
    return result;
  }

  private string ReplaceCommentaryTagsRhematic(string text)
  {
    return text.Replace("(RealgaStart)", "<div class=\"quote rea\">")
      .Replace("(UnlockStart)", "<div class=\"quote basic\">")
      .Replace("(BasicStart)", "<div class=\"quote basic\">")
      .Replace("(GatherStart)", "<div class=\"quote gather\">")
      .Replace("(EnemyStart)", "<div class=\"quote enemy\">")
      .Replace("(End)", "</div>")
      .Replace("(UnlockEnd)", "</div>");
  }

  private string ReplaceStaticPlaceholdersRhematic(string text)
  {
    return Program.Config.StaticPlaceholders.Aggregate(text, (current, entry)
      => current.Replace(entry.Key, $"<img src=\"../img/{entry.Value}\">"));
  }

  private string ReplaceMusicPlaceholdersRhematic(string text)
  {
    var result = text;
    foreach (var entry in Program.Config.MusicPlaceholders)
    {
      var imagePath =
        $"<a href=\"{entry.Value.StandardMusicPath}\"><img src=\"../img/{entry.Value.StandardImagePath}\"></a><a href=\"{entry.Value.FmMusicPath}\"><img src=\"../img/{entry.Value.FmImagePath}\"></a>";
      result = result.Replace(entry.Key, imagePath);
    }
    return result;
  }

  private string RemoveUnnecessaryBreaksRhematic(string text)
  {
    var result = text;
    result = RemoveBreaksBefore.Aggregate(
      result, (current, entry) => current.Replace($"<br>{entry}", entry));
    result = RemoveBreaksAfter.Aggregate(
      result, (current, entry) => current.Replace($"{entry}<br>", entry));
    return result;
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
    EnemyWriteup.EnemyName = enemyName;
    EnemyWriteup.UpdateEnemyIndex = enemyCounter;
    EnemyWriteup.InstanceId = 1;
    string toReplaceWith = EnemyWriteup.GenerateRhematic();
    text = text.Replace(placeholder, toReplaceWith);
  }

  private void ReplaceRhematicImageRhematic(string placeholder, string bracketless, ref string text)
  {
    text = text.Replace(placeholder, string.Format(RhematicImageFormatRhematic, bracketless));
  }

  private void ReplaceFacilityEstablishingShotRhematic(string placeholder, string bracketless, ref string text)
  {
    // Bad way of doing this! This *will* bug out if you have a facility with a lowercase f in its name!
    // I'm not going to touch this for now, but this may need to be fixed in the future.
    var split = bracketless.Replace("f", string.Empty).Split("-");
    var facility = split[0];
    var hour = int.Parse(split[1].Substring(0, 2));
    text = text.Replace(
      placeholder,
      string.Format(RhematicImageFormatRhematic, $"EstablishingShots/{facility}/{hour}.webp"));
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
        var item = unlock.Items[0].Quantity > 1
          ? Program.Names.UseItemPlural[unlock.Items[0].Id]
          : Program.Names.UseItem[unlock.Items[0].Id];
        var itemSource = $" ({Program.DropSources[unlock.Items[0].Id]})";
        madeFrom = OneItemUnlock
          .Replace("{itemQuantity}", unlock.Items[0].Quantity.ToString())
          .Replace("{item}", item)
          .Replace("{itemSource}", itemSource);
      }
      else if (unlock.Items.Count == 2)
      {
        var item1 = unlock.Items[0].Quantity > 1
          ? Program.Names.UseItemPlural[unlock.Items[0].Id]
          : Program.Names.UseItem[unlock.Items[0].Id];
        var item2 = unlock.Items[1].Quantity > 1
          ? Program.Names.UseItemPlural[unlock.Items[1].Id]
          : Program.Names.UseItem[unlock.Items[1].Id];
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
        var item1 = unlock.Items[0].Quantity > 1
          ? Program.Names.UseItemPlural[unlock.Items[0].Id]
          : Program.Names.UseItem[unlock.Items[0].Id];
        var item2 = unlock.Items[1].Quantity > 1
          ? Program.Names.UseItemPlural[unlock.Items[1].Id]
          : Program.Names.UseItem[unlock.Items[1].Id];
        var item3 = unlock.Items[2].Quantity > 1
          ? Program.Names.UseItemPlural[unlock.Items[2].Id]
          : Program.Names.UseItem[unlock.Items[2].Id];
        var item1Source = $" ({Program.DropSources[unlock.Items[0].Id]}) ";
        var item2Source = $" ({Program.DropSources[unlock.Items[1].Id]})";
        var item3Source = $" ({Program.DropSources[unlock.Items[2].Id]})";
        madeFrom = ThreeItemUnlock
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
        var item = unlock.Items[0].Quantity > 1
          ? Program.Names.UseItemPlural[unlock.Items[0].Id]
          : Program.Names.UseItem[unlock.Items[0].Id];
        var itemSource = $" ({Program.DropSources[unlock.Items[0].Id]})";
        madeFrom = OneItemUnlock
          .Replace("{itemQuantity}", unlock.Items[0].Quantity.ToString())
          .Replace("{item}", item)
          .Replace("{itemSource}", itemSource);
      }
      else if (unlock.Items.Count == 2)
      {
        var item1 = unlock.Items[0].Quantity > 1
          ? Program.Names.UseItemPlural[unlock.Items[0].Id]
          : Program.Names.UseItem[unlock.Items[0].Id];
        var item2 = unlock.Items[1].Quantity > 1
          ? Program.Names.UseItemPlural[unlock.Items[1].Id]
          : Program.Names.UseItem[unlock.Items[1].Id];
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

  private string HandleFormattingTagsRhematic(string text)
  {
    return text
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
  /// Using the update name, and the optional file override, determines the path to the update file this replacer will
  /// be working on.
  /// </summary>
  private string DetermineFilePath(ReplaceOptions options)
  {
    var filename = options.FileOverride ?? Path.ChangeExtension(options.UpdateName, "txt");
    return Path.Combine(Program.Config.UpdateRoot, options.UpdateName, filename);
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
      ImageProcessor.Request request;
      int imageIndex;
      string actualName;
      // Why do I need to use Matches[1] for this very simple regex on this very simple string? I wish I knew.
      switch (entry.Value)
      {
        case ImageTypes.TopScreen:
          imageIndex = int.Parse(NumbersOnlyRegex().Matches(entry.Key)[1].Value) - 1;
          request = new ImageProcessor.Request
          {
            Crop = ImageProcessor.Request.CropType.TopScreen,
            SourceImagePath = rawImages[imageIndex],
            DestinationImagePath = Path.Combine(destDirectory, $"{entry.Key}.webp")
          };
          break;
        case ImageTypes.BottomScreen:
          imageIndex = int.Parse(NumbersOnlyRegex().Matches(entry.Key)[1].Value) - 1;
          request = new ImageProcessor.Request
          {
            Crop = ImageProcessor.Request.CropType.BottomScreen,
            SourceImagePath = rawImages[imageIndex],
            DestinationImagePath = Path.Combine(destDirectory, $"{entry.Key}.webp")
          };
          break;
        case ImageTypes.Uncropped:
          imageIndex = int.Parse(NumbersOnlyRegex().Matches(entry.Key)[1].Value) - 1;
          request = new ImageProcessor.Request
          {
            Crop = ImageProcessor.Request.CropType.Uncropped,
            SourceImagePath = rawImages[imageIndex],
            DestinationImagePath = Path.Combine(destDirectory, $"{entry.Key}.webp")
          };
          break;
        case ImageTypes.Special:
          actualName = entry.Key.Remove(0, 1);
          request = new ImageProcessor.Request
          {
            Crop = ImageProcessor.Request.CropType.Uncropped,
            SourceImagePath = rawImages.First(imagePath =>
              imagePath.StartsWith(Path.Combine(updatePath, "RawImages", actualName))),
            DestinationImagePath = Path.Combine(destDirectory, $"{entry.Key}.webp")
          };
          break;
        case ImageTypes.SpecialLossless:
          actualName = entry.Key.Remove(0, 2);
          request = new ImageProcessor.Request
          {
            Crop = ImageProcessor.Request.CropType.Uncropped,
            SourceImagePath = rawImages.First(imagePath =>
              imagePath.StartsWith(Path.Combine(updatePath, "RawImages", actualName))),
            DestinationImagePath = Path.Combine(destDirectory, $"{entry.Key}.webp"),
            Lossy = false
          };
          break;
        // May the gods have mercy on my soul.
        case ImageTypes.Animated:
          var split = entry.Key.Split('-');
          var filename = split[0];
          var inFrame = int.Parse(split[1]);
          var outFrame = int.Parse(split[2]);
          request = new ImageProcessor.AnimatedRequest
          {
            DestinationImagePath = Path.Combine(destDirectory, $"{filename}.webp"),
            InFrame = inFrame,
            OutFrame = outFrame
          };
          break;
        default:
          throw new NotImplementedException($"Unimplemented image type: {entry.Value}");
      }
      if (File.Exists(request.DestinationImagePath) && !allImages) continue;
      Processor.AddRequest(request);
      ProcessedImages.Add(request.DestinationImagePath);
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
    public bool IsClassOverview { get; init; }

    /// <summary>
    /// Whether the Next Update link should be commented out. Use for the most recent update, when there's
    /// nothing to link to.
    /// </summary>
    public bool UncommentNextUpdate { get; init; } = true;

    public DocumentHeaders(string path)
    {
      using var reader = new StreamReader(new FileStream(path, FileMode.Open));
      var buffer = reader.ReadLine();
      if (buffer == null)
      {
        throw new InvalidOperationException($"Somehow got null from first ReadLine() on this file: {path}");
      }
      if (buffer != "(HeadersStart)")
      {
        throw new InvalidDataException("You need to add headers to your update file.");
      }
      buffer = reader.ReadLine();
      while (buffer != "(HeadersEnd)")
      {
        if (buffer == null)
        {
          throw new InvalidOperationException($"Somehow null from ReadLine() on this file: {path}");
        }
        var split = buffer.Split(':');
        var configToken = split[0];
        var value = split[1];
        if (value.StartsWith(' '))
        {
          value = value.Remove(0, 1);
        } // Remove preceding whitespace.
        switch (configToken)
        {
          case "Title":
            Title = value;
            break;
          case "UpdateName":
            UpdateName = string.Join(":", split.Skip(1));
            break;
          case "Directory":
            Directory = value;
            break;
          case "Previous":
            Previous = value;
            break;
          case "Next":
            Next = value;
            break;
          case "IsClassOverview":
            IsClassOverview = bool.Parse(value);
            break;
          case "UncommentNextUpdate":
            UncommentNextUpdate = bool.Parse(value);
            break;
          default:
            throw new InvalidDataException($"Unknown update header: {configToken}");
        }
        buffer = reader.ReadLine();
      }
    }
  }

  private class SceneHeaders
  {
    /// <summary>
    /// The name of the scene. Automatically has "Event:" prepended to it.
    /// </summary>
    public string Title { get; } = "No Name Provided";

    /// <summary>
    /// The date the scene takes place on.
    /// </summary>
    public string Date { get; } = "No Date Provided";

    /// <summary>
    /// The time the scene occurs.
    /// </summary>
    public string Time { get; } = "No Time Provided";

    /// <summary>
    /// The characters that participate in the scene, using portrait placeholders.
    /// </summary>
    public List<string> Participants { get; } = [];

    public SceneHeaders(string path)
    {
      using var reader = new StreamReader(new FileStream(path, FileMode.Open));
      var buffer = reader.ReadLine();
      if (buffer != "(SceneHeadersStart)")
      {
        throw new InvalidDataException("You need to add headers to your scene file.");
      }
      buffer = reader.ReadLine();
      while (buffer != "(SceneHeadersEnd)")
      {
        if (buffer == null)
        {
          throw new InvalidOperationException($"Somehow got null on ReadLine() on this file: {path}");
        }
        var split = buffer.Split(':');
        var configToken = split[0];
        var value = split[1];
        if (value.StartsWith(' '))
        {
          value = value.Remove(0, 1);
        } // Remove preceding whitespace.
        switch (configToken)
        {
          case "Title":
            Title = value;
            break;
          case "Date":
            Date = value;
            break;
          case "Time":
            Time = value;
            break;
          case "Participants":
            var participants = value.Replace(" ", string.Empty).Split(',').ToList();
            foreach (var participant in participants)
            {
              Participants.Add($"[{participant}]");
            }
            break;
          default:
            throw new InvalidDataException($"Unknown scene header: {configToken}");
        }
        buffer = reader.ReadLine();
      }
    }
  }
}