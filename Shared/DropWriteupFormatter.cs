using System.Text;
using LibEtrian.Common;
using LibEtrian.Item;
using Shared.Inserts;

namespace Shared;

public static class DropWriteupFormatter
{
  public static string GetDropWriteups(IEnumerable<Drop> drops,
    List<UnlockEntryV2> equipUnlocks,
    List<UnlockEntryV2> useUnlocks,
    Dictionary<S32, ItemInsert> equipInserts,
    Dictionary<S32, ItemInsert> useInserts,
    Dictionary<S32, UnlockInsert> equipUnlockInserts,
    Dictionary<S32, UnlockInsert> useUnlockInserts,
    Dictionary<S32, string>? conditionalDropStrings,
    bool ignoreContainsAncient = false)
  {
    return string.Concat(drops
      .Where(d => d.ItemId != 0)
      .Select(d => GetDropWriteup(d, equipUnlocks, useUnlocks, equipInserts, useInserts, equipUnlockInserts,
        useUnlockInserts, conditionalDropStrings, ignoreContainsAncient)));
  }

  private static string GetDropWriteup(Drop drop,
    List<UnlockEntryV2> equipUnlocks,
    List<UnlockEntryV2> useUnlocks,
    Dictionary<S32, ItemInsert> equipInserts,
    Dictionary<S32, ItemInsert> useInserts,
    Dictionary<S32, UnlockInsert> equipUnlockInserts,
    Dictionary<S32, UnlockInsert> useUnlockInserts,
    Dictionary<S32, string>? conditionalDropStrings,
    bool ignoreContainsAncient)
  {
    var resultBuilder = new StringBuilder();
    var itemInsert = useInserts[drop.ItemId - 924];
    // Don't need to account for an extant Explain, since materials never have one.
    if (conditionalDropStrings != null && drop.RequirementType != 0)
    {
      resultBuilder.Append($"(li)[{itemInsert.Icon}] (b){itemInsert.Name}(/b): " +
                           $"{drop.Chance}% chance. {conditionalDropStrings[drop.RequirementType]}" +
                           $" {itemInsert.Money}(/li)");
    }
    else
    {
      resultBuilder.Append($"(li)[{itemInsert.Icon}] (b){itemInsert.Name}(/b): " +
                           $"{drop.Chance}% chance. {itemInsert.Money}(/li)");
    }
    // Adding items made from this drop.
    var useItemId = (U16)(drop.ItemId - 924);
    var equipItemsMade = equipUnlocks
      .Select((ue, i) => new { ue, i })
      .Where(uet => uet.ue.ItemIds.Contains(useItemId))
      .ToList();
    var useItemsMade = useUnlocks
      .Select((ue, i) => new { ue, i })
      .Where(uet => uet.ue.ItemIds.Contains(useItemId))
      .ToList();
    resultBuilder.Append("(ul)");
    if (equipItemsMade.Count == 0 && useItemsMade.Count == 0)
    {
      resultBuilder.Append("(li)Makes nothing.(/li)");
      resultBuilder.Append("(/ul)");
      return resultBuilder.ToString();
    }
    equipItemsMade.ForEach(uet => resultBuilder.Append(
      GetUnlockWriteup((uet.ue, uet.i), equipInserts, equipUnlockInserts, useItemId, ignoreContainsAncient)));
    useItemsMade.ForEach(uet => resultBuilder.Append(
      GetUnlockWriteup((uet.ue, uet.i + 1), useInserts, useUnlockInserts, useItemId, ignoreContainsAncient)));
    resultBuilder.Append("(/ul)");
    return resultBuilder.ToString();
  }

  private static string GetUnlockWriteup(
    (UnlockEntryV2 ue, S32 i) unlockTuple,
    Dictionary<S32, ItemInsert> itemInserts,
    Dictionary<S32, UnlockInsert> unlockInserts,
    U16 useItemId,
    bool ignoreContainsAncient)
  {
    var insert = itemInserts[unlockTuple.i];
    var equipUnlockInsert = unlockInserts[unlockTuple.i];
    var madeFrom = Array.IndexOf(unlockTuple.ue.ItemIds, useItemId) switch
    {
      0 => equipUnlockInsert.SkipFirst,
      1 => equipUnlockInsert.SkipSecond,
      2 => equipUnlockInsert.SkipThird,
      _ => equipUnlockInsert.All
    };
    // Hack for EO4.
    if (ignoreContainsAncient && insert.Name.Contains("Ancient ")) { return string.Empty; }
    return !string.IsNullOrWhiteSpace(insert.Explain)
      ? $"(li)[{insert.Icon}] (b){insert.Name}(/b) ((u){insert.Explain}(/u)): " +
        $"{madeFrom} {insert.Money}(/li)"
      : $"(li)[{insert.Icon}] (b){insert.Name}(/b): " +
        $"{madeFrom} {insert.Money}(/li)";
  }
}