using System.ComponentModel.DataAnnotations;

namespace Shared.Inserts;

public class ItemInsert
{
  [Key]
  public S32 ItemId { get; }
  public string Name { get; }
  public string Icon { get; }
  public string Explain { get; }
  public string Money { get; }
  
  public ItemInsert() { }

  public ItemInsert(S32 itemId, string name, string icon, string explain, string money)
  {
    ItemId = itemId;
    Name = name;
    Icon = icon;
    Explain = explain;
    Money = money;
  }

  public override string ToString()
  {
    return !string.IsNullOrWhiteSpace(Explain)
      ? $"[{Icon}] (b){Name}(/b) (u){Explain}(/u): Unlock string here. {Money}"
      : $"[{Icon}] (b){Name}(/b): Unlock string here. {Money}";
  }
}