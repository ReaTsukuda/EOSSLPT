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
    var test = new DynamicPlaceholder("[g3_A_7]");
    RawText = rawText;
    Logger.LogInformation("Preprocessing update.");
  }
}