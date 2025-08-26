using System.Runtime.Serialization;
using Newtonsoft.Json;
namespace Shared;

/// <summary>
/// All image paths are relative to the LP's img directory, i.e. eo4_lp/img/Portraits/Party/Harper.webp's value is
/// Portraits/Party/Harper.webp.
/// </summary>
public class Config
{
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
  public string SshKeyPath { get; init; }
  
  [JsonProperty]
  private string CitraSaveLocationRaw { get; init; }
  
  public string CitraSaveLocation { get; private set; }
  
  [JsonProperty]
  public string GameDataRoot { get; init; }
  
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
  /// Music. No alterations made to names.
  /// </summary>
  [JsonProperty]
  private Dictionary<string, MusicEntry> Music { get; init; }

  /// <summary>
  /// Music placeholders.
  /// </summary>
  public Dictionary<string, MusicEntry> MusicPlaceholders { get; } = new();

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
      MusicPlaceholders.Add($"[{entry.Key}]", entry.Value);
    }
  }

  /// <summary>
  /// Represents the components of a music placeholder.
  /// </summary>
  public class MusicEntry
  {
    /// <summary>
    /// The path to the standard image, relative to the LP root (i.e. https://rhematic.net/eo4_lp).
    /// </summary>
    public string StandardImagePath { get; init; }
    /// <summary>
    /// The path to the standard image, relative to the LP root (i.e. https://rhematic.net/eo4_lp).
    /// </summary>
    public string FmImagePath { get; init; }
    /// <summary>
    /// The path to the standard music (i.e. the clyp link).
    /// </summary>
    public string StandardMusicPath { get; init; }
    /// <summary>
    /// The path to the FM music (i.e. the clyp link).
    /// </summary>
    public string FmMusicPath { get; init; }
  }
}
