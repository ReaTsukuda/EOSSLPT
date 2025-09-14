namespace Shared;

public static class PathUtil
{
  public static string ApplyPathReplacements(string input)
  {
    return input
      .Replace("{User}", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
  }
}