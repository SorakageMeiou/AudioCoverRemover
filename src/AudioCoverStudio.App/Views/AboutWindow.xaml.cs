using System.Diagnostics;
using System.Windows;
using System.Windows.Input;

namespace AudioCoverStudio.App.Views;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Close();
    }

    private void Backdrop_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => Close();
    private void Card_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => e.Handled = true;
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Github_Click(object sender, RoutedEventArgs e)
        => OpenUrl("https://github.com/SorakageMeiou/AudioCoverRemover");

    private void Wiki_Click(object sender, RoutedEventArgs e)
        => OpenUrl("https://github.com/SorakageMeiou/AudioCoverRemover/wiki");

    private static void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch
        {
            // Ignore shell launch errors
        }
    }
}
