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

  [GeneratedRegex(@"\(HeadersStart\).*\(HeadersEnd\)", RegexOptions.Singleline)]
  private partial Regex UpdateHeadersRegex();

  private readonly Config GameConfig;
  private readonly string UpdateRoot;
  private readonly string DbPath;
  private UpdateHeaders Headers;
  private readonly string RawText;
  private readonly StringBuilder Result;
  private readonly ImageDynamicPlaceholderProcessor3DS ImageDpProcessor;
  private readonly Template RhematicTemplate; 

  private readonly List<string> EnemyNameTable;
  private readonly List<string> GlobalItemNameTable;
  private List<DynamicPlaceholder> DynamicPlaceholders = [];
  private List<DynamicPlaceholder> ImagePlaceholders = [];
  private List<DynamicPlaceholder> ItemInsertPlaceholders = [];
  private List<DynamicPlaceholder> EnemyInsertPlaceholders = [];
  private List<DynamicPlaceholder> GatherInsertPlaceholders = [];
  
  private Dictionary<S32, ItemInsert> EquipInserts = null!;
  private Dictionary<S32, UnlockInsert> EquipUnlockInserts = null!;
  private Dictionary<S32, ItemInsert> UseInserts = null!;
  private Dictionary<S32, UnlockInsert> UseUnlockInserts = null!;
  private Dictionary<S32, EnemyInsert> EnemyInserts = null!;
  private Dictionary<(S32, string, string, S32), GatherInsert> GatherInserts = new();

  public Update(Config gameConfig, string dbPath, string updateRoot, string rawText, string avsPath)
  {
    GameConfig = gameConfig;
    EnemyNameTable = new Table(Path.Combine(GameConfig.GameDataRoot, "Monster", "Table", "enemynametable.tbl"));
    GlobalItemNameTable = new GlobalNameTable(new Dictionary<string, string>()
    {
      { GlobalNameTable.EquipItemNameKey, 
        Path.Combine(GameConfig.GameDataRoot, "Item", "equipitemnametable.tbl") },
      { GlobalNameTable.UseItemNameKey, 
        Path.Combine(GameConfig.GameDataRoot, "Item", "useitemnametable.tbl") },
      { GlobalNameTable.SkyItemNameKey, 
        Path.Combine(GameConfig.GameDataRoot, "Item", "skyitemname.tbl") }
    }, Games.EO4);
    UpdateRoot = updateRoot;
    DbPath = dbPath;
    RhematicTemplate = Template.Parse(File.ReadAllText(Path.Combine(GameConfig.SslptDataRoot, "RhematicTemplate.txt")));
    Directory.CreateDirectory(Path.Combine(UpdateRoot, "ProcessedImages"));
    ImageDpProcessor = new ImageDynamicPlaceholderProcessor3DS(UpdateRoot, avsPath);
    RawText = rawText;
    Result = new StringBuilder(rawText);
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
    Logger.LogInformation($"Found {DynamicPlaceholders.Count} dynamic placeholders.");
    var dynamicPlaceholderTypes = DynamicPlaceholders
      .Select(dp => dp.Type)
      .Distinct()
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
      .ForEach(gi => GatherInserts.TryAdd((gi.Floor, gi.XSector, gi.YSector, gi.SetId), gi));
    connection.Close();
    Logger.LogInformation("Loaded inserts from db.");
  }

  public void ProcessRhematicVersion()
  {
    Logger.LogInformation("Processing rhematic HTML version.");
    var htmlPath = Path.Combine(UpdateRoot, "index.html");
    // Remove header and trailing newline.
    Result.Replace($"{UpdateHeadersRegex().Match(RawText).Value}\r\n\r\n", string.Empty);
    ResolveRhematicRealgaHat();
    ResolveItemInsertPlaceholders();
    ResolveEnemyInsertPlaceholders();
    // These need to be done at the end, since inserts can contain static placeholders and image dynamic placeholders.
    ResolveRhematicTokens();
    ResolveStaticPlaceholders();
    ResolveImageDynamicPlaceholders();
    var finalText = RhematicTemplate.Render(new
    {
      DocumentTitle = Headers.Title,
      Headers.UpdateName,
      UpdateContents = Result.ToString(),
      HasNext = Headers.Next != null || Headers.IsClassOverview,
      NextUpdate = Headers.Next,
      HasPrevious = Headers.Previous != null || Headers.IsClassOverview,
      PreviousUpdate = Headers.Previous
    });
    File.WriteAllText(htmlPath, Uglify.Html(finalText).Code);
    Logger.LogInformation("Finished processing rhematic HTML version.");
  }

  private void ResolveItemInsertPlaceholders()
  {
    if (ItemInsertPlaceholders.Count == 0) { return; }
    ItemInsertPlaceholders.ForEach(ResolveItemInsertPlaceholder);
    Logger.LogInformation("Resolved item insert placeholders.");
  }

  private void ResolveItemInsertPlaceholder(DynamicPlaceholder ip)
  {
    var nameTableMatches = GlobalItemNameTable
      .Select((name, i) => (name, i))
      .Where(nt => nt.name == ip.Args[0])
      .ToList();
    // TODO disambiguation
    if (nameTableMatches.Count > 1)
    {
      Logger.LogWarning($"Ambiguous item name {ip.Args[0]}, defaulting to first result");
    }
    // This neglects sky items, but it's way too late and way too much effort to implement inserts for those.
    var isUseItem = nameTableMatches[0].i > 895;
    var itemInsert = isUseItem
      ? UseInserts[nameTableMatches[0].i - 895]
      : EquipInserts[nameTableMatches[0].i];
    var unlockInsert = isUseItem
      ? UseUnlockInserts[nameTableMatches[0].i - 895]
      : EquipUnlockInserts[nameTableMatches[0].i];
    var insertString = !string.IsNullOrWhiteSpace(itemInsert.Explain)
      ? $"[{itemInsert.Icon}] (b){itemInsert.Name}(/b) ((u){itemInsert.Explain}(/u)): " +
        $"{unlockInsert.All} {unlockInsert.Cost}"
      : $"[{itemInsert.Icon}] (b){itemInsert.Name}(/b): " +
          $"{unlockInsert.All} {unlockInsert.Cost}";
    Result.Replace(ip.RawText, insertString);
  }

  private void ResolveEnemyInsertPlaceholders()
  {
    if (EnemyInsertPlaceholders.Count == 0) { return; }
    EnemyInsertPlaceholders.ForEach(ResolveEnemyInsertPlaceholder);
    Logger.LogInformation("Resolved enemy insert placeholders.");
  }

  private void ResolveEnemyInsertPlaceholder(DynamicPlaceholder ep)
  {
    var nameTableMatches = EnemyNameTable
      .Select((name, i) => (name, i))
      .Where(nt => nt.name == ep.Args[0])
      .ToList();
    // TODO disambiguation
    if (nameTableMatches.Count > 1)
    {
      Logger.LogWarning($"Ambiguous enemy name {ep.Args[0]}, defaulting to first result");
    }
    var insertString = EnemyInserts[nameTableMatches[0].i].Text;
    Result.Replace(ep.RawText, insertString);
  }

  private void ResolveRhematicRealgaHat()
  {
    var randomRealgaIndex = new Random().Next(0, GameConfig.StaticPlaceholders
        .Count(sp => sp.Key.StartsWith("[Realga")));
    var randomRealga = GameConfig.StaticPlaceholders
      .Where(sp => sp.Key.StartsWith("[Realga"))
      .Select(sp => sp)
      .ToList()[randomRealgaIndex].Key;
    Result.Replace("[Realga]", randomRealga);
    Logger.LogInformation("Randomized Realga's hat.");
  }

  private void ResolveRhematicTokens()
  {
    GameConfig.RhematicTokens
      .ForEach(rt => Result.Replace(rt.Token, rt.ResolvesTo));
    Logger.LogInformation("Resolved rhematic tokens.");
  }

  private void ResolveStaticPlaceholders()
  {
    GameConfig.StaticPlaceholders
      .Select(kvp => (kvp.Key, kvp.Value))
      .ToList()
      .ForEach(sp => Result.Replace($"{sp.Key}", $"<img src=\"../img/{sp.Value}\">"));
    Logger.LogInformation("Resolved static placeholders.");
  }

  private void ResolveImageDynamicPlaceholders()
  {
    ImagePlaceholders
      .ForEach(ip => Result.Replace(ip.RawText, ip.ToImgTag()));
    var enemyGraphicPlaceholders = 
      DynamicPlaceholder.DynamicPlaceholderRegex().Matches(Result.ToString())
      .Select(m => new DynamicPlaceholder(m.Value))
      .Where(dp => dp.Type == DynamicPlaceholderTypes.EnemyGraphicImage)
      .ToList();
    enemyGraphicPlaceholders
      .ForEach(egp => Result.Replace(egp.RawText, $"<img src=\"../img/Enemy/{egp.Args[0]}.webp\">"));
    Logger.LogInformation("Resolved image dynamic placeholders.");
  }

  public void ProcessImages()
  {
    Logger.LogInformation("Processing images.");
    ImageDpProcessor.ProcessImages(ImagePlaceholders);
    Logger.LogInformation("Finished processing images.");
  }
}