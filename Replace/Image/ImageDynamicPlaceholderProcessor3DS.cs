using System.Diagnostics;
using Microsoft.Extensions.Logging;
using NaturalSort.Extension;
using NeoSolve.ImageSharp.AVIF;
using Replace.UpdateReplacer;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;
using Timecode4net;

namespace Replace.Image;

public class ImageDynamicPlaceholderProcessor3DS(string updateRoot, string avsPath, FrameRate videoFps = FrameRate.fps30)
{
  private const string FfmpegPathEnvVarName = "FFMPEG_PATH";
  private const string FfmpegAnimatedArgsFormat =
    "-ss {1} -to {2} -i {0} -vcodec libsvtav1 -vf crop=400:240:0:0 -lossless 0 " 
    + "-crf 15 -an -vsync 0 -s 400:240 -loop 0 {3} -y"; 
  private const string FfmpegAnimatedArgsBothScreensFormat =
    "-ss {1} -to {2} -i {0} -vcodec libsvtav1 -lossless 0 " 
    + "-crf 15 -an -vsync 0 -loop 0 {3} -y"; 
  private const string FfmpegFrameArgsFormat =
    "-ss {1} -i {0} -vf crop=400:240:0:0 -frames:v 1 -s 400:240 -loop 0 {2} -y"; 
  
  private static ILogger Logger = Program.LoggerFactory.CreateLogger<ImageDynamicPlaceholderProcessor3DS>();

  private static readonly Rectangle TopScreenRegion = new(0, 0, 400, 240);
  private static readonly Rectangle BottomScreenRegion = new(40, 240, 320, 240);
  private static readonly AVIFEncoder LossyAvifEncoder = new() { CQLevel = 20 };
  private static readonly AVIFEncoder LosslessAvifEncoder = new() { CQLevel = 20, Lossless = true};
  private static readonly WebpEncoder LossyWebpEncoder = new() { Quality = 90 };
  private static readonly WebpEncoder LosslessWebpEncoder = new();
  
  public const string OutputExtension = "avif";

  private IImageEncoder LossyEncoder => LossyAvifEncoder;
  private IImageEncoder LosslessEncoder => LosslessAvifEncoder;

  public List<string> ProcessedImages = [];

  private List<string> RawImagePaths;

  public void ProcessImages(List<DynamicPlaceholder> dynamicPlaceholders)
  {
    RawImagePaths = Directory.GetFiles(Path.Combine(updateRoot, "RawImages"))
      .OrderBy(ip => ip, StringComparison.OrdinalIgnoreCase.WithNaturalSort())
      .ToList();
    var tasks = dynamicPlaceholders
      .Distinct(new DynamicPlaceholderComparer())
      .Select(dp => Task.Run(() => ProcessImage(dp)))
      .ToArray();
    Task.WaitAll(tasks);
  }

  private void ProcessImage(DynamicPlaceholder dynamicPlaceholder)
  {
    switch (dynamicPlaceholder.Type)
    {
      case DynamicPlaceholderTypes.TopScreenImage:
        ProcessIndexedImage(dynamicPlaceholder, TopScreenRegion);
        break;
      case DynamicPlaceholderTypes.BottomScreenImage:
        ProcessIndexedImage(dynamicPlaceholder, BottomScreenRegion);
        break;
      case DynamicPlaceholderTypes.UncroppedImage:
        ProcessIndexedImage(dynamicPlaceholder);
        break;
      case DynamicPlaceholderTypes.DirectImage:
        ProcessDirectImage(Path.Combine(updateRoot, "RawImages", $"{dynamicPlaceholder.Args[0]}.png"),
          Path.Combine(updateRoot, "ProcessedImages", $"d{dynamicPlaceholder.Args[0]}.webp"));
        break;
      case DynamicPlaceholderTypes.AvsFrameImage:
        ProcessAvsFrameImage(dynamicPlaceholder);
        break;
      case DynamicPlaceholderTypes.AnimatedImage:
        ProcessAnimatedImage(dynamicPlaceholder);
        break;
    }
  }

  private void ProcessIndexedImage(DynamicPlaceholder dynamicPlaceholder, Rectangle? cropRegion = null)
  {
    var imageIndex = ParseImageIndexArg(dynamicPlaceholder);
    var inputPath = RawImagePaths[imageIndex];
    var outputFilename = dynamicPlaceholder.Type switch
    {
      DynamicPlaceholderTypes.TopScreenImage    => $"t{dynamicPlaceholder.Args[0]}.{OutputExtension}",
      DynamicPlaceholderTypes.BottomScreenImage => $"b{dynamicPlaceholder.Args[0]}.{OutputExtension}",
      DynamicPlaceholderTypes.UncroppedImage    => $"u{dynamicPlaceholder.Args[0]}.{OutputExtension}",
      _                                         => $"{dynamicPlaceholder.Args[0]}.{OutputExtension}"
    };
    var outputPath = Path.Combine(updateRoot, "ProcessedImages", outputFilename);
    if (File.Exists(outputPath))
    {
      Logger.LogDebug($"Ignored {outputFilename}, file already exists");
      return;
    }
    var image = SixLabors.ImageSharp.Image.Load(inputPath);
    if (cropRegion != null)
    {
      image.Mutate(img => img.Crop(cropRegion.Value));
    }
    image.Save(outputPath, LossyEncoder);
    ProcessedImages.Add(outputPath);
    Logger.LogInformation($"Processed {outputFilename}");
  }

