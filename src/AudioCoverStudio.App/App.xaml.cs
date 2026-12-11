using System.IO;
using System.Windows;

namespace AudioCoverStudio.App;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        string? capturePath = null;
        var initialPaths = new List<string>();

        for (int i = 0; i < e.Args.Length; i++)
        {
            if (string.Equals(e.Args[i], "--capture", StringComparison.OrdinalIgnoreCase) && i + 1 < e.Args.Length)
            {
                capturePath = e.Args[++i];
                continue;
            }
            if (!string.IsNullOrWhiteSpace(e.Args[i]) && (File.Exists(e.Args[i]) || Directory.Exists(e.Args[i])))
            {
                initialPaths.Add(e.Args[i]);
            }
        }

        var window = new MainWindow();
        MainWindow = window;
        window.Show();

        if (initialPaths.Count > 0)
        {
            await window.LoadInitialPathsAsync(initialPaths);
        }

        if (!string.IsNullOrWhiteSpace(capturePath))
        {
            await Task.Delay(350);
            window.CaptureToPng(capturePath);
            Shutdown();
        }
    }
}
