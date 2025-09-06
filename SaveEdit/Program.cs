using System.CommandLine;
using System.Runtime.Serialization;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using SaveEdit.Processors;
using Shared;
using UnlockInsert.Processors;

namespace SaveEdit;

internal static class Program
{
  public static readonly ILoggerFactory LoggerFactory = Microsoft.Extensions.Logging.LoggerFactory.Create(builder =>
    builder.AddSimpleConsole(options =>
    {
      options.SingleLine = true;
      options.TimestampFormat = "[HH:mm:ss] ";
    }));

  private static readonly ILogger Logger = LoggerFactory.CreateLogger("SaveEdit.Program");

  private static readonly Option<string> SaveOption = new("--save", "-s")
  {
    Description = "The name to backup the game's current save data with"
  };

  private static readonly Option<string> RestoreOption = new("--restore", "-r")
  {
    Description = "The name of the backup to restore"
  };

  private static readonly Option<string> GameOption = new("--game", "-g")
  {
    Description = "The game whose config to load",
    Required = true
  };

  private static void Main(string[] args)
  {
    RootCommand rootCommand = new("Save data manager for EOSSLPT");
    rootCommand.Options.Add(GameOption);
    rootCommand.Options.Add(SaveOption);
    rootCommand.Options.Add(RestoreOption);
    var parseResult = rootCommand.Parse(args);
    if (parseResult == null)
    {
      throw new InvalidDataException("Unable to parse args");
    }
    if (parseResult.GetValue(GameOption) != null && parseResult.GetValue(SaveOption) != null)
    {
      Save(parseResult.GetValue(GameOption)!.ToUpper(),
        parseResult.GetValue(SaveOption)!);
    }
    else if (parseResult.GetValue(GameOption) != null && parseResult.GetValue(RestoreOption) != null)
    {
      Restore(parseResult.GetValue(GameOption)!.ToUpper(),
        parseResult.GetValue(RestoreOption)!);
    }
    else if (parseResult.GetValue(GameOption) != null)
    {
      Logger.LogError("No operation provided.");
    }
    foreach (var parseError in parseResult.Errors)
    {
      Console.Error.WriteLine(parseError.Message);
    }
    Logger.LogInformation("Done.");
  }

  private static void Save(string game, string saveName)
  {
    var bootConfig = BootConfig.Load();
    if (!bootConfig.TryGetValue(game, out var gameConfigPath))
    {
      throw new ArgumentException($"No boot config entry for game: {game}");
    }
    var gameConfig = JsonConvert.DeserializeObject<Config>(File.ReadAllText(gameConfigPath));
    if (gameConfig == null)
    {
      throw new SerializationException($"Unable to deserialize config for game: {game}");
    }
    Processor processor = game switch
    {
      "EO5" => new EO5Processor(gameConfig),
      _     => throw new NotImplementedException()
    };
    processor.Save(saveName);
  }

  private static string ResolveSaveNameArg(Config gameConfig, string arg)
  {
    return string.Empty;
  }

  private static void Restore(string game, string saveName)
  {
    var bootConfig = BootConfig.Load();
    if (!bootConfig.TryGetValue(game, out var gameConfigPath))
    {
      throw new ArgumentException($"No boot config entry for game: {game}");
    }
    var gameConfig = JsonConvert.DeserializeObject<Config>(File.ReadAllText(gameConfigPath));
    if (gameConfig == null)
    {
      throw new SerializationException($"Unable to deserialize config for game: {game}");
    }
    Processor processor = game switch
    {
      "EO5" => new EO5Processor(gameConfig),
      _     => throw new NotImplementedException()
    };
    processor.Save(saveName);
  }
}