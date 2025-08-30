namespace Shared.Inserts;

public class EnemyInsert
{
  public S32 EnemyId { get; init; }
  public string Text { get; init; }
  
  public EnemyInsert() { }

  public EnemyInsert(S32 enemyId, string text)
  {
    EnemyId = enemyId;
    Text = text;
  }
}