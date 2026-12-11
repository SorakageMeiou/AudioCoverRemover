namespace AudioCoverStudio.Core.Models;

public enum CoverPictureType
{
    Front = 0,
    Back = 1,
    Leaflet = 2,
    Media = 3,
    LeadArtist = 4,
    Artist = 5,
    Band = 6,
    Composer = 7,
    Other = 99
}

public enum ProcessingStatus
{
    Pending,
    Processing,
    Completed,
    Skipped,
    Failed,
    Simulated
}

public sealed class CoverArtInfo
{
    public int Index { get; init; }
    public CoverPictureType PictureType { get; init; }
    public string NativeTypeName { get; init; } = string.Empty;
    public string MimeType { get; init; } = "image/jpeg";
    public string FileExtension { get; init; } = ".jpg";
    public long SizeBytes { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public string Description { get; init; } = string.Empty;
    public string Sha256Short { get; init; } = string.Empty;
    public byte[] Data { get; init; } = [];

    public string ResolutionText => Width > 0 && Height > 0 ? $"{Width}×{Height}" : "—";
}

public sealed class AudioFileEntry
{
    public string FilePath { get; init; } = string.Empty;
    public string SourceRoot { get; init; } = string.Empty;
    public string FileName => Path.GetFileName(FilePath);
    public string Extension => Path.GetExtension(FilePath).ToLowerInvariant();
    public string DirectoryPath => Path.GetDirectoryName(FilePath) ?? string.Empty;
    public long FileSizeBytes { get; set; }

    public string Title { get; set; } = string.Empty;
    public string Artist { get; set; } = string.Empty;
    public string Album { get; set; } = string.Empty;
    public string Year { get; set; } = string.Empty;
    public int TrackNumber { get; set; }

    public string FormatName { get; set; } = string.Empty;
    public string MetadataFormat { get; set; } = string.Empty;
    public int BitrateKbps { get; set; }
    public int SampleRateHz { get; set; }
    public int BitDepth { get; set; }
    public int Channels { get; set; }
    public double DurationMs { get; set; }
    public bool IsLossless { get; set; }

    public List<CoverArtInfo> Pictures { get; set; } = [];
    public int CoverCount => Pictures.Count;
    public long TotalCoverBytes => Pictures.Sum(p => p.SizeBytes);
    public double CoverRatioPercent => FileSizeBytes > 0 ? (TotalCoverBytes * 100.0 / FileSizeBytes) : 0;

    public ProcessingStatus Status { get; set; } = ProcessingStatus.Pending;
    public string LastMessage { get; set; } = string.Empty;
    public long DeltaBytes { get; set; }
    public bool HasBackup { get; set; }
}
