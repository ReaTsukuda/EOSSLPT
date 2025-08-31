using System.Text.RegularExpressions;

namespace Replace.UpdateReplacer;

public partial class DynamicPlaceholder
{
  private static readonly Dictionary<string, DynamicPlaceholderTypes> PlaceholderTypeTokens = new()
  {
    { "t", DynamicPlaceholderTypes.TopScreenImage },
    { "b", DynamicPlaceholderTypes.BottomScreenImage },
    { "u", DynamicPlaceholderTypes.UncroppedImage },
    { "a", DynamicPlaceholderTypes.AnimatedImage },
    { "d", DynamicPlaceholderTypes.DirectImage },
    { "f", DynamicPlaceholderTypes.FrameImage },
    { "n", DynamicPlaceholderTypes.EnemyGraphicImage },
    { "e", DynamicPlaceholderTypes.EnemyInsert },
    { "i", DynamicPlaceholderTypes.ItemInsert },
    { "g", DynamicPlaceholderTypes.GatherInsert },
    { "s", DynamicPlaceholderTypes.SceneInsert },
  };
  
  private static readonly Dictionary<string, S32> ExpectedArgCounts = new()
  {
    { "t", 1 }, // Image ID
    { "b", 1 }, // Image ID
    { "u", 1 }, // Image ID
    { "a", 3 }, // Output filename, start frame, end frame
    { "d", 1 }, // Image name
    { "f", 1 }, // Image frame
    { "n", 1 }, // enemygraphic filename
    { "e", 1 }, // Enemy name
    { "i", 1 }, // Item name
    { "g", 3 }, // Floor, X sector, Y sector
    { "s", 1 }, // Scene filename
  };
  
  public const string DynamicPlaceholderPattern = @"\[[a-z].*?\]";

  [GeneratedRegex(DynamicPlaceholderPattern)]
  public static partial Regex DynamicPlaceholderRegex();

  private const string BracketlessPattern = @"[^\[].*[^\]]";
  
  [GeneratedRegex(BracketlessPattern)]
  public static partial Regex BracketlessRegex();
  
  public DynamicPlaceholderTypes Type { get; }
  public string[] Args { get; }
  public override string ToString() => $"{Type.ToString()} ({string.Join(", ", Args)})";
  
  public DynamicPlaceholder(string rawText)
  {
    if (ExpectedArgCounts.Any(eac => !PlaceholderTypeTokens.ContainsKey(eac.Key)))
    {
      throw new KeyNotFoundException("Mismatch between PlaceholderTypeTokens keys and ExpectedArgCounts keys. " +
                                     "You need to fix them in DynamicPlaceholder.");
    }
    var bracketless = BracketlessRegex().Match(rawText);
    if (!bracketless.Success)
    {
      throw new ArgumentException($"Could not match rawText with the bracketless regex: {rawText}");
    }
    var token = bracketless.Captures[0].Value[..1];
    var contents = bracketless.Captures[0].Value[1..];
    if (!PlaceholderTypeTokens.TryGetValue(token, out var tokenType))
    {
      throw new InvalidDataException($"Unknown dynamic placeholder type token: {token}");
    }
    Type = tokenType;
    Args = contents.Split("_");
    if (ExpectedArgCounts[token] != Args.Length)
    {
      throw new ArgumentException($"Args count mismatch for dynamic placeholder type {Type} {rawText}. " +
                                  $"Expected {ExpectedArgCounts[token]}, got {Args.Length}.");
    }
  }
}