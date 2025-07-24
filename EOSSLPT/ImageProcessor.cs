using System.Diagnostics;
using FFmpeg.NET;
using FFmpeg.NET.Enums;
using Shorthand.ImageSharp.WebP;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;
using Rectangle = System.Drawing.Rectangle;
using System.Diagnostics;
namespace EOSSLPT;

public class ImageProcessor
{
  private readonly SixLabors.ImageSharp.Rectangle TopScreenRegion = new SixLabors.ImageSharp.Rectangle(0, 0, 400, 240);
  private readonly SixLabors.ImageSharp.Rectangle BottomScreenRegion = new SixLabors.ImageSharp.Rectangle(40, 240, 320, 240);
  private readonly Queue<Request> Requests = new();
  private readonly WebpEncoder LossyEncoder = new() { Quality = 90 };
  private readonly WebpEncoder LosslessEncoder = new();

  private static readonly string AvsLocation = "C:/EO5R/EO5R.avs";
  private static readonly string FfmpegExeLocation = "C:/Misc/ffmpeg/ffmpeg.exe";
  private static readonly string FfmpegArgsFormat =
    "-i {0} -vcodec libwebp -filter:v fps=fps=30 -vf crop=400:240:0:0,trim=start_frame={1}:end_frame={2} -lossless 0 " 
    + "-compression_level 3 -q:v 80 -an -vsync 0 -s 400:240 -loop 0 {3} -y"; 

  public void AddRequest(Request request)
  {
    Requests.Enqueue(request);
  }

  public void Process()
  {
    while (Requests.Count > 0)
    {
      var request = Requests.Dequeue();
      if (request is AnimatedRequest aniRequest)
      {
        ProcessAnimated(aniRequest);
      }
      else
      {
        ProcessStatic(request);
      }
    }
  }

  private void ProcessAnimated(AnimatedRequest aniRequest)
  {
    var args = string.Format(
      FfmpegArgsFormat, 
      AvsLocation,
      aniRequest.InFrame,
      aniRequest.OutFrame,
      aniRequest.DestinationImagePath);
    var processStartInfo = new ProcessStartInfo
    {
      CreateNoWindow = true,
      UseShellExecute = false,
      FileName = FfmpegExeLocation,
      Arguments = args
    };
    Console.WriteLine($"IMG: Processing animated image {aniRequest.DestinationImagePath}...");
    using var ffmpegInstance = System.Diagnostics.Process.Start(processStartInfo);
    ffmpegInstance.WaitForExit();
    Console.WriteLine("IMG: Done.");
  }

  private void ProcessStatic(Request request)
  {
    var sourceImageBytes = File.ReadAllBytes(request.SourceImagePath);
    using var sourceImage = Image.Load(sourceImageBytes);
    if (request.Crop != Request.CropType.Uncropped)
    {
      var cropRegion = request.Crop == Request.CropType.TopScreen ? TopScreenRegion : BottomScreenRegion;
      sourceImage.Mutate(src => src.Crop(cropRegion));
    }
    var encoder = request.Lossy ? LossyEncoder : LosslessEncoder;
    sourceImage.Save(request.DestinationImagePath, encoder);
  }

  public class Request
  {
    public string SourceImagePath { get; init; }
    public string DestinationImagePath { get; init; }
    public CropType Crop { get; init; }
    public bool Lossy { get; init; } = true;

    public enum CropType
    {
      Uncropped,
      TopScreen,
      BottomScreen,
    }
  }

  public class AnimatedRequest : Request
  {
    public int InFrame { get; init; }
    public int OutFrame { get; init; }
  }
}
