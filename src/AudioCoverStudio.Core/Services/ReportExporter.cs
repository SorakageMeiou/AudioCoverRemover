using System.Text;
using System.Text.Json;
using AudioCoverStudio.Core.Models;

namespace AudioCoverStudio.Core.Services;

public static class ReportExporter
{
    public static async Task ExportCsvAsync(string filePath, IEnumerable<AudioFileEntry> entries)
    {
        var sb = new StringBuilder();
        sb.AppendLine("FileName,Format,Title,Artist,Album,CoverCount,CoverBytes,FileBytes,CoverRatioPercent,Status,DeltaBytes,Message,FilePath");
        foreach (var e in entries)
        {
            sb.AppendLine(string.Join(",",
                EscapeCsv(e.FileName),
                EscapeCsv(e.FormatName),
                EscapeCsv(e.Title),
                EscapeCsv(e.Artist),
                EscapeCsv(e.Album),
                e.CoverCount,
                e.TotalCoverBytes,
                e.FileSizeBytes,
                e.CoverRatioPercent.ToString("F2"),
                e.Status,
                e.DeltaBytes,
                EscapeCsv(e.LastMessage),
                EscapeCsv(e.FilePath)));
        }
        await File.WriteAllTextAsync(filePath, sb.ToString(), new UTF8Encoding(true));
    }

    public static async Task ExportJsonAsync(string filePath, IEnumerable<AudioFileEntry> entries)
    {
        var payload = entries.Select(e => new
        {
            e.FilePath,
            e.FileName,
            e.FormatName,
            e.MetadataFormat,
            e.Title,
            e.Artist,
            e.Album,
            e.BitrateKbps,
            e.SampleRateHz,
            e.BitDepth,
            e.DurationMs,
            e.FileSizeBytes,
            e.CoverCount,
            e.TotalCoverBytes,
            CoverRatioPercent = Math.Round(e.CoverRatioPercent, 2),
            Covers = e.Pictures.Select(p => new
            {
                p.Index,
                Type = p.PictureType.ToString(),
                p.MimeType,
                p.Width,
                p.Height,
                p.SizeBytes,
                p.Sha256Short
            }),
            Status = e.Status.ToString(),
            e.DeltaBytes,
            e.LastMessage
        });

        var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(filePath, json, Encoding.UTF8);
    }

    public static async Task ExportTextLogAsync(string filePath, IEnumerable<string> logLines)
    {
        await File.WriteAllLinesAsync(filePath, logLines, new UTF8Encoding(true));
    }

    private static string EscapeCsv(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "\"\"";
        return $"\"{value.Replace("\"", "\"\"")}\"";
    }
}
