namespace AudioCoverStudio.Core.Models;

public enum OperationMode
{
    RemoveAllCovers,
    KeepFrontCoverOnly,
    ExportCovers,
    ExportAndRemove,
    OptimizeCovers,
    EmbedCover,
    StripAllMetadata
}

public enum OutputMode
{
    InPlace,
    OutputDirectory
}

public enum CollisionPolicy
{
    Overwrite,
    Skip,
    Rename
}

public enum ExportNamingRule
{
    FolderCover,
    TrackName,
    AlbumName
}

public sealed class BatchOptions
{
    public OperationMode Mode { get; set; } = OperationMode.RemoveAllCovers;
    public OutputMode OutputMode { get; set; } = OutputMode.InPlace;
    public string? OutputDirectory { get; set; }
    public string? ExportDirectory { get; set; }
    public bool CreateBackup { get; set; } = false;
    public CollisionPolicy CollisionPolicy { get; set; } = CollisionPolicy.Overwrite;
    public bool DryRun { get; set; } = false;
    public int MaxConcurrency { get; set; } = Math.Clamp(Environment.ProcessorCount / 2, 1, 8);

    // Export options
    public ExportNamingRule ExportNaming { get; set; } = ExportNamingRule.TrackName;
    public bool ExportFrontOnly { get; set; } = false;
    public bool DeduplicateByHash { get; set; } = false;

    // Optimize options
    public int MaxCoverDimension { get; set; } = 1000;
    public int JpegQuality { get; set; } = 85;
    public bool ConvertPngToJpeg { get; set; } = true;

    // Embed options
    public string? EmbedImagePath { get; set; }
    public bool AutoDiscoverFolderCover { get; set; } = false;
    public CoverPictureType EmbedPictureType { get; set; } = CoverPictureType.Front;
    public bool ReplaceExistingOnEmbed { get; set; } = true;
}

public sealed class FileOperationResult
{
    public required string FilePath { get; init; }
    public required string OutputPath { get; init; }
    public ProcessingStatus Status { get; init; }
    public string MessageKey { get; init; } = string.Empty;
    public string Detail { get; init; } = string.Empty;
    public long OriginalSizeBytes { get; init; }
    public long NewSizeBytes { get; init; }
    public long DeltaBytes => NewSizeBytes - OriginalSizeBytes;
    public int ExportedFilesCount { get; init; }
}

public sealed class BatchProgressUpdate
{
    public int Completed { get; init; }
    public int Total { get; init; }
    public required FileOperationResult LastResult { get; init; }
}
