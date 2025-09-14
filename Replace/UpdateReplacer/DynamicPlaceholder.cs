using System.Text.RegularExpressions;
using Replace.Image;

namespace Replace.UpdateReplacer;

public partial class DynamicPlaceholder
{
  public static readonly List<DynamicPlaceholderTypes> ImageTypes =
  [
    DynamicPlaceholderTypes.TopScreenImage,
    DynamicPlaceholderTypes.BottomScreenImage,
    DynamicPlaceholderTypes.UncroppedImage,
    DynamicPlaceholderTypes.AnimatedImage,
    DynamicPlaceholderTypes.DirectImage,
    DynamicPlaceholderTypes.AvsFrameImage
  ];
  
  private static readonly Dictionary<string, DynamicPlaceholderTypes> PlaceholderTypeTokens = new()
  {
    { "t", DynamicPlaceholderTypes.TopScreenImage },
    { "b", DynamicPlaceholderTypes.BottomScreenImage },
    { "u", DynamicPlaceholderTypes.UncroppedImage },
    { "a", DynamicPlaceholderTypes.AnimatedImage },
    { "d", DynamicPlaceholderTypes.DirectImage },
    { "v", DynamicPlaceholderTypes.AvsFrameImage },
    { "n", DynamicPlaceholderTypes.EnemyGraphicImage },
    { "r", DynamicPlaceholderTypes.LegacyRhematicImage },
    { "f", DynamicPlaceholderTypes.EstablishingImage },
    { "e", DynamicPlaceholderTypes.EnemyInsert },
    { "i", DynamicPlaceholderTypes.ItemInsert },
    { "g", DynamicPlaceholderTypes.GatherInsert },
    { "s", DynamicPlaceholderTypes.SceneInsert },
  };
  
  private static readonly Dictionary<DynamicPlaceholderTypes, string> PlaceholderTypeTokenReverseLookup = new()
  {
    { DynamicPlaceholderTypes.TopScreenImage, "t" },
    { DynamicPlaceholderTypes.BottomScreenImage, "b" },
    { DynamicPlaceholderTypes.UncroppedImage, "u" },
    { DynamicPlaceholderTypes.AnimatedImage, "a" },
    { DynamicPlaceholderTypes.DirectImage, "d" },
    { DynamicPlaceholderTypes.AvsFrameImage, "v" },
  };
  
  private static readonly Dictionary<string, S32> MinArgCounts = new()
  {
    { "t", 1 }, // Image ID
    { "b", 1 }, // Image ID
    { "u", 1 }, // Image ID
    { "a", 3 }, // Output filename, start frame, end frame
    { "d", 1 }, // Image name
    { "v", 1 }, // Image frame
    { "n", 1 }, // enemygraphic filename
    { "r", 1 }, // img/Misc filename
    { "f", 2 }, // Facility name, time (24-hour, 0-indexed)
    { "e", 1 }, // Enemy name
    { "i", 1 }, // Item name
    { "g", 4 }, // Floor, X sector, Y sector, set
    { "s", 1 }, // Scene filename
  };
  
  public const string DynamicPlaceholderPattern = @"\[[a-z].*?\]";

  [GeneratedRegex(DynamicPlaceholderPattern)]
  public static partial Regex DynamicPlaceholderRegex();

  private const string BracketlessPattern = @"[^\[].*[^\]]";
  
  [GeneratedRegex(BracketlessPattern)]
  public static partial Regex BracketlessRegex();

  public string RawText;
  public DynamicPlaceholderTypes Type { get; }
  public string[] Args { get; }
  public override string ToString() => $"{Type.ToString()} ({string.Join(", ", Args)})";
  
  public DynamicPlaceholder(string rawText)
  {
    if (MinArgCounts.Any(eac => !PlaceholderTypeTokens.ContainsKey(eac.Key)))
    {
      throw new KeyNotFoundException("Mismatch between PlaceholderTypeTokens keys and ExpectedArgCounts keys. " +
                                     "You need to fix them in DynamicPlaceholder.");
    }
    RawText = rawText;
    var bracketless = BracketlessRegex().Match(RawText);
    if (!bracketless.Success)
    {
      throw new ArgumentException($"Could not match RawText with the bracketless regex: {RawText}");
    }
    var token = bracketless.Captures[0].Value[..1];
    var contents = bracketless.Captures[0].Value[1..];
    if (!PlaceholderTypeTokens.TryGetValue(token, out var tokenType))
    {
      throw new InvalidDataException($"Unknown dynamic placeholder type token: {token}");
    }
    Type = tokenType;
    Args = contents.Split("_");
    if (MinArgCounts[token] > Args.Length)
    {
      throw new ArgumentException($"Args count mismatch for dynamic placeholder type {Type} {rawText}. " +
                                  $"Expected {MinArgCounts[token]}, got {Args.Length}.");
    }
  }

  public string ToImgTag()
  {
    if (!ImageTypes.Contains(Type))
    {
      throw new InvalidOperationException($"Called ToImgTag on a dynamic placeholder that is not an image type: " +
                                          $"{this}");
    }
    var extension = Type == DynamicPlaceholderTypes.DirectImage
      ? "webp"
      : ImageDynamicPlaceholderProcessor3DS.OutputExtension;
    return $"<img src=\"img/{PlaceholderTypeTokenReverseLookup[Type]}{Args[0]}.{extension}\">";
  }
}