using System.CommandLine;
using System.CommandLine.Parsing;
using System.Diagnostics.CodeAnalysis;
using Newtonsoft.Json;
using Renci.SshNet;
using Shared;

namespace Replace;

public static class Program
{
  private const string SftpHost = "rhematic.net";
  private const string SftpUsername = "realga";
  private const string SftpRoot = "/var/www/rhematic";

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
    try
    {
      var parseResult = rootCommand.Parse(args);
      if (parseResult == null)
      {
        throw new InvalidDataException("Unable to parse args");
      }
      if (parseResult.GetValue(GameOption) != null
          && parseResult.GetValue(UpdateNameOption) != null)
      {
      }
      foreach (var parseError in parseResult.Errors)
      {
        Console.Error.WriteLine(parseError.Message);
      }
      Console.WriteLine("Done.");
    }
    catch (InvalidOperationException e)
    {
      Console.WriteLine(e.Message);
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
      privateKey = new PrivateKeyFile(string.Empty, keyPassphrase);
    }
    catch (InvalidOperationException)
    {
      keyPassphrase = Environment.GetEnvironmentVariable("SSH_KEY_PASSPHRASE");
      privateKey = new PrivateKeyFile(string.Empty, keyPassphrase);
    }
    var client = new SftpClient(SftpHost, SftpUsername, privateKey);
    client.Connect();
    Console.WriteLine("SFTP: Connected to rhematic. Uploading...");
    if (!client.Exists(Path.Combine($"{SftpRoot}/{updateDirectory}")))
    {
      Console.WriteLine($"SFTP: Remote directory {updateDirectory} does not exist. Will create it.");
      client.CreateDirectory($"{SftpRoot}/{updateDirectory}");
      client.CreateDirectory($"{SftpRoot}/{updateDirectory}/img");
    }
    client.UploadFile(new FileStream(Path.Combine(string.Empty, updateName, "index.html"), FileMode.Open),
      $"{SftpRoot}/{updateDirectory}/index.html");
    if (uploadImages)
    {
      foreach (var file in imagesToUpload)
      {
        client.UploadFile(
          new FileStream(file, FileMode.Open), $"{SftpRoot}/{updateDirectory}/img/{Path.GetFileName(file)}");
      }
    }
    client.Disconnect();
    Console.WriteLine("SFTP: All files uploaded. Connection to rhematic closed.");
  }
}
