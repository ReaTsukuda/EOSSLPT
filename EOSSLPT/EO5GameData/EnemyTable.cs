namespace EOSSLPT.EO5GameData;

public class Enemies : List<EnemyData>
{
  private static readonly string TablePath = "{AssemblyPath}/Resources/EO5GameData/enemydata.tbl";
  
  public Enemies()
  {
    using var reader = new BinaryReader(new FileStream(Util.ApplyAssemblyPath(TablePath), FileMode.Open));
    for (int enemyIndex = 0; enemyIndex < Program.Names.Enemy.Count; enemyIndex += 1)
    {
      Add(new EnemyData(reader));
    }
  }
}
