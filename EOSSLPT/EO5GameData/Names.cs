using OriginTablets.Types;
namespace EOSSLPT.EO5GameData;

public class Names
{
  public Table Enemy { get; }
  public Table EnemySkill { get; }
  public Table EquipItem { get; }
  public Table PlayerSkill { get; }
  public Table UseItem { get; }
  public Table UseItemPlural { get; }

  public Names()
  {
    Enemy = new Table(Util.ApplyAssemblyPath("{AssemblyPath}/Resources/EO5GameData/enemynametable.tbl"), false);
    EnemySkill = new Table(Util.ApplyAssemblyPath("{AssemblyPath}/Resources/EO5GameData/enemyskillnametable.tbl"), false);
    EquipItem = new Table(Util.ApplyAssemblyPath("{AssemblyPath}/Resources/EO5GameData/equipitemnametable.tbl"), false);
    PlayerSkill = new Table(Util.ApplyAssemblyPath("{AssemblyPath}/Resources/EO5GameData/playerskillnametable.tbl"), false);
    UseItem = new Table(Util.ApplyAssemblyPath("{AssemblyPath}/Resources/EO5GameData/useitemnametable.tbl"), false);
    UseItemPlural = new Table(Util.ApplyAssemblyPath("{AssemblyPath}/Resources/EO5GameData/useitemnametableplural.tbl"), false);
  }
}
