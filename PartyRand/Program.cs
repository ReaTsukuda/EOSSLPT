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

  static readonly Option<string> MandatoryOption = new("--mandatory", "-m")
  {
    Description = "Which characters are mandatory (input as a single quoted string, separated by commas)",
    Required = false,
    DefaultValueFactory = _ => string.Empty
  };

  static readonly Option<string> ExcludeOption = new("--exclude", "-e")
  {
    Description = "Which characters should be excluded (input as a single quoted string, separated by commas)",
    Required = false,
    DefaultValueFactory = _ => string.Empty
  };

  static readonly Option<string> RaceSkillsOption = new("--race-skills", "-r")
  {
    Description = "Which race skills need to be considered (input as a single quoted string, separated by commas)",
    Required = false,
    DefaultValueFactory = _ => string.Empty
  };

  static void Main(string[] args)
  {
    RootCommand rootCommand = new("Party randomizer for EOSSLPT");
    rootCommand.Options.Add(GameOption);
    rootCommand.Options.Add(MandatoryOption);
    rootCommand.Options.Add(ExcludeOption);
    rootCommand.Options.Add(RaceSkillsOption);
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
        var randomizer = new PartyRandomizer(config.PlayerCharacters);
        List<string> mandatory = CsvOptionToList(parseResult.GetValue(MandatoryOption)!);
        List<string> excluded = CsvOptionToList(parseResult.GetValue(ExcludeOption)!);
        List<string> raceSkills = CsvOptionToList(parseResult.GetValue(RaceSkillsOption)!);
        randomizer.RandomizeEO5(mandatory, excluded, raceSkills);
      }
    }
    foreach (var parseError in parseResult.Errors)
    {
      Console.Error.WriteLine(parseError.Message);
    }
    Logger.LogInformation("Done.");
  }

  private static List<string> CsvOptionToList(string input)
  {
    return string.IsNullOrWhiteSpace(input) 
      ? [] 
      : input.Split(",").Select(ins => ins.Trim()).ToList();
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