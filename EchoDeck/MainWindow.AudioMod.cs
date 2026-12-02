using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using LibVLCSharp.Shared;

namespace EchoDeck;

public partial class MainWindow
{
    // ------------------------------------------------------------------ Audio Mod (live: speed, pitch, reverb ... on the playing song)

    /// <summary>One song playing through Audio Mod: the engine's stream, what LibVLC reads it with, and the media.</summary>
    private sealed class ModSession
    {
        public ModSession(string song, AudioModLiveStream stream, StreamMediaInput input, Media media)
        {
            Song = song;
            Stream = stream;
            Input = input;
            Media = media;
        }

        public string Song { get; }
        public AudioModLiveStream Stream { get; }
        public StreamMediaInput Input { get; }
        public Media Media { get; }

        public void Dispose()
        {
            try { Media.Dispose(); } catch { /* already gone */ }
            try { Input.Dispose(); } catch { /* already gone */ }
            try { Stream.Dispose(); } catch { /* already gone */ }
        }
    }

    private ModSession? _mod;             // the song playing through Audio Mod now
    private ModSession? _modStale;        // the one before it: let go of once the new song is really playing
    private bool _modOn;                  // Audio Mod is switched on (this song and, with "Stay on", the next ones)
    private AudioModSettings _modSettings = new();
    private string? _modPassFor;          // the next StartPlayback of this song is the switch-on itself
    private bool _modTouchedRate;
    private DispatcherTimer? _modRateTimer;

    private void QuickMod_Click(object sender, RoutedEventArgs e)
    {
        ClosePopup(QuickPopup, animate: false);
        OpenAudioMod();
    }

    private string? CurrentSongPath() =>
        _queueIndex >= 0 && _queueIndex < _queue.Count ? _queue[_queueIndex].FullPath : null;

    private bool ModAvailable(string? song) =>
        !_anon && _libVlc != null && song != null && File.Exists(song) && MediaTypes.IsAudio(song);

