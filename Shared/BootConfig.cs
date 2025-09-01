using System.Reflection;
using Newtonsoft.Json;

namespace Shared;

public static class BootConfig
{
  public static Dictionary<string, string> Load()
  {
    return JsonConvert.DeserializeObject<Dictionary<string, string>>(
             File.ReadAllText(
               Path.Combine(Path.GetDirectoryName(Assembly.GetEntryAssembly()?.Location) ?? string.Empty, 
                 "Resources", 
                 "BootConfig.json")))
           ?? throw new InvalidOperationException("Unable to deserialize boot config");
  }
}