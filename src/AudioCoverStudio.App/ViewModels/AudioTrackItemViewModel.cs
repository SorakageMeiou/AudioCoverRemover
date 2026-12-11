using AudioCoverStudio.App.Localization;
using AudioCoverStudio.App.Utils;
using AudioCoverStudio.Core.Models;

namespace AudioCoverStudio.App.ViewModels;

public sealed class AudioTrackItemViewModel : ObservableObject
{
    private bool _isChecked;
    private AudioFileEntry _entry;

    public AudioTrackItemViewModel(AudioFileEntry entry)
    {
        _entry = entry;
        _isChecked = entry.CoverCount > 0;
    }

    public AudioFileEntry Entry
    {
        get => _entry;
        set
        {
            _entry = value;
            NotifyAll();
        }
    }

    public bool IsChecked
    {
        get => _isChecked;
        set => SetProperty(ref _isChecked, value);
    }

    public string FilePath => _entry.FilePath;
    public string FileName => _entry.FileName;
    public string DirectoryPath => _entry.DirectoryPath;
    public string DisplayTitle => string.IsNullOrWhiteSpace(_entry.Title) ? _entry.FileName : _entry.Title;
    public string DisplaySubline
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(_entry.Artist)) parts.Add(_entry.Artist);
            if (!string.IsNullOrWhiteSpace(_entry.Album)) parts.Add(_entry.Album);
            return parts.Count > 0 ? string.Join(" · ", parts) : _entry.DirectoryPath;
        }
    }

    public string FormatBadge => _entry.FormatName;
    public int CoverCount => _entry.CoverCount;
    public string CoverCountBadge => _entry.CoverCount > 0 ? $"{_entry.CoverCount}" : "—";
    public string CoverSizeText => _entry.TotalCoverBytes > 0 ? FormatHelper.FormatBytes(_entry.TotalCoverBytes) : "—";
    public string FileSizeText => FormatHelper.FormatBytes(_entry.FileSizeBytes);
    public string CoverRatioText => _entry.TotalCoverBytes > 0 ? $"{_entry.CoverRatioPercent:F1}%" : "";

    public string StatusBadge
    {
        get
        {
            var loc = Loc.Instance;
            return _entry.Status switch
            {
                ProcessingStatus.Pending => loc["StatusPending"],
                ProcessingStatus.Processing => loc["StatusProcessing"],
                ProcessingStatus.Completed => _entry.DeltaBytes != 0
                    ? $"{loc["StatusCompleted"]} ({FormatHelper.FormatDeltaBytes(_entry.DeltaBytes)})"
                    : loc["StatusCompleted"],
                ProcessingStatus.Simulated => _entry.DeltaBytes != 0
                    ? $"{loc["StatusSimulated"]} ({FormatHelper.FormatDeltaBytes(_entry.DeltaBytes)})"
                    : loc["StatusSimulated"],
                ProcessingStatus.Skipped => loc["StatusSkipped"],
                ProcessingStatus.Failed => loc["StatusFailed"],
                _ => string.Empty
            };
        }
    }

    public string StatusGlyph => _entry.Status switch
    {
        ProcessingStatus.Completed => "●",
        ProcessingStatus.Simulated => "◈",
        ProcessingStatus.Processing => "◐",
        ProcessingStatus.Failed => "▲",
        ProcessingStatus.Skipped => "○",
        _ => _entry.CoverCount > 0 ? "▪" : "·"
    };

    public string DurationText => FormatHelper.FormatDuration(_entry.DurationMs);
    public string SampleRateText => _entry.SampleRateHz > 0
        ? (_entry.BitDepth > 0 ? $"{_entry.SampleRateHz / 1000.0:F1} kHz / {_entry.BitDepth}-bit" : $"{_entry.SampleRateHz / 1000.0:F1} kHz")
        : "—";
    public string BitrateText => _entry.BitrateKbps > 0 ? $"{_entry.BitrateKbps} kbps / {_entry.Channels}ch" : "—";
    public string MetadataFormatText => string.IsNullOrWhiteSpace(_entry.MetadataFormat) ? "None" : _entry.MetadataFormat;

    public void RefreshStatus()
    {
        OnPropertyChanged(nameof(StatusBadge));
        OnPropertyChanged(nameof(StatusGlyph));
    }

    public void NotifyAll()
    {
        OnPropertyChanged(string.Empty);
    }
}
