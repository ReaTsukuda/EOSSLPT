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
    Dictionary<S32, string> conditionalDropStrings)
  {
    return string.Concat(drops
      .Where(d => d.ItemId != 0)
      .Select(d => GetDropWriteup(d, equipUnlocks, useUnlocks, equipInserts, useInserts, equipUnlockInserts,
        useUnlockInserts, conditionalDropStrings)));
  }

  public static string GetDropWriteup(Drop drop,
    List<UnlockEntryV2> equipUnlocks,
    List<UnlockEntryV2> useUnlocks,
    Dictionary<S32, ItemInsert> equipInserts,
    Dictionary<S32, ItemInsert> useInserts,
    Dictionary<S32, UnlockInsert> equipUnlockInserts,
    Dictionary<S32, UnlockInsert> useUnlockInserts,
    Dictionary<S32, string> conditionalDropStrings)
  {
    var resultBuilder = new StringBuilder();
    var itemInsert = useInserts[drop.ItemId - 924];
    // Don't need to account for an extant Explain, since materials never have one.
    if (drop.RequirementType != 0)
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
      GetUnlockWriteup((uet.ue, uet.i), equipInserts, equipUnlockInserts, useItemId)));
    useItemsMade.ForEach(uet => resultBuilder.Append(
      GetUnlockWriteup((uet.ue, uet.i), useInserts, useUnlockInserts, useItemId)));
    resultBuilder.Append("(/ul)");
    return resultBuilder.ToString();
  }

  private static string GetUnlockWriteup(
    (UnlockEntryV2 ue, S32 i) unlockTuple,
    Dictionary<S32, ItemInsert> itemInserts,
    Dictionary<S32, UnlockInsert> unlockInserts,
    U16 useItemId)
  {
    var insert = itemInserts[unlockTuple.i];
    // Hack. I think the game handles Formaldehyde weirdly, it's item ID 454 but the unlock table treats it as item ID
    // 453.
    if (insert.Name == "ダミー")
    {
      insert = itemInserts[unlockTuple.i + 1];
    }
    var equipUnlockInsert = unlockInserts[unlockTuple.i];
    var madeFrom = Array.IndexOf(unlockTuple.ue.ItemIds, useItemId) switch
    {
      0 => equipUnlockInsert.SkipFirst,
      1 => equipUnlockInsert.SkipSecond,
      2 => equipUnlockInsert.SkipThird,
      _ => equipUnlockInsert.All
    };
    return !string.IsNullOrWhiteSpace(insert.Explain)
      ? $"(li)[{insert.Icon}] (b){insert.Name}(/b) ((u){insert.Explain}(/u)): " +
        $"{madeFrom} {insert.Money}(/li)"
      : $"(li)[{insert.Icon}] (b){insert.Name}(/b): " +
        $"{madeFrom} {insert.Money}(/li)";
  }
}