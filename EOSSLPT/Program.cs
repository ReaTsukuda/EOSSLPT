using System.Security.Cryptography;
using System.Text;
using CommandLine;
using EmbedIO;
using EOSSLPT.EO5GameData;
using Newtonsoft.Json;
using Renci.SshNet;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

// ReSharper disable StringLiteralTypo

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.

namespace EOSSLPT;

[Verb("save")] 
public class SaveOptions
{
  [Option('n', "name", Required = true)] 
  public string SaveName { get; set; }
}
[Verb("dump")] 
public class DumpSaveOptions
{
  [Option('n', "name", Required = true)] 
  public string SaveName { get; set; }

  [Option('o', "outPath", Required = true)]
  public string JsonPath { get; set; }
}
[Verb("apply")] 
public class ApplySaveOptions
{
  [Option('i', "inPath", Required = true)]
  public string JsonPath { get; set; }

  [Option('n', "name", Required = true)] 
  public string SaveName { get; set; }
}
[Verb("restore")] 
public class RestoreOptions
{
  [Option('n', "name", Required = true)] 
  public string SaveName { get; set; }
}
[Verb("make")] public class MakeOptions
{
  [Option('n', "name", Required = true)] 
  public string UpdateName { get; set; }
}
[Verb("scene-make")] public class SceneMakeOptions
{
  [Option('n', "name", Required = true)] 
  public string SceneFilename { get; set; }
}
[Verb("replace")] public class ReplaceOptions
{
  [Option('n', "name", Required = true)] 
  public string UpdateName { get; set; }

  [Option('f', "file", Required = false, Default = null)]
  public string? FileOverride { get; set; }

  [Option('i', "images", Default = true)]
  public bool ProcessImages { get; set; }

  [Option('a', "allImages")] public bool AllImages { get; set; }

  [Option('l', "local")] public bool Local { get; set; }

  [Option('u', "upload", Default = null)]
  public string KeyPassphrase { get; set; }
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

  private static readonly string SftpHost = "rhematic.net";
  private static readonly string SftpUsername = "realga";
  private static readonly string SftpUpdateRoot = "/var/www/rhematic/eo5_redux";

  private static readonly string BaseLocalServerUrl = "http://localhost:{0}/";
  
  private static readonly string UpdateMetadataTemplate =
    "(HeadersStart)\n" +
    "Title: CHANGEME\n" +
    "UpdateName: CHANGEME\n" +
    "Directory: CHANGEME\n" +
    "Next: CHANGEME\n" +
    "Previous: CHANGEME\n" +
    "UncommentNextUpdate: False\n" +
    "(HeadersEnd)";
  
  private static readonly string SceneMetadataTemplate =
    "(SceneHeadersStart)\n" +
    "Title: CHANGEME\n" +
    "Date: CHANGEME\n" +
    "Time: CHANGEME\n" +
    "Participants: CHANGEME\n" +
    "(SceneHeadersEnd)";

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
    Config = JsonConvert.DeserializeObject(configText, typeof(Config)) as Config;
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
        SceneMakeOptions,
        SaveOptions,
        RestoreOptions,
        DumpSaveOptions, 
        ApplySaveOptions>(args)
      .WithParsed<ReplaceOptions>(HandleReplace)
      .WithParsed<MakeOptions>(HandleMake)
      .WithParsed<SceneMakeOptions>(HandleSceneMake)
      .WithParsed<SaveOptions>(HandleSave)
      .WithParsed<RestoreOptions>(HandleRestore)
      .WithParsed<DumpSaveOptions>(HandleDumpSave)
      .WithParsed<ApplySaveOptions>(HandleApplySave);
    Console.WriteLine("Done.");
  }

  static void HandleMake(MakeOptions options)
  {
    var pathToCreate = Path.Combine(Config.UpdateRoot, options.UpdateName);
    if (Directory.Exists(pathToCreate))
    {
      Console.WriteLine($"{options.UpdateName} already exists, not doing anything.");
      return;
    }
    Directory.CreateDirectory(pathToCreate);
    Directory.CreateDirectory(Path.Combine(pathToCreate, "RawImages"));
    using var updateWriter = 
      new StreamWriter(new FileStream(Path.Combine(pathToCreate, $"{options.UpdateName}.txt"), FileMode.Create));
    updateWriter.Write(UpdateMetadataTemplate);
  }

  static void HandleSceneMake(SceneMakeOptions options)
  {
    using var sceneWriter = 
      new StreamWriter(new FileStream(Path.Combine(Config.SceneRoot, $"{options.SceneFilename}.txt"), FileMode.Create));
    sceneWriter.Write(SceneMetadataTemplate);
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
    var client = new SftpClient(SftpHost, SftpUsername, privateKey);
    client.Connect();
    Console.WriteLine("SFTP: Connected to rhematic. Uploading...");
    if (!client.Exists(Path.Combine($"{SftpUpdateRoot}/{updateDirectory}")))
    {
      Console.WriteLine($"SFTP: Remote directory {updateDirectory} does not exist. Will create it.");
      client.CreateDirectory($"{SftpUpdateRoot}/{updateDirectory}");
      client.CreateDirectory($"{SftpUpdateRoot}/{updateDirectory}/img");
    }
    client.UploadFile(new FileStream(Path.Combine(Config.UpdateRoot, updateName, "index.html"), FileMode.Open),
      $"{SftpUpdateRoot}/{updateDirectory}/index.html");
    if (uploadImages)
    {
      foreach (var file in imagesToUpload)
      {
        client.UploadFile(
          new FileStream(file, FileMode.Open), $"{SftpUpdateRoot}/{updateDirectory}/img/{Path.GetFileName(file)}");
      }
    }
    client.Disconnect();
    Console.WriteLine("SFTP: All files uploaded. Connection to rhematic closed.");
  }

  static void HandleSave(SaveOptions options)
  {
    var targetBackupPath = Path.Combine(Config.SaveArchiveRoot, options.SaveName);
    if (Directory.Exists(targetBackupPath) && !targetBackupPath.Contains("Temp"))
    {
      Console.WriteLine($"Save backup {options.SaveName} already exists; will not overwrite.");
      return;
    }
    Directory.CreateDirectory(targetBackupPath);
    foreach (var file in Directory.GetFiles(Config.CitraSaveLocation))
    {
      File.Copy(file, Path.Combine(targetBackupPath, Path.GetFileName(file)), overwrite: true);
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
