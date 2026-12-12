using SkiaSharp;
using TechWise.Infrastructure.Evidence;

namespace TechWise.Api.Tests;

/// <summary>
/// The upload path must prove the stored bytes are a real re-encoded image, not the client's
/// original container. These tests use generated PNGs so they do not depend on a fixture file.
/// </summary>
public sealed class EvidenceImageProcessorTests
{
    private static byte[] Png(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.CornflowerBlue);
            using var paint = new SKPaint { Color = SKColors.OrangeRed };
            canvas.DrawRect(new SKRect(0, 0, width / 2f, height / 2f), paint);
        }

        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    [Fact]
    public void Png_is_reencoded_as_jpeg_and_metadata_container_is_replaced()
    {
        var original = Png(800, 600);

        Assert.True(EvidenceImageProcessor.TryProcess(original, out var processed, out var error), error);
        Assert.NotNull(processed);

        // JPEG signature, not the PNG signature.
        Assert.Equal([0xFF, 0xD8, 0xFF], processed!.Content.Take(3).ToArray());
        Assert.Equal(800, processed.Width);
        Assert.Equal(600, processed.Height);
        Assert.True(processed.Content.Length > 0);
    }

    [Fact]
    public void Very_wide_images_are_scaled_to_the_stored_long_edge()
    {
        Assert.True(
            EvidenceImageProcessor.TryProcess(Png(4000, 1000), out var processed, out var error),
            error);

        Assert.Equal(EvidenceImageProcessor.MaxStoredDimension, processed!.Width);
        Assert.Equal(600, processed.Height);
    }

    [Fact]
    public void Image_above_the_input_dimension_limit_is_rejected()
    {
        var original = Png(EvidenceImageProcessor.MaxInputDimension + 1, 1);

        Assert.False(EvidenceImageProcessor.TryProcess(original, out var processed, out var error));
        Assert.Null(processed);
        Assert.Contains(EvidenceImageProcessor.MaxInputDimension.ToString(), error);
    }

    [Fact]
    public void Non_image_bytes_are_rejected()
    {
        Assert.False(EvidenceImageProcessor.TryProcess([1, 2, 3, 4], out var processed, out var error));
        Assert.Null(processed);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }
}
