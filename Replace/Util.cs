using LibEtrian.Item;

namespace Replace;

public static class Util
{
  public static string ApplyAssemblyPath(string original)
  {
    var assemblyPath = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
    return original.Replace("{AssemblyPath}", assemblyPath);
  }
  
  public static bool IsBitSet(S32 bitfield, S32 bitIndex)
  {
    return (bitfield & (1 << bitIndex)) == 1 << bitIndex;
  }
  
  public static List<S32> GetItemIdsMadeFromItem(S32 useItemId, List<UnlockEntryV1> unlocks)
  {
    return unlocks
      .Select((ue, i) => (ue, i))
      .Where(ut => ut.ue.ItemIds.Contains((U16)useItemId))
      .Select(ut => ut.i)
      .ToList();
  }
  
  public static List<S32> GetItemIdsMadeFromItem(S32 useItemId, List<UnlockEntryV2> unlocks)
  {
    return unlocks
      .Select((ue, i) => (ue, i))
      .Where(ut => ut.ue.ItemIds.Contains((U16)useItemId))
      .Select(ut => ut.i)
      .ToList();
  }
}
