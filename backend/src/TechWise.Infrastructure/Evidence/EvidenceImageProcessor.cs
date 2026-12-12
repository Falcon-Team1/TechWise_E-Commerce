using SkiaSharp;

namespace TechWise.Infrastructure.Evidence;

/// <summary>A decoded, re-encoded image: metadata from the original container is dropped.</summary>
public sealed record ProcessedImage(byte[] Content, int Width, int Height);

/// <summary>
/// Decodes and re-encodes uploaded photographs before they are persisted. The library drops EXIF,
/// GPS, and other container metadata by re-encoding from pixels. Images are bounded so a single
/// upload cannot exhaust memory, and transparency is flattened onto white.
/// </summary>
public static class EvidenceImageProcessor
{
    /// <summary>Largest accepted long edge before the upload is rejected.</summary>
    public const int MaxInputDimension = 12_000;

    /// <summary>Largest accepted pixel count (about 40 megapixels).</summary>
    public const long MaxInputPixels = 40_000_000;

    /// <summary>Long edge of the stored copy.</summary>
    public const int MaxStoredDimension = 2400;

    public const int JpegQuality = 82;

    public static bool TryProcess(byte[] input, out ProcessedImage? image, out string? error)
    {
        image = null;
        error = null;

        if (input.Length == 0)
        {
            error = "The image is empty.";
            return false;
        }

        SKBitmap? decoded;

        try
        {
            decoded = SKBitmap.Decode(input);
        }
        catch (Exception)
        {
            // SkiaSharp throws rather than returning null for some malformed containers.
            decoded = null;
        }

        using (decoded)
        {
            if (decoded is null || decoded.Width <= 0 || decoded.Height <= 0)
            {
                error = "The file content could not be decoded as an image.";
                return false;
            }

            if (decoded.Width > MaxInputDimension || decoded.Height > MaxInputDimension)
            {
                error = $"Images wider or taller than {MaxInputDimension} pixels are not accepted.";
                return false;
            }

            if ((long)decoded.Width * decoded.Height > MaxInputPixels)
            {
                error = "The image has too many pixels. Reduce its resolution and try again.";
                return false;
            }

            var scale = Math.Min(1d, (double)MaxStoredDimension / Math.Max(decoded.Width, decoded.Height));
            var width = Math.Max(1, (int)Math.Round(decoded.Width * scale));
            var height = Math.Max(1, (int)Math.Round(decoded.Height * scale));

            using var surface = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);

            using (var canvas = new SKCanvas(surface))
            {
                // Flatten transparency on white so PNG icons do not become black in the JPEG copy.
                canvas.Clear(SKColors.White);

                using var paint = new SKPaint { IsAntialias = true };
                using var scaled = decoded.Resize(
                    new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul),
                    new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
                using var skImage = SKImage.FromBitmap(scaled);
                canvas.DrawImage(skImage, 0, 0, paint);
            }

            using var encoded = surface.Encode(SKEncodedImageFormat.Jpeg, JpegQuality);

            if (encoded is null || encoded.Size == 0)
            {
                error = "The image could not be re-encoded.";
                return false;
            }

            image = new ProcessedImage(encoded.ToArray(), width, height);
            return true;
        }
    }
}
