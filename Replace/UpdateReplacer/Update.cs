using System.Text;
using System.Text.RegularExpressions;
using Dapper;
using LibEtrian;
using LibEtrian.Item;
using LibEtrian.Text.Types;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using NUglify;
using Replace.Image;
using Scriban;
using Shared;
using Shared.Inserts;

namespace Replace.UpdateReplacer;

public partial class Update
{
  private static ILogger Logger = Program.LoggerFactory.CreateLogger<Update>();

  [GeneratedRegex(@"\(HeadersStart\).*?\(HeadersEnd\)", RegexOptions.Singleline)]
  private partial Regex UpdateHeadersRegex();

  [GeneratedRegex(@"\(SceneHeadersStart\).*?\(SceneHeadersEnd\)", RegexOptions.Singleline)]
  private partial Regex SceneHeadersRegex();

  [GeneratedRegex(@"\(UnlockStart\).*?\(UnlockEnd\)", RegexOptions.Singleline)]
  private partial Regex UnlockBoxRegex();

  private readonly Config GameConfig;
  private readonly string UpdateRoot;
  private readonly string DbPath;
  public readonly UpdateHeaders Headers;
  private readonly string RawText;
  // I *was* using a StringBuilder for this, but then Rider's debugger suddenly started having horrific memory leaks
  // with the StringBuilder, so I have to rever to a plain string for the debugger to not be unusably slow.
  private string Result;
  private readonly ImageDynamicPlaceholderProcessor3DS ImageDpProcessor;
  private readonly Template RhematicTemplate;

  private readonly List<string> EnemyNameTable;
  private List<string> GlobalItemNameTable;
  private List<DynamicPlaceholder> DynamicPlaceholders = [];
  private List<DynamicPlaceholder> ImagePlaceholders = [];
  private List<DynamicPlaceholder> ItemInsertPlaceholders = [];
  private List<DynamicPlaceholder> EnemyInsertPlaceholders = [];
  private List<DynamicPlaceholder> GatherInsertPlaceholders = [];
  private List<DynamicPlaceholder> SceneInsertPlaceholders = [];

  private Dictionary<S32, ItemInsert> EquipInserts = null!;
  private Dictionary<S32, UnlockInsert> EquipUnlockInserts = null!;
  private Dictionary<S32, ItemInsert> UseInserts = null!;
  private Dictionary<S32, UnlockInsert> UseUnlockInserts = null!;
  private Dictionary<S32, EnemyInsert> EnemyInserts = null!;
  private Dictionary<(S32, S32, string, string, S32), GatherInsert> GatherInserts = new();

  private readonly string SceneTemplate;

  public Update(
    Config gameConfig,
    string game, 
    string dbPath, 
    string updateRoot, 
    string rawText, 
    string avsPath,
    S32 useItemOffset = 924)
  {
    GameConfig = gameConfig;
    EnemyNameTable = new Table(Path.Combine(GameConfig.GameDataRoot, "Monster", "Table", "enemynametable.tbl"));
    InitGlobalItemNameTable(game);
    UpdateRoot = updateRoot;
    DbPath = dbPath;
    RhematicTemplate = Template.Parse(File.ReadAllText(Path.Combine(GameConfig.SslptDataRoot, "RhematicTemplate.txt")));
    ImageDpProcessor = new ImageDynamicPlaceholderProcessor3DS(UpdateRoot, avsPath);
    SceneTemplate = File.ReadAllText(Path.Combine(GameConfig.SslptDataRoot, "SceneTemplate.txt"));
    RawText = rawText;
    Result = rawText;
    Logger.LogInformation("Preprocessing update.");
    if (!UpdateHeadersRegex().IsMatch(rawText))
    {
      throw new InvalidDataException("Update is missing headers section");
    }
    Headers = new UpdateHeaders(UpdateHeadersRegex().Match(RawText).Value);
    Logger.LogInformation("Loaded headers.");
    DynamicPlaceholderPreprocessing();
    LoadCachedInserts();
  }

