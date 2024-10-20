using System.Security.Cryptography;
using System.Text;
using CommandLine;
using EmbedIO;
using EOSSLPT.EO5GameData;
using Newtonsoft.Json;
using Renci.SshNet;
using System.Diagnostics.CodeAnalysis;

// ReSharper disable StringLiteralTypo

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.

namespace EOSSLPT;

[Verb("save")] public class SaveOptions
{
  [Option('n', "name", Required = true)] public string SaveName { get; set; }
}
[Verb("dump")] public class DumpSaveOptions
{
  [Option('n', "name", Required = true)] public string SaveName { get; set; }

  [Option('o', "outPath", Required = true)]
  public string JsonPath { get; set; }
}
[Verb("apply")] public class ApplySaveOptions
{
  [Option('i', "inPath", Required = true)]
  public string JsonPath { get; set; }

  [Option('n', "name", Required = true)] public string SaveName { get; set; }
}
[Verb("restore")] public class RestoreOptions
{
  [Option('n', "name", Required = true)] public string SaveName { get; set; }
}
[Verb("make")] public class MakeOptions
{
  [Option('n', "name", Required = true)] public string UpdateName { get; set; }
}
[Verb("replace")] public class ReplaceOptions
{
  [Option('n', "name", Required = true)] public string UpdateName { get; set; }

  [Option('f', "file", Required = false, Default = null)]
  public string FileOverride { get; set; }

  [Option('i', "images", Default = true)]
  public bool ProcessImages { get; set; }

  [Option('a', "allImages")] public bool AllImages { get; set; }

  [Option('l', "local")] public bool Local { get; set; }

  [Option('u', "upload", Default = null)]
  public string KeyPassphrase { get; set; }
}
[Verb("server")] public class ServerOptions
{
  [Option('p', "port", Default = 8000)] public int Port { get; set; }

  [Option('n', "name", Required = true)] public string UpdateName { get; set; }

  [Option('d', "directory", Required = true)]
  public string UpdateDirectory { get; set; }
}
[Verb("scene")] public class SceneOptions
{
  [Option('n', "number", Default = -1)] public int NumberOfCharacters { get; set; }
}
[Verb("votes")] public class VoteTallyOptions
{
  [Option('n', "name", Required = true)] public string UpdateName { get; set; }
}
public static class Program
{
  private static string ConfigPath = "{AssemblyPath}/Resources/Config.json";
  private static string EquipItemCompoundPath = "{AssemblyPath}/Resources/EO5GameData/equipitemcompound.tbl";
  private static string UseItemCompoundPath = "{AssemblyPath}/Resources/EO5GameData/useitemcompound.tbl";
  private static string UseItemPath = "{AssemblyPath}/Resources/EO5GameData/useitemtable.tbl";
  private static string EquipItemPath = "{AssemblyPath}/Resources/EO5GameData/equipitemtable.tbl";
  private static string DropSourcesPath = "{AssemblyPath}/Resources/DropSources.txt";
  private static string ItemPointPath = "{AssemblyPath}/Resources/EO5GameData/itemPoint.tbl";
  private static string UseItemExplainPath = "{AssemblyPath}/Resources/UseItemExplain.txt";

  private static readonly string ScpHost = "rhematic.net";
  private static readonly string ScpUsername = "realga";
  private static readonly string ScpUpdateRoot = "/var/www/rhematic/eo5_redux";

  private static readonly string BaseLocalServerUrl = "http://localhost:{0}/";

  public static Config Config { get; private set; }
  public static Names Names { get; private set; }
  public static Enemies Enemies { get; private set; }
  public static EnemyGraphic EnemyGraphic { get; private set; }
  public static UnlockTable EquipItemUnlock { get; private set; }
  public static UnlockTable UseItemUnlock { get; private set; }
  public static UseItemTable UseItems { get; private set; }
  public static EquipItemTable EquipItems { get; private set; }
  public static List<string> DropSources { get; private set; }
  public static GatherPoints GatherPoints { get; private set; }
  public static List<string> UseItemExplain { get; private set; }

