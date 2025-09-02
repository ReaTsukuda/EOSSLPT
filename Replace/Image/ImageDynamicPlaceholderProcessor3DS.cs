using System.Diagnostics;
using Microsoft.Extensions.Logging;
using NaturalSort.Extension;
using Replace.UpdateReplacer;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;
using Timecode4net;

namespace Replace.Image;

public class ImageDynamicPlaceholderProcessor3DS(string updateRoot, string avsPath, FrameRate videoFps = FrameRate.fps30)
{
  private const string FfmpegExeLocation = "C:/Misc/ffmpeg/ffmpeg.exe";
  private const string FfmpegAnimatedArgsFormat =
    "-ss {1} -i {0} -t {2} -vcodec libwebp -vf crop=400:240:0:0 -lossless 0 " 
    + "-compression_level 3 -q:v 80 -an -vsync 0 -s 400:240 -loop 0 {3} -y"; 
  private const string FfmpegFrameArgsFormat =
    "-ss {1} -i {0} -vf crop=400:240:0:0 -frames:v 1 -s 400:240 -loop 0 {2} -y"; 
  
  private static ILogger Logger = Program.LoggerFactory.CreateLogger<ImageDynamicPlaceholderProcessor3DS>();

  private static readonly Rectangle TopScreenRegion = new(0, 0, 400, 240);
  private static readonly Rectangle BottomScreenRegion = new(40, 240, 320, 240);
  private static readonly WebpEncoder LossyEncoder = new() { Quality = 90 };
  private static readonly WebpEncoder LosslessEncoder = new();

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
      DynamicPlaceholderTypes.TopScreenImage    => $"t{dynamicPlaceholder.Args[0]}.webp",
      DynamicPlaceholderTypes.BottomScreenImage => $"b{dynamicPlaceholder.Args[0]}.webp",
      DynamicPlaceholderTypes.UncroppedImage    => $"u{dynamicPlaceholder.Args[0]}.webp",
      _                                         => $"{dynamicPlaceholder.Args[0]}.webp"
    };
    var outputPath = Path.Combine(updateRoot, "ProcessedImages", outputFilename);
    if (File.Exists(outputPath))
    {
      Logger.LogInformation($"Ignored {outputFilename}, file already exists");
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
      Logger.LogInformation($"Ignored {Path.GetFileName(dst)}, file already exists");
      return;
    }
    var image = SixLabors.ImageSharp.Image.Load(src);
    image.Save(dst, LosslessEncoder);
    ProcessedImages.Add(dst);
    Logger.LogInformation($"Processed {Path.GetFileName(dst)}");
  }

  // Image placeholders are 1-indexed, but internally we are 0-indexed, so we decrement to account for that.
  private S32 ParseImageIndexArg(DynamicPlaceholder dynamicPlaceholder) => S32.Parse(dynamicPlaceholder.Args[0]) - 1;
  
  private void ProcessAnimatedImage(DynamicPlaceholder dynamicPlaceholder)
  {
    var outputFilenameBase = dynamicPlaceholder.Args[0];
    var outputFilename = $"a{outputFilenameBase}.webp";
    var outputPath = Path.Combine(updateRoot, "ProcessedImages", outputFilename);
    var startFrame = S32.Parse(dynamicPlaceholder.Args[1]);
    var endFrame = S32.Parse(dynamicPlaceholder.Args[2]);
    var args = string.Format(
      FfmpegAnimatedArgsFormat, 
      avsPath, 
      ReplaceLastOccurrence(Timecode.FromFrames(startFrame, 
        videoFps, false).ToString(), ":", "."),
      ReplaceLastOccurrence(Timecode.FromFrames(endFrame - startFrame, 
        videoFps, false).ToString(), ":", "."),
      outputPath);
    var processStartInfo = new ProcessStartInfo
    {
      CreateNoWindow = true,
      UseShellExecute = false,
      FileName = FfmpegExeLocation,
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
    var frame = S32.Parse(dynamicPlaceholder.Args[0]);
    var args = string.Format(
      FfmpegFrameArgsFormat, 
      avsPath, 
      ReplaceLastOccurrence(Timecode.FromFrames(frame, 
        videoFps, false).ToString(), ":", "."),
      pngOutputPath);
    var processStartInfo = new ProcessStartInfo
    {
      CreateNoWindow = true,
      UseShellExecute = false,
      FileName = FfmpegExeLocation,
      Arguments = args
    };
    using var ffmpegInstance = Process.Start(processStartInfo)!;
    ffmpegInstance.WaitForExit();
    var webpOutputPath = Path.Combine(updateRoot, "ProcessedImages", $"v{outputFilenameBase}.webp");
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