  private void InitGlobalItemNameTable(string game)
  {
    switch (game)
    {
      case "EO4":
        GlobalItemNameTable = new GlobalNameTable(new Dictionary<string, string>()
        {
          {
            GlobalNameTable.EquipItemNameKey,
            Path.Combine(GameConfig.GameDataRoot, "Item", "equipitemnametable.tbl")
          },
          {
            GlobalNameTable.UseItemNameKey,
            Path.Combine(GameConfig.GameDataRoot, "Item", "useitemnametable.tbl")
          },
          {
            GlobalNameTable.SkyItemNameKey,
            Path.Combine(GameConfig.GameDataRoot, "Item", "skyitemname.tbl")
          }
        }, Games.EO4);
        break;
      case "EO5":
        GlobalItemNameTable = new GlobalNameTable(new Dictionary<string, string>()
        {
          {
            GlobalNameTable.EquipItemNameKey,
            Path.Combine(GameConfig.GameDataRoot, "Item", "equipitemnametable.tbl")
          },
          {
            GlobalNameTable.UseItemNameKey,
            Path.Combine(GameConfig.GameDataRoot, "Item", "useitemnametable.tbl")
          },
          {
            GlobalNameTable.FoodItemNameKey,
            Path.Combine(GameConfig.GameDataRoot, "Item", "fooditemname.tbl")
          }
        }, Games.EO5);
        break;
    }
  }

  private void DynamicPlaceholderPreprocessing()
  {
    DynamicPlaceholders = DynamicPlaceholder.DynamicPlaceholderRegex().Matches(RawText)
      .Select(m => new DynamicPlaceholder(m.Value))
      .ToList();
    ImagePlaceholders = DynamicPlaceholders
      .Where(dp => DynamicPlaceholder.ImageTypes.Contains(dp.Type))
      .ToList();
    ItemInsertPlaceholders = DynamicPlaceholders
      .Where(dp => dp.Type == DynamicPlaceholderTypes.ItemInsert)
      .ToList();
    EnemyInsertPlaceholders = DynamicPlaceholders
      .Where(dp => dp.Type == DynamicPlaceholderTypes.EnemyInsert)
      .ToList();
    GatherInsertPlaceholders = DynamicPlaceholders
      .Where(dp => dp.Type == DynamicPlaceholderTypes.GatherInsert)
      .ToList();
    SceneInsertPlaceholders = DynamicPlaceholders
      .Where(dp => dp.Type == DynamicPlaceholderTypes.SceneInsert)
      .ToList();
    Logger.LogInformation($"Found {DynamicPlaceholders.Count} dynamic placeholders.");
    var dynamicPlaceholderTypes = DynamicPlaceholders
      .Select(dp => dp.Type)
      .Distinct()
      .OrderBy(dpt => (S32)dpt)
      .ToList();
    foreach (var dpType in dynamicPlaceholderTypes)
    {
      Logger.LogInformation($"  {dpType.ToString()} x{DynamicPlaceholders
        .Count(dp => dp.Type == dpType)}");
    }
  }

  private void LoadCachedInserts()
  {
    using var connection = new SqliteConnection($"Data Source={DbPath}");
    connection.Open();
    var sqlQuery = "SELECT * FROM EquipItems";
    EquipInserts = connection.Query<ItemInsert>(sqlQuery)
      .Select(ii => new { ii.ItemId, ii })
      .ToDictionary(ii => ii.ItemId, ii => ii.ii);
    sqlQuery = "SELECT * FROM EquipUnlock";
    EquipUnlockInserts = connection.Query<UnlockInsert>(sqlQuery)
      .Select(ui => new { ui.ItemId, ui })
      .ToDictionary(ui => ui.ItemId, ui => ui.ui);
    sqlQuery = "SELECT * FROM UseItems";
    UseInserts = connection.Query<ItemInsert>(sqlQuery)
      .Select(ii => new { ii.ItemId, ii })
      .ToDictionary(ii => ii.ItemId, ii => ii.ii);
    sqlQuery = "SELECT * FROM UseUnlock";
    UseUnlockInserts = connection.Query<UnlockInsert>(sqlQuery)
      .Select(ui => new { ui.ItemId, ui })
      .ToDictionary(ui => ui.ItemId, ui => ui.ui);
    sqlQuery = "SELECT * FROM EnemyInserts";
    EnemyInserts = connection.Query<EnemyInsert>(sqlQuery)
      .Select(ei => new { ei.EnemyId, ei })
      .ToDictionary(ei => ei.EnemyId, ei => ei.ei);
    // Loading gather inserts is done differently to avoid collisions between points within the same sector on the same
    // floor. This occurs in EO4 primarily in Golden Lair.
    sqlQuery = "SELECT * FROM GatherInserts";
    connection.Query<GatherInsert>(sqlQuery)
      .ToList()
      .ForEach(gi => GatherInserts.TryAdd((gi.Floor, gi.PointId, gi.XSector, gi.YSector, gi.SetId), gi));
    connection.Close();
    Logger.LogInformation("Loaded inserts from db.");
  }

