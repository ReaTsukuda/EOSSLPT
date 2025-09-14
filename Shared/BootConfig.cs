using System.Reflection;
using Newtonsoft.Json;

namespace Shared;

public static class BootConfig
{
  public const string GameConfigPathKey = "GameConfigPath";
  public const string DbPathKey = "DbPath";
  
  public static Dictionary<string, Dictionary<string, string>> Load()
  {
    return JsonConvert.DeserializeObject<Dictionary<string, Dictionary<string, string>>>(
             PathUtil.ApplyPathReplacements(File.ReadAllText(
               Path.Combine(Path.GetDirectoryName(Assembly.GetEntryAssembly()?.Location) ?? string.Empty, 
                 "Resources", 
                 "BootConfig.json"))))
           ?? throw new InvalidOperationException("Unable to deserialize boot config");
  }
}