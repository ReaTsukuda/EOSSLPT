namespace Replace.UpdateReplacer;

public class SceneHeaders
{
  public string Title { get; init; }
  public string Date { get; init; }
  public string Time { get; init; }
  public string Participants { get; init; }

  public SceneHeaders(string headersRawText)
  {
    var splitToken = headersRawText.Contains("\r\n")
      ? "\r\n"
      : "\n";
    var headersDict =  headersRawText.Split(splitToken)
      .Where(l => l.Trim() != "(HeadersStart)" && l.Trim() != "(HeadersEnd)")
      .ToDictionary(l => l.Trim().Split(": ")[0], l => string.Join(": ", l.Trim().Split(": ").Skip(1)));
    Title = headersDict["Title"].Trim();
    Date = headersDict["Date"].Trim();
    Time = headersDict["Time"].Trim();
    Participants = string.Join(" ", headersDict["Participants"]
      .Split(",")
      .Select(l => $"[{l.Trim()}]"));
  }
}