    private void OpenAudioMod()
    {
        if (_modalOpen) return;

        if (_anon)
        {
            TempoDialog.Show(this,
                "Audio Mod isn't available in Anonymous Mode: it reads the song with its own player, and Anonymous Mode only plays through its encrypted stream.",
                AppName, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string? song = CurrentSongPath();
        if (!_hasMedia || !ModAvailable(song))
        {
            TempoDialog.Show(this, "Audio Mod works on music files. Play a song, then open it again.",
                AppName, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _modalOpen = true;
        try
        {
            var start = _modOn ? _modSettings : AudioModSettings.FromJson(_cfg.AudioModJson);
            var window = new AudioModWindow(
                DisplayNames.Clean(Path.GetFileNameWithoutExtension(song!)),
                start, _modOn && _mod != null, _cfg.AudioModStayOn,
                (settings, on) => SetAudioMod(song!, settings, on),
                stayOn => _cfg.AudioModStayOn = stayOn,
                settings =>
                {
                    _cfg.AudioModJson = settings.ToJson();
                    _cfg.Save(notify: false);
                })
            { Owner = this };
            window.ShowDialog();
        }
        finally { _modalOpen = false; }
    }

    /// <summary>
    /// The window moved something (or switched Audio Mod on or off). Already running: the engine is told, and is heard within about a
    /// second (the stream only runs that far ahead, see <see cref="AudioModLiveStream.DefaultLeadMs"/>). Not yet: the song restarts through
    /// the engine at the same moment of the song. Switched off, the song keeps playing through the engine, which then changes nothing, so
    /// there is no restart and no gap (and switching on again is just as quick).
    /// </summary>
    private void SetAudioMod(string song, AudioModSettings settings, bool on)
    {
        _modSettings = settings.Clamp();
        _cfg.AudioModActive = on;   // saved when the window closes; with "Stay on" it decides whether Audio Mod comes back after a restart
        bool running = _mod != null && string.Equals(_mod.Song, song, StringComparison.OrdinalIgnoreCase);

        if (!on)
        {
            if (!_modOn) return;
            _modOn = false;
            _modRateTimer?.Stop();
            if (running)
            {
                _mod!.Stream.Engine.Configure(new AudioModSettings());
                ResetRateAfterMod(song);
                LogMod("off", _mod.Stream, force: true);
            }
            return;
        }

        _modOn = true;
        if (running)
        {
            _mod!.Stream.Engine.Configure(_modSettings);
            ScheduleModRate();
            LogMod("change", _mod.Stream, force: false);
            return;
        }

        if (_player is null) return;
        _modPassFor = song;
        StartPlayback(song, Math.Max(0, _player.Time), isMrl: false);
    }

    /// <summary>
    /// What was last used does not come back after Tempo is closed unless it is saved: a built-in preset or a .tempmod mod (with "Stay on" and
    /// Audio Mod switched on, it is then on again for the first song that can use it). Unsaved custom settings are forgotten here, so the
    /// window starts untouched. Called once, from the constructor (field initialisers across the partial files have no order).
    /// </summary>
    private void RestoreStayOnMod()
    {
        var last = AudioModSettings.FromJson(_cfg.AudioModJson);
        if (!TempModFile.IsSaved(last, TempModFile.LoadAll(AppPaths.ModsDir)))
        {
            _cfg.AudioModJson = "";
            _cfg.AudioModActive = false;
            return;
        }

        if (!_cfg.AudioModStayOn || !_cfg.AudioModActive) return;
        _modSettings = last;
        _modOn = true;
    }

    /// <summary>The "Audio mod…" button is only there for music: a video, Anonymous Mode or nothing playing hides it.</summary>
    private void UpdateModButton() =>
        QModButton.Visibility = _hasMedia && _currentIsAudio && ModAvailable(CurrentSongPath()) ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// Audio Mod is off for this song: the speed goes back to what it was before. LibVLC does not report a failed speed change, so the
    /// speed is read back shortly after; if it did not take, the song restarts at the same moment (a new start has the normal speed).
    /// </summary>
    private void ResetRateAfterMod(string song)
    {
        if (_player is null) return;
        try
        {
            object result = _player.SetRate((float)_cfg.DefaultSpeed);
            _modTouchedRate = false;
            AppLog.Event(AppLogLevel.Info, "audiomod.rate-reset", ("wanted", _cfg.DefaultSpeed.ToString("0.000", CultureInfo.InvariantCulture)),
                ("result", result), ("vlcRate", ReadPlayerRate()?.ToString("0.000", CultureInfo.InvariantCulture) ?? "unknown"));
        }
        catch (Exception ex)
        {
            AppLog.Write("Audio Mod", ex, "speed could not be reset");
        }

        var check = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        check.Tick += (_, _) =>
        {
            check.Stop();
            if (_player is null || _modOn || _mod is null) return;   // switched on again, or the song changed, meanwhile
            double? have = ReadPlayerRate();
            if (have is null || Math.Abs(have.Value - _cfg.DefaultSpeed) < 0.02) return;

            AppLog.Event(AppLogLevel.Info, "audiomod.rate-stuck", ("vlcRate", have.Value.ToString("0.000", CultureInfo.InvariantCulture)));
            _modPassFor = null;
            StartPlayback(song, Math.Max(0, _player.Time), isMrl: false);
        };
        check.Start();
    }

    private long _modLoggedAt;
    private long _modAskedAt;   // when the Audio Mod song was asked to play (NoteStartLatency resets _playAskedAt before the log line needs it)

    /// <summary>One line in tempo.log about Audio Mod (settings only, never a name or path): at most every 2 seconds unless forced.</summary>
    private void LogMod(string what, AudioModLiveStream stream, bool force)
    {
        long now = Environment.TickCount64;
        if (!force && now - _modLoggedAt < 2000) return;
        _modLoggedAt = now;
        var s = _modSettings;
        var (waits, timeouts) = stream.WaitCounts;
        var pitch = stream.Engine.PitchState;
        AppLog.Event(AppLogLevel.Info, "audiomod." + what,
            ("speed", s.SpeedPercent), ("pitch", s.PitchSemitones), ("reverb", s.ReverbOn ? s.Reverb : 0),
            ("aheadMs", stream.AheadMs?.ToString(CultureInfo.InvariantCulture) ?? "unknown"),
            ("waits", waits), ("timeouts", timeouts),
            ("pitchOn", pitch.Active), ("pitchMix", pitch.Mix.ToString("0.00", CultureInfo.InvariantCulture)),
            ("pitchRatio", pitch.Ratio.ToString("0.000", CultureInfo.InvariantCulture)),
            ("vlcRate", ReadPlayerRate()?.ToString("0.000", CultureInfo.InvariantCulture) ?? "unknown"));
    }

    /// <summary>The speed the player reports (null when it cannot be read). Looked up by name, so a different wrapper version cannot break the build.</summary>
    private double? ReadPlayerRate()
    {
        if (_player is null) return null;
        try
        {
            object? value = _player.GetType().GetProperty("Rate")?.GetValue(_player);
            if (value is float f) return f;
            if (value is double d) return d;
            return null;
        }
        catch (Exception ex)
        {
            AppLog.Write("Audio Mod", ex, "speed could not be read");
            return null;
        }
    }

    /// <summary>
    /// Called by StartPlayback first. When Audio Mod is on, the song is played from <see cref="AudioModLiveStream"/> instead of the file
    /// (returns true); otherwise any Audio Mod stream of the previous song is let go of and the normal start goes on (false).
    /// </summary>
    private bool TryStartWithMod(string path, long startMs, bool isMrl)
    {
        bool switchOn = string.Equals(_modPassFor, path, StringComparison.OrdinalIgnoreCase);
        _modPassFor = null;
        bool wants = _modOn && !isMrl && !_xfPlanned && ModAvailable(path) && (switchOn || _cfg.AudioModStayOn);

        if (!wants)
        {
            if (_mod != null)
            {
                DisposeLater(_modStale);
                _modStale = _mod;   // still being read until the new song really plays (DisposeStaleMod)
                _mod = null;
            }
            // another song, and "Stay on" is off: Audio Mod ends here. With "Stay on" the settings stay active through a video or any other
            // song it cannot touch, and come back with the next music file (saved as a .tempmod or not)
            if (_modOn && !switchOn && !_cfg.AudioModStayOn) _modOn = false;
            return false;
        }

        ModSession? session = null;
        try
        {
            var engine = new AudioModEngine(new NAudioFrameSource(path), _modSettings);
            var stream = new AudioModLiveStream(engine) { PlayerMs = startMs };   // the stream paces itself to the player from the first read
            var input = new StreamMediaInput(stream);
            var media = new Media(_libVlc!, input);
            session = new ModSession(path, stream, input, media);

            // a short read-ahead (the stream also holds itself to about a second ahead of the player): what the sliders do is heard within a
            // moment, not minutes later; 300 ms is LibVLC's own default for files, so a slow moment of the engine does not run the audio dry
            media.AddOption(":file-caching=300");
            media.AddOption(":network-caching=300");
            if (startMs > 0)
            {
                media.AddOption(":start-time=" + (startMs / 1000.0).ToString("0.000", CultureInfo.InvariantCulture));
                _pendingSeekMs = startMs;
            }
            else
            {
                _pendingSeekMs = null;
            }

            _hasMedia = true;
            _firstPlay = true;
            _lengthMs = 0;
            SeekBar.Progress = 0;
            WaveBar.Progress = 0;
            UpdateTransportEnabled();

            _playAskedAt = Environment.TickCount64;
            _modAskedAt = _playAskedAt;
            _xfAttemptKey = null;
            CancelCrossfade();
            _player!.Play(media);
            StartVolumeGuard();
            ApplyStereoMode(_player);

            DisposeLater(_modStale);
            _modStale = _mod;
            _mod = session;
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Write("Audio Mod", ex, "could not start for this song");
            DisposeLater(session);
            _modOn = false;
            Notify("Audio Mod couldn't start for this song, so it plays as it is.");
            return false;
        }
    }

    private static void DisposeLater(ModSession? session)
    {
        if (session != null) _ = Task.Run(session.Dispose);
    }

    private void DisposeStaleMod()
    {
        var stale = _modStale;
        _modStale = null;
        DisposeLater(stale);
    }

    /// <summary>Audio Mod's speed is LibVLC's own (its time stretch keeps the pitch); the pitch and the effects are the engine's.</summary>
    private void ApplyModRate()
    {
        if (_player is null || _mod is null || !_modOn) return;
        try
        {
            double wanted = _modSettings.Clamp().SpeedPercent / 100.0;
            object result = _player.SetRate((float)wanted);
            _modTouchedRate = true;
            AppLog.Event(AppLogLevel.Info, "audiomod.rate-set", ("wanted", wanted.ToString("0.000", CultureInfo.InvariantCulture)),
                ("result", result), ("vlcRate", ReadPlayerRate()?.ToString("0.000", CultureInfo.InvariantCulture) ?? "unknown"));
        }
        catch (Exception ex)
        {
            AppLog.Write("Audio Mod", ex, "speed could not be set");
        }
    }

    /// <summary>Dragging the speed slider changes it many times a second: the speed is set once the slider rests for a moment.</summary>
    private void ScheduleModRate()
    {
        if (_modRateTimer == null)
        {
            _modRateTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            _modRateTimer.Tick += (_, _) =>
            {
                _modRateTimer.Stop();
                ApplyModRate();
            };
        }
        _modRateTimer.Stop();
        _modRateTimer.Start();
    }
}
