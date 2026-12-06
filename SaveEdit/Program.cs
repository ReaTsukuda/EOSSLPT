using System.CommandLine;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using LibEtrian;
using LibEtrian.Skill.Tree;
using LibEtrian.Text.Types;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using SaveEdit.Processors;
using Shared;
using UnlockInsert.Processors;

namespace SaveEdit;

internal static partial class Program
{
  public static readonly ILoggerFactory LoggerFactory = Microsoft.Extensions.Logging.LoggerFactory.Create(builder =>
    builder.AddSimpleConsole(options =>
    {
      options.SingleLine = true;
      options.TimestampFormat = "[HH:mm:ss] ";
    }));

  [GeneratedRegex(@"[0-9]*?_")]
  private static partial Regex SaveIdRegex();

  private static readonly ILogger Logger = LoggerFactory.CreateLogger("SaveEdit.Program");

  private static readonly Option<string> GameOption = new("--game", "-g")
  {
    Description = "The game whose config to load"
  };

  private static readonly Option<string> SaveOption = new("--save", "-s")
  {
    Description = "The name to backup the game's current save data with"
  };

  private static readonly Option<string> RestoreOption = new("--restore", "-r")
  {
    Description = "The name of the backup to restore"
  };

  private static readonly Option<bool> NoAssumeOption = new("--no-assume", "-na")
  {
    Description = "Whether to automatically assign an ID to a save name that lacks one"
  };

  private static readonly Option<bool> OverwriteOption = new("--overwrite", "-o")
  {
    Description = "Whether to overwrite a save, even if it already exists"
  };

  private static readonly Option<S32> CatchupExpOption = new("--catchup-exp", "-x")
  {
    Description = "Whether to apply catchup EXP, and if so, what stratum this save is in",
    DefaultValueFactory = _ => -1
  };

  private static readonly Option<bool> MaxVitalsOption = new("--max-vitals", "-v")
  {
    Description = "Whether to automatically set all characters' vitals (HP/TP) to their maximum values",
  };

  private static void Main(string[] args)
  {
    // Not doing this breaks SJIS text on Linux.
    System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
    RootCommand rootCommand = new("Save data manager for EOSSLPT");
    rootCommand.Options.Add(GameOption);
    rootCommand.Options.Add(SaveOption);
    rootCommand.Options.Add(RestoreOption);
    rootCommand.Options.Add(NoAssumeOption);
    rootCommand.Options.Add(OverwriteOption);
    rootCommand.Options.Add(CatchupExpOption);
    rootCommand.Options.Add(MaxVitalsOption);
    var parseResult = rootCommand.Parse(args);
    if (args.Contains("-h"))
    {
      rootCommand.Parse("-h").Invoke();
      return;
    }
    if (parseResult == null)
    {
      throw new InvalidDataException("Unable to parse args");
    }
    if (parseResult.GetValue(GameOption) != null && parseResult.GetValue(SaveOption) != null)
    {
      if (parseResult.GetValue(MaxVitalsOption))
      {
        Logger.LogInformation("All characters' current HP/TP will be set to their maximum values.");
      }
      Save(parseResult.GetValue(GameOption)!.ToUpper(),
        parseResult.GetValue(SaveOption)!,
        parseResult.GetValue(NoAssumeOption),
        parseResult.GetValue(OverwriteOption),
        parseResult.GetValue(CatchupExpOption),
        parseResult.GetValue(MaxVitalsOption));
    }
    else if (parseResult.GetValue(GameOption) != null && parseResult.GetValue(RestoreOption) != null)
    {
      if (parseResult.GetValue(MaxVitalsOption))
      {
        Logger.LogInformation("All characters' current HP/TP will be set to their maximum values.");
      }
      Restore(parseResult.GetValue(GameOption)!.ToUpper(),
        parseResult.GetValue(RestoreOption)!,
        parseResult.GetValue(MaxVitalsOption)!);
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

  private static void Save(string game, string saveName, bool noAssume, bool overwrite, S32 catchupExp, bool maxVitals)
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
    var finalSaveName = noAssume
      ? saveName
      : ResolveSaveNameArg(gameConfig, saveName);
    Processor processor = game switch
    {
      "EO5" => new EO5Processor(gameConfig),
      _     => throw new NotImplementedException()
    };
    var matchingSaveName = Directory.GetDirectories(gameConfig.SaveArchiveRoot)
      .FirstOrDefault(sn => sn.Contains(saveName));
    if (matchingSaveName != null && !overwrite)
    {
      Logger.LogError($"Matched existing save {Path.GetFullPath(matchingSaveName)} to name arg {saveName}. " +
                      $"Will not overwrite.");
      Logger.LogError($"Use --overwrite or -o to enable overwriting.");
      return;
    }
    if (matchingSaveName != null && overwrite)
    {
      Logger.LogWarning($"Matched existing save {Path.GetFullPath(matchingSaveName)} to name arg {saveName}. " +
                      $"Overwriting.");
      finalSaveName = matchingSaveName;
    }
    processor.Save(finalSaveName, catchupExp != -1, catchupExp, maxVitals);
  }

  private static void Restore(string game, string saveName, bool maxVitals)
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
    var matchingSaveName = Directory.GetDirectories(gameConfig.SaveArchiveRoot)
      .FirstOrDefault(sn => sn.Contains(saveName));
    if (matchingSaveName == null)
    {
      Logger.LogError($"Unable to match name arg {saveName}");
      return;
    }
    Processor processor = game switch
    {
      "EO5" => new EO5Processor(gameConfig),
      _     => throw new NotImplementedException()
    };
    processor.Restore(matchingSaveName, maxVitals);
  }

  private static string ResolveSaveNameArg(Config gameConfig, string arg)
  {
    if (SaveIdRegex().IsMatch(arg))
    {
      var argId = int.Parse(SaveIdRegex().Match(arg).Value.Replace("_", string.Empty));
      var idCollision = Directory.GetDirectories(gameConfig.SaveArchiveRoot)
        .Where(sn => SaveIdRegex().IsMatch(sn))
        .Any(sn => argId == int.Parse(SaveIdRegex().Match(sn).Value.Replace("_", string.Empty)));
      Logger.LogInformation($"ID already in {arg}, using directly.");
      if (idCollision)
      {
        Logger.LogWarning($"ID {argId:D3} is already used on another save.");
      }
      return arg;
    }
    // Just immediately return the arg, autoformatted with a 0 ID, if the saves dir is empty.
    if (Directory.GetDirectories(gameConfig.SaveArchiveRoot).Length == 0)
    {
      Logger.LogInformation($"Automatically assumed save name: 000_{arg}");
      return $"000_{arg}";
    }
    var numericId = Directory.GetDirectories(gameConfig.SaveArchiveRoot)
      .Where(sn => SaveIdRegex().IsMatch(sn))
      .Max(sn => int.Parse(SaveIdRegex().Match(sn).Value.Replace("_", string.Empty))) + 1;
    var assumedSaveName = $"{numericId:D3}_{arg}";
    Logger.LogInformation($"Automatically assumed save name: {assumedSaveName}");
    return assumedSaveName;
  }
}