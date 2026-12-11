using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using ATL;
using ATL.AudioData;
using AudioCoverStudio.Core.Models;

namespace AudioCoverStudio.Core.Services;

public sealed class PauseGate
{
    private volatile bool _isPaused;
    private readonly SemaphoreSlim _signal = new(0, int.MaxValue);

    public bool IsPaused => _isPaused;

    public void Pause() => _isPaused = true;

    public void Resume()
    {
        if (!_isPaused) return;
        _isPaused = false;
        _signal.Release(100);
    }

    public async Task WaitIfPausedAsync(CancellationToken ct)
    {
        while (_isPaused)
        {
            ct.ThrowIfCancellationRequested();
            await _signal.WaitAsync(150, ct);
        }
    }
}

public sealed partial class CoverOperationEngine
{
    private readonly IImageOptimizer? _imageOptimizer;

    public CoverOperationEngine(IImageOptimizer? imageOptimizer = null)
    {
        _imageOptimizer = imageOptimizer;
    }

    public async Task<IReadOnlyList<FileOperationResult>> ExecuteBatchAsync(
        IReadOnlyList<AudioFileEntry> entries,
        BatchOptions options,
        IProgress<BatchProgressUpdate>? progress = null,
        PauseGate? pauseGate = null,
        CancellationToken cancellationToken = default)
    {
        var results = new FileOperationResult[entries.Count];
        int completed = 0;
        var exportedHashes = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);

        byte[]? sharedEmbedBytes = null;
        if (options.Mode == OperationMode.EmbedCover && !string.IsNullOrWhiteSpace(options.EmbedImagePath))
        {
            if (File.Exists(options.EmbedImagePath))
                sharedEmbedBytes = await File.ReadAllBytesAsync(options.EmbedImagePath, cancellationToken);
        }

        await Parallel.ForEachAsync(
            Enumerable.Range(0, entries.Count),
            new ParallelOptions
            {
                MaxDegreeOfParallelism = Math.Clamp(options.MaxConcurrency, 1, Environment.ProcessorCount),
                CancellationToken = cancellationToken
            },
            async (index, ct) =>
            {
                if (pauseGate is not null)
                    await pauseGate.WaitIfPausedAsync(ct);

                ct.ThrowIfCancellationRequested();
                var entry = entries[index];
                var result = ProcessSingle(entry, options, sharedEmbedBytes, exportedHashes);
                results[index] = result;

                int done = Interlocked.Increment(ref completed);
                progress?.Report(new BatchProgressUpdate
                {
                    Completed = done,
                    Total = entries.Count,
                    LastResult = result
                });
            });

