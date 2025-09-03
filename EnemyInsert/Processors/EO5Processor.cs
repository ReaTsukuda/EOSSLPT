using System.Text.RegularExpressions;
using Dapper;
using LibEtrian;
using LibEtrian.Enemy.EnemyData;
using LibEtrian.Enemy.EnemyGraphic;
using LibEtrian.Item;
using LibEtrian.Text.Types;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Scriban;
using Shared;
using Shared.Inserts;

namespace EnemyInsert.Processors;

public partial class EO5Processor(string dbPath, Config gameConfig) : Processor(dbPath, gameConfig)
{
  private static readonly ILogger Logger = Program.LoggerFactory.CreateLogger<EO5Processor>();

  private readonly string DbPath = dbPath;

  private readonly Config GameConfig = gameConfig;

  [GeneratedRegex("\r\n\r\n*")]
  private partial Regex ExcessiveNewlineCarriageReturnRegex();

  [GeneratedRegex("\n\n\n*")]
  private partial Regex ExcessiveNewlineRegex();

  [GeneratedRegex(@"\(.*\)")]
  private partial Regex EnemyIdInParenthesesRegex();

  private const string IndentationToken = "  ";

  private readonly Template EnemyMarkupTemplate = Template.Parse(File.ReadAllText(
    Path.Combine(gameConfig.SslptDataRoot, "EnemyTemplate.txt")));

  private readonly Table EnemyNames = new(
    Path.Combine(gameConfig.GameDataRoot, "Monster", "Table", "enemynametable.tbl"));

  private readonly List<EnemyDataV3> Enemies = TableBuilder.BuildTable<EnemyDataV3>(
    Path.Combine(gameConfig.GameDataRoot, "Monster", "Table", "enemydata.tbl"));

  private readonly List<EnemyGraphicEntryV3> EnemyGraphicTable = TableBuilder.BuildTable<EnemyGraphicEntryV3>(
    Path.Combine(gameConfig.GameDataRoot, "Monster", "Table", "enemygraphic.tbl"));

  private readonly List<UnlockEntryV2> EquipUnlocks = TableBuilder.BuildTable<UnlockEntryV2>(
    Path.Combine(gameConfig.GameDataRoot, "Item", "equipitemcompound.tbl"));

  private readonly List<UnlockEntryV2> UseUnlocks = TableBuilder.BuildTable<UnlockEntryV2>(
    Path.Combine(gameConfig.GameDataRoot, "Item", "useitemcompound.tbl"));

  private Dictionary<S32, ItemInsert> EquipInserts = null!;
  private Dictionary<S32, UnlockInsert> EquipUnlockInserts = null!;
  private Dictionary<S32, ItemInsert> UseInserts = null!;
  private Dictionary<S32, UnlockInsert> UseUnlockInserts = null!;
  private Dictionary<S32, string> SpecialSections = null!;
  private Dictionary<S32, string> SkillSimpleSections = null!;
  private Dictionary<S32, string> SkillCompleteSections = null!;
  private Dictionary<S32, string> AiSimpleSections = null!;
  private Dictionary<S32, string> AiCompleteSections = null!;
  private Dictionary<S32, string> DropSections = null!;

  private readonly Dictionary<S32, string> ConditionalDropStrings = new()
  {
    { 4, "Obtained by killing the enemy with (u)non-elemental damage(/u)." },
    { 8, "Obtained by killing the enemy with (u)cut damage(/u)." },
    { 10, "Obtained by killing the enemy with (u)stab damage(/u)." },
    { 12, "Obtained by killing the enemy with (u)bash damage(/u)." },
    { 14, "Obtained by killing the enemy with (u)fire damage(/u)." },
    { 16, "Obtained by killing the enemy with (u)ice damage(/u)." },
    { 18, "Obtained by killing the enemy with (u)volt damage(/u)." },
    { 20, "Obtained by killing the enemy (u)while it is afflicted with poison(/u)." },
    { 22, "Obtained by killing the enemy with (u)poison damage(/u)." },
    { 24, "Obtained by killing the enemy (u)while it is afflicted with paralysis(/u)." },
    { 26, "Obtained by killing the enemy (u)while it is afflicted with blind(/u)." },
    { 28, "Obtained by killing the enemy (u)while it is afflicted with panic(/u)." },
    { 32, "Obtained by killing the enemy with (u)curse damage(/u)." },
    { 34, "Obtained by killing the enemy (u)while it is afflicted with sleep(/u)." },
    { 38, "Obtained by (u)petrifying(/u) the enemy." },
    { 40, "Obtained by (u)instantly killing(/u) the enemy." },
    { 42, "Obtained by killing the enemy (u)while its head is bound(/u)." },
    { 44, "Obtained by killing the enemy (u)while its arms are bound(/u)." },
    { 46, "Obtained by killing the enemy (u)while its legs are bound(/u)." },
    { 48, "Obtained by killing the enemy (u)while it is fully bound(/u)." },
    { 50, "Obtained by killing the enemy (u)on the first turn(/u)." },
    { 60, "Obtained if the conditional drop was not obtained." },
    { 80, "Obtained by killing the enemy with (u)physical damage(/u)." },
    { 82, "Obtained by killing the enemy with (u)elemental damage(/u)." },
    { 84, "Obtained by killing the enemy (u)while any of its body parts are bound(/u)." },
    { 86, "Obtained from the enemy (u)killing itself with Explosion(/u)." },
  };

