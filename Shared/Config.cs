using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Text;
using Newtonsoft.Json;
using Shared.ConfigObjects;

namespace Shared;

/// <summary>
/// All image paths are relative to the LP's img directory, i.e. eo4_lp/img/Portraits/Party/Harper.webp's value is
/// Portraits/Party/Harper.webp.
/// </summary>
public class Config
{
  private const string GameDataRootEnvVarKey = "EO_GAME_DATA_ROOT";
  private const string SshKeyRootEnvVarKey = "SSH_KEY_ROOT";
  private const string FootageRootEnvVarKey = "FOOTAGE_ROOT";

  [JsonProperty]
  private string SslptDataRootRaw { get; init; }
  
  public string SslptDataRoot { get; private set; }
  
  /// <summary>
  /// Where SSLPT will look for and write update data to. This is the raw version from the JSON, which can contain tokens like {User}.
  /// </summary>
  [JsonProperty]
  private string UpdateRootRaw { get; init; }
  
  /// <summary>
  /// Where SSLPT will look for and write updates to.
  /// </summary>
  public string UpdateRoot { get; private set; }
  
  [JsonProperty]
  private string SceneRootRaw { get; init; }
  
  public string SceneRoot { get; private set; }
  
  [JsonProperty]
  private string SaveArchiveRootRaw { get; init; }
  
  public string SaveArchiveRoot { get; private set; }
  
  [JsonProperty]
  private string SshKeyPathRaw { get; init; }
  
  public string SshKeyPath { get; private set; }
  
  [JsonProperty]
  private string CitraSaveLocationRaw { get; init; }
  
  public string CitraSaveLocation { get; private set; }
  
  [JsonProperty]
  private string GameDataRootRaw { get; init; }
  
  public string GameDataRoot { get; private set; }
  
  [JsonProperty]
  private string AvsPathRaw { get; init; }
  
  public string AvsPath { get; private set; }
  
  [JsonProperty]
  public string RhematicSubdirectory { get; init; }
  
  [JsonProperty]
  public S32 UseItemOffset { get; init; }
  
  [JsonProperty]
  public List<ReplacementToken> RhematicTokens { get; init; }
  
  /// <summary>
  /// Character portraits. No alterations made to names.
  /// </summary>
  [JsonProperty]
  private Dictionary<string, string> CharacterPortraits { get; init; }
  
  /// <summary>
  /// Character portraits from Sympathy. No alterations made to names.
  /// </summary>
  [JsonProperty]
  private Dictionary<string, string>? SympathyPortraits { get; init; }
  
  /// <summary>
  /// Commentary portraits. No alterations made to names.
  /// </summary>
  [JsonProperty]
  private Dictionary<string, string> CommentaryPortraits { get; init; }

  /// <summary>
  /// Damage icons. Prefixed with "Dm".
  /// </summary>
  [JsonProperty]
  private Dictionary<string, string> DamageIcons { get; init; }
  
  /// <summary>
  /// The prefix for damage icons.
  /// </summary>
  private static readonly string DamagePrefix = "Dm";

  /// <summary>
  /// Disable icons. Prefixed with "Ds".
  /// </summary>
  [JsonProperty]
  private Dictionary<string, string> DisableIcons { get; init; }
  
  /// <summary>
  /// The prefix for disable icons.
  /// </summary>
  private static readonly string DisablePrefix = "Ds";

  /// <summary>
  /// Item icons. Prefixed with "Item". Additionally, duplicates with "Gold" at the end are generated.
  /// </summary>
  [JsonProperty]
  private Dictionary<string, string> ItemIcons { get; init; }
  
  /// <summary>
  /// The prefix for equipment icons.
  /// </summary>
  private static readonly string ItemPrefix = "Eq";

  /// <summary>
  /// Music.
  /// </summary>
  [JsonProperty]
  private List<MusicEntry> Music { get; init; }

  /// <summary>
  /// Player characters.
  /// </summary>
  [JsonProperty]
  public List<PlayerCharacter>? PlayerCharacters { get; init; }

  /// <summary>
  /// Music placeholders.
  /// </summary>
  public Dictionary<string, string> MusicPlaceholders { get; } = new();

  /// <summary>
  /// Placeholders generated from the config file and not modified after it has been deserialized.
  /// </summary>
  public Dictionary<string, string> StaticPlaceholders { get; } = new();

  public Config() { }

  Dictionary<string, string> DeserializeDictionary(BinaryReader reader)
  {
    var result = new Dictionary<string, string>();
    var count = reader.ReadInt32();
    for (int i = 0; i < count; i += 1)
    {
      var key = reader.ReadString();
      var value = reader.ReadString();
      result.Add(key, value);
    }
    return result;
  }

