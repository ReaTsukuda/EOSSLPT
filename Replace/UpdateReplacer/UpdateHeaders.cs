namespace Replace.UpdateReplacer;

public class UpdateHeaders
{
  public string Title { get; init; }
  public string UpdateName { get; init; }
  public string Directory { get; init; }
  public string? Next { get; init; }
  public string? Previous { get; init; }
  public bool UncommentNextUpdate { get; init; } = false;
  public bool IsClassOverview { get; init; } = false;

  public UpdateHeaders(string headersRawText)
  {
    var splitToken = headersRawText.Contains("\r\n")
      ? "\r\n"
      : "\n";
    var headersDict =  headersRawText.Split(splitToken)
      .Where(l => l.Trim() != "(HeadersStart)" && l.Trim() != "(HeadersEnd)")
      .ToDictionary(l => l.Trim().Split(": ")[0], l => string.Join(": ", l.Trim().Split(": ").Skip(1)));
    Title = headersDict["Title"];
    UpdateName = headersDict["UpdateName"];
    Directory = headersDict["Directory"];
    var hasPrevious = headersDict.TryGetValue("Previous", out var previous);
    if (hasPrevious) { Previous = previous!; }
    var hasNext = headersDict.TryGetValue("Next", out var next);
    if (hasNext) { Next = next!; }
    var hasUncomment = headersDict.TryGetValue("UncommentNextUpdate", out var uncomment);
    if (hasUncomment) { UncommentNextUpdate = bool.Parse(uncomment!); }
    var hasIsClass = headersDict.TryGetValue("IsClassOverview", out var isClass);
    if (hasIsClass) { IsClassOverview = bool.Parse(isClass!); }
  }
}