using System.Windows.Media;
using System.Windows.Threading;

namespace AudioCoverStudio.App.Services;

public sealed class AudioPreviewPlayer : IDisposable
{
    private readonly MediaPlayer _player = new();
    private readonly DispatcherTimer _timer;
    private bool _isPlaying;

    public event Action? StateChanged;

    public string? CurrentFilePath { get; private set; }
    public bool IsPlaying => _isPlaying;
    public TimeSpan Position => _player.Position;
    public TimeSpan Duration => _player.NaturalDuration.HasTimeSpan ? _player.NaturalDuration.TimeSpan : TimeSpan.Zero;

    public double Volume
    {
        get => _player.Volume;
        set => _player.Volume = Math.Clamp(value, 0, 1);
    }

    public AudioPreviewPlayer()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _timer.Tick += (_, _) => StateChanged?.Invoke();

        _player.Volume = 0.75;
        _player.MediaEnded += (_, _) =>
        {
            _isPlaying = false;
            _player.Position = TimeSpan.Zero;
            _timer.Stop();
            StateChanged?.Invoke();
        };
        _player.MediaFailed += (_, _) =>
        {
            _isPlaying = false;
            _timer.Stop();
            StateChanged?.Invoke();
        };
        _player.MediaOpened += (_, _) => StateChanged?.Invoke();
    }

    public void TogglePlay(string filePath)
    {
        if (string.Equals(CurrentFilePath, filePath, StringComparison.OrdinalIgnoreCase))
        {
            if (_isPlaying)
                Pause();
            else
                Resume();
            return;
        }

        Play(filePath);
    }

    public void Play(string filePath)
    {
        try
        {
            _player.Stop();
            CurrentFilePath = filePath;
            _player.Open(new Uri(filePath));
            _player.Play();
            _isPlaying = true;
            _timer.Start();
            StateChanged?.Invoke();
        }
        catch
        {
            _isPlaying = false;
            _timer.Stop();
            StateChanged?.Invoke();
        }
    }

    public void Pause()
    {
        _player.Pause();
        _isPlaying = false;
        _timer.Stop();
        StateChanged?.Invoke();
    }

    public void Resume()
    {
        _player.Play();
        _isPlaying = true;
        _timer.Start();
        StateChanged?.Invoke();
    }

    public void Stop()
    {
        _player.Stop();
        _player.Close();
        _isPlaying = false;
        CurrentFilePath = null;
        _timer.Stop();
        StateChanged?.Invoke();
    }

    public void SeekSeconds(double seconds)
    {
        if (!_player.NaturalDuration.HasTimeSpan) return;
        var clamped = Math.Clamp(seconds, 0, _player.NaturalDuration.TimeSpan.TotalSeconds);
        _player.Position = TimeSpan.FromSeconds(clamped);
        StateChanged?.Invoke();
    }

    public void Dispose()
    {
        _timer.Stop();
        _player.Close();
    }
}
