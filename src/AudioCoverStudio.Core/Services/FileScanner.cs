using AudioCoverStudio.Core.Models;

namespace AudioCoverStudio.Core.Services;

public static class FileScanner
{
    public sealed record DiscoveredFile(string FilePath, string SourceRoot);

    public static List<DiscoveredFile> CollectAudioFiles(IEnumerable<string> inputPaths, bool recursive)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var results = new List<DiscoveredFile>();

        var enumOptions = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = recursive,
            AttributesToSkip = FileAttributes.System
        };

        foreach (var rawPath in inputPaths)
        {
            if (string.IsNullOrWhiteSpace(rawPath)) continue;
            var fullPath = Path.GetFullPath(rawPath.Trim());

            if (File.Exists(fullPath))
            {
                if (AudioInspector.IsSupportedAudioFile(fullPath) && seen.Add(fullPath))
                {
                    var root = Path.GetDirectoryName(fullPath) ?? fullPath;
                    results.Add(new DiscoveredFile(fullPath, root));
                }
            }
            else if (Directory.Exists(fullPath))
            {
                foreach (var file in Directory.EnumerateFiles(fullPath, "*", enumOptions))
                {
                    if (AudioInspector.IsSupportedAudioFile(file) && seen.Add(file))
                    {
                        results.Add(new DiscoveredFile(file, fullPath));
                    }
                }
            }
        }

        return results;
    }

    public static async Task<List<AudioFileEntry>> ScanEntriesAsync(
        IEnumerable<string> inputPaths,
        bool recursive,
        IProgress<(int Current, int Total, AudioFileEntry Entry)>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var discovered = CollectAudioFiles(inputPaths, recursive);
        var entries = new AudioFileEntry[discovered.Count];
        int completed = 0;

        await Parallel.ForEachAsync(
            Enumerable.Range(0, discovered.Count),
            new ParallelOptions
            {
                MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount, 2, 8),
                CancellationToken = cancellationToken
            },
            (index, ct) =>
            {
                ct.ThrowIfCancellationRequested();
                var item = discovered[index];
                var entry = AudioInspector.Inspect(item.FilePath, item.SourceRoot);
                entries[index] = entry;
                int done = Interlocked.Increment(ref completed);
                progress?.Report((done, discovered.Count, entry));
                return ValueTask.CompletedTask;
            });

        return [.. entries];
    }
}
