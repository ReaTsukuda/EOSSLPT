using System.Text;
using OriginTablets.Types;
namespace EOSSLPT.EO5GameData;

public class EnemyGraphic : List<string>
{
  private static readonly string TablePath = "{AssemblyPath}/Resources/EO5GameData/enemygraphic.tbl";

  public EnemyGraphic()
  {
    using var reader = new BinaryReader(new FileStream(Util.ApplyAssemblyPath(TablePath), FileMode.Open));
    var builder = new StringBuilder();
    for (int enemyIndex = 0; enemyIndex < Program.Names.Enemy.Count; enemyIndex += 1)
    {
      for (int i = 0; i < 6; i += 1)
      {
        builder.Append((char)reader.ReadByte());
      }
      Add(builder.ToString());
      builder.Clear();
      reader.ReadBytes(0x82);
    }
  }
}
