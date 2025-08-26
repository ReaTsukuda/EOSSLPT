using Newtonsoft.Json;

namespace Shared;

public class ReplacementToken
{
  [JsonProperty]
  public string Token { get; init; }
  
  [JsonProperty]
  public string ResolvesTo { get; init; }
}