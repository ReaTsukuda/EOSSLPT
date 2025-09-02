namespace Replace.UpdateReplacer;

public class DynamicPlaceholderComparer : IEqualityComparer<DynamicPlaceholder>
{
  public bool Equals(DynamicPlaceholder? x, DynamicPlaceholder? y)
  {
    if (ReferenceEquals(x, y)) return true;
    if (x is null) return false;
    if (y is null) return false;
    if (x.GetType() != y.GetType()) return false;
    return x.RawText == y.RawText;
  }

  public S32 GetHashCode(DynamicPlaceholder obj)
  {
    return obj.RawText.GetHashCode();
  }
}