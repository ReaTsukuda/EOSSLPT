using System.CommandLine;
using System.Runtime.Serialization;
using System.Security.Cryptography.X509Certificates;
using LibEtrian;
using LibEtrian.Enemy.EnemyData;
using LibEtrian.Text.Types;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Shared;

class Program
{
  private const string EnemyTablePathEO3 = "Enemy";
  private const string EnemyTablePathOther = "Monster/Table";

  private static readonly List<string> DirectoriesToCreate =
  [
    "AiSimple",
    "AiComplete",
    "SkillSimple",
    "SkillComplete",
    "Special"
  ];
  
  public static ILoggerFactory LoggerFactory = Microsoft.Extensions.Logging.LoggerFactory.Create(builder =>
    builder.AddSimpleConsole(options =>
    {
      options.SingleLine = true;
      options.TimestampFormat = "[HH:mm:ss] ";
    }));

  private static ILogger Logger = LoggerFactory.CreateLogger("ResourceGen.Program");

  private static readonly Option<string> GameOption = new("--game", "-g")
  {
    Description = "The game whose config to load",
    Required = true
  };

  static void Main(string[] args)
  {
    RootCommand rootCommand = new("Update replacer and uploader for EOSSLPT");
    rootCommand.Options.Add(GameOption);
    var parseResult = rootCommand.Parse(args);
    if (parseResult == null)
    {
      throw new InvalidDataException("Unable to parse args");
    }
    if (parseResult.GetValue(GameOption) != null)
    {
      Generate(parseResult.GetValue(GameOption)!.ToUpper());
    }
    foreach (var parseError in parseResult.Errors)
    {
      Console.Error.WriteLine(parseError.Message);
    }
    Logger.LogInformation("Done.");
  }

  static void Generate(string game)
  {
    var bootConfig = BootConfig.Load();
    if (!bootConfig.TryGetValue(game, out var gameValues))
    {
      throw new ArgumentException($"No boot config entry for game: {game}");
    }
    var gameConfigPath = gameValues[BootConfig.GameConfigPathKey];
    var gameConfig = JsonConvert.DeserializeObject<Config>(File.ReadAllText(gameConfigPath));
    if (gameConfig == null)
    {
      throw new SerializationException($"Unable to deserialize config for game: {game}");
    }
    Logger.LogInformation("{Game} config loaded.", game);
    DirectoriesToCreate
      .ForEach(dir => Directory.CreateDirectory(Path.Combine(gameConfig.SslptDataRoot, "Enemy", dir)));
    switch (game)
    {
      case "EO3":
        var enemyData = TableBuilder.BuildTable<EnemyDataV1>(
          Path.Combine(gameConfig.GameDataRoot, EnemyTablePathEO3, "enemydata.tbl"));
        var enemyName = 
          new Table(Path.Combine(gameConfig.GameDataRoot, EnemyTablePathEO3, "enemynametable.tbl"));
        enemyData
          .Where(ed => ed.InternalOrder != 0)
          .Select(ed => (ed, enemyName[ed.InternalOrder]))
          .ToList()
          .ForEach(edt =>
          {
            var finalFilename = $"{edt.Item2} ({edt.ed.InternalOrder:D3}).txt";
            DirectoriesToCreate.ForEach(dir =>
            {
              var outputPath = Path.Combine(gameConfig.SslptDataRoot, "Enemy", dir, finalFilename);
              if (File.Exists(outputPath))
              {
                Logger.LogError($"{outputPath} already exists, will not overwrite.");
              }
              else
              {
                File.Create(outputPath);
              }
            });
            Console.WriteLine(finalFilename);
          });
        break;
    }
  }
}