using System.CommandLine;
using System.Runtime.Serialization;
using GatherInsert.Processors;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Shared;

namespace GatherInsert;

static class Program
{
  private const string DbRoot = "C:/projects/EOSSLPT";

  public static ILoggerFactory LoggerFactory = Microsoft.Extensions.Logging.LoggerFactory.Create(builder =>
    builder.AddSimpleConsole(options =>
    {
      options.SingleLine = true;
      options.TimestampFormat = "[HH:mm:ss] ";
    }));
  
  private static ILogger Logger = LoggerFactory.CreateLogger("GatherInsert.Program");
  
  static readonly Option<string> GameOption = new("--game", "-g")
  {
    Description = "The game whose config to load",
    Required = true
  };

  static void Main(string[] args)
  {
    RootCommand rootCommand = new("Gather insert generator for EOSSLPT");
    rootCommand.Options.Add(GameOption);
    var parseResult = rootCommand.Parse(args);
    if (parseResult == null)
    {
      throw new InvalidDataException("Unable to parse args");
    }
    if (parseResult.GetValue(GameOption) != null)
    {
      GenerateInserts(parseResult.GetValue(GameOption)!.ToUpper());
    }
    foreach (var parseError in parseResult.Errors)
    {
      Console.Error.WriteLine(parseError.Message);
    }
    Logger.LogInformation("Done.");
  }

  static void GenerateInserts(string game)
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
    Processor processor = game switch
    {
      "EO4" => new EO4Processor(Path.Combine(DbRoot, $"{game}Inserts.db"), gameConfig),
      "EO5" => new EO5Processor(Path.Combine(DbRoot, $"{game}Inserts.db"), gameConfig),
      _     => throw new NotImplementedException()
    };
    processor.Process();
  }
}