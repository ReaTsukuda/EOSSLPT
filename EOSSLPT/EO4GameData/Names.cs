using OriginTablets.Types;
namespace EOSSLPT.EO4GameData;

public class Names
{
  public Table Enemy { get; }
  public Table EnemySkill { get; }
  public Table EquipItem { get; }
  public Table LimitItem { get; }
  public Table PlayerSkill { get; }
  public Table UseItem { get; }
  public Table UseItemPlural { get; }

  public Names()
  {
    Enemy = new Table(Util.ApplyAssemblyPath("{AssemblyPath}/Resources/EO4GameData/enemynametable.tbl"), false);
    EnemySkill = new Table(Util.ApplyAssemblyPath("{AssemblyPath}/Resources/EO4GameData/enemyskillnametable.tbl"), false);
    EquipItem = new Table(Util.ApplyAssemblyPath("{AssemblyPath}/Resources/EO4GameData/equipitemnametable.tbl"), false);
    LimitItem = new Table(Util.ApplyAssemblyPath("{AssemblyPath}/Resources/EO4GameData/limititemnametable.tbl"), false);
    PlayerSkill = new Table(Util.ApplyAssemblyPath("{AssemblyPath}/Resources/EO4GameData/playerskillnametable.tbl"), false);
    UseItem = new Table(Util.ApplyAssemblyPath("{AssemblyPath}/Resources/EO4GameData/useitemnametable.tbl"), false);
    UseItemPlural = new Table(Util.ApplyAssemblyPath("{AssemblyPath}/Resources/EO4GameData/useitemnametableplural.tbl"), false);
  }
}