  public override void Process()
  {
    // Database setup.
    using var connection = new SqliteConnection($"Data Source={DbPath}");
    connection.Open();
    // A bunch of loading from other sources, be it the db or disk.
    Logger.LogInformation("Loading inserts from database.");
    LoadCachedInserts(connection);
    Logger.LogInformation("Loading enemy sections from disk.");
    LoadEnemySectionsFromDisk();
    Logger.LogInformation("Loading drops.");
    DropSections = Enemies
      .Select((e, i) => (e, i))
      .ToDictionary(et => et.i, et => DropWriteupFormatter.GetDropWriteups(
        et.e.Drops, EquipUnlocks, UseUnlocks, EquipInserts, UseInserts, EquipUnlockInserts, UseUnlockInserts,
        ConditionalDropStrings));
    // Enemy insert transaction. Clear tables first.
    Logger.LogInformation("Creating enemy insert transaction.");
    var command = connection.CreateCommand();
    command.CommandText = "DELETE FROM EnemyInserts;";
    command.ExecuteNonQuery();
    command = connection.CreateCommand();
    command.CommandText = "BEGIN";
    command.ExecuteNonQuery();
    // Prepare each enemy insert.
    Logger.LogInformation("Generating writeups and preparing insert objects.");
    foreach (var enemyInsert in Enemies
               .Select((e, i) => (i, GetEnemyWriteup(i, e)))
               .Select(et => new Shared.Inserts.EnemyInsert(et.i, et.Item2)))
    {
      command = connection.CreateCommand();
      command.CommandText = "INSERT INTO EnemyInserts VALUES ($EnemyId, $Text)";
      command.Parameters.AddWithValue("$EnemyId", enemyInsert.EnemyId);
      command.Parameters.AddWithValue("$Text", enemyInsert.Text);
      command.ExecuteNonQuery();
    }
    // Execute transaction.
    command = connection.CreateCommand();
    command.CommandText = "END";
    command.ExecuteNonQuery();
    Logger.LogInformation("Executed transaction successfully.");
  }

  private void LoadCachedInserts(SqliteConnection connection)
  {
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
  }

  private void LoadEnemySectionsFromDisk()
  {
    SpecialSections = Util.GetEnemyResourcesUsingRegex(
      Path.Combine(GameConfig.SslptDataRoot, "Enemy", "Special"),
      IndentationToken,
      EnemyIdInParenthesesRegex());
    SkillSimpleSections = Util.GetEnemyResourcesUsingRegex(
      Path.Combine(GameConfig.SslptDataRoot, "Enemy", "SkillSimple"),
      IndentationToken,
      EnemyIdInParenthesesRegex());
    SkillCompleteSections = Util.GetEnemyResourcesUsingRegex(
      Path.Combine(GameConfig.SslptDataRoot, "Enemy", "SkillComplete"),
      IndentationToken,
      EnemyIdInParenthesesRegex());
    AiSimpleSections = Util.GetEnemyResourcesUsingRegex(
      Path.Combine(GameConfig.SslptDataRoot, "Enemy", "AiSimple"),
      IndentationToken,
      EnemyIdInParenthesesRegex());
    AiCompleteSections = Util.GetEnemyResourcesUsingRegex(
      Path.Combine(GameConfig.SslptDataRoot, "Enemy", "AiComplete"),
      IndentationToken,
      EnemyIdInParenthesesRegex());
  }

  private string GetEnemyWriteup(S32 enemyId, EnemyDataV3 enemy)
  {
    // Render template.
    var hasDrops = DropSections.TryGetValue(enemyId, out var drops)
                   && !string.IsNullOrWhiteSpace(drops);
    var hasSpecial = SpecialSections.TryGetValue(enemyId, out var special)
                     && !string.IsNullOrWhiteSpace(special);
    var hasSkillsSimple = SkillSimpleSections.TryGetValue(enemyId, out var skillsSimple)
                          && !string.IsNullOrWhiteSpace(skillsSimple);
    var hasSkillsComplete = SkillCompleteSections.TryGetValue(enemyId, out var skillsComplete)
                            && !string.IsNullOrWhiteSpace(skillsComplete);
    var hasAiSimple = AiSimpleSections.TryGetValue(enemyId, out var aiSimple)
                      && !string.IsNullOrWhiteSpace(aiSimple);
    var hasAiComplete = AiCompleteSections.TryGetValue(enemyId, out var aiComplete)
                        && !string.IsNullOrWhiteSpace(aiComplete);
    var rawRender = EnemyMarkupTemplate.Render(new
    {
      Enemy = enemy,
      EnemyGraphic = enemy.InternalOrder < EnemyGraphicTable.Count 
        ? EnemyGraphicTable[enemy.InternalOrder].ModelFilename
          .Replace(".bam", string.Empty)
          .Replace("en451b", "en451a")
        : "NONE",
      EnemyName = enemy.InternalOrder < EnemyNames.Count 
        ? EnemyNames[enemy.InternalOrder]
          .Replace("Golem Body", "Amalgolem")
        : "NONE",
      HasSpecialSection = hasSpecial,
      SpecialString = special,
      HasSkillsSection = hasSkillsSimple || hasSkillsComplete,
      SkillsSimpleString = skillsSimple ?? string.Empty,
      SkillsCompleteString = skillsComplete ?? string.Empty,
      HasAiSection = hasAiSimple || hasAiComplete,
      AiSimpleString = aiSimple ?? string.Empty,
      AiCompleteString = aiComplete ?? string.Empty,
      HasDropsSection = hasDrops,
      DropsString = drops
    });
    var result = rawRender;
    // Remove excessive newlines from how Scriban handles conditionals and blank space.
    while (ExcessiveNewlineRegex().IsMatch(result))
    {
      result = ExcessiveNewlineRegex().Replace(result, "\n");
    }
    while (ExcessiveNewlineCarriageReturnRegex().IsMatch(result))
    {
      result = ExcessiveNewlineCarriageReturnRegex().Replace(result, "\r\n");
    }
    return result;
  }
}