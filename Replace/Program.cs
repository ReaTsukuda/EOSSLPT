using System.CommandLine;
using System.Runtime.Serialization;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Renci.SshNet;
using Replace.UpdateReplacer;
using Shared;

namespace Replace;

public static class Program
{
  private const string SftpHost = "rhematic.net";
  private const string SftpUsername = "realga";
  private const string SftpRoot = "/home/realga/docker/rhematic/content";

  public static ILoggerFactory LoggerFactory = Microsoft.Extensions.Logging.LoggerFactory.Create(builder =>
    builder.AddSimpleConsole(options =>
    {
      options.SingleLine = true;
      options.TimestampFormat = "[HH:mm:ss] ";
    }));

  private static ILogger Logger = LoggerFactory.CreateLogger("Replace.Program");

  private const string SshKeyPassphraseEnvVarKey = "SSH_KEY_PASSPHRASE";

  static readonly Option<string> GameOption = new("--game", "-g")
  {
    Description = "The game whose config to load",
    Required = true
  };

  static readonly Option<string> UpdateNameOption = new("--update-name", "-u", "-n")
  {
    Description = "The update name to replace and upload",
    Required = true
  };

  static readonly Option<bool> ForceProcessImagesOption = 
    new("--force-process-images", "-f")
  {
    Description = "If true, forces images to be processed even if they already exist",
    DefaultValueFactory = _ => false 
  };

  static async Task Main(string[] args)
  {
    RootCommand rootCommand = new("Update replacer and uploader for EOSSLPT");
    rootCommand.Options.Add(GameOption);
    rootCommand.Options.Add(UpdateNameOption);
    rootCommand.Options.Add(ForceProcessImagesOption);
    var parseResult = rootCommand.Parse(args);
    if (parseResult == null)
    {
      throw new InvalidDataException("Unable to parse args");
    }
    if (parseResult.GetValue(GameOption) != null
        && parseResult.GetValue(UpdateNameOption) != null)
    {
      await ReplaceAndUpload(parseResult.GetValue(GameOption)!.ToUpper(),
        parseResult.GetValue(UpdateNameOption)!,
        parseResult.GetValue(ForceProcessImagesOption)!);
    }
    foreach (var parseError in parseResult.Errors)
    {
      Console.Error.WriteLine(parseError.Message);
    }
    Logger.LogInformation("Done.");
  }

  static async Task ReplaceAndUpload(string game, string updateName, bool forceProcessImages)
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
    Logger.LogInformation("Replacing {UpdateName}.", updateName);
    var updateText = LoadUpdate(gameConfig, updateName);
    var update = new Update(
      gameConfig,
      game,
      gameValues[BootConfig.DbPathKey],
      Path.Combine(gameConfig.UpdateRoot, updateName), updateText, gameConfig.AvsPath);
    update.ProcessRhematicVersion();
    var processedImagesPath = Path.Combine(gameConfig.UpdateRoot, updateName, "ProcessedImages");
    Directory.CreateDirectory(processedImagesPath);
    var images = await update.ProcessImages(forceProcessImages);
    UploadUpdate(images, updateName, update.Headers.Directory, gameConfig);
  }

  private static string LoadUpdate(Config gameConfig, string updateName)
  {
    var expectedUpdatePath = Path.Combine(gameConfig.UpdateRoot, updateName, $"{updateName}.txt");
    return !File.Exists(expectedUpdatePath)
      ? throw new FileNotFoundException($"Could not find update, was expecting it at {expectedUpdatePath}")
      : File.ReadAllText(expectedUpdatePath);
  }

  static void UploadUpdate(
    IEnumerable<string> imagesToUpload, 
    string updateName, 
    string updateDirectory,
    Config gameConfig,
    bool uploadImages = true)
  {
    var imagesToUploadList = imagesToUpload.ToList();
    if (!Environment.GetEnvironmentVariables().Contains(SshKeyPassphraseEnvVarKey))
    {
      throw new InvalidOperationException($"{SshKeyPassphraseEnvVarKey} is not in the env vars");
    }
    var keyPassphrase = Environment.GetEnvironmentVariable(SshKeyPassphraseEnvVarKey);
    var privateKey = new PrivateKeyFile(gameConfig.SshKeyPath, keyPassphrase);
    var client = new SftpClient(SftpHost, SftpUsername, privateKey);
    client.Connect();
    Logger.LogInformation("Connected to rhematic.");
    if (!client.Exists(Path.Combine($"{SftpRoot}/{gameConfig.RhematicSubdirectory}/{updateDirectory}")))
    {
      Logger.LogInformation($"Remote directory {updateDirectory} does not exist. Will create it.");
      client.CreateDirectory($"{SftpRoot}/{gameConfig.RhematicSubdirectory}/{updateDirectory}");
      client.CreateDirectory($"{SftpRoot}/{gameConfig.RhematicSubdirectory}/{updateDirectory}/img");
    }
    client.UploadFile(new FileStream(Path.Combine(gameConfig.UpdateRoot, updateName, "index.html"), FileMode.Open),
      $"{SftpRoot}/{gameConfig.RhematicSubdirectory}/{updateDirectory}/index.html");
    Logger.LogInformation("Uploaded update text.");
    Logger.LogInformation($"Uploading {imagesToUploadList.Count} images.");
    if (uploadImages)
    {
      foreach (var file in imagesToUploadList)
      {
        client.UploadFile(
          new FileStream(file, FileMode.Open), 
          $"{SftpRoot}/{gameConfig.RhematicSubdirectory}/{updateDirectory}/img/{Path.GetFileName(file)}");
      }
    }
    client.Disconnect();
    Logger.LogInformation("Uploaded all new images.");
  }
}