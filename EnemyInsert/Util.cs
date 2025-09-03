using System.Text.RegularExpressions;

namespace EnemyInsert;

public static class Util
{
  public static Dictionary<S32, string> GetEnemyResourcesUsingRegex(
    string directory, 
    string indentationToken, 
    Regex regex)
  {
    return Directory.GetFiles(directory, "*.txt")
      .Select(p =>
      {
        var key = S32.Parse(
          regex.Match(Path.GetFileNameWithoutExtension(p)).Value
            .Replace("(", string.Empty)
            .Replace(")", string.Empty));
        var value = string.Concat(File.ReadAllLines(p)
          .Select(l => FormatEnemySubsectionListString(l, indentationToken)));
        return (key, value);
      })
      .ToDictionary();
  }

  public static Dictionary<S32, string> GetEnemyResourcesWithIdsAfterUnderscores(
    string directory, 
    string indentationToken)
  {
    return Directory.GetFiles(directory, "*.txt")
      .Select(p =>
      {
        var key = S32.Parse(
          Path.GetFileNameWithoutExtension(p).Split("_")[1]);
        var value = string.Concat(File.ReadAllLines(p)
          .Select(l => FormatEnemySubsectionListString(l,  indentationToken)));
        return (key, value);
      })
      .ToDictionary();
  }

  private static string FormatEnemySubsectionListString(string sectionString, string indentationToken)
  {
    var regex = new Regex(indentationToken);
    var indentationLevel = regex.Matches(sectionString).Count;
    return $"{string.Concat(Enumerable.Repeat("(ul)", indentationLevel))}" +
           $"(li){sectionString.Trim()}(/li)" +
           $"{string.Concat(Enumerable.Repeat("(/ul)", indentationLevel))}";
  }
}