  private void ProcessDirectImage(string src, string dst)
  {
    if (File.Exists(dst))
    {
      Logger.LogDebug($"Ignored {Path.GetFileName(dst)}, file already exists");
      return;
    }
    var image = SixLabors.ImageSharp.Image.Load(src);
    image.Save(dst, LosslessWebpEncoder);
    ProcessedImages.Add(dst);
    Logger.LogInformation($"Processed {Path.GetFileName(dst)}");
  }

  // Image placeholders are 1-indexed, but internally we are 0-indexed, so we decrement to account for that.
  private S32 ParseImageIndexArg(DynamicPlaceholder dynamicPlaceholder) => S32.Parse(dynamicPlaceholder.Args[0]) - 1;
  
  private void ProcessAnimatedImage(DynamicPlaceholder dynamicPlaceholder)
  {
    var outputFilenameBase = dynamicPlaceholder.Args[0];
    var outputFilename = $"a{outputFilenameBase}.avif";
    var outputPath = Path.Combine(updateRoot, "ProcessedImages", outputFilename);
    if (File.Exists(outputPath))
    {
      Logger.LogDebug($"Ignored {outputFilename}, file already exists");
      return;
    }
    var startFrame = S32.Parse(dynamicPlaceholder.Args[1]);
    var endFrame = S32.Parse(dynamicPlaceholder.Args[2]);
    // Switch to the both screens args if any optional args are present.
    var argsFormat = dynamicPlaceholder.Args.Length > 3
      ? FfmpegAnimatedArgsBothScreensFormat
      : FfmpegAnimatedArgsFormat;
    var args = string.Format(
      argsFormat, 
      avsPath, 
      (startFrame / 30.0d),
      ((endFrame + 1) / 30.0d),
      outputPath);
    var processStartInfo = new ProcessStartInfo
    {
      CreateNoWindow = true,
      UseShellExecute = false,
      RedirectStandardOutput = false,
      RedirectStandardError = false,
      FileName = Environment.GetEnvironmentVariable(FfmpegPathEnvVarName),
      Arguments = args
    };
    using var ffmpegInstance = Process.Start(processStartInfo)!;
    ffmpegInstance.WaitForExit();
    ProcessedImages.Add(outputPath);
    Logger.LogInformation($"Processed {outputFilename}");
  }

  private void ProcessAvsFrameImage(DynamicPlaceholder dynamicPlaceholder)
  {
    var outputFilenameBase = dynamicPlaceholder.Args[0];
    var outputFilename = $"v{outputFilenameBase}.png";
    Directory.CreateDirectory(Path.Combine(updateRoot, "FrameImages"));
    var pngOutputPath = Path.Combine(updateRoot, "FrameImages", outputFilename);
    if (File.Exists(pngOutputPath))
    {
      Logger.LogDebug($"Ignored {outputFilename}, file already exists");
      return;
    }
    var frame = S32.Parse(dynamicPlaceholder.Args[0]);
    var args = string.Format(
      FfmpegFrameArgsFormat, 
      avsPath, 
      (frame / 30.0d),
      pngOutputPath);
    var processStartInfo = new ProcessStartInfo
    {
      CreateNoWindow = true,
      UseShellExecute = false,
      RedirectStandardOutput = false,
      RedirectStandardError = false,
      FileName = Environment.GetEnvironmentVariable(FfmpegPathEnvVarName),
      Arguments = args
    };
    using var ffmpegInstance = Process.Start(processStartInfo)!;
    ffmpegInstance.WaitForExit();
    var webpOutputPath = Path.Combine(updateRoot, "ProcessedImages", $"v{outputFilenameBase}.{OutputExtension}");
    SixLabors.ImageSharp.Image.Load(pngOutputPath).Save(webpOutputPath, LossyEncoder);
    ProcessedImages.Add(webpOutputPath);
    Logger.LogInformation($"Processed {outputFilename}");
  }
  
  private static string ReplaceLastOccurrence(string source, string find, string replace)
  {
    var place = source.LastIndexOf(find, StringComparison.Ordinal);
    return place == -1 
      ? source 
      : source.Remove(place, find.Length).Insert(place, replace);
  }
}