  [SuppressMessage("ReSharper.DPA", "DPA0003: Excessive memory allocations in LOH", MessageId = "type: System.String; size: 71MB")]
  static void Main(string[] args)
  {
    ConfigPath = Util.ApplyAssemblyPath(ConfigPath);
    EquipItemCompoundPath = Util.ApplyAssemblyPath(EquipItemCompoundPath);
    UseItemCompoundPath = Util.ApplyAssemblyPath(UseItemCompoundPath);
    UseItemPath = Util.ApplyAssemblyPath(UseItemPath);
    EquipItemPath = Util.ApplyAssemblyPath(EquipItemPath);
    DropSourcesPath = Util.ApplyAssemblyPath(DropSourcesPath);
    ItemPointPath = Util.ApplyAssemblyPath(ItemPointPath);
    UseItemExplainPath = Util.ApplyAssemblyPath(UseItemExplainPath);
    var configText = File.ReadAllText(ConfigPath);
    using (var sha = SHA256.Create())
    {
      var jsonHash = sha.ComputeHash(Encoding.UTF8.GetBytes(configText));
      var cachedHash = File.Exists(ConfigPath + ".sha") ? File.ReadAllBytes(ConfigPath + ".sha") : new byte[32];
      if (jsonHash.SequenceEqual(cachedHash))
      {
        Config = new Config(Path.ChangeExtension(ConfigPath, "bin"));
      }
      else
      {
        File.WriteAllBytes(ConfigPath + ".sha", jsonHash);
        Config = JsonConvert.DeserializeObject(configText, typeof(Config)) as Config;
        Config.Serialize(ConfigPath);
      }
    }
    Names = new Names();
    Enemies = new Enemies();
    EnemyGraphic = new EnemyGraphic();
    EquipItemUnlock = new UnlockTable(EquipItemCompoundPath);
    UseItemUnlock = new UnlockTable(UseItemCompoundPath);
    UseItems = new UseItemTable(UseItemPath);
    EquipItems = new EquipItemTable(EquipItemPath);
    DropSources = File.ReadAllLines(DropSourcesPath).ToList();
    GatherPoints = new GatherPoints(ItemPointPath);
    UseItemExplain = File.ReadAllLines(UseItemExplainPath).ToList();
    Parser.Default.ParseArguments<ReplaceOptions,
        MakeOptions,
        SaveOptions,
        RestoreOptions,
        ServerOptions,
        SceneOptions,
        VoteTallyOptions, 
        DumpSaveOptions, 
        ApplySaveOptions>(args)
      .WithParsed<ReplaceOptions>(HandleReplace)
      .WithParsed<MakeOptions>(CreateUpdate)
      .WithParsed<SaveOptions>(HandleSave)
      .WithParsed<RestoreOptions>(HandleRestore)
      .WithParsed<ServerOptions>(RunServer)
      .WithParsed<SceneOptions>(HandleScene)
      .WithParsed<VoteTallyOptions>(HandleVotes)
      .WithParsed<DumpSaveOptions>(HandleDumpSave)
      .WithParsed<ApplySaveOptions>(HandleApplySave);
    Console.WriteLine("Done.");
  }

  static void CreateUpdate(MakeOptions options)
  {
    var pathToCreate = Path.Combine(Config.UpdateRoot, options.UpdateName);
    if (Directory.Exists(pathToCreate))
    {
      Console.WriteLine($"{options.UpdateName} already exists, not doing anything.");
      return;
    }
    Directory.CreateDirectory(pathToCreate);
    Directory.CreateDirectory(Path.Combine(pathToCreate, "RawImages"));
    File.Create(Path.Combine(pathToCreate, $"{options.UpdateName}.txt"));
  }

  static void HandleReplace(ReplaceOptions options)
  {
    var replacer = new Update(options);
    if (string.IsNullOrEmpty(options.KeyPassphrase) == false)
    {
      UploadUpdate(replacer.ProcessedImages, options.UpdateName, replacer.Headers.Directory,
        options.ProcessImages, options.KeyPassphrase);
    }
  }

  static void UploadUpdate(List<string> imagesToUpload, string updateName, string updateDirectory,
    bool uploadImages, string providedKeyPassphrase)
  {
    PrivateKeyFile privateKey;
    var keyPassphrase = Environment.GetEnvironmentVariable("SSH_KEY_PASSPHRASE") != null
      ? Environment.GetEnvironmentVariable("SSH_KEY_PASSPHRASE")
      : providedKeyPassphrase;
    try
    {
      privateKey = new PrivateKeyFile(Config.SshKeyPath, keyPassphrase);
    }
    catch (InvalidOperationException)
    {
      keyPassphrase = Environment.GetEnvironmentVariable("SSH_KEY_PASSPHRASE");
      privateKey = new PrivateKeyFile(Config.SshKeyPath, keyPassphrase);
    }
    var client = new ScpClient(ScpHost, ScpUsername, privateKey);
    client.Connect();
    Console.WriteLine("SCP: Connected to rhematic. Uploading...");
    client.Upload(new FileStream(Path.Combine(Config.UpdateRoot, updateName, "index.html"), FileMode.Open),
      $"{ScpUpdateRoot}/{updateDirectory}/index.html");
    if (uploadImages)
    {
      foreach (var file in imagesToUpload)
      {
        client.Upload(new FileStream(file, FileMode.Open), $"{ScpUpdateRoot}/{updateDirectory}/img/{Path.GetFileName(file)}");
      }
    }
    client.Disconnect();
    Console.WriteLine("SCP: All files uploaded. Connection to rhematic closed.");
  }

