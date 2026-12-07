using System.Diagnostics;
using Microsoft.Extensions.Logging;
using NaturalSort.Extension;
using NeoSolve.ImageSharp.AVIF;
using NUglify.Helpers;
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
    "-hide_banner -ss {1} -to {2} -f avisynth -i {0} -vcodec libsvtav1 -vf crop=400:240:0:0 -lossless 0 " 
    + "-crf 15 -an -s 400:240 -loop 0 {3} -y"; 
  private const string FfmpegAnimatedArgsBothScreensFormat =
    "-hide_banner -ss {1} -to {2} -f avisynth -i {0} -vcodec libsvtav1 -lossless 0 " 
    + "-crf 15 -an -loop 0 {3} -y"; 
  private const string FfmpegFrameArgsFormat =
    "-hide_banner -ss {1} -f avisynth -i {0} -vf crop=400:240:0:0 -frames:v 1 -s 400:240 -loop 0 {2} -y"; 
  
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

  public async Task ProcessImages(List<DynamicPlaceholder> dynamicPlaceholders, bool forceProcessImages)
  {
    RawImagePaths = Directory.GetFiles(Path.Combine(updateRoot, "RawImages"))
      .OrderBy(ip => ip, StringComparison.OrdinalIgnoreCase.WithNaturalSort())
      .ToList();
    // Handle images that don't require FFmpeg in a parallel manner.
    var nonFfmpegTasks = dynamicPlaceholders
      .Distinct(new DynamicPlaceholderComparer())
      .Where(dp => dp.Type != DynamicPlaceholderTypes.AnimatedImage 
                   && dp.Type != DynamicPlaceholderTypes.AvsFrameImage)
      .Select(dp => Task.Run(() => ProcessImage(dp, forceProcessImages)))
      .ToArray();
    Task.WaitAll(nonFfmpegTasks);
    // Tasks that require FFmpeg need to be handled sequentially. Submitting them all at once can and will
    // saturate the system's RAM due to how big these stupid AviSynth scripts get, which will result in
    // either a deadlock or a bunch of random programs being killed.
    var ffmpegTasks = dynamicPlaceholders
      .Distinct(new DynamicPlaceholderComparer())
      .Where(dp => dp.Type is DynamicPlaceholderTypes.AnimatedImage
        or DynamicPlaceholderTypes.AvsFrameImage)
      .ToList();
    foreach (var task in ffmpegTasks)
    {
      await ProcessImage(task, forceProcessImages);
    }
  }

  private async Task ProcessImage(DynamicPlaceholder dynamicPlaceholder, bool forceProcessImages)
  {
    switch (dynamicPlaceholder.Type)
    {
      case DynamicPlaceholderTypes.TopScreenImage:
        await ProcessIndexedImage(dynamicPlaceholder, forceProcessImages, TopScreenRegion);
        break;
      case DynamicPlaceholderTypes.BottomScreenImage:
        await ProcessIndexedImage(dynamicPlaceholder, forceProcessImages, BottomScreenRegion);
        break;
      case DynamicPlaceholderTypes.UncroppedImage:
        await ProcessIndexedImage(dynamicPlaceholder, forceProcessImages);
        break;
      case DynamicPlaceholderTypes.DirectImage:
        await ProcessDirectImage(
          Path.Combine(updateRoot, "RawImages", $"{dynamicPlaceholder.Args[0]}.png"),
          Path.Combine(updateRoot, "ProcessedImages", $"d{dynamicPlaceholder.Args[0]}.webp"), 
          forceProcessImages);
        break;
      case DynamicPlaceholderTypes.AvsFrameImage:
        await ProcessAvsFrameImage(dynamicPlaceholder, forceProcessImages);
        break;
      case DynamicPlaceholderTypes.AnimatedImage:
        await ProcessAnimatedImage(dynamicPlaceholder, forceProcessImages);
        break;
    }
  }

  private async Task ProcessIndexedImage(
    DynamicPlaceholder dynamicPlaceholder, 
    bool forceProcessImages,
    Rectangle? cropRegion = null)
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
    if (File.Exists(outputPath) && !forceProcessImages)
    {
      Logger.LogDebug($"Ignored {outputFilename}, file already exists");
      return;
    }
    var image = SixLabors.ImageSharp.Image.Load(inputPath);
    if (cropRegion != null)
    {
      image.Mutate(img => img.Crop(cropRegion.Value));
    }
    await image.SaveAsync(outputPath, LossyEncoder);
    ProcessedImages.Add(outputPath);
    Logger.LogInformation($"Processed {outputFilename}");
  }

  private async Task ProcessDirectImage(string src, string dst, bool forceProcessImages)
  {
    if (File.Exists(dst) && !forceProcessImages)
    {
      Logger.LogDebug($"Ignored {Path.GetFileName(dst)}, file already exists");
      return;
    }
    var image = SixLabors.ImageSharp.Image.Load(src);
    await image.SaveAsync(dst, LosslessWebpEncoder);
    ProcessedImages.Add(dst);
    Logger.LogInformation($"Processed {Path.GetFileName(dst)}");
  }

  // Image placeholders are 1-indexed, but internally we are 0-indexed, so we decrement to account for that.
  private S32 ParseImageIndexArg(DynamicPlaceholder dynamicPlaceholder) => 
    S32.Parse(dynamicPlaceholder.Args[0]) - 1;
  
  private async Task ProcessAnimatedImage(DynamicPlaceholder dynamicPlaceholder, bool forceProcessImages)
  {
    var outputFilenameBase = dynamicPlaceholder.Args[0];
    var outputFilename = $"a{outputFilenameBase}.avif";
    var outputPath = Path.Combine(updateRoot, "ProcessedImages", outputFilename);
    if (File.Exists(outputPath) && !forceProcessImages)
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
    await ffmpegInstance.WaitForExitAsync();
    ProcessedImages.Add(outputPath);
    Logger.LogInformation($"Processed {outputFilename}");
  }

  private async Task ProcessAvsFrameImage(DynamicPlaceholder dynamicPlaceholder, bool forceProcessImages)
  {
    var outputFilenameBase = dynamicPlaceholder.Args[0];
    var outputFilename = $"v{outputFilenameBase}.png";
    Directory.CreateDirectory(Path.Combine(updateRoot, "FrameImages"));
    var pngOutputPath = Path.Combine(updateRoot, "FrameImages", outputFilename);
    if (File.Exists(pngOutputPath) && !forceProcessImages)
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
    await ffmpegInstance.WaitForExitAsync();
    var webpOutputPath = Path.Combine(updateRoot, "ProcessedImages", $"v{outputFilenameBase}.{OutputExtension}");
    SixLabors.ImageSharp.Image.Load(pngOutputPath).Save(webpOutputPath, LossyEncoder);
    ProcessedImages.Add(webpOutputPath);
    Logger.LogInformation($"Processed {outputFilename}");
  }
}