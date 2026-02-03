using System.CommandLine;
using System.Runtime.Serialization;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Shared;

namespace PartyRand;

public static class Program
{
  public static ILoggerFactory LoggerFactory = Microsoft.Extensions.Logging.LoggerFactory.Create(builder =>
    builder.AddSimpleConsole(options =>
    {
      options.SingleLine = true;
      options.TimestampFormat = "[HH:mm:ss] ";
    }));

  private static ILogger Logger = LoggerFactory.CreateLogger("PartyRand.Program");

  static readonly Option<string> GameOption = new("--game", "-g")
  {
    Description = "The game whose config to load",
    Required = true
  };

  static void Main(string[] args)
  {
    RootCommand rootCommand = new("Party randomizer for EOSSLPT");
    rootCommand.Options.Add(GameOption);
    var parseResult = rootCommand.Parse(args);
    if (parseResult == null)
    {
      throw new InvalidDataException("Unable to parse args");
    }
    if (parseResult.GetValue(GameOption) != null)
    {
      var config = LoadConfig(parseResult.GetValue(GameOption)!);
      if (config.PlayerCharacters != null)
      {
        // TODO: obvious.
        var test = new PartyRandomizer(config.PlayerCharacters);
        while (true)
        {
          test.RandomizeEO5(new List<string>(), new List<string>());
        }
      }
    }
    foreach (var parseError in parseResult.Errors)
    {
      Console.Error.WriteLine(parseError.Message);
    }
    Logger.LogInformation("Done.");
  }

  private static Config LoadConfig(string game)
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
    return gameConfig;
  }
}