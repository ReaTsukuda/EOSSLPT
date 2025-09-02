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
  private const string DbRoot = "C:/projects/EOSSLPT";
  private const string SftpHost = "rhematic.net";
  private const string SftpUsername = "realga";
  private const string SftpRoot = "/var/www/rhematic";

  public static ILoggerFactory LoggerFactory = Microsoft.Extensions.Logging.LoggerFactory.Create(builder =>
    builder.AddSimpleConsole(options =>
    {
      options.SingleLine = true;
      options.TimestampFormat = "[HH:mm:ss] ";
    }));

  private static ILogger Logger = LoggerFactory.CreateLogger("Replace.Program");

  private const string UpdateMetadataTemplate =
    "(HeadersStart)\n" +
    "Title: CHANGEME\n" +
    "UpdateName: CHANGEME\n" +
    "Directory: CHANGEME\n" +
    "Next: CHANGEME\n" +
    "Previous: CHANGEME\n" +
    "UncommentNextUpdate: False\n" +
    "(HeadersEnd)";

  private const string SceneMetadataTemplate =
    "(SceneHeadersStart)\n" +
    "Title: CHANGEME\n" +
    "Date: CHANGEME\n" +
    "Time: CHANGEME\n" +
    "Participants: CHANGEME\n" +
    "(SceneHeadersEnd)";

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

  static void Main(string[] args)
  {
    RootCommand rootCommand = new("Update replacer and uploader for EOSSLPT");
    rootCommand.Options.Add(GameOption);
    rootCommand.Options.Add(UpdateNameOption);
    var parseResult = rootCommand.Parse(args);
    if (parseResult == null)
    {
      throw new InvalidDataException("Unable to parse args");
    }
    if (parseResult.GetValue(GameOption) != null
        && parseResult.GetValue(UpdateNameOption) != null)
    {
      ReplaceAndUpload(parseResult.GetValue(GameOption)!,
        parseResult.GetValue(UpdateNameOption)!);
    }
    foreach (var parseError in parseResult.Errors)
    {
      Console.Error.WriteLine(parseError.Message);
    }
    Logger.LogInformation("Done.");
  }

  static void ReplaceAndUpload(string game, string updateName)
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
    Logger.LogInformation("{Game} config loaded.", game);
    Logger.LogInformation("Replacing {UpdateName}.", updateName);
    var updateText = LoadUpdate(gameConfig, updateName);
    var update = new Update(
      gameConfig,
      Path.Combine(DbRoot, $"{game}Inserts.db"),
      Path.Combine(gameConfig.UpdateRoot, updateName), updateText, gameConfig.AvsPath);
    update.ProcessRhematicVersion();
    var processedImagesPath = Path.Combine(gameConfig.UpdateRoot, updateName, "ProcessedImages");
    Directory.CreateDirectory(processedImagesPath);
    update.ProcessImages();
    var images = Directory.GetFiles(processedImagesPath);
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
    var imagesListing = client.ListDirectory(
      $"{SftpRoot}/{gameConfig.RhematicSubdirectory}/{updateDirectory}/img")
      .Select(il => il.Name);
    var uploadList = imagesToUpload
      .Where(img => !imagesListing.Contains(Path.GetFileName(img)))
      .ToList();
    Logger.LogInformation($"Uploading {uploadList.Count} new images.");
    if (uploadImages)
    {
      foreach (var file in uploadList)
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