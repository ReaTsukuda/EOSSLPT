using System.Runtime.Serialization;
using Newtonsoft.Json;
namespace EOSSLPT;

/// <summary>
/// All image paths are relative to eo4_lp/img, i.e. eo4_lp/img/Portraits/Party/Harper.webp's value is Portraits/Party/Harper.webp.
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
  /// Where SSLPT will look for and write update to.
  /// </summary>
  public string UpdateRoot { get; private set; }
  
  [JsonProperty]
  private string SaveArchiveRootRaw { get; init; }
  
  public string SaveArchiveRoot { get; private set; }
  
  [JsonProperty]
  public string SshKeyPath { get; init; }
  
  [JsonProperty]
  private string CitraSaveLocationRaw { get; init; }
  
  public string CitraSaveLocation { get; private set; }
  
  /// <summary>
  /// Character portraits. No alterations made to names.
  /// </summary>
  [JsonProperty]
  private Dictionary<string, string> CharacterPortraits { get; init; }
  
  /// <summary>
  /// Commentary portraits. No alterations made to names.
  /// </summary>
  [JsonProperty]
  private Dictionary<string, string> CommentaryPortraits { get; init; }

  /// <summary>
  /// Damage icons. Prefixed with "Damage".
  /// </summary>
  [JsonProperty]
  private Dictionary<string, string> DamageIcons { get; init; }
  
  /// <summary>
  /// The prefix for damage icons.
  /// </summary>
  private static readonly string DamagePrefix = "Dm";

  /// <summary>
  /// Disable icons. Prefixed with "Disable".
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

  public Config(string path)
  {
    using var reader = new BinaryReader(new FileStream(path, FileMode.Open));
    SslptDataRootRaw = reader.ReadString();
    UpdateRootRaw = reader.ReadString();
    SaveArchiveRootRaw = reader.ReadString();
    CitraSaveLocationRaw = reader.ReadString();
    SshKeyPath = reader.ReadString();
    CharacterPortraits = DeserializeDictionary(reader);
    CommentaryPortraits = DeserializeDictionary(reader);
    DamageIcons = DeserializeDictionary(reader);
    DisableIcons = DeserializeDictionary(reader);
    ItemIcons = DeserializeDictionary(reader);
    Music = new Dictionary<string, MusicEntry>();
    var musicCount = reader.ReadInt32();
    for (int i = 0; i < musicCount; i += 1)
    {
      var key = reader.ReadString();
      var standardImagePath = reader.ReadString();
      var fmImagePath = reader.ReadString();
      var standardMusicPath = reader.ReadString();
      var fmMusicPath = reader.ReadString();
      var value = new MusicEntry()
      {
        StandardImagePath = standardImagePath,
        FmImagePath = fmImagePath,
        StandardMusicPath = standardMusicPath,
        FmMusicPath = fmMusicPath
      };
      Music.Add(key, value);
    }
    OnDeserialized(new StreamingContext());
  }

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
    SetSslptDataRootLiteralPath();
    SetSaveArchiveRootLiteralPath();
    SetCitraSaveLocationLiteralPath();
    AddEntries(CharacterPortraits, string.Empty);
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

  public void Serialize(string jsonPath)
  {
    var path = Path.ChangeExtension(jsonPath, "bin");
    using var writer = new BinaryWriter(new FileStream(path, FileMode.Create));
    writer.Write(SslptDataRootRaw);
    writer.Write(UpdateRootRaw);
    writer.Write(SaveArchiveRootRaw);
    writer.Write(CitraSaveLocationRaw);
    writer.Write(SshKeyPath);
    SerializeDictionary(writer, CharacterPortraits);
    SerializeDictionary(writer, CommentaryPortraits);
    SerializeDictionary(writer, DamageIcons);
    SerializeDictionary(writer, DisableIcons);
    SerializeDictionary(writer, ItemIcons);
    writer.Write(Music.Count);
    foreach (var entry in Music)
    {
      writer.Write(entry.Key);
      writer.Write(entry.Value.StandardImagePath);
      writer.Write(entry.Value.FmImagePath);
      writer.Write(entry.Value.StandardMusicPath);
      writer.Write(entry.Value.FmMusicPath);
    }
  }

  void SerializeDictionary(BinaryWriter writer, Dictionary<string, string> target)
  {
    writer.Write(target.Count);
    foreach (var entry in target)
    {
      writer.Write(entry.Key);
      writer.Write(entry.Value);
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
