using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AudioCoverStudio.App.Localization;
using AudioCoverStudio.App.Themes;
using AudioCoverStudio.App.Utils;
using AudioCoverStudio.App.ViewModels;
using AudioCoverStudio.App.Views;
using AudioCoverStudio.Core.Models;
using AudioCoverStudio.Core.Services;
using Microsoft.Win32;

namespace AudioCoverStudio.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;

    public MainWindow()
    {
        InitializeComponent();
        _vm = new MainViewModel();
        DataContext = _vm;

        if (_vm.LogEntries is INotifyCollectionChanged ncc)
        {
            ncc.CollectionChanged += (_, _) =>
            {
                if (LogListBox.Items.Count > 0)
                    LogListBox.ScrollIntoView(LogListBox.Items[^1]);
            };
        }
    }

    public Task LoadInitialPathsAsync(IEnumerable<string> paths) => _vm.AddPathsAsync(paths);

    public void CaptureToPng(string outputPath)
    {
        UpdateLayout();
        Dispatcher.Invoke(() => { }, DispatcherPriority.Render);

        var dpi = VisualTreeHelper.GetDpi(this);
        int width = Math.Max(1, (int)Math.Round(ActualWidth * dpi.DpiScaleX));
        int height = Math.Max(1, (int)Math.Round(ActualHeight * dpi.DpiScaleY));

        var rtb = new RenderTargetBitmap(width, height, dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        rtb.Render(RootFrameBorder);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(outputPath);
        encoder.Save(fs);
    }

    // ====== Window Chrome Controls ======
    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e)
        => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Maximized)
        {
            RootFrameBorder.Margin = new Thickness(7);
            BtnMaximize.Content = "❐";
        }
        else
        {
            RootFrameBorder.Margin = new Thickness(0);
            BtnMaximize.Content = "□";
        }
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        _vm.Dispose();
    }

    // ====== Theme & Language & About ======
    private void ToggleTheme_Click(object sender, RoutedEventArgs e) => ThemeManager.ToggleTheme();
    private void ToggleLang_Click(object sender, RoutedEventArgs e) => Loc.Instance.ToggleLanguage();

    private void Github_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("https://github.com/SorakageMeiou/AudioCoverRemover")
            {
                UseShellExecute = true
            });
        }
        catch
        {
            // Ignore shell launch errors
        }
    }

    private void About_Click(object sender, RoutedEventArgs e)
    {
        var win = new AboutWindow { Owner = this };
        win.ShowDialog();
    }

    // ====== File & Folder Adding ======
    private async void AddFiles_Click(object sender, RoutedEventArgs e) => await PickAndAddFilesAsync();
    private async void AddFolder_Click(object sender, RoutedEventArgs e) => await PickAndAddFolderAsync();

    private async Task PickAndAddFilesAsync()
    {
        var exts = string.Join(";", AudioInspector.SupportedExtensions.Select(x => $"*{x}"));
        var dlg = new OpenFileDialog
        {
            Multiselect = true,
            Filter = $"Audio Files ({exts})|{exts}|All Files (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) == true)
            await _vm.AddPathsAsync(dlg.FileNames);
    }

    private async Task PickAndAddFolderAsync()
    {
        var dlg = new OpenFolderDialog();
        if (dlg.ShowDialog(this) == true)
            await _vm.AddPathsAsync([dlg.FolderName]);
    }

    private async void Rescan_Click(object sender, RoutedEventArgs e) => await _vm.RescanAsync();
    private void ClearList_Click(object sender, RoutedEventArgs e) => _vm.ClearAllTracks();

    // ====== Drag & Drop ======
    private void Window_PreviewDragEnter(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            DragOverlay.Visibility = Visibility.Visible;
            e.Effects = DragDropEffects.Copy;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
    }

    private void Window_PreviewDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_PreviewDragLeave(object sender, DragEventArgs e)
    {
        DragOverlay.Visibility = Visibility.Collapsed;
    }

    private async void Window_Drop(object sender, DragEventArgs e)
    {
        DragOverlay.Visibility = Visibility.Collapsed;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths && paths.Length > 0)
        {
            // If user drops a single image while in Embed mode, set it as EmbedImagePath
            if (_vm.IsModeEmbed && paths.Length == 1 && IsImageFile(paths[0]))
            {
                _vm.EmbedImagePath = paths[0];
                _vm.AppendLog($"[+] Selected embed cover image: {paths[0]}");
                return;
            }
            await _vm.AddPathsAsync(paths);
        }
    }

    private static bool IsImageFile(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return ext is ".jpg" or ".jpeg" or ".png" or ".bmp" or ".webp" or ".gif";
    }

    // ====== Keyboard Shortcuts ======
    private async void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is TextBox) return;

        var mods = Keyboard.Modifiers;
        if (mods == ModifierKeys.Control && e.Key == Key.O)
        {
            e.Handled = true;
            await PickAndAddFilesAsync();
        }
        else if (mods == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.O)
        {
            e.Handled = true;
            await PickAndAddFolderAsync();
        }
        else if (mods == ModifierKeys.Control && e.Key == Key.A)
        {
            e.Handled = true;
            _vm.SelectAllVisible();
        }
        else if (mods == ModifierKeys.Control && e.Key == Key.Enter)
        {
            e.Handled = true;
            await _vm.ExecuteBatchAsync();
        }
        else if (mods == ModifierKeys.None && e.Key == Key.Space)
        {
            e.Handled = true;
            _vm.TogglePlaySelected();
        }
        else if (mods == ModifierKeys.None && e.Key == Key.Delete && _vm.IsIdle)
        {
            var selected = TrackListView.SelectedItems.Cast<AudioTrackItemViewModel>().ToList();
            if (selected.Count > 0)
            {
                e.Handled = true;
                _vm.RemoveTracks(selected);
            }
        }
    }

    // ====== Parameter Browsers ======
    private void BrowseEmbedImage_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "Image Files (*.jpg;*.jpeg;*.png;*.webp;*.bmp)|*.jpg;*.jpeg;*.png;*.webp;*.bmp|All Files (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) == true)
            _vm.EmbedImagePath = dlg.FileName;
    }

    private void BrowseExportDir_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog();
        if (dlg.ShowDialog(this) == true)
            _vm.ExportDirectory = dlg.FolderName;
    }

    private void BrowseOutputDir_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog();
        if (dlg.ShowDialog(this) == true)
            _vm.OutputDirectory = dlg.FolderName;
    }

    // ====== Selection & Batch Execution ======
    private void SelectAll_Click(object sender, RoutedEventArgs e) => _vm.SelectAllVisible();
    private void SelectHasCover_Click(object sender, RoutedEventArgs e) => _vm.SelectHasCover();
    private void InvertSelection_Click(object sender, RoutedEventArgs e) => _vm.InvertSelection();

    private async void Execute_Click(object sender, RoutedEventArgs e) => await _vm.ExecuteBatchAsync();
    private void PauseResume_Click(object sender, RoutedEventArgs e) => _vm.TogglePause();
    private void Cancel_Click(object sender, RoutedEventArgs e) => _vm.CancelBatch();

    private async void RestoreBackups_Click(object sender, RoutedEventArgs e)
        => await _vm.RestoreBackupsAsync(_vm.Tracks.ToList());

    // ====== Inspector & Cover Actions ======
    private void CoverStage_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => OpenLightbox();

    private void OpenLightbox()
    {
        var cover = _vm.CurrentInspectedCover;
        var track = _vm.SelectedTrack;
        if (cover is null || track is null) return;

        var lightbox = new CoverLightboxWindow(cover, Path.GetFileNameWithoutExtension(track.FilePath))
        {
            Owner = this
        };
        lightbox.ShowDialog();
    }

    private void PrevCover_Click(object sender, RoutedEventArgs e) => _vm.PrevCover();
    private void NextCover_Click(object sender, RoutedEventArgs e) => _vm.NextCover();

    private void ExportSingleCover_Click(object sender, RoutedEventArgs e)
    {
        var cover = _vm.CurrentInspectedCover;
        var track = _vm.SelectedTrack;
        if (cover is null || track is null) return;

        var dlg = new SaveFileDialog
        {
            FileName = $"{Path.GetFileNameWithoutExtension(track.FilePath)}_cover{cover.FileExtension}",
            Filter = $"Image (*{cover.FileExtension})|*{cover.FileExtension}|All files (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) == true)
        {
            File.WriteAllBytes(dlg.FileName, cover.Data);
            _vm.AppendLog($"[✓] Exported cover to {dlg.FileName}");
        }
    }

    private void CopySingleCover_Click(object sender, RoutedEventArgs e)
    {
        var cover = _vm.CurrentInspectedCover;
        if (cover is null) return;
        var bmp = FormatHelper.LoadBitmapFromBytes(cover.Data);
        if (bmp is not null)
        {
            Clipboard.SetImage(bmp);
            _vm.AppendLog("[✓] Copied cover image to clipboard.");
        }
    }

    private async void RemoveSingleCover_Click(object sender, RoutedEventArgs e)
    {
        var cover = _vm.CurrentInspectedCover;
        var track = _vm.SelectedTrack;
        if (cover is null || track is null) return;
        await _vm.RemoveSingleTrackCoverAsync(track, cover.Index);
    }

    // ====== Audio Player ======
    private void TogglePlay_Click(object sender, RoutedEventArgs e) => _vm.TogglePlaySelected();
    private void PlayerSlider_MouseDown(object sender, MouseButtonEventArgs e) => _vm.IsPlayerDragging = true;
    private void PlayerSlider_MouseUp(object sender, MouseButtonEventArgs e) => _vm.IsPlayerDragging = false;

    private void TrackListView_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_vm.SelectedTrack is not null)
            _vm.TogglePlaySelected();
    }

    // ====== Context Menu Actions ======
    private void CtxInspect_Click(object sender, RoutedEventArgs e) => OpenLightbox();
    private void CtxPlay_Click(object sender, RoutedEventArgs e) => _vm.TogglePlaySelected();

    private async void CtxRemoveCover_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.SelectedTrack is not null && _vm.SelectedTrack.CoverCount > 0)
            await _vm.RemoveSingleTrackCoverAsync(_vm.SelectedTrack, 0);
    }

    private void CtxExportCover_Click(object sender, RoutedEventArgs e) => ExportSingleCover_Click(sender, e);

    private async void CtxRestoreBak_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.SelectedTrack is not null)
            await _vm.RestoreBackupsAsync([_vm.SelectedTrack]);
    }

    private void CtxOpenFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.SelectedTrack is null || !File.Exists(_vm.SelectedTrack.FilePath)) return;
        Process.Start("explorer.exe", $"/select,\"{_vm.SelectedTrack.FilePath}\"");
    }

    private void CtxRemoveRow_Click(object sender, RoutedEventArgs e)
    {
        var selected = TrackListView.SelectedItems.Cast<AudioTrackItemViewModel>().ToList();
        _vm.RemoveTracks(selected);
    }

    // ====== Log & Report Exports ======
    private async void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { FileName = "audio_cover_report.csv", Filter = "CSV (*.csv)|*.csv" };
        if (dlg.ShowDialog(this) == true)
        {
            await ReportExporter.ExportCsvAsync(dlg.FileName, _vm.Tracks.Select(t => t.Entry));
            _vm.AppendLog($"[✓] Exported CSV report: {dlg.FileName}");
        }
    }

    private async void ExportJson_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { FileName = "audio_cover_report.json", Filter = "JSON (*.json)|*.json" };
        if (dlg.ShowDialog(this) == true)
        {
            await ReportExporter.ExportJsonAsync(dlg.FileName, _vm.Tracks.Select(t => t.Entry));
            _vm.AppendLog($"[✓] Exported JSON report: {dlg.FileName}");
        }
    }

    private async void ExportLog_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog { FileName = "execution_log.txt", Filter = "Text Log (*.txt)|*.txt" };
        if (dlg.ShowDialog(this) == true)
        {
            await ReportExporter.ExportTextLogAsync(dlg.FileName, _vm.LogEntries);
            _vm.AppendLog($"[✓] Exported execution log: {dlg.FileName}");
        }
    }

    private void ClearLog_Click(object sender, RoutedEventArgs e) => _vm.LogEntries.Clear();
}
