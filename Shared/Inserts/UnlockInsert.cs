namespace Shared.Inserts;

public class UnlockInsert
{
  public S32 ItemId { get; init; }
  public string All { get; init; }
  public string SkipFirst { get; init; }
  public string SkipSecond { get; init; }
  public string SkipThird { get; init; }
  public string Cost { get; init; }
}