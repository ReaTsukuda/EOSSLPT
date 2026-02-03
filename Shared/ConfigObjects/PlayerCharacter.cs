using Newtonsoft.Json;

namespace Shared.ConfigObjects;

/// <summary>
/// A configuration for a player character. Used for the party determination tool.
/// </summary>
public class PlayerCharacter
{
  /// <summary>
  /// The character's name.
  /// </summary>
  [JsonProperty]
  public string Name { get; init; }
  
  /// <summary>
  /// The character's order in the guild. Used for organizing parties based on guild order (so, for me, functionally
  /// just class order).
  /// </summary>
  [JsonProperty]
  public int SortOrder { get; init; }
  
  /// <summary>
  /// The character's tags. Informs the party determination tool what row a character should be put in, what special
  /// criteria they meet, who they synergize well with, etc.
  /// </summary>
  [JsonProperty]
  public List<string> Tags { get; init; }
  
  public override string ToString() => Name;
}