  public void ProcessRhematicVersion()
  {
    Logger.LogInformation("Processing rhematic HTML version.");
    var htmlPath = Path.Combine(UpdateRoot, "index.html");
    // Remove header and trailing newline.
    Result = Result.Replace($"{UpdateHeadersRegex().Match(RawText).Value}\n\n", string.Empty);
    Result = Result.Replace($"{UpdateHeadersRegex().Match(RawText).Value}\r\n\r\n", string.Empty);
    // This section involves anything that can be done before static placeholders and image dynamic placeholders are
    // handled.
    FormatUnlockBoxes();
    ResolveRhematicRealgaHat();
    ResolveItemInsertPlaceholders();
    ResolveEnemyInsertPlaceholders();
    ResolveGatherInsertPlaceholders();
    ResolveSceneInsertPlaceholders();
    // These need to be done at the end, since inserts can contain static placeholders and image dynamic placeholders.
    ResolveRhematicTokens();
    ResolveStaticAndMusicPlaceholders();
    ResolveImageDynamicPlaceholders();
    // Final HTML output.
    var finalText = RhematicTemplate.Render(new
    {
      DocumentTitle = Headers.Title,
      Headers.UpdateName,
      UpdateContents = GetTextWithBrTags(),
      HasNext = Headers is { Next: not null, IsClassOverview: false },
      NextUpdate = Headers.Next,
      HasPrevious = Headers is { Previous: not null, IsClassOverview: false },
      PreviousUpdate = Headers.Previous
    });
    File.WriteAllText(htmlPath, Uglify.Html(finalText).Code);
    Logger.LogInformation("Finished processing rhematic HTML version.");
  }

  private void FormatUnlockBoxes()
  {
    var boxes = UnlockBoxRegex().Matches(Result).Select(box => box.Value).ToList();
    if (boxes.Count == 0)
    {
      return;
    }
    boxes.ForEach(box => Result = Result.Replace(box, FormatUnlockBox(box)));
    Logger.LogInformation("Formatted unlock boxes.");
  }

