using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AudioCoverStudio.Core.Services;

namespace AudioCoverStudio.App.Services;

public sealed class WpfImageOptimizer : IImageOptimizer
{
    public byte[] Optimize(byte[] imageBytes, int maxDimension, int jpegQuality, bool convertPngToJpeg, out bool changed)
    {
        changed = false;
        if (imageBytes.Length == 0) return imageBytes;

        try
        {
            using var ms = new MemoryStream(imageBytes);
            var decoder = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            if (decoder.Frames.Count == 0) return imageBytes;

            BitmapSource frame = decoder.Frames[0];
            int origW = frame.PixelWidth;
            int origH = frame.PixelHeight;
            bool isPng = decoder is PngBitmapDecoder;
            bool hasAlpha = isPng && HasTransparency(frame);

            bool needsResize = maxDimension > 0 && (origW > maxDimension || origH > maxDimension);
            bool encodeAsJpeg = !isPng || (convertPngToJpeg && !hasAlpha);

            if (!needsResize && !encodeAsJpeg && imageBytes.Length < 120 * 1024)
                return imageBytes;

            BitmapSource processed = frame;
            if (needsResize)
            {
                double scale = Math.Min((double)maxDimension / origW, (double)maxDimension / origH);
                var transform = new ScaleTransform(scale, scale);
                var scaled = new TransformedBitmap(frame, transform);
                scaled.Freeze();
                processed = scaled;
            }

            using var outMs = new MemoryStream();
            if (encodeAsJpeg)
            {
                var encoder = new JpegBitmapEncoder
                {
                    QualityLevel = Math.Clamp(jpegQuality, 40, 100)
                };
                encoder.Frames.Add(BitmapFrame.Create(processed));
                encoder.Save(outMs);
            }
            else
            {
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(processed));
                encoder.Save(outMs);
            }

            var result = outMs.ToArray();
            if (result.Length < imageBytes.Length)
            {
                changed = true;
                return result;
            }

            return imageBytes;
        }
        catch
        {
            return imageBytes;
        }
    }

    private static bool HasTransparency(BitmapSource source)
    {
        if (source.Format != PixelFormats.Bgra32 &&
            source.Format != PixelFormats.Pbgra32 &&
            source.Format != PixelFormats.Prgba64 &&
            source.Format != PixelFormats.Rgba64)
            return false;

        int w = source.PixelWidth;
        int h = source.PixelHeight;
        if (w <= 0 || h <= 0) return false;

        // Sample grid for speed
        var converted = source.Format == PixelFormats.Bgra32
            ? source
            : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);

        int stride = w * 4;
        var pixels = new byte[stride * h];
        converted.CopyPixels(pixels, stride, 0);

        int stepY = Math.Max(1, h / 64);
        int stepX = Math.Max(1, w / 64);
        for (int y = 0; y < h; y += stepY)
        {
            for (int x = 0; x < w; x += stepX)
            {
                byte alpha = pixels[y * stride + x * 4 + 3];
                if (alpha < 250) return true;
            }
        }
        return false;
    }
}
