using ATL;
using ATL.AudioData;
using AudioCoverStudio.Core.Models;

namespace AudioCoverStudio.Core.Services;

public static class AudioInspector
{
    public static readonly string[] SupportedExtensions =
    [
        ".mp3", ".flac", ".ogg", ".opus", ".m4a", ".mp4", ".aac", ".alac",
        ".wav", ".aiff", ".aif", ".ape", ".wv", ".mpc", ".wma", ".dsf", ".mka", ".tta"
    ];

    private static readonly HashSet<string> ExtensionSet = new(SupportedExtensions, StringComparer.OrdinalIgnoreCase);

    private static readonly string[] FolderCoverCandidates =
    [
        "cover.jpg", "cover.jpeg", "cover.png", "cover.webp",
        "folder.jpg", "folder.jpeg", "folder.png",
        "front.jpg", "front.jpeg", "front.png",
        "album.jpg", "album.jpeg", "album.png"
    ];

    public static bool IsSupportedAudioFile(string path)
        => ExtensionSet.Contains(Path.GetExtension(path));

    public static AudioFileEntry Inspect(string filePath, string? sourceRoot = null)
    {
        var fullPath = Path.GetFullPath(filePath);
        var fileInfo = new FileInfo(fullPath);
        var root = string.IsNullOrWhiteSpace(sourceRoot)
            ? (fileInfo.DirectoryName ?? string.Empty)
            : Path.GetFullPath(sourceRoot);

        var entry = new AudioFileEntry
        {
            FilePath = fullPath,
            SourceRoot = root,
            FileSizeBytes = fileInfo.Exists ? fileInfo.Length : 0,
            HasBackup = File.Exists(fullPath + ".bak")
        };

        try
        {
            var track = new Track(fullPath, true);
            var validMeta = track.MetadataFormats?
                .Where(m => !string.IsNullOrWhiteSpace(m.ShortName) &&
                            !m.ShortName.Equals("Unknown", StringComparison.OrdinalIgnoreCase))
                .Select(m => m.ShortName)
                .Distinct()
                .ToList();
            bool hasTags = validMeta is { Count: > 0 };
            entry.Title = hasTags ? (track.Title ?? string.Empty) : string.Empty;
            entry.Artist = hasTags ? (track.Artist ?? string.Empty) : string.Empty;
            entry.Album = hasTags ? (track.Album ?? string.Empty) : string.Empty;
            entry.Year = hasTags && track.Year is > 0 ? track.Year.Value.ToString() : string.Empty;
            entry.TrackNumber = hasTags ? (track.TrackNumber ?? 0) : 0;

            entry.FormatName = !string.IsNullOrWhiteSpace(track.AudioFormat?.ShortName)
                ? track.AudioFormat.ShortName
                : Path.GetExtension(fullPath).TrimStart('.').ToUpperInvariant();
            entry.BitrateKbps = track.Bitrate;
            entry.SampleRateHz = (int)track.SampleRate;
            entry.BitDepth = track.BitDepth;
            entry.Channels = track.ChannelsArrangement?.NbChannels ?? 0;
            entry.DurationMs = track.DurationMs;
            entry.IsLossless = track.CodecFamily == AudioDataIOFactory.CF_LOSSLESS;

            if (hasTags)
            {
                entry.MetadataFormat = string.Join(" + ", validMeta!);
            }

            if (track.EmbeddedPictures is { Count: > 0 })
            {
                int idx = 0;
                foreach (var pic in track.EmbeddedPictures)
                {
                    var bytes = pic.PictureData ?? [];
                    var (w, h, mime, ext) = ImageHeaderReader.Inspect(bytes);
                    if (string.IsNullOrWhiteSpace(mime) && !string.IsNullOrWhiteSpace(pic.MimeType))
                        mime = pic.MimeType;

                    entry.Pictures.Add(new CoverArtInfo
                    {
                        Index = idx++,
                        PictureType = MapPictureType(pic.PicType),
                        NativeTypeName = pic.PicType.ToString(),
                        MimeType = mime,
                        FileExtension = ext,
                        SizeBytes = bytes.LongLength,
                        Width = w,
                        Height = h,
                        Description = pic.Description ?? string.Empty,
                        Sha256Short = ImageHeaderReader.ComputeShortSha256(bytes),
                        Data = bytes
                    });
                }
            }
        }
        catch (Exception ex)
        {
            entry.Status = ProcessingStatus.Failed;
            entry.LastMessage = ex.Message;
        }

        return entry;
    }

    public static string? FindFolderCoverImage(string audioFilePath)
    {
        var dir = Path.GetDirectoryName(audioFilePath);
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            return null;

        foreach (var candidate in FolderCoverCandidates)
        {
            var path = Path.Combine(dir, candidate);
            if (File.Exists(path))
                return path;
        }

        return null;
    }

    public static CoverPictureType MapPictureType(PictureInfo.PIC_TYPE picType) => picType switch
    {
        PictureInfo.PIC_TYPE.Front => CoverPictureType.Front,
        PictureInfo.PIC_TYPE.Back => CoverPictureType.Back,
        PictureInfo.PIC_TYPE.Leaflet => CoverPictureType.Leaflet,
        PictureInfo.PIC_TYPE.CD => CoverPictureType.Media,
        PictureInfo.PIC_TYPE.LeadArtist => CoverPictureType.LeadArtist,
        PictureInfo.PIC_TYPE.Artist => CoverPictureType.Artist,
        PictureInfo.PIC_TYPE.Band => CoverPictureType.Band,
        PictureInfo.PIC_TYPE.Composer => CoverPictureType.Composer,
        _ => CoverPictureType.Other
    };

    public static PictureInfo.PIC_TYPE MapToAtlPictureType(CoverPictureType picType) => picType switch
    {
        CoverPictureType.Front => PictureInfo.PIC_TYPE.Front,
        CoverPictureType.Back => PictureInfo.PIC_TYPE.Back,
        CoverPictureType.Leaflet => PictureInfo.PIC_TYPE.Leaflet,
        CoverPictureType.Media => PictureInfo.PIC_TYPE.CD,
        CoverPictureType.LeadArtist => PictureInfo.PIC_TYPE.LeadArtist,
        CoverPictureType.Artist => PictureInfo.PIC_TYPE.Artist,
        CoverPictureType.Band => PictureInfo.PIC_TYPE.Band,
        CoverPictureType.Composer => PictureInfo.PIC_TYPE.Composer,
        _ => PictureInfo.PIC_TYPE.Generic
    };
}