  private string FormatUnlockBox(string box)
  {
    return $"(UnlockStart)(ul){string.Concat(box.Split("\n")
      .Where(line => !line.Contains("Unlock"))
      .Select(line => $"(li){line}(/li)"))}" +
           $"(/ul)(UnlockEnd)";
  }

  private void ResolveItemInsertPlaceholders()
  {
    if (ItemInsertPlaceholders.Count == 0)
    {
      return;
    }
    ItemInsertPlaceholders.ForEach(ResolveItemInsertPlaceholder);
    Logger.LogInformation("Resolved item insert placeholders.");
  }

  private void ResolveItemInsertPlaceholder(DynamicPlaceholder ip)
  {
    var nameTableMatches = GlobalItemNameTable
      .Select((name, i) => (name, i))
      .Where(nt => nt.name == ip.Args[0].Replace("'", "’"))
      .ToList();
    if (nameTableMatches.Count == 0)
    {
      Logger.LogWarning($"Unable to find an item with name {ip.Args[0]}");
      return;
    }
    // TODO disambiguation
    if (nameTableMatches.Count > 1)
    {
      Logger.LogWarning($"Ambiguous item name {ip.Args[0]}, defaulting to first result");
    }
    var isUseItem = nameTableMatches[0].i > GameConfig.UseItemOffset;
    var itemInsert = isUseItem
      ? UseInserts[nameTableMatches[0].i - GameConfig.UseItemOffset]
      : EquipInserts[nameTableMatches[0].i];
    var unlockInsert = isUseItem
      ? UseUnlockInserts[nameTableMatches[0].i - GameConfig.UseItemOffset]
      : EquipUnlockInserts[nameTableMatches[0].i];
    var insertString = !string.IsNullOrWhiteSpace(itemInsert.Explain)
      ? $"[{itemInsert.Icon}] (b){itemInsert.Name}(/b) ((u){itemInsert.Explain}(/u)): " +
        $"{unlockInsert.All} {unlockInsert.Cost}"
      : $"[{itemInsert.Icon}] (b){itemInsert.Name}(/b): " +
        $"{unlockInsert.All} {unlockInsert.Cost}";
    Result = Result.Replace(ip.RawText, insertString.Replace("’", "'"));
  }

  private void ResolveEnemyInsertPlaceholders()
  {
    if (EnemyInsertPlaceholders.Count == 0)
    {
      return;
    }
    EnemyInsertPlaceholders.ForEach(ResolveEnemyInsertPlaceholder);
    Logger.LogInformation("Resolved enemy insert placeholders.");
  }

  private void ResolveEnemyInsertPlaceholder(DynamicPlaceholder ep)
  {
    var nameTableMatches = EnemyNameTable
      .Select((name, i) => (name, i))
      .Where(nt => nt.name == ep.Args[0])
      .ToList();
    var nameTableMatch = nameTableMatches[0];
    switch (nameTableMatches.Count)
    {
      case > 1 when ep.Args.Length == 1:
        Logger.LogWarning($"Ambiguous enemy name {ep.Args[0]}, defaulting to first result");
        break;
      case > 1 when ep.Args.Length > 1:
        nameTableMatch = nameTableMatches[S32.Parse(ep.Args[1])];
        break;
    }
    // Handles replacing the id used for simple/complete swapping.
    var updateScopeId = EnemyInsertPlaceholders.IndexOf(ep);
    var result = new StringBuilder();
    result.Append(EnemyInserts[nameTableMatch.i].Text);
    // Handle replacing rhematic tokens now, so that we can put the enemy scope ID in.
    GameConfig.RhematicTokens
      .ForEach(rt => result.Replace(rt.Token, rt.ResolvesTo));
    result.Replace("{id}", updateScopeId.ToString());
    Result = Result.Replace(ep.RawText, result.ToString());
  }

  private void ResolveGatherInsertPlaceholders()
  {
    if (GatherInsertPlaceholders.Count == 0)
    {
      return;
    }
    GatherInsertPlaceholders.ForEach(ResolveGatherInsertPlaceholder);
    Logger.LogInformation("Resolved gather insert placeholders.");
  }

  private void ResolveGatherInsertPlaceholder(DynamicPlaceholder ep)
  {
    // The point ID logic is to help resolve collisions between different points in the same sector, such as
    // Golden Deer Keep A3, which has both a take and mine point in it.
    var pointId = GatherInserts
      .FirstOrDefault(gi =>
        gi.Key.Item1 == S32.Parse(ep.Args[0]) && gi.Key.Item3 == ep.Args[2] && gi.Key.Item4 == ep.Args[1])
      .Key.Item2;
    if (ep.Args.Length == 5)
    {
      pointId = S32.Parse(ep.Args[4]);
    }
    var keyTuple = (S32.Parse(ep.Args[0]), pointId, ep.Args[2], ep.Args[1], S32.Parse(ep.Args[3]));
    Result = Result.Replace(ep.RawText, $"(GatherStart){GatherInserts[keyTuple].Text}(End)");
  }

  private void ResolveSceneInsertPlaceholders()
  {
    if (SceneInsertPlaceholders.Count == 0)
    {
      return;
    }
    SceneInsertPlaceholders
      .Select((s, i) => (s, i))
      .ToList()
      .ForEach(st => ResolveSceneInsertPlaceholder(st.s, st.i));
    Logger.LogInformation("Resolved scene insert placeholders.");
  }

  private void ResolveSceneInsertPlaceholder(DynamicPlaceholder sp, S32 index)
  {
    var expectedScenePath = Path.Combine(GameConfig.SceneRoot, $"{sp.Args[0]}.txt");
    if (!File.Exists(expectedScenePath))
    {
      throw new FileNotFoundException($"Could not find scene {Path.GetFileNameWithoutExtension(expectedScenePath)}");
    }
    Logger.LogInformation($"Loading scene {sp.Args[0]}.");
    var sceneText = File.ReadAllText(expectedScenePath);
    var sceneHeaders = new SceneHeaders(SceneHeadersRegex().Match(sceneText).Value);
    var sceneObject = SceneTemplate
      .Replace("{SceneIndex}", index.ToString())
      .Replace("{Title}", sceneHeaders.Title)
      .Replace("{Date}", sceneHeaders.Date)
      .Replace("{Time}", sceneHeaders.Time)
      .Replace("{Participants}", sceneHeaders.Participants)
      .Replace("{SceneComplete}", SceneHeadersRegex().Replace(sceneText, string.Empty));
    Result = Result.Replace(sp.RawText, sceneObject.Replace("\r\n", "\n"));
  }

  private void ResolveRhematicRealgaHat()
  {
    var randomRealgaIndex = new Random().Next(0, GameConfig.StaticPlaceholders
      .Count(sp => sp.Key.StartsWith("[Realga")));
    var randomRealga = GameConfig.StaticPlaceholders
      .Where(sp => sp.Key.StartsWith("[Realga"))
      .Select(sp => sp)
      .ToList()[randomRealgaIndex].Key;
    Result = Result.Replace("[Realga]", randomRealga);
    Logger.LogInformation("Randomized Realga's hat.");
  }

  private void ResolveRhematicTokens()
  {
    GameConfig.RhematicTokens
      .ForEach(rt => Result = Result.Replace(rt.Token, rt.ResolvesTo));
    Logger.LogInformation("Resolved rhematic tokens.");
  }

  private void ResolveStaticAndMusicPlaceholders()
  {
    GameConfig.StaticPlaceholders
      .Select(kvp => (kvp.Key, kvp.Value))
      .ToList()
      .ForEach(sp => Result = Result.Replace(sp.Key, $"<img src=\"../img/{sp.Value}\">"));
    GameConfig.MusicPlaceholders
      .Select(kvp => (kvp.Key, kvp.Value))
      .ToList()
      .ForEach(sp => Result = Result.Replace(sp.Key, sp.Value));
    Logger.LogInformation("Resolved static placeholders and music placeholders.");
  }

  private void ResolveImageDynamicPlaceholders()
  {
    ImagePlaceholders
      .ForEach(ip => Result = Result.Replace(ip.RawText, ip.ToImgTag()));
    var enemyGraphicPlaceholders =
      DynamicPlaceholder.DynamicPlaceholderRegex().Matches(Result)
        .Select(m => new DynamicPlaceholder(m.Value))
        .Where(dp => dp.Type == DynamicPlaceholderTypes.EnemyGraphicImage)
        .ToList();
    enemyGraphicPlaceholders
      .ForEach(egp => 
        Result = Result.Replace(egp.RawText, $"<img src=\"../img/Enemy/{egp.Args[0]}.webp\">"));
    var legacyRhematicImagePlaceholders =
      DynamicPlaceholder.DynamicPlaceholderRegex().Matches(Result)
        .Select(m => new DynamicPlaceholder(m.Value))
        .Where(dp => dp.Type == DynamicPlaceholderTypes.LegacyRhematicImage)
        .ToList();
    legacyRhematicImagePlaceholders
      .ForEach(egp => Result = Result.Replace(egp.RawText, $"<img src=\"../img/{egp.Args[0]}\">"));
    var establishingShotPlaceholders =
      DynamicPlaceholder.DynamicPlaceholderRegex().Matches(Result)
        .Select(m => new DynamicPlaceholder(m.Value))
        .Where(dp => dp.Type == DynamicPlaceholderTypes.EstablishingImage)
        .ToList();
    establishingShotPlaceholders
      .ForEach(egp => Result = Result.Replace(
        egp.RawText, 
        $"<img src=\"../img/EstablishingShots/{egp.Args[0]}/{egp.Args[1]}.webp\">"));
    Logger.LogInformation("Resolved image dynamic placeholders.");
  }

  private string GetTextWithBrTags()
  {
    Result = Result.Replace("\r\n", "\n");
    return string.Concat(Result.Split("\n")
        .Select(l => LineShouldHaveBrTag(l.Trim())
          ? $"{l.Trim()}<br>"
          : $"{l.Trim()}"))
      // One final bit of kinda jank cleanup: remove preceding and following linebreaks from quote divs.
      .Replace("<br><div class=\"quote", "<div class=\"quote")
      .Replace("</div><br>", "</div>");
  }

  private static bool LineShouldHaveBrTag(string line)
  {
    // Don't linebreak after div openers.
    if (line.StartsWith("<div"))
    {
      return false;
    }
    // Don't linebreak after div closers.
    if (line.EndsWith("</div>"))
    {
      return false;
    }
    // Don't linebreak after table tag openers and closers.
    if (line.StartsWith("<t") || line.StartsWith("</t"))
    {
      return false;
    }
    // Don't linebreak after list openers and closers.
    if (line.StartsWith("<ul") || line.StartsWith("</ul"))
    {
      return false;
    }
    // Don't linebreak after list node openers and closers.
    return !line.StartsWith("<li") && !line.StartsWith("</li");
  }

  public List<string> ProcessImages()
  {
    Logger.LogInformation("Processing images.");
    ImageDpProcessor.ProcessImages(ImagePlaceholders);
    // Hack to make sure everything is processed. Since switching to Linux, I've been running into an occasional
    // issue where the processor reports "all done" before everything is actually written. I assume this is an
    // issue with the AVIF library I'm using. Since I don't want to delve into that mess to fix it, this should
    // do: stall until the processed images directory's file count matches the expected count.
    var processedDirListing = Directory.GetFiles(Path.Combine(UpdateRoot, "ProcessedImages"));
    while (processedDirListing.Length != ImagePlaceholders.Count)
    {
      processedDirListing = Directory.GetFiles(UpdateRoot, "ProcessedImages");
    }
    Logger.LogInformation("Finished processing images.");
    return ImageDpProcessor.ProcessedImages;
  }
}