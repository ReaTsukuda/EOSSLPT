namespace Replace.UpdateReplacer;

public class UpdateHeaders
{
  public string Title { get; init; }
  public string UpdateName { get; init; }
  public string Directory { get; init; }
  public string? Next { get; init; }
  public string? Previous { get; init; }
  public bool IsClassOverview { get; init; } = false;

  public UpdateHeaders(string headersRawText)
  {
    var headersDict =  headersRawText.Split("\r\n")
      .Where(l => l.Trim() != "(HeadersStart)" && l.Trim() != "(HeadersEnd)")
      .ToDictionary(l => l.Trim().Split(": ")[0], l => l.Trim().Split(": ")[1]);
    Title = headersDict["Title"];
    UpdateName = headersDict["UpdateName"];
    Directory = headersDict["Directory"];
    var hasPrevious = headersDict.TryGetValue("Previous", out var previous);
    if (hasPrevious) { Previous = previous!; }
    var hasNext = headersDict.TryGetValue("Next", out var next);
    if (hasNext) { Next = next!; }
    var hasIsClass = headersDict.TryGetValue("IsClassOverview", out var isClass);
    if (hasIsClass) { IsClassOverview = bool.Parse(isClass!); }
  }
}