  static void HandleSave(SaveOptions options)
  {
    var targetBackupPath = Path.Combine(Config.SaveArchiveRoot, options.SaveName);
    if (Directory.Exists(targetBackupPath))
    {
      Console.WriteLine($"Save backup {options.SaveName} already exists; will not overwrite.");
      return;
    }
    Directory.CreateDirectory(targetBackupPath);
    foreach (var file in Directory.GetFiles(Config.CitraSaveLocation))
    {
      File.Copy(file, Path.Combine(targetBackupPath, Path.GetFileName(file)));
    }
  }

  static void HandleRestore(RestoreOptions options)
  {
    var targetBackupPath = Path.Combine(Config.SaveArchiveRoot, options.SaveName);
    foreach (var file in Directory.GetFiles(targetBackupPath))
    {
      File.Copy(file, Path.Combine(Config.CitraSaveLocation, Path.GetFileName(file)), true);
    }
  }

  static void RunServer(ServerOptions options)
  {
    var url = string.Format(BaseLocalServerUrl, options.Port);
    var server = new WebServer(serverOptions => serverOptions
        .WithUrlPrefix(url)
        .WithMode(HttpListenerMode.EmbedIO))
      .WithStaticFolder("/" + options.UpdateDirectory, Path.Combine(Config.UpdateRoot, options.UpdateName), false)
      .WithStaticFolder("/img", Path.Combine(Config.UpdateRoot, options.UpdateName, "img"), false)
      .WithStaticFolder("/rimg", Path.Combine(Config.UpdateRoot, "RhematicImgMirror"), true)
      .WithStaticFolder("/", Config.UpdateRoot, true);
    server.Start();
    Console.WriteLine("Local server has been started. Press any key to stop.");
    Console.ReadKey();
  }

  static void HandleScene(SceneOptions options)
  {
    var rng = new Random();
    var allCharacters = new List<string>() { "Jeanne", "Rouge", "Margit", "Serena", "Kiara", "Luka", "Nitya", "???", "Aoi", "Percy", "April" };
    var selectedCharacters = new List<string>();
    var numberOfCharacters = options.NumberOfCharacters is >= 2 and <= 4
      ? options.NumberOfCharacters
      : rng.Next(2, 4);
    for (int idx = 0; idx < numberOfCharacters; idx += 1)
    {
      var characterIndex = rng.Next(0, allCharacters.Count);
      selectedCharacters.Add(allCharacters[characterIndex]);
      allCharacters.RemoveAt(characterIndex);
    }
    Console.WriteLine(string.Join(", ", selectedCharacters));
  }

  static void HandleVotes(VoteTallyOptions options)
  {
    var votesFilePath = Path.Combine(Config.UpdateRoot, options.UpdateName, "Votes.txt");
    var resultsFilePath = Path.Combine(Config.UpdateRoot, options.UpdateName, "Results.txt");
    var input = File.ReadAllLines(votesFilePath);
    var votes = new Dictionary<string, int>();
    foreach (var line in input)
    {
      var split = line.Split(",");
      foreach (var character in split)
      {
        if (votes.TryAdd(character, 1) == false)
        {
          votes[character] += 1;
        }
      }
    }
    using var writer = new StreamWriter(new FileStream(resultsFilePath, FileMode.Create));
    foreach (var result in votes.OrderByDescending(entry => entry.Value))
    {
      writer.WriteLine($"{result.Key}: {result.Value}");
    }
  }

  static void HandleDumpSave(DumpSaveOptions options)
  {
    var targetPath = Path.Combine(Config.SaveArchiveRoot, options.SaveName, "m500_game.sav");
    if (File.Exists(targetPath) == false)
    {
      throw new InvalidOperationException($"Could not find a save at the following path: {targetPath}");
    }
    using var reader = new BinaryReader(new FileStream(targetPath, FileMode.Open));
    var deserializedSave = new Save(reader);
    deserializedSave.WriteToJson(options.JsonPath);
  }

  static void HandleApplySave(ApplySaveOptions options)
  {
    var targetPath = Path.Combine(Config.SaveArchiveRoot, options.SaveName, "m500_game.sav");
    if (File.Exists(targetPath) == false)
    {
      throw new InvalidOperationException($"Could not find a save at the following path: {targetPath}");
    }
    using var writer = new BinaryWriter(new FileStream(targetPath, FileMode.Open));
    var deserializedSave = JsonConvert.DeserializeObject(File.ReadAllText(options.JsonPath), typeof(Save)) as Save;
    deserializedSave.ApplyToSaveData(writer);
  }
}
