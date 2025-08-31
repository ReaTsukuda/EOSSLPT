namespace Shared.Inserts;

public class GatherInsert
{
  public S32 PointId { get; init; }
  public string XSector { get; init; }
  public string YSector { get; init; }
  public S32 SetId { get; init; }
  public string Text { get; init; }
  
  public GatherInsert() { }

  public GatherInsert(S32 pointId, string xSector, string ySector, S32 setId, string text)
  {
    PointId = pointId;
    XSector = xSector;
    YSector = ySector;
    SetId = setId;
    Text = text;
  }
}