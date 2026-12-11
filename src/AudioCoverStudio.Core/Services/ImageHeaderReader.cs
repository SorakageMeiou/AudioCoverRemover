using System.Buffers.Binary;
using System.Security.Cryptography;

namespace AudioCoverStudio.Core.Services;

/// <summary>
/// Pure-managed image header parser for JPEG, PNG, GIF, BMP, and WebP dimensions and MIME detection.
/// Avoids GDI+/WPF dependencies inside the headless Core library.
/// </summary>
public static class ImageHeaderReader
{
    public static (int Width, int Height, string MimeType, string Extension) Inspect(byte[] data)
    {
        if (data.Length < 12)
            return (0, 0, "application/octet-stream", ".bin");

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (data.Length >= 24 &&
            data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47)
        {
            int w = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(16, 4));
            int h = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(20, 4));
            return (w, h, "image/png", ".png");
        }

        // GIF: GIF87a / GIF89a
        if (data.Length >= 10 &&
            data[0] == (byte)'G' && data[1] == (byte)'I' && data[2] == (byte)'F')
        {
            int w = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(6, 2));
            int h = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(8, 2));
            return (w, h, "image/gif", ".gif");
        }

        // BMP: BM
        if (data.Length >= 26 && data[0] == (byte)'B' && data[1] == (byte)'M')
        {
            int w = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(18, 4));
            int h = Math.Abs(BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(22, 4)));
            return (w, h, "image/bmp", ".bmp");
        }

        // WebP: RIFF....WEBP
        if (data.Length >= 30 &&
            data[0] == (byte)'R' && data[1] == (byte)'I' && data[2] == (byte)'F' && data[3] == (byte)'F' &&
            data[8] == (byte)'W' && data[9] == (byte)'E' && data[10] == (byte)'B' && data[11] == (byte)'P')
        {
            var (w, h) = ParseWebP(data);
            return (w, h, "image/webp", ".webp");
        }

        // JPEG: FF D8
        if (data[0] == 0xFF && data[1] == 0xD8)
        {
            var (w, h) = ParseJpeg(data);
            return (w, h, "image/jpeg", ".jpg");
        }

        return (0, 0, "image/jpeg", ".jpg");
    }

    public static string ComputeShortSha256(byte[] data)
    {
        if (data.Length == 0) return string.Empty;
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(data, hash);
        return Convert.ToHexString(hash[..4]).ToLowerInvariant();
    }

    private static (int Width, int Height) ParseJpeg(byte[] data)
    {
        int i = 2;
        while (i + 4 < data.Length)
        {
            if (data[i] != 0xFF)
            {
                i++;
                continue;
            }

            while (i < data.Length && data[i] == 0xFF) i++;
            if (i >= data.Length) break;

            byte marker = data[i++];
            if (marker is 0xD8 or 0xD9 or 0x00 or (>= 0xD0 and <= 0xD7))
                continue;

            if (i + 1 >= data.Length) break;
            int segmentLen = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(i, 2));
            if (segmentLen < 2) break;

            // SOF0..SOF3, SOF5..SOF7, SOF9..SOF11, SOF13..SOF15
            if (marker is 0xC0 or 0xC1 or 0xC2 or 0xC3 or 0xC5 or 0xC6 or 0xC7 or 0xC9 or 0xCA or 0xCB or 0xCD or 0xCE or 0xCF)
            {
                if (i + 6 < data.Length)
                {
                    int h = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(i + 3, 2));
                    int w = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(i + 5, 2));
                    return (w, h);
                }
                break;
            }

            i += segmentLen;
        }
        return (0, 0);
    }

    private static (int Width, int Height) ParseWebP(byte[] data)
    {
        if (data.Length < 30) return (0, 0);
        // VP8X
        if (data[12] == (byte)'V' && data[13] == (byte)'P' && data[14] == (byte)'8' && data[15] == (byte)'X')
        {
            int w = 1 + (data[24] | (data[25] << 8) | (data[26] << 16));
            int h = 1 + (data[27] | (data[28] << 8) | (data[29] << 16));
            return (w, h);
        }
        // VP8L
        if (data[12] == (byte)'V' && data[13] == (byte)'P' && data[14] == (byte)'8' && data[15] == (byte)'L' && data.Length >= 25)
        {
            uint b = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(21, 4));
            int w = (int)(b & 0x3FFF) + 1;
            int h = (int)((b >> 14) & 0x3FFF) + 1;
            return (w, h);
        }
        // VP8
        if (data[12] == (byte)'V' && data[13] == (byte)'P' && data[14] == (byte)'8' && data[15] == (byte)' ' && data.Length >= 30)
        {
            int w = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(26, 2)) & 0x3FFF;
            int h = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(28, 2)) & 0x3FFF;
            return (w, h);
        }
        return (0, 0);
    }
}
