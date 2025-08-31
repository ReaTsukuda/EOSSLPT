using System.Text;
using Microsoft.Extensions.Logging;

namespace Replace.UpdateReplacer;

public class Update
{
  private string RawText;
  private StringBuilder ProcessedTextBuilder = new();
  
  private List<DynamicPlaceholder> DynamicPlaceholders = [];
  
  private static ILogger Logger = Program.LoggerFactory.CreateLogger<Update>();

  public Update(string rawText)
  {
    RawText = rawText;
    Logger.LogInformation("Preprocessing update.");
    DynamicPlaceholders = DynamicPlaceholder.DynamicPlaceholderRegex().Matches(RawText)
      .Select(m => new DynamicPlaceholder(m.Value))
      .ToList();
    Logger.LogInformation($"Found {DynamicPlaceholders.Count} dynamic placeholders.");
    var dynamicPlaceholderTypes = DynamicPlaceholders
      .Select(dp => dp.Type)
      .Distinct()
      .ToList();
    foreach (var dpType in dynamicPlaceholderTypes)
    {
      Logger.LogInformation($"  {dpType.ToString()} x{DynamicPlaceholders
        .Count(dp => dp.Type == dpType)}");
    }
  }
}