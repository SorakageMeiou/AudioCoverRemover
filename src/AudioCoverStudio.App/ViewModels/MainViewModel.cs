using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media.Imaging;
using AudioCoverStudio.App.Localization;
using AudioCoverStudio.App.Services;
using AudioCoverStudio.App.Themes;
using AudioCoverStudio.App.Utils;
using AudioCoverStudio.Core.Models;
using AudioCoverStudio.Core.Services;

namespace AudioCoverStudio.App.ViewModels;

public enum QuickFilterKind
{
    All,
    HasCover,
    NoCover,
    Lossless,
    MultiCover
}

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly CoverOperationEngine _engine;
    private readonly AudioPreviewPlayer _player;
    private readonly List<string> _loadedSourceRoots = [];

    private CancellationTokenSource? _batchCts;
    private PauseGate? _pauseGate;

    // Collections
    public ObservableCollection<AudioTrackItemViewModel> Tracks { get; } = [];
    public ICollectionView TracksView { get; }
    public ObservableCollection<string> LogEntries { get; } = [];

    // Selected Track & Cover Inspector
    private AudioTrackItemViewModel? _selectedTrack;
    private int _selectedCoverIndex;
    private BitmapImage? _inspectorCoverImage;

    // Filters
    private string _searchQuery = string.Empty;
    private QuickFilterKind _activeFilter = QuickFilterKind.All;
    private bool _includeSubdirectories = true;

    // Operation Options
    private OperationMode _selectedMode = OperationMode.RemoveAllCovers;
    private OutputMode _outputMode = OutputMode.InPlace;
    private string _outputDirectory = string.Empty;
    private string _exportDirectory = string.Empty;
    private bool _createBackup = true;
    private CollisionPolicy _collisionPolicy = CollisionPolicy.Overwrite;
    private bool _dryRun;
    private int _maxConcurrency = Math.Clamp(Environment.ProcessorCount / 2, 1, 8);
    private bool _processCheckedOnly;

    // Optimize Options
    private int _maxCoverDimension = 1000;
    private int _jpegQuality = 85;
    private bool _convertPngToJpeg = true;

    // Embed Options
    private string _embedImagePath = string.Empty;
    private bool _autoDiscoverFolderCover = true;
    private CoverPictureType _embedPictureType = CoverPictureType.Front;
    private bool _replaceExistingOnEmbed = true;

    // Export Options
    private ExportNamingRule _exportNaming = ExportNamingRule.TrackName;
    private bool _exportFrontOnly;
    private bool _deduplicateByHash;

    // Execution State
    private bool _isBusy;
    private bool _isPaused;
    private int _progressValue;
    private int _progressMax = 100;
    private string _statusHeadline = string.Empty;
    private bool _isLogExpanded = true;

    // Player State
    private bool _isPlayerDragging;
    private double _playerPositionSeconds;
    private double _playerDurationSeconds = 1;

    public MainViewModel()
    {
        _engine = new CoverOperationEngine(new WpfImageOptimizer());
        _player = new AudioPreviewPlayer();
        _player.StateChanged += OnPlayerStateChanged;

        TracksView = CollectionViewSource.GetDefaultView(Tracks);
        TracksView.Filter = FilterTrack;

        Loc.Instance.PropertyChanged += (_, _) =>
        {
            foreach (var t in Tracks) t.RefreshStatus();
            OnPropertyChanged(nameof(ExecuteButtonText));
            OnPropertyChanged(nameof(ThemeButtonText));
            OnPropertyChanged(nameof(InspectorCoverMeta));
            OnPropertyChanged(nameof(InspectorCoverHeader));
            OnPropertyChanged(nameof(PlayerPlayLabel));
        };

        ThemeManager.ThemeChanged += _ => OnPropertyChanged(nameof(ThemeButtonText));
    }

    public int CpuCoreCount => Environment.ProcessorCount;

    // ====== Theme & Language ======
    public string ThemeButtonText => ThemeManager.IsDark ? Loc.Instance["ThemeDark"] : Loc.Instance["ThemeLight"];

    // ====== KPI Properties ======
    public int TotalCount => Tracks.Count;
    public int WithCoverCount => Tracks.Count(t => t.CoverCount > 0);
    public string TotalPayloadText => FormatHelper.FormatBytes(Tracks.Sum(t => t.Entry.TotalCoverBytes));
    public string NetDeltaText
    {
        get
        {
            long sum = Tracks.Sum(t => t.Entry.DeltaBytes);
            return sum == 0 ? "0 B" : FormatHelper.FormatDeltaBytes(sum);
        }
    }

    public bool HasAnyTracks => Tracks.Count > 0;
    public bool HasBackups => Tracks.Any(t => t.Entry.HasBackup);

    // ====== Selection & Inspector ======
    public AudioTrackItemViewModel? SelectedTrack
    {
        get => _selectedTrack;
        set
        {
            if (SetProperty(ref _selectedTrack, value))
            {
                _selectedCoverIndex = 0;
                RefreshInspectorCover();
                OnPropertyChanged(nameof(HasSelectedTrack));
                OnPropertyChanged(nameof(HasSelectedCover));
                OnPropertyChanged(nameof(HasMultipleCovers));
                OnPropertyChanged(nameof(InspectorCoverHeader));
                OnPropertyChanged(nameof(InspectorCoverMeta));
                OnPropertyChanged(nameof(PlayerPlayLabel));
            }
        }
    }

    public bool HasSelectedTrack => _selectedTrack is not null;
    public bool HasSelectedCover => _selectedTrack?.Entry.Pictures.Count > 0;
    public bool HasMultipleCovers => (_selectedTrack?.Entry.Pictures.Count ?? 0) > 1;

    public BitmapImage? InspectorCoverImage
    {
        get => _inspectorCoverImage;
        private set => SetProperty(ref _inspectorCoverImage, value);
    }

    public CoverArtInfo? CurrentInspectedCover
    {
        get
        {
            var pics = _selectedTrack?.Entry.Pictures;
            if (pics is null || pics.Count == 0) return null;
            int idx = Math.Clamp(_selectedCoverIndex, 0, pics.Count - 1);
            return pics[idx];
        }
    }

    public string InspectorCoverHeader
    {
        get
        {
            var pics = _selectedTrack?.Entry.Pictures;
            if (pics is null || pics.Count == 0) return Loc.Instance["NoCoverEmbedded"];
            int idx = Math.Clamp(_selectedCoverIndex, 0, pics.Count - 1);
            var pic = pics[idx];
            return $"{idx + 1}/{pics.Count} · {pic.PictureType.ToString().ToUpperInvariant()}";
        }
    }

    public string InspectorCoverMeta
    {
        get
        {
            var pic = CurrentInspectedCover;
            if (pic is null || _selectedTrack is null) return string.Empty;
            double pct = _selectedTrack.Entry.FileSizeBytes > 0
                ? pic.SizeBytes * 100.0 / _selectedTrack.Entry.FileSizeBytes
                : 0;
            return $"{pic.ResolutionText}  ·  {pic.MimeType}  ·  {FormatHelper.FormatBytes(pic.SizeBytes)} ({pct:F1}%)  ·  #{pic.Sha256Short}";
        }
    }

    // ====== Filter & Search ======
    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (SetProperty(ref _searchQuery, value))
                TracksView.Refresh();
        }
    }

    public QuickFilterKind ActiveFilter
    {
        get => _activeFilter;
        set
        {
            if (SetProperty(ref _activeFilter, value))
            {
                TracksView.Refresh();
                OnPropertyChanged(nameof(IsFilterAll));
                OnPropertyChanged(nameof(IsFilterHasCover));
                OnPropertyChanged(nameof(IsFilterNoCover));
                OnPropertyChanged(nameof(IsFilterLossless));
                OnPropertyChanged(nameof(IsFilterMultiCover));
            }
        }
    }

    public bool IsFilterAll { get => _activeFilter == QuickFilterKind.All; set { if (value) ActiveFilter = QuickFilterKind.All; } }
    public bool IsFilterHasCover { get => _activeFilter == QuickFilterKind.HasCover; set { if (value) ActiveFilter = QuickFilterKind.HasCover; } }
    public bool IsFilterNoCover { get => _activeFilter == QuickFilterKind.NoCover; set { if (value) ActiveFilter = QuickFilterKind.NoCover; } }
    public bool IsFilterLossless { get => _activeFilter == QuickFilterKind.Lossless; set { if (value) ActiveFilter = QuickFilterKind.Lossless; } }
    public bool IsFilterMultiCover { get => _activeFilter == QuickFilterKind.MultiCover; set { if (value) ActiveFilter = QuickFilterKind.MultiCover; } }

    public bool IncludeSubdirectories
    {
        get => _includeSubdirectories;
        set => SetProperty(ref _includeSubdirectories, value);
    }

    // ====== Mode & Parameters ======
    public OperationMode SelectedMode
    {
        get => _selectedMode;
        set
        {
            if (SetProperty(ref _selectedMode, value))
            {
                OnPropertyChanged(nameof(IsModeRemoveAll));
                OnPropertyChanged(nameof(IsModeKeepFront));
                OnPropertyChanged(nameof(IsModeExport));
                OnPropertyChanged(nameof(IsModeExportRemove));
                OnPropertyChanged(nameof(IsModeOptimize));
                OnPropertyChanged(nameof(IsModeEmbed));
                OnPropertyChanged(nameof(IsModeStripAll));
                OnPropertyChanged(nameof(ShowOptimizeParams));
                OnPropertyChanged(nameof(ShowEmbedParams));
                OnPropertyChanged(nameof(ShowExportParams));
                OnPropertyChanged(nameof(ShowOutputSafetyParams));
            }
        }
    }

    public bool IsModeRemoveAll { get => _selectedMode == OperationMode.RemoveAllCovers; set { if (value) SelectedMode = OperationMode.RemoveAllCovers; } }
    public bool IsModeKeepFront { get => _selectedMode == OperationMode.KeepFrontCoverOnly; set { if (value) SelectedMode = OperationMode.KeepFrontCoverOnly; } }
    public bool IsModeExport { get => _selectedMode == OperationMode.ExportCovers; set { if (value) SelectedMode = OperationMode.ExportCovers; } }
    public bool IsModeExportRemove { get => _selectedMode == OperationMode.ExportAndRemove; set { if (value) SelectedMode = OperationMode.ExportAndRemove; } }
    public bool IsModeOptimize { get => _selectedMode == OperationMode.OptimizeCovers; set { if (value) SelectedMode = OperationMode.OptimizeCovers; } }
    public bool IsModeEmbed { get => _selectedMode == OperationMode.EmbedCover; set { if (value) SelectedMode = OperationMode.EmbedCover; } }
    public bool IsModeStripAll { get => _selectedMode == OperationMode.StripAllMetadata; set { if (value) SelectedMode = OperationMode.StripAllMetadata; } }

    public bool ShowOptimizeParams => _selectedMode == OperationMode.OptimizeCovers;
    public bool ShowEmbedParams => _selectedMode == OperationMode.EmbedCover;
    public bool ShowExportParams => _selectedMode is OperationMode.ExportCovers or OperationMode.ExportAndRemove;
    public bool ShowOutputSafetyParams => _selectedMode != OperationMode.ExportCovers;

    public OutputMode OutputMode
    {
        get => _outputMode;
        set
        {
            if (SetProperty(ref _outputMode, value))
            {
                OnPropertyChanged(nameof(IsInPlace));
                OnPropertyChanged(nameof(IsOutputDir));
            }
        }
    }

    public bool IsInPlace { get => _outputMode == OutputMode.InPlace; set { if (value) OutputMode = OutputMode.InPlace; } }
    public bool IsOutputDir { get => _outputMode == OutputMode.OutputDirectory; set { if (value) OutputMode = OutputMode.OutputDirectory; } }

    public string OutputDirectory { get => _outputDirectory; set => SetProperty(ref _outputDirectory, value); }
    public string ExportDirectory { get => _exportDirectory; set => SetProperty(ref _exportDirectory, value); }
    public bool CreateBackup { get => _createBackup; set => SetProperty(ref _createBackup, value); }
    public CollisionPolicy CollisionPolicy { get => _collisionPolicy; set => SetProperty(ref _collisionPolicy, value); }

    public bool DryRun
    {
        get => _dryRun;
        set
        {
            if (SetProperty(ref _dryRun, value))
                OnPropertyChanged(nameof(ExecuteButtonText));
        }
    }

    public int MaxConcurrency { get => _maxConcurrency; set => SetProperty(ref _maxConcurrency, value); }
    public bool ProcessCheckedOnly { get => _processCheckedOnly; set => SetProperty(ref _processCheckedOnly, value); }

    public int MaxCoverDimension { get => _maxCoverDimension; set => SetProperty(ref _maxCoverDimension, value); }
    public int JpegQuality { get => _jpegQuality; set => SetProperty(ref _jpegQuality, value); }
    public bool ConvertPngToJpeg { get => _convertPngToJpeg; set => SetProperty(ref _convertPngToJpeg, value); }

    public string EmbedImagePath { get => _embedImagePath; set => SetProperty(ref _embedImagePath, value); }
    public bool AutoDiscoverFolderCover { get => _autoDiscoverFolderCover; set => SetProperty(ref _autoDiscoverFolderCover, value); }
    public CoverPictureType EmbedPictureType { get => _embedPictureType; set => SetProperty(ref _embedPictureType, value); }
    public bool ReplaceExistingOnEmbed { get => _replaceExistingOnEmbed; set => SetProperty(ref _replaceExistingOnEmbed, value); }

    public ExportNamingRule ExportNaming { get => _exportNaming; set => SetProperty(ref _exportNaming, value); }
    public bool ExportFrontOnly { get => _exportFrontOnly; set => SetProperty(ref _exportFrontOnly, value); }
    public bool DeduplicateByHash { get => _deduplicateByHash; set => SetProperty(ref _deduplicateByHash, value); }

    public Array PictureTypeValues => Enum.GetValues(typeof(CoverPictureType));
    public Array CollisionPolicyValues => Enum.GetValues(typeof(CollisionPolicy));
    public Array ExportNamingValues => Enum.GetValues(typeof(ExportNamingRule));

    // ====== Execution Status ======
    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(IsIdle));
                RelayCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsIdle => !_isBusy;

    public bool IsPaused
    {
        get => _isPaused;
        set
        {
            if (SetProperty(ref _isPaused, value))
                OnPropertyChanged(nameof(PauseResumeText));
        }
    }

    public string PauseResumeText => _isPaused ? Loc.Instance["Resume"] : Loc.Instance["Pause"];
    public string ExecuteButtonText => _dryRun ? Loc.Instance["ExecuteDryRun"] : Loc.Instance["Execute"];

    public int ProgressValue { get => _progressValue; set => SetProperty(ref _progressValue, value); }
    public int ProgressMax { get => _progressMax; set => SetProperty(ref _progressMax, value); }
    public string StatusHeadline { get => _statusHeadline; set => SetProperty(ref _statusHeadline, value); }
    public bool IsLogExpanded { get => _isLogExpanded; set => SetProperty(ref _isLogExpanded, value); }

    // ====== Audio Player ======
    public double PlayerPositionSeconds
    {
        get => _playerPositionSeconds;
        set
        {
            if (SetProperty(ref _playerPositionSeconds, value) && _isPlayerDragging)
                _player.SeekSeconds(value);
        }
    }

    public double PlayerDurationSeconds
    {
        get => _playerDurationSeconds;
        private set => SetProperty(ref _playerDurationSeconds, Math.Max(1, value));
    }

    public bool IsPlayerDragging
    {
        get => _isPlayerDragging;
        set
        {
            _isPlayerDragging = value;
            if (!value)
                _player.SeekSeconds(_playerPositionSeconds);
        }
    }

    public string PlayerPlayLabel
    {
        get
        {
            if (_selectedTrack is null) return "▶";
            bool playingThis = _player.IsPlaying &&
                string.Equals(_player.CurrentFilePath, _selectedTrack.FilePath, StringComparison.OrdinalIgnoreCase);
            return playingThis ? "❚❚" : "▶";
        }
    }

    public string PlayerTimeText
        => $"{FormatHelper.FormatDuration(_player.Position.TotalMilliseconds)} / {FormatHelper.FormatDuration(_player.Duration.TotalMilliseconds)}";

    // ====== Actions ======
    public async Task AddPathsAsync(IEnumerable<string> paths)
    {
        if (_isBusy) return;
        var pathList = paths.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (pathList.Count == 0) return;

        foreach (var p in pathList)
        {
            if (!_loadedSourceRoots.Contains(p, StringComparer.OrdinalIgnoreCase))
                _loadedSourceRoots.Add(p);
        }

        IsBusy = true;
        ProgressValue = 0;
        ProgressMax = 100;
        StatusHeadline = "Scanning...";

        try
        {
            var existing = new HashSet<string>(Tracks.Select(t => t.FilePath), StringComparer.OrdinalIgnoreCase);
            var progress = new Progress<(int Current, int Total, AudioFileEntry Entry)>(p =>
            {
                ProgressMax = Math.Max(1, p.Total);
                ProgressValue = p.Current;
                StatusHeadline = $"{p.Current} / {p.Total}";
            });

            var scanned = await FileScanner.ScanEntriesAsync(pathList, _includeSubdirectories, progress);
            int added = 0;
            foreach (var entry in scanned)
            {
                if (existing.Add(entry.FilePath))
                {
                    Tracks.Add(new AudioTrackItemViewModel(entry));
                    added++;
                }
            }

            if (SelectedTrack is null && Tracks.Count > 0)
                SelectedTrack = Tracks[0];

            AppendLog($"[+] Scanned {scanned.Count} file(s), added {added} new track(s).");
            RefreshKpis();
            StatusHeadline = $"{Tracks.Count} tracks ready";
        }
        catch (Exception ex)
        {
            AppendLog($"[!] Scan failed: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task RescanAsync()
    {
        if (_isBusy || Tracks.Count == 0) return;
        var snapshot = Tracks.Select(t => (t.FilePath, t.Entry.SourceRoot)).ToList();
        IsBusy = true;
        ProgressValue = 0;
        ProgressMax = snapshot.Count;
        try
        {
            var refreshed = await Task.Run(() =>
                snapshot.Select(item => AudioInspector.Inspect(item.FilePath, item.SourceRoot)).ToList());

            for (int i = 0; i < refreshed.Count && i < Tracks.Count; i++)
                Tracks[i].Entry = refreshed[i];

            RefreshInspectorCover();
            RefreshKpis();
            AppendLog($"[↻] Rescanned {refreshed.Count} track(s).");
            StatusHeadline = "Rescan complete";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task ExecuteBatchAsync()
    {
        if (_isBusy) return;

        var targets = GetTargetTrackViewModels();
        if (targets.Count == 0)
        {
            AppendLog("[!] No tracks selected for execution.");
            return;
        }

        if (_selectedMode == OperationMode.EmbedCover &&
            string.IsNullOrWhiteSpace(_embedImagePath) &&
            !_autoDiscoverFolderCover)
        {
            AppendLog("[!] Choose a cover image or enable auto-discover folder cover.");
            return;
        }

        if (_outputMode == OutputMode.OutputDirectory && string.IsNullOrWhiteSpace(_outputDirectory))
        {
            AppendLog("[!] Specify an output directory first.");
            return;
        }

        IsBusy = true;
        IsPaused = false;
        _batchCts = new CancellationTokenSource();
        _pauseGate = new PauseGate();
        ProgressValue = 0;
        ProgressMax = targets.Count;

        var sw = Stopwatch.StartNew();
        var options = BuildBatchOptions();
        var map = targets.ToDictionary(t => t.FilePath, StringComparer.OrdinalIgnoreCase);

        AppendLog($"[▶] Mode={options.Mode} | DryRun={options.DryRun} | Targets={targets.Count} | Workers={options.MaxConcurrency}");

        try
        {
            var entries = targets.Select(t => t.Entry).ToList();
            var progress = new Progress<BatchProgressUpdate>(u =>
            {
                ProgressValue = u.Completed;
                var speed = sw.Elapsed.TotalSeconds > 0.1 ? u.Completed / sw.Elapsed.TotalSeconds : 0;
                StatusHeadline = $"{u.Completed}/{u.Total} · {speed:F1} files/s";

                if (map.TryGetValue(u.LastResult.FilePath, out var vm))
                {
                    vm.Entry.Status = u.LastResult.Status;
                    vm.Entry.DeltaBytes = u.LastResult.DeltaBytes;
                    vm.Entry.LastMessage = string.IsNullOrEmpty(u.LastResult.Detail)
                        ? Loc.Instance[u.LastResult.MessageKey]
                        : $"{Loc.Instance[u.LastResult.MessageKey]} ({u.LastResult.Detail})";
                    vm.RefreshStatus();
                }
            });

            var results = await _engine.ExecuteBatchAsync(entries, options, progress, _pauseGate, _batchCts.Token);

            // Re-inspect modified files when not dry-run and modified in-place
            if (!options.DryRun && options.OutputMode == OutputMode.InPlace && options.Mode != OperationMode.ExportCovers)
            {
                var modifiedPaths = results
                    .Where(r => r.Status == ProcessingStatus.Completed)
                    .Select(r => r.FilePath)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                if (modifiedPaths.Count > 0)
                {
                    var updated = await Task.Run(() =>
                        targets.Where(t => modifiedPaths.Contains(t.FilePath))
                               .Select(t => (Vm: t, Fresh: AudioInspector.Inspect(t.FilePath, t.Entry.SourceRoot)))
                               .ToList());

                    foreach (var item in updated)
                    {
                        item.Fresh.Status = item.Vm.Entry.Status;
                        item.Fresh.DeltaBytes = item.Vm.Entry.DeltaBytes;
                        item.Fresh.LastMessage = item.Vm.Entry.LastMessage;
                        item.Vm.Entry = item.Fresh;
                    }
                }
            }

            int done = results.Count(r => r.Status is ProcessingStatus.Completed or ProcessingStatus.Simulated);
            int skipped = results.Count(r => r.Status == ProcessingStatus.Skipped);
            int failed = results.Count(r => r.Status == ProcessingStatus.Failed);
            long netDelta = results.Sum(r => r.DeltaBytes);

            foreach (var r in results.Where(r => r.Status == ProcessingStatus.Failed))
                AppendLog($"[!] {Path.GetFileName(r.FilePath)}: {r.Detail}");

            AppendLog($"[✓] Finished in {sw.Elapsed.TotalSeconds:F2}s — Done: {done}, Skipped: {skipped}, Failed: {failed}, Net Delta: {FormatHelper.FormatDeltaBytes(netDelta)}");
            StatusHeadline = $"{done} done · {skipped} skipped · {failed} failed";
            RefreshInspectorCover();
            RefreshKpis();
        }
        catch (OperationCanceledException)
        {
            AppendLog("[■] Operation cancelled by user.");
            StatusHeadline = "Cancelled";
        }
        finally
        {
            _batchCts?.Dispose();
            _batchCts = null;
            _pauseGate = null;
            IsPaused = false;
            IsBusy = false;
        }
    }

    public void TogglePause()
    {
        if (_pauseGate is null || !_isBusy) return;
        if (_pauseGate.IsPaused)
        {
            _pauseGate.Resume();
            IsPaused = false;
            AppendLog("[▶] Resumed batch execution.");
        }
        else
        {
            _pauseGate.Pause();
            IsPaused = true;
            AppendLog("[❚❚] Paused batch execution.");
        }
    }

    public void CancelBatch()
    {
        _batchCts?.Cancel();
        _pauseGate?.Resume();
    }

    public async Task RemoveSingleTrackCoverAsync(AudioTrackItemViewModel vm, int coverIndex)
    {
        if (_isBusy) return;
        bool ok = await _engine.RemovePictureAtAsync(vm.FilePath, coverIndex, _createBackup);
        if (ok)
        {
            var fresh = await Task.Run(() => AudioInspector.Inspect(vm.FilePath, vm.Entry.SourceRoot));
            fresh.Status = ProcessingStatus.Completed;
            fresh.DeltaBytes = fresh.FileSizeBytes - vm.Entry.FileSizeBytes;
            vm.Entry = fresh;
            _selectedCoverIndex = 0;
            RefreshInspectorCover();
            RefreshKpis();
            AppendLog($"[✓] Removed cover #{coverIndex + 1} from {vm.FileName}");
        }
    }

    public async Task RestoreBackupsAsync(IEnumerable<AudioTrackItemViewModel> items)
    {
        if (_isBusy) return;
        int restored = 0;
        foreach (var vm in items.Where(i => i.Entry.HasBackup))
        {
            if (await _engine.RestoreBackupAsync(vm.FilePath))
            {
                var fresh = await Task.Run(() => AudioInspector.Inspect(vm.FilePath, vm.Entry.SourceRoot));
                vm.Entry = fresh;
                restored++;
            }
        }
        if (restored > 0)
        {
            RefreshInspectorCover();
            RefreshKpis();
            AppendLog($"[↺] Restored {restored} file(s) from .bak backup.");
        }
    }

    public void NextCover()
    {
        if (_selectedTrack is null || _selectedTrack.Entry.Pictures.Count <= 1) return;
        _selectedCoverIndex = (_selectedCoverIndex + 1) % _selectedTrack.Entry.Pictures.Count;
        RefreshInspectorCover();
    }

    public void PrevCover()
    {
        if (_selectedTrack is null || _selectedTrack.Entry.Pictures.Count <= 1) return;
        int count = _selectedTrack.Entry.Pictures.Count;
        _selectedCoverIndex = (_selectedCoverIndex - 1 + count) % count;
        RefreshInspectorCover();
    }

    public void TogglePlaySelected()
    {
        if (_selectedTrack is null || !File.Exists(_selectedTrack.FilePath)) return;
        _player.TogglePlay(_selectedTrack.FilePath);
    }

    public void StopPlayer() => _player.Stop();

    public void SelectAllVisible()
    {
        foreach (AudioTrackItemViewModel item in TracksView)
            item.IsChecked = true;
    }

    public void SelectHasCover()
    {
        foreach (AudioTrackItemViewModel item in TracksView)
            item.IsChecked = item.CoverCount > 0;
    }

    public void InvertSelection()
    {
        foreach (AudioTrackItemViewModel item in TracksView)
            item.IsChecked = !item.IsChecked;
    }

    public void RemoveTracks(IEnumerable<AudioTrackItemViewModel> toRemove)
    {
        var list = toRemove.ToList();
        foreach (var item in list)
        {
            if (string.Equals(_player.CurrentFilePath, item.FilePath, StringComparison.OrdinalIgnoreCase))
                _player.Stop();
            Tracks.Remove(item);
        }
        if (SelectedTrack is not null && !Tracks.Contains(SelectedTrack))
            SelectedTrack = Tracks.FirstOrDefault();
        RefreshKpis();
    }

    public void ClearAllTracks()
    {
        _player.Stop();
        Tracks.Clear();
        _loadedSourceRoots.Clear();
        SelectedTrack = null;
        RefreshKpis();
        StatusHeadline = string.Empty;
    }

    public void AppendLog(string message)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        if (Application.Current?.Dispatcher.CheckAccess() == true)
            LogEntries.Add(line);
        else
            Application.Current?.Dispatcher.Invoke(() => LogEntries.Add(line));
    }

    public void RefreshKpis()
    {
        OnPropertyChanged(nameof(TotalCount));
        OnPropertyChanged(nameof(WithCoverCount));
        OnPropertyChanged(nameof(TotalPayloadText));
        OnPropertyChanged(nameof(NetDeltaText));
        OnPropertyChanged(nameof(HasAnyTracks));
        OnPropertyChanged(nameof(HasBackups));
    }

    private void RefreshInspectorCover()
    {
        var pic = CurrentInspectedCover;
        InspectorCoverImage = pic is not null ? FormatHelper.LoadBitmapFromBytes(pic.Data, 700) : null;
        OnPropertyChanged(nameof(CurrentInspectedCover));
        OnPropertyChanged(nameof(HasSelectedCover));
        OnPropertyChanged(nameof(HasMultipleCovers));
        OnPropertyChanged(nameof(InspectorCoverHeader));
        OnPropertyChanged(nameof(InspectorCoverMeta));
    }

    private List<AudioTrackItemViewModel> GetTargetTrackViewModels()
    {
        var visible = TracksView.Cast<AudioTrackItemViewModel>().ToList();
        return _processCheckedOnly
            ? visible.Where(t => t.IsChecked).ToList()
            : visible;
    }

    private BatchOptions BuildBatchOptions() => new()
    {
        Mode = _selectedMode,
        OutputMode = _outputMode,
        OutputDirectory = string.IsNullOrWhiteSpace(_outputDirectory) ? null : _outputDirectory.Trim(),
        ExportDirectory = string.IsNullOrWhiteSpace(_exportDirectory) ? null : _exportDirectory.Trim(),
        CreateBackup = _createBackup,
        CollisionPolicy = _collisionPolicy,
        DryRun = _dryRun,
        MaxConcurrency = _maxConcurrency,
        MaxCoverDimension = _maxCoverDimension,
        JpegQuality = _jpegQuality,
        ConvertPngToJpeg = _convertPngToJpeg,
        EmbedImagePath = string.IsNullOrWhiteSpace(_embedImagePath) ? null : _embedImagePath.Trim(),
        AutoDiscoverFolderCover = _autoDiscoverFolderCover,
        EmbedPictureType = _embedPictureType,
        ReplaceExistingOnEmbed = _replaceExistingOnEmbed,
        ExportNaming = _exportNaming,
        ExportFrontOnly = _exportFrontOnly,
        DeduplicateByHash = _deduplicateByHash
    };

    private bool FilterTrack(object obj)
    {
        if (obj is not AudioTrackItemViewModel vm) return false;

        bool matchesChip = _activeFilter switch
        {
            QuickFilterKind.HasCover => vm.CoverCount > 0,
            QuickFilterKind.NoCover => vm.CoverCount == 0,
            QuickFilterKind.Lossless => vm.Entry.IsLossless,
            QuickFilterKind.MultiCover => vm.CoverCount > 1,
            _ => true
        };
        if (!matchesChip) return false;

        if (string.IsNullOrWhiteSpace(_searchQuery)) return true;

        var q = _searchQuery.Trim();
        return vm.FileName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
               vm.Entry.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
               vm.Entry.Artist.Contains(q, StringComparison.OrdinalIgnoreCase) ||
               vm.Entry.Album.Contains(q, StringComparison.OrdinalIgnoreCase) ||
               vm.FormatBadge.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    private void OnPlayerStateChanged()
    {
        if (Application.Current?.Dispatcher.CheckAccess() == false)
        {
            Application.Current.Dispatcher.Invoke(OnPlayerStateChanged);
            return;
        }

        if (!_isPlayerDragging)
        {
            _playerPositionSeconds = _player.Position.TotalSeconds;
            OnPropertyChanged(nameof(PlayerPositionSeconds));
        }
        PlayerDurationSeconds = _player.Duration.TotalSeconds;
        OnPropertyChanged(nameof(PlayerPlayLabel));
        OnPropertyChanged(nameof(PlayerTimeText));
    }

    public void Dispose() => _player.Dispose();
}
