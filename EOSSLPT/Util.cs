namespace EOSSLPT;

public static class Util
{
  public static string ApplyAssemblyPath(string original)
  {
    var assemblyPath = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
    return original.Replace("{AssemblyPath}", assemblyPath);
  }
  
  public static bool IsBitSet(int bitfield, int bitIndex)
  {
    return (bitfield & (1 << bitIndex)) == 1 << bitIndex;
  }
  
  public static List<int> GetEquipItemIdsMadeFromItem(int useItemId)
  {
    var result = new List<int>();
    var equipItemId = 0;
    foreach (var entry in Program.EquipItemUnlock)
    {
      if (entry.Items.Any(item => item.Id == useItemId))
      {
        result.Add(equipItemId);
      }
      equipItemId += 1;
    }
    return result;
  }
  
  public static List<int> GetUseItemIdsMadeFromItem(int useItemId)
  {
    var result = new List<int>();
    var unlockUseItemId = 0;
    foreach (var entry in Program.UseItemUnlock)
    {
      if (entry.Items.Any(item => item.Id == useItemId))
      {
        result.Add(unlockUseItemId);
      }
      unlockUseItemId += 1;
    }
    return result;
  }
}
