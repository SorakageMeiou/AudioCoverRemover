using System.Buffers.Binary;

namespace AudioCoverStudio.Tests;

public static class AudioFixtureFactory
{
    /// <summary>
    /// Minimal valid 1x1 RGB PNG image bytes.
    /// </summary>
    public static byte[] CreateMinimalPng() =>
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, // PNG signature
        0x00, 0x00, 0x00, 0x0D, // IHDR length
        0x49, 0x48, 0x44, 0x52, // IHDR
        0x00, 0x00, 0x00, 0x02, // width = 2
        0x00, 0x00, 0x00, 0x03, // height = 3
        0x08, 0x02, 0x00, 0x00, 0x00, // 8-bit RGB
        0xFD, 0xD4, 0x9A, 0x73, // CRC
        0x00, 0x00, 0x00, 0x00, // IEND length
        0x49, 0x45, 0x4E, 0x44, // IEND
        0xAE, 0x42, 0x60, 0x82  // CRC
    ];

    /// <summary>
    /// Minimal valid MP3 file (MPEG-1 Layer 3 frames, 128 kbps, 44.1 kHz).
    /// </summary>
    public static void CreateMinimalMp3(string path)
    {
        // MPEG1 Layer3, 128kbps (index 9 = 0x90), 44100Hz (0x00), padding=0 => frame size 417 bytes
        const int frameSize = 417;
        var bytes = new byte[frameSize * 4];
        for (int f = 0; f < 4; f++)
        {
            int off = f * frameSize;
            bytes[off] = 0xFF;
            bytes[off + 1] = 0xFB;
            bytes[off + 2] = 0x90;
            bytes[off + 3] = 0x00;
        }
        File.WriteAllBytes(path, bytes);
    }

    /// <summary>
    /// Minimal valid FLAC file with STREAMINFO metadata block.
    /// </summary>
    public static void CreateMinimalFlac(string path)
    {
        var ms = new MemoryStream();
        // "fLaC"
        ms.Write("fLaC"u8);
        // Metadata block header: Last-metadata-block flag (0x80) | STREAMINFO (0) + length = 34 (0x000022)
        ms.Write([0x80, 0x00, 0x00, 0x22]);
        // STREAMINFO (34 bytes)
        var streamInfo = new byte[34];
        BinaryPrimitives.WriteUInt16BigEndian(streamInfo.AsSpan(0, 2), 4096); // min block size
        BinaryPrimitives.WriteUInt16BigEndian(streamInfo.AsSpan(2, 2), 4096); // max block size
        // sample rate 44100 (20 bits), channels-1 = 1 (3 bits), bps-1 = 15 (5 bits), total samples = 4096
        uint packed = (44100u << 12) | (1u << 9) | (15u << 4);
        BinaryPrimitives.WriteUInt32BigEndian(streamInfo.AsSpan(10, 4), packed);
        BinaryPrimitives.WriteUInt32BigEndian(streamInfo.AsSpan(14, 4), 4096);
        ms.Write(streamInfo);

        // Minimal FLAC audio frame after metadata so stream length is valid for tag rewriting
        ms.Write([0xFF, 0xF8, 0x69, 0x18, 0x00, 0x00]);
        ms.Write(new byte[128]);

        File.WriteAllBytes(path, ms.ToArray());
    }

    /// <summary>
    /// Minimal valid PCM WAV file.
    /// </summary>
    public static void CreateMinimalWav(string path)
    {
        var wav = new byte[44 + 128];
        "RIFF"u8.CopyTo(wav.AsSpan(0, 4));
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(4, 4), wav.Length - 8);
        "WAVE"u8.CopyTo(wav.AsSpan(8, 4));
        "fmt "u8.CopyTo(wav.AsSpan(12, 4));
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(16, 4), 16); // PCM chunk size
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(20, 2), 1);  // PCM format
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(22, 2), 2);  // channels
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(24, 4), 44100);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(28, 4), 44100 * 4);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(32, 2), 4);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(34, 2), 16);
        "data"u8.CopyTo(wav.AsSpan(36, 4));
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(40, 4), 128);
        File.WriteAllBytes(path, wav);
    }
}
