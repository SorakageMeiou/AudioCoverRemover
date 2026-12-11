using System.IO;
using System.Windows;
using System.Windows.Input;
using AudioCoverStudio.App.Localization;
using AudioCoverStudio.App.Utils;
using AudioCoverStudio.Core.Models;
using Microsoft.Win32;

namespace AudioCoverStudio.App.Views;

public partial class CoverLightboxWindow : Window
{
    private readonly CoverArtInfo _cover;
    private readonly string _suggestedName;

    public CoverLightboxWindow(CoverArtInfo cover, string trackStem)
    {
        InitializeComponent();
        _cover = cover;
        _suggestedName = $"{trackStem}_cover{_cover.FileExtension}";

        HeaderTitle.Text = $"{_cover.PictureType.ToString().ToUpperInvariant()}  ·  {_cover.ResolutionText}";
        MetaText.Text = $"{_cover.MimeType}  ·  {FormatHelper.FormatBytes(_cover.SizeBytes)}  ·  SHA256 #{_cover.Sha256Short}";
        PreviewImage.Source = FormatHelper.LoadBitmapFromBytes(_cover.Data);

        BtnCopy.Content = Loc.Instance["CopyImage"];
        BtnSave.Content = Loc.Instance["ExportThis"];
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Close();
    }

    private void Backdrop_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => Close();
    private void Card_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => e.Handled = true;
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        var bmp = FormatHelper.LoadBitmapFromBytes(_cover.Data);
        if (bmp is not null)
            Clipboard.SetImage(bmp);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            FileName = _suggestedName,
            Filter = $"Image (*{_cover.FileExtension})|*{_cover.FileExtension}|All files (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) == true)
            File.WriteAllBytes(dlg.FileName, _cover.Data);
    }
}
