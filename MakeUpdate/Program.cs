using System.CommandLine;
using System.Runtime.Serialization;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Shared;

namespace MakeUpdate;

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
  
  static readonly Option<string> UpdateOption = new("--update", "-u")
  {
    Description = "The update to create",
    Required = true
  };

  private const string UpdateMetadataTemplate =
    "(HeadersStart)\n" +
    "Title: CHANGEME\n" +
    "UpdateName: CHANGEME\n" +
    "Directory: CHANGEME\n" +
    "Next: CHANGEME\n" +
    "Previous: CHANGEME\n" +
    "UncommentNextUpdate: False\n" +
    "(HeadersEnd)";

  static void Main(string[] args)
  {
    RootCommand rootCommand = new("Update generator for EOSSLPT");
    rootCommand.Options.Add(GameOption);
    rootCommand.Options.Add(UpdateOption);
    var parseResult = rootCommand.Parse(args);
    if (parseResult == null)
    {
      throw new InvalidDataException("Unable to parse args");
    }
    if (parseResult.GetValue(GameOption) != null
        && parseResult.GetValue(UpdateOption) != null)
    {
      MakeUpdate(parseResult.GetValue(GameOption)!.ToUpper(), 
        parseResult.GetValue(UpdateOption)!);
    }
    foreach (var parseError in parseResult.Errors)
    {
      Console.Error.WriteLine(parseError.Message);
    }
    Logger.LogInformation("Done.");
  }

  static void MakeUpdate(string game, string updateName)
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
    var updatePath = Path.Combine(gameConfig.UpdateRoot, $"{updateName}");
    if (Directory.Exists(updatePath))
    {
      Logger.LogError($"Update {updateName} already exists");
      return;
    }
    Directory.CreateDirectory(updatePath);
    Directory.CreateDirectory(Path.Combine(updatePath, "RawImages"));
    File.WriteAllText(Path.Combine(updatePath, $"{updateName}.txt"), UpdateMetadataTemplate);
  }
}