using Shorthand.ImageSharp.WebP;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;
using Rectangle = System.Drawing.Rectangle;
namespace EOSSLPT;

public class ImageProcessor
{
  private readonly SixLabors.ImageSharp.Rectangle TopScreenRegion = new SixLabors.ImageSharp.Rectangle(0, 0, 400, 240);
  private readonly SixLabors.ImageSharp.Rectangle BottomScreenRegion = new SixLabors.ImageSharp.Rectangle(40, 240, 320, 240);
  private readonly Queue<Request> Requests = new();
  private readonly WebpEncoder LossyEncoder = new() { Quality = 90 };
  private readonly WebpEncoder LosslessEncoder = new();

  public void AddRequest(Request request)
  {
    Requests.Enqueue(request);
  }

  public void Process()
  {
    while (Requests.Count > 0)
    {
      var request = Requests.Dequeue();
      if (request.NoOp)
      {
        File.Copy(request.SourceImagePath, request.DestinationImagePath, true);
        continue;
      }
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
  }

  public class Request
  {
    public string SourceImagePath { get; init; }
    public string DestinationImagePath { get; init; }
    public CropType Crop { get; init; }
    public bool Lossy { get; init; } = true;
    /// <summary>
    ///  Whether or not to just copy this image from the source path to the destination path.
    /// </summary>
    public bool NoOp { get; init; } = false;

    public enum CropType
    {
      Uncropped,
      TopScreen,
      BottomScreen,
    }
  }
}