        return results;
    }

    public FileOperationResult ProcessSingle(
        AudioFileEntry entry,
        BatchOptions options,
        byte[]? sharedEmbedBytes = null,
        ConcurrentDictionary<string, byte>? exportedHashes = null)
    {
        var sourcePath = entry.FilePath;
        if (!File.Exists(sourcePath))
        {
            return new FileOperationResult
            {
                FilePath = sourcePath,
                OutputPath = sourcePath,
                Status = ProcessingStatus.Failed,
                MessageKey = "msg_file_missing",
                Detail = "File not found"
            };
        }

        var originalSize = new FileInfo(sourcePath).Length;
        string targetPath = ResolveAudioTargetPath(entry, options, out bool shouldSkipCollision);
        if (shouldSkipCollision)
        {
            return new FileOperationResult
            {
                FilePath = sourcePath,
                OutputPath = targetPath,
                Status = ProcessingStatus.Skipped,
                MessageKey = "msg_skipped_exists",
                OriginalSizeBytes = originalSize,
                NewSizeBytes = originalSize
            };
        }

        try
        {
            return options.Mode switch
            {
                OperationMode.RemoveAllCovers => HandleRemoveAllCovers(sourcePath, targetPath, originalSize, options),
                OperationMode.KeepFrontCoverOnly => HandleKeepFrontOnly(sourcePath, targetPath, originalSize, options),
                OperationMode.ExportCovers => HandleExportCovers(entry, options, originalSize, exportedHashes),
                OperationMode.ExportAndRemove => HandleExportAndRemove(entry, targetPath, originalSize, options, exportedHashes),
                OperationMode.OptimizeCovers => HandleOptimizeCovers(sourcePath, targetPath, originalSize, options),
                OperationMode.EmbedCover => HandleEmbedCover(sourcePath, targetPath, originalSize, options, sharedEmbedBytes),
                OperationMode.StripAllMetadata => HandleStripAllMetadata(sourcePath, targetPath, originalSize, options),
                _ => throw new NotSupportedException($"Unsupported mode: {options.Mode}")
            };
        }
        catch (Exception ex)
        {
            return new FileOperationResult
            {
                FilePath = sourcePath,
                OutputPath = targetPath,
                Status = ProcessingStatus.Failed,
                MessageKey = "msg_error",
                Detail = ex.Message,
                OriginalSizeBytes = originalSize,
                NewSizeBytes = originalSize
            };
        }
    }

    public async Task<bool> RemovePictureAtAsync(string filePath, int index, bool createBackup)
    {
        return await Task.Run(() =>
        {
            var track = new Track(filePath, true);
            if (index < 0 || index >= track.EmbeddedPictures.Count)
                return false;

            if (createBackup)
                EnsureBackup(filePath);

            track.EmbeddedPictures.RemoveAt(index);
            return track.Save();
        });
    }

    public async Task<bool> RestoreBackupAsync(string filePath)
    {
        return await Task.Run(() =>
        {
            var backupPath = filePath + ".bak";
            if (!File.Exists(backupPath)) return false;
            File.Copy(backupPath, filePath, overwrite: true);
            File.Delete(backupPath);
            return true;
        });
    }

    private FileOperationResult HandleRemoveAllCovers(string sourcePath, string targetPath, long originalSize, BatchOptions options)
    {
        var readTrack = new Track(sourcePath, true);
        if (readTrack.EmbeddedPictures.Count == 0)
        {
            return new FileOperationResult
            {
                FilePath = sourcePath,
                OutputPath = targetPath,
                Status = ProcessingStatus.Skipped,
                MessageKey = "msg_no_cover",
                OriginalSizeBytes = originalSize,
                NewSizeBytes = originalSize
            };
        }

        long estimatedCoverBytes = readTrack.EmbeddedPictures.Sum(p => p.PictureData?.LongLength ?? 0);
        if (options.DryRun)
        {
            return new FileOperationResult
            {
                FilePath = sourcePath,
                OutputPath = targetPath,
                Status = ProcessingStatus.Simulated,
                MessageKey = "msg_dry_remove",
                Detail = $"-{readTrack.EmbeddedPictures.Count} cover(s)",
                OriginalSizeBytes = originalSize,
                NewSizeBytes = Math.Max(0, originalSize - estimatedCoverBytes)
            };
        }

        var workingPath = PrepareTargetFile(sourcePath, targetPath, options);
        var track = new Track(workingPath, true);
        track.EmbeddedPictures.Clear();
        if (!track.Save())
        {
            return FailedResult(sourcePath, workingPath, originalSize, "ATL Save returned false");
        }

        long newSize = new FileInfo(workingPath).Length;
        return new FileOperationResult
        {
            FilePath = sourcePath,
            OutputPath = workingPath,
            Status = ProcessingStatus.Completed,
            MessageKey = "msg_cover_removed",
            OriginalSizeBytes = originalSize,
            NewSizeBytes = newSize
        };
    }

    private FileOperationResult HandleKeepFrontOnly(string sourcePath, string targetPath, long originalSize, BatchOptions options)
    {
        var readTrack = new Track(sourcePath, true);
        var pics = readTrack.EmbeddedPictures;
        if (pics.Count == 0)
        {
            return SkippedResult(sourcePath, targetPath, originalSize, "msg_no_cover");
        }

        var frontIndex = -1;
        for (int i = 0; i < pics.Count; i++)
        {
            if (pics[i].PicType == PictureInfo.PIC_TYPE.Front)
            {
                frontIndex = i;
                break;
            }
        }
        if (frontIndex < 0) frontIndex = 0; // Keep first image if none explicitly tagged Front

        if (pics.Count == 1 && frontIndex == 0)
        {
            return SkippedResult(sourcePath, targetPath, originalSize, "msg_already_single_front");
        }

        long removedBytes = 0;
        for (int i = 0; i < pics.Count; i++)
        {
            if (i != frontIndex)
                removedBytes += pics[i].PictureData?.LongLength ?? 0;
        }

        if (options.DryRun)
        {
            return new FileOperationResult
            {
                FilePath = sourcePath,
                OutputPath = targetPath,
                Status = ProcessingStatus.Simulated,
                MessageKey = "msg_dry_keep_front",
                Detail = $"-{pics.Count - 1} extra cover(s)",
                OriginalSizeBytes = originalSize,
                NewSizeBytes = Math.Max(0, originalSize - removedBytes)
            };
        }

        var workingPath = PrepareTargetFile(sourcePath, targetPath, options);
        var track = new Track(workingPath, true);
        var kept = track.EmbeddedPictures[frontIndex];
        track.EmbeddedPictures.Clear();
        track.EmbeddedPictures.Add(kept);
        if (!track.Save())
            return FailedResult(sourcePath, workingPath, originalSize, "ATL Save returned false");

        return new FileOperationResult
        {
            FilePath = sourcePath,
            OutputPath = workingPath,
            Status = ProcessingStatus.Completed,
            MessageKey = "msg_kept_front",
            OriginalSizeBytes = originalSize,
            NewSizeBytes = new FileInfo(workingPath).Length
        };
    }

    private FileOperationResult HandleExportCovers(
        AudioFileEntry entry,
        BatchOptions options,
        long originalSize,
        ConcurrentDictionary<string, byte>? exportedHashes)
    {
        var track = new Track(entry.FilePath, true);
        if (track.EmbeddedPictures.Count == 0)
            return SkippedResult(entry.FilePath, entry.FilePath, originalSize, "msg_no_cover");

        int exported = ExportTrackPictures(entry, track, options, exportedHashes);
        return new FileOperationResult
        {
            FilePath = entry.FilePath,
            OutputPath = options.ExportDirectory ?? entry.DirectoryPath,
            Status = options.DryRun ? ProcessingStatus.Simulated : (exported > 0 ? ProcessingStatus.Completed : ProcessingStatus.Skipped),
            MessageKey = exported > 0 ? (options.DryRun ? "msg_dry_export" : "msg_exported") : "msg_skipped_dedup",
            Detail = $"{exported} image(s)",
            OriginalSizeBytes = originalSize,
            NewSizeBytes = originalSize,
            ExportedFilesCount = exported
        };
    }

    private FileOperationResult HandleExportAndRemove(
        AudioFileEntry entry,
        string targetPath,
        long originalSize,
        BatchOptions options,
        ConcurrentDictionary<string, byte>? exportedHashes)
    {
        var track = new Track(entry.FilePath, true);
        if (track.EmbeddedPictures.Count == 0)
            return SkippedResult(entry.FilePath, targetPath, originalSize, "msg_no_cover");

        int exported = ExportTrackPictures(entry, track, options, exportedHashes);
        var removeResult = HandleRemoveAllCovers(entry.FilePath, targetPath, originalSize, options);
        return new FileOperationResult
        {
            FilePath = removeResult.FilePath,
            OutputPath = removeResult.OutputPath,
            Status = removeResult.Status,
            MessageKey = options.DryRun ? "msg_dry_export_remove" : "msg_exported_removed",
            Detail = $"{exported} exported",
            OriginalSizeBytes = originalSize,
            NewSizeBytes = removeResult.NewSizeBytes,
            ExportedFilesCount = exported
        };
    }

    private FileOperationResult HandleOptimizeCovers(string sourcePath, string targetPath, long originalSize, BatchOptions options)
    {
        if (_imageOptimizer is null)
            return FailedResult(sourcePath, targetPath, originalSize, "Image optimizer unavailable");

        var readTrack = new Track(sourcePath, true);
        if (readTrack.EmbeddedPictures.Count == 0)
            return SkippedResult(sourcePath, targetPath, originalSize, "msg_no_cover");

        var optimized = new List<(PictureInfo.PIC_TYPE Type, byte[] Data, string Desc)>();
        bool anyChanged = false;
        long deltaEstimate = 0;

        foreach (var pic in readTrack.EmbeddedPictures)
        {
            var raw = pic.PictureData ?? [];
            var resultBytes = _imageOptimizer.Optimize(raw, options.MaxCoverDimension, options.JpegQuality, options.ConvertPngToJpeg, out bool changed);
            if (changed && resultBytes.Length < raw.Length)
            {
                anyChanged = true;
                deltaEstimate += resultBytes.Length - raw.LongLength;
                optimized.Add((pic.PicType, resultBytes, pic.Description ?? string.Empty));
            }
            else
            {
                optimized.Add((pic.PicType, raw, pic.Description ?? string.Empty));
            }
        }

        if (!anyChanged)
            return SkippedResult(sourcePath, targetPath, originalSize, "msg_already_optimal");

        if (options.DryRun)
        {
            return new FileOperationResult
            {
                FilePath = sourcePath,
                OutputPath = targetPath,
                Status = ProcessingStatus.Simulated,
                MessageKey = "msg_dry_optimize",
                OriginalSizeBytes = originalSize,
                NewSizeBytes = Math.Max(0, originalSize + deltaEstimate)
            };
        }

        var workingPath = PrepareTargetFile(sourcePath, targetPath, options);
        var track = new Track(workingPath, true);
        track.EmbeddedPictures.Clear();
        foreach (var item in optimized)
        {
            var newPic = PictureInfo.fromBinaryData(item.Data, item.Type);
            if (!string.IsNullOrEmpty(item.Desc)) newPic.Description = item.Desc;
            track.EmbeddedPictures.Add(newPic);
        }

        if (!track.Save())
            return FailedResult(sourcePath, workingPath, originalSize, "ATL Save returned false");

        return new FileOperationResult
        {
            FilePath = sourcePath,
            OutputPath = workingPath,
            Status = ProcessingStatus.Completed,
            MessageKey = "msg_optimized",
            OriginalSizeBytes = originalSize,
            NewSizeBytes = new FileInfo(workingPath).Length
        };
    }

    private FileOperationResult HandleEmbedCover(
        string sourcePath,
        string targetPath,
        long originalSize,
        BatchOptions options,
        byte[]? sharedEmbedBytes)
    {
        byte[]? imageBytes = sharedEmbedBytes;
        if (imageBytes is null && options.AutoDiscoverFolderCover)
        {
            var discovered = AudioInspector.FindFolderCoverImage(sourcePath);
            if (discovered is not null)
                imageBytes = File.ReadAllBytes(discovered);
        }

        if (imageBytes is null || imageBytes.Length == 0)
            return SkippedResult(sourcePath, targetPath, originalSize, "msg_no_source_image");

        if (options.DryRun)
        {
            var readTrack = new Track(sourcePath, true);
            long existing = options.ReplaceExistingOnEmbed
                ? readTrack.EmbeddedPictures.Sum(p => p.PictureData?.LongLength ?? 0)
                : 0;

            return new FileOperationResult
            {
                FilePath = sourcePath,
                OutputPath = targetPath,
                Status = ProcessingStatus.Simulated,
                MessageKey = "msg_dry_embed",
                OriginalSizeBytes = originalSize,
                NewSizeBytes = Math.Max(0, originalSize - existing + imageBytes.LongLength)
            };
        }

        var workingPath = PrepareTargetFile(sourcePath, targetPath, options);
        var track = new Track(workingPath, true);
        if (options.ReplaceExistingOnEmbed)
            track.EmbeddedPictures.Clear();

        var newPic = PictureInfo.fromBinaryData(imageBytes, AudioInspector.MapToAtlPictureType(options.EmbedPictureType));
        track.EmbeddedPictures.Add(newPic);
        if (!track.Save())
            return FailedResult(sourcePath, workingPath, originalSize, "ATL Save returned false");

        return new FileOperationResult
        {
            FilePath = sourcePath,
            OutputPath = workingPath,
            Status = ProcessingStatus.Completed,
            MessageKey = "msg_embedded",
            OriginalSizeBytes = originalSize,
            NewSizeBytes = new FileInfo(workingPath).Length
        };
    }

    private FileOperationResult HandleStripAllMetadata(string sourcePath, string targetPath, long originalSize, BatchOptions options)
    {
        if (options.DryRun)
        {
            return new FileOperationResult
            {
                FilePath = sourcePath,
                OutputPath = targetPath,
                Status = ProcessingStatus.Simulated,
                MessageKey = "msg_dry_strip_all",
                OriginalSizeBytes = originalSize,
                NewSizeBytes = originalSize
            };
        }

        var workingPath = PrepareTargetFile(sourcePath, targetPath, options);
        var track = new Track(workingPath, true);
        track.Remove(MetaDataIOFactory.TagType.ID3V2);
        track.Remove(MetaDataIOFactory.TagType.ID3V1);
        track.Remove(MetaDataIOFactory.TagType.APE);
        track.Remove(MetaDataIOFactory.TagType.NATIVE);
        track.Remove(MetaDataIOFactory.TagType.ANY);

        return new FileOperationResult
        {
            FilePath = sourcePath,
            OutputPath = workingPath,
            Status = ProcessingStatus.Completed,
            MessageKey = "msg_metadata_stripped",
            OriginalSizeBytes = originalSize,
            NewSizeBytes = new FileInfo(workingPath).Length
        };
    }

    private static int ExportTrackPictures(
        AudioFileEntry entry,
        Track track,
        BatchOptions options,
        ConcurrentDictionary<string, byte>? exportedHashes)
    {
        int count = 0;
        var baseExportDir = !string.IsNullOrWhiteSpace(options.ExportDirectory)
            ? Path.GetFullPath(options.ExportDirectory)
            : entry.DirectoryPath;

        if (!options.DryRun)
            Directory.CreateDirectory(baseExportDir);

        var pics = options.ExportFrontOnly
            ? track.EmbeddedPictures.Where(p => p.PicType == PictureInfo.PIC_TYPE.Front).Take(1).ToList()
            : track.EmbeddedPictures.ToList();

        if (options.ExportFrontOnly && pics.Count == 0 && track.EmbeddedPictures.Count > 0)
            pics.Add(track.EmbeddedPictures[0]);

        for (int i = 0; i < pics.Count; i++)
        {
            var data = pics[i].PictureData;
            if (data is null || data.Length == 0) continue;

            if (options.DeduplicateByHash && exportedHashes is not null)
            {
                var hash = ImageHeaderReader.ComputeShortSha256(data);
                if (!exportedHashes.TryAdd(hash, 1))
                    continue;
            }

            var (_, _, _, ext) = ImageHeaderReader.Inspect(data);
            string baseName = options.ExportNaming switch
            {
                ExportNamingRule.FolderCover => "cover",
                ExportNamingRule.AlbumName => SanitizeFileName(
                    string.IsNullOrWhiteSpace(entry.Album)
                        ? Path.GetFileNameWithoutExtension(entry.FilePath)
                        : string.IsNullOrWhiteSpace(entry.Artist) ? entry.Album : $"{entry.Artist} - {entry.Album}"),
                _ => Path.GetFileNameWithoutExtension(entry.FilePath)
            };

            string suffix = i == 0 ? "" : $"_{i + 1}_{pics[i].PicType}";
            string targetDir = baseExportDir;

            if (!string.IsNullOrWhiteSpace(options.ExportDirectory) &&
                !string.IsNullOrWhiteSpace(entry.SourceRoot) &&
                options.ExportNaming == ExportNamingRule.FolderCover)
            {
                var relDir = Path.GetRelativePath(entry.SourceRoot, entry.DirectoryPath);
                if (relDir != "." && !relDir.StartsWith(".."))
                    targetDir = Path.Combine(baseExportDir, relDir);
            }

            string outFile = Path.Combine(targetDir, $"{baseName}{suffix}{ext}");
            if (!options.DryRun)
            {
                Directory.CreateDirectory(targetDir);
                outFile = ResolveCollisionPath(outFile, options.CollisionPolicy, out bool skip);
                if (skip) continue;
                File.WriteAllBytes(outFile, data);
            }
            count++;
        }

        return count;
    }

    private static string PrepareTargetFile(string sourcePath, string targetPath, BatchOptions options)
    {
        if (options.OutputMode == OutputMode.InPlace)
        {
            if (options.CreateBackup)
                EnsureBackup(sourcePath);
            return sourcePath;
        }

        var parent = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrEmpty(parent))
            Directory.CreateDirectory(parent);

        File.Copy(sourcePath, targetPath, overwrite: true);
        return targetPath;
    }

    private static void EnsureBackup(string filePath)
    {
        var bakPath = filePath + ".bak";
        if (!File.Exists(bakPath))
            File.Copy(filePath, bakPath, overwrite: false);
    }

    private static string ResolveAudioTargetPath(AudioFileEntry entry, BatchOptions options, out bool shouldSkip)
    {
        shouldSkip = false;
        if (options.OutputMode == OutputMode.InPlace || string.IsNullOrWhiteSpace(options.OutputDirectory))
            return entry.FilePath;

        var outRoot = Path.GetFullPath(options.OutputDirectory);
        string relPath = entry.FileName;

        if (!string.IsNullOrWhiteSpace(entry.SourceRoot))
        {
            var candidateRel = Path.GetRelativePath(entry.SourceRoot, entry.FilePath);
            if (!candidateRel.StartsWith("..") && !Path.IsPathRooted(candidateRel))
                relPath = candidateRel;
        }

        var combined = Path.Combine(outRoot, relPath);
        return ResolveCollisionPath(combined, options.CollisionPolicy, out shouldSkip);
    }

    private static string ResolveCollisionPath(string desiredPath, CollisionPolicy policy, out bool shouldSkip)
    {
        shouldSkip = false;
        if (!File.Exists(desiredPath))
            return desiredPath;

        switch (policy)
        {
            case CollisionPolicy.Skip:
                shouldSkip = true;
                return desiredPath;
            case CollisionPolicy.Rename:
                var dir = Path.GetDirectoryName(desiredPath) ?? string.Empty;
                var stem = Path.GetFileNameWithoutExtension(desiredPath);
                var ext = Path.GetExtension(desiredPath);
                int n = 1;
                string candidate;
                do
                {
                    candidate = Path.Combine(dir, $"{stem} ({n++}){ext}");
                } while (File.Exists(candidate));
                return candidate;
            default:
                return desiredPath;
        }
    }

    private static FileOperationResult SkippedResult(string sourcePath, string targetPath, long originalSize, string msgKey) => new()
    {
        FilePath = sourcePath,
        OutputPath = targetPath,
        Status = ProcessingStatus.Skipped,
        MessageKey = msgKey,
        OriginalSizeBytes = originalSize,
        NewSizeBytes = originalSize
    };

    private static FileOperationResult FailedResult(string sourcePath, string targetPath, long originalSize, string detail) => new()
    {
        FilePath = sourcePath,
        OutputPath = targetPath,
        Status = ProcessingStatus.Failed,
        MessageKey = "msg_error",
        Detail = detail,
        OriginalSizeBytes = originalSize,
        NewSizeBytes = originalSize
    };

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
        return MultiSpaceRegex().Replace(cleaned, " ");
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiSpaceRegex();
}
