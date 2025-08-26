using Newtonsoft.Json;

namespace Shared;

public static class BootConfig
{
  public static Dictionary<string, string> FromJson()
  {
    return JsonConvert.DeserializeObject<Dictionary<string, string>>(
             File.ReadAllText("Resources/BootConfig.json")) 
           ?? throw new InvalidOperationException("Unable to deserialize boot config");
  }
}