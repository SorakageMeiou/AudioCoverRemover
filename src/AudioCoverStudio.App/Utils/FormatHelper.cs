using System.IO;
using System.Windows.Media.Imaging;

namespace AudioCoverStudio.App.Utils;

public static class FormatHelper
{
    public static string FormatBytes(long bytes)
    {
        if (bytes == 0) return "0 B";
        string sign = bytes < 0 ? "-" : "";
        double abs = Math.Abs((double)bytes);
        return abs switch
        {
            >= 1024 * 1024 * 1024 => $"{sign}{abs / (1024 * 1024 * 1024):F2} GB",
            >= 1024 * 1024 => $"{sign}{abs / (1024 * 1024):F2} MB",
            >= 1024 => $"{sign}{abs / 1024:F1} KB",
            _ => $"{sign}{abs:F0} B"
        };
    }

    public static string FormatDeltaBytes(long deltaBytes)
    {
        if (deltaBytes == 0) return "—";
        string sign = deltaBytes > 0 ? "+" : "-";
        return $"{sign}{FormatBytes(Math.Abs(deltaBytes))}";
    }

    public static string FormatDuration(double ms)
    {
        if (ms <= 0) return "00:00";
        var ts = TimeSpan.FromMilliseconds(ms);
        return ts.TotalHours >= 1
            ? ts.ToString(@"hh\:mm\:ss")
            : ts.ToString(@"mm\:ss");
    }

    public static BitmapImage? LoadBitmapFromBytes(byte[]? data, int decodeWidth = 0)
    {
        if (data is null || data.Length == 0) return null;
        try
        {
            using var ms = new MemoryStream(data);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            if (decodeWidth > 0)
                bmp.DecodePixelWidth = decodeWidth;
            bmp.StreamSource = ms;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }
}