  /// <summary>
  /// When the config has finished deserializing, this function constructs the static placeholders. It reads from
  /// all of the placeholders in the config, prefixes and duplicates them as necessary, and generates
  /// string-string key-value pairs for music entries. It also replaces path variables in UpdateRoot.
  /// </summary>
  [OnDeserialized]
  private void OnDeserialized(StreamingContext context)
  {
    SetUpdateRootLiteralPath();
    SetSceneRootLiteralPath();
    SetSslptDataRootLiteralPath();
    SetSaveArchiveRootLiteralPath();
    SetCitraSaveLocationLiteralPath();
    SetGameDataRootLiteralPath();
    SetSshKeyPathLiteralPath();
    SetAvsPathLiteralPath();
    AddEntries(CharacterPortraits, string.Empty);
    if (SympathyPortraits != null)
    {
      AddEntries(SympathyPortraits, string.Empty);
    }
    AddEntries(CommentaryPortraits, string.Empty);
    AddEntries(DamageIcons, DamagePrefix);
    AddEntries(DisableIcons, DisablePrefix);
    AddEntries(ItemIcons, ItemPrefix);
    AddMusicEntries();
  }

  private void SetUpdateRootLiteralPath()
  {
    UpdateRoot = UpdateRootRaw;
    UpdateRoot = UpdateRoot.Replace("{User}", 
                                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
  }

  private void SetSceneRootLiteralPath()
  {
    SceneRoot = SceneRootRaw;
    SceneRoot = SceneRoot.Replace("{User}", 
      Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
  }

  private void SetSslptDataRootLiteralPath()
  {
    SslptDataRoot = SslptDataRootRaw;
    SslptDataRoot = SslptDataRoot.Replace("{User}", 
                                          Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
  }

  private void SetSaveArchiveRootLiteralPath()
  {
    SaveArchiveRoot = SaveArchiveRootRaw;
    SaveArchiveRoot = SaveArchiveRoot.Replace("{User}", 
      Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
  }

  private void SetCitraSaveLocationLiteralPath()
  {
    CitraSaveLocation = CitraSaveLocationRaw;
    CitraSaveLocation = CitraSaveLocation.Replace("{User}", 
      Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
  }

  private void SetGameDataRootLiteralPath()
  {
    GameDataRoot = GameDataRootRaw;
    if (!Environment.GetEnvironmentVariables().Contains(GameDataRootEnvVarKey))
    {
      throw new InvalidOperationException($"Env vars does not contain {GameDataRootEnvVarKey}");
    }
    GameDataRoot = GameDataRoot.Replace("{GameDataRoot}", 
      Environment.GetEnvironmentVariable(GameDataRootEnvVarKey));
  }

  private void SetSshKeyPathLiteralPath()
  {
    SshKeyPath = SshKeyPathRaw;
    if (!Environment.GetEnvironmentVariables().Contains(SshKeyRootEnvVarKey))
    {
      throw new InvalidOperationException($"Env vars does not contain {SshKeyRootEnvVarKey}");
    }
    SshKeyPath = SshKeyPathRaw.Replace("{SshKeyRoot}", 
      Environment.GetEnvironmentVariable(SshKeyRootEnvVarKey));
  }

  private void SetAvsPathLiteralPath()
  {
    AvsPath = AvsPathRaw;
    if (!Environment.GetEnvironmentVariables().Contains(FootageRootEnvVarKey))
    {
      throw new InvalidOperationException($"Env vars does not contain {FootageRootEnvVarKey}");
    }
    AvsPath = AvsPathRaw.Replace("{FootageRoot}", 
      Environment.GetEnvironmentVariable(FootageRootEnvVarKey));
  }

  private void AddEntries(Dictionary<string, string> source, string prefix)
  {
    foreach (var entry in source)
    {
      StaticPlaceholders.Add($"[{prefix}{entry.Key}]", entry.Value);
    }
  }

  private void AddMusicEntries()
  {
    foreach (var entry in Music)
    {
      var result = new StringBuilder();
      foreach (var node in entry.Nodes)
      {
        result.Append($"<a href=\"{node.MusicPath}\"><img src=\"../img/{node.ImagePath}\"></a>");
      }
      MusicPlaceholders.Add($"[{entry.Title}]", result.ToString());
    }
  }

  /// <summary>
  /// Represents the components of a music placeholder.
  /// </summary>
  public class MusicEntry
  {
    public string Title { get; init; }
    public List<MusicNode> Nodes { get; init; }
  }

  public class MusicNode
  {
    public string ImagePath { get; init; }
    public string MusicPath { get; init; }
  }
}
