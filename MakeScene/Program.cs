using System.CommandLine;
using System.Runtime.Serialization;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Shared;

namespace MakeScene;

static class Program
{
  private const string DbRoot = "C:/projects/EOSSLPT";

  public static ILoggerFactory LoggerFactory = Microsoft.Extensions.Logging.LoggerFactory.Create(builder =>
    builder.AddSimpleConsole(options =>
    {
      options.SingleLine = true;
      options.TimestampFormat = "[HH:mm:ss] ";
    }));
  
  private static ILogger Logger = LoggerFactory.CreateLogger("MakeUpdate.Program");
  
  static readonly Option<string> GameOption = new("--game", "-g")
  {
    Description = "The game whose config to load",
    Required = true
  };
  
  static readonly Option<string> SceneOption = new("--scene", "-s")
  {
    Description = "The scene to create",
    Required = true
  };

  private const string SceneMetadataTemplate =
    "(SceneHeadersStart)\n" +
    "Title: CHANGEME\n" +
    "Date: CHANGEME\n" +
    "Time: CHANGEME\n" +
    "Participants: CHANGEME\n" +
    "(SceneHeadersEnd)";

  static void Main(string[] args)
  {
    RootCommand rootCommand = new("Update generator for EOSSLPT");
    rootCommand.Options.Add(GameOption);
    rootCommand.Options.Add(SceneOption);
    var parseResult = rootCommand.Parse(args);
    if (parseResult == null)
    {
      throw new InvalidDataException("Unable to parse args");
    }
    if (parseResult.GetValue(GameOption) != null
        && parseResult.GetValue(SceneOption) != null)
    {
      MakeScene(parseResult.GetValue(GameOption)!.ToUpper(), 
        parseResult.GetValue(SceneOption)!);
    }
    foreach (var parseError in parseResult.Errors)
    {
      Console.Error.WriteLine(parseError.Message);
    }
    Logger.LogInformation("Done.");
  }

  static void MakeScene(string game, string sceneName)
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
    var scenePath = Path.Combine(gameConfig.SceneRoot, $"{sceneName}.txt");
    if (File.Exists(scenePath))
    {
      Logger.LogError($"Scene {sceneName} already exists");
      return;
    }
    File.WriteAllText(scenePath, SceneMetadataTemplate);
  }
}