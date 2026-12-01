using System.Text.Json;
using System.Text.Json.Serialization;

namespace EchoDeck;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ThemeMode { Dark, Light, System, Midnight, Amoled /* retired */, LiquidGlass /* retired */ }   // the retired ones are only kept so an old settings.json still loads: they become Dark

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum LoopMode { Off, One, All }

/// <summary>
/// User preferences, stored as JSON in %LOCALAPPDATA%\Tempo\settings.json.
/// Nothing about what was watched or played is ever stored here (no history, no resume positions).
/// </summary>
public sealed class AppSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static AppSettings Current { get; private set; } = new();

    /// <summary>Raised after a setting changed and was saved, so the player can apply it live.</summary>
    public static event Action? Changed;

    // ---- first run / look
    public bool OnboardingDone { get; set; }
    public ThemeMode Theme { get; set; } = ThemeMode.Dark;
    public int AccentIndex { get; set; }                 // 0 = Sky (light blue)
    public string MediaFolder { get; set; } = "";
    public List<string> MusicFolders { get; set; } = new();
    public List<string> VideoFolders { get; set; } = new();

    // ---- interface / privacy
    public bool ShowSidebarAtStart { get; set; }
    public bool LibraryGrid { get; set; } = true;
    public string StartPage { get; set; } = "Recent";     // Recent, Home or Blank
    public bool RememberRecent { get; set; } = true;
    public bool AnonymousExitOnMinimize { get; set; } = true;
    public bool AnonymousDeleteOriginals { get; set; }
    public bool AnonymousPasscodeBox { get; set; } = true;   // a box with one dot per digit appears in the middle of Tempo while the passcode is typed
    public bool AnonymousVideoThumbnails { get; set; }   // off: vault videos get no preview picture (Windows' thumbnail cache would keep a copy)

    // ---- playback
    public bool AutoAdvance { get; set; } = true;
    public bool SmartQueue { get; set; } = true;          // a single opened file also queues the rest of its series (Episode 1 to 7) from its folder
    public LoopMode Loop { get; set; } = LoopMode.Off;
    public double DefaultSpeed { get; set; } = 1.0;
    public int SkipSeconds { get; set; } = 10;
    public int Volume { get; set; } = 80;

    // ---- video
    public bool StartFullscreen { get; set; }
    public bool KeepAwake { get; set; } = true;
    public double Hue { get; set; }                      // -180 .. 180 (0 = unchanged)
    public double Brightness { get; set; } = 1.0;        // 0 .. 2
    public double Contrast { get; set; } = 1.0;         // 0 .. 2
    public double Saturation { get; set; } = 1.0;        // 0 .. 3
    public double Gamma { get; set; } = 1.0;             // 0.1 .. 4
    public string AspectRatio { get; set; } = "Default";

    // ---- subtitles (size applies on next launch)
    public bool SubtitlesOnByDefault { get; set; } = true;
    public int SubtitleSize { get; set; } = 1;           // 0 small, 1 normal, 2 large, 3 larger

    // ---- performance / network / recording (cache + decoding apply on next launch)
    public bool HardwareDecoding { get; set; } = true;
    public int NetworkCachingMs { get; set; } = 1000;
    public string SnapshotFolder { get; set; } = "";
    public bool Shuffle { get; set; }
    public string HardwareMode { get; set; } = "auto";   // auto, d3d11, dxva2 (used while HardwareDecoding is on)

    // ---- interface additions
    public int VisualizerStyle { get; set; }              // music view: 0 ripples, 1 radial bars, 2 wave ring
    public bool TaskbarControls { get; set; } = true;     // taskbar thumbnail buttons + progress on the taskbar icon

    // ---- system-wide keys
    public string MiniDock { get; set; } = "right";        // small player docks to the "left" or "right" while browsing
    public bool SmoothResize { get; set; } = true;          // the video area slides when the side bar / queue opens (otherwise one quick step)
    public double VisualizerIntensity { get; set; } = 1.0;   // how tall / bold the visualiser moves (0.4 - 2.0)
    public double VisualizerSensitivity { get; set; } = 1.0; // how strongly it reacts to the song (0.4 - 2.5)
    public string LyricsEngine { get; set; } = "local";      // "local" (whisper.cpp on this PC) or "cloud" (OpenAI-compatible service)
    public string CloudEndpoint { get; set; } = "https://api.openai.com/v1";
    public string CloudModel { get; set; } = "whisper-1";
    public string CloudKeyProtected { get; set; } = "";      // API key, encrypted with Windows DPAPI for this user
    public bool RememberPosition { get; set; } = true;    // offer to continue a video where it was left off
    public bool GlobalMediaKeys { get; set; } = true;     // Play/Pause, Next, Previous, Stop keys work with Tempo in the background
    public bool GlobalVolumeKeys { get; set; }            // volume keys change Tempo's volume instead of the system volume

    // ---- lyrics
    public int LyricsOffsetMs { get; set; }                // timing of every song's lyrics (positive = later); each song can add its own nudge
    public bool CleanTitles { get; set; } = true;          // show tidy song names (no site names or quality tags); files are never renamed
    public bool CoverFromYouTube { get; set; } = true;    // part of "find missing covers": the song's YouTube thumbnail as a last resort (remixes, new uploads)
    public bool FetchCoversOnline { get; set; }           // look up missing covers at MusicBrainz / Cover Art Archive (sends artist and title)
    public bool DiscordPresence { get; set; }             // show the playing song as a Discord status (needs the application ID below)
    public string DiscordClientId { get; set; } = "";      // application ID from discord.com/developers
    public string DiscordDetailsText { get; set; } = "Playing: {title}";
    public string DiscordStateText { get; set; } = "by {artist}";
    public bool CrossfadeEnabled { get; set; }            // overlap and fade songs into each other (audio only)
    public int CrossfadeSeconds { get; set; } = 6;        // length of the crossfade, 1-12 seconds
    public bool MiniVideoWhileDragging { get; set; } = true;   // the mini player's picture keeps playing while the card is dragged (off: blank until it is docked)
    public int StereoMode { get; set; }                   // 0 normal, 1 mono, 2 reverse stereo, 3 left only, 4 right only, 5 Dolby surround
    public int SoundSpace { get; set; }                   // 0 off, 1 wide stereo, 2 room (3D), 3 wide + room (needs a restart)
    public bool AudioModStayOn { get; set; }               // Audio Mod stays on for the songs that follow
    public string AudioModJson { get; set; } = "";         // the last Audio Mod settings (speed, pitch, reverb ...), as JSON
    public bool AudioModActive { get; set; }               // Audio Mod was switched on when it was last used (with "Stay on", it comes back after a restart)
    public bool NormalizeVolume { get; set; }             // even out loud and quiet songs (needs a restart)
    public bool GaplessEnabled { get; set; }              // start the next song just before the end so there is no silence between songs
    public int MotionMode { get; set; } = 1;              // moving background: 0 automatic (still when Windows animations are off), 1 always moving, 2 always still
    public bool LyricsBounce { get; set; }       // Apple Music style: the sung line springs up, the lines around it settle with a stretchy lag
    public bool LyricsWordByWord { get; set; }            // light up the sung line word by word (off: the whole line is highlighted)
    public bool HideInterface { get; set; }               // hide the title bar, side bar and controls while playing (H, or the right-click menu)
    public bool AutoLoadLyrics { get; set; } = true;      // lyrics from the hidden Tempo lyrics folder (or an .lrc / .txt next to the song)
    public bool LyricsOpen { get; set; }                  // lyrics panel is open in the music view
    public bool SaveGeneratedLyrics { get; set; } = true; // keep AI-generated lyrics in the hidden Tempo lyrics folder
    public string WhisperExePath { get; set; } = "";      // whisper.cpp command line program (whisper-cli.exe)
    public string WhisperModelPath { get; set; } = "";    // ggml model, for example ggml-base.en.bin
    public string WhisperLanguage { get; set; } = "auto"; // auto, en, es, fr ...

    /// <summary>Library locations: seeded from the single folder chosen earlier, or the Windows Music / Videos folders.</summary>
    public void EnsureFolders()
    {
        MusicFolders = MusicFolders.Where(f => !string.IsNullOrWhiteSpace(f)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        VideoFolders = VideoFolders.Where(f => !string.IsNullOrWhiteSpace(f)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        if (MusicFolders.Count == 0)
        {
            if (!string.IsNullOrWhiteSpace(MediaFolder) && Directory.Exists(MediaFolder)) MusicFolders.Add(MediaFolder);
            MusicFolders.Add(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic));
        }
        if (VideoFolders.Count == 0)
        {
            if (!string.IsNullOrWhiteSpace(MediaFolder) && Directory.Exists(MediaFolder)) VideoFolders.Add(MediaFolder);
            VideoFolders.Add(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos));
        }
        MusicFolders = MusicFolders.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        VideoFolders = VideoFolders.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static string FilePath => Path.Combine(AppPaths.DataDir, "settings.json");

    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath))
                Current = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
            if (Current.Theme is ThemeMode.LiquidGlass or ThemeMode.Amoled) Current.Theme = ThemeMode.Dark;   // the Liquid Glass and AMOLED themes were removed
        }
        catch
        {
            Current = new AppSettings();
        }
        Current.EnsureFolders();
    }

    /// <summary>Saves to disk (best effort) and notifies listeners.</summary>
    public void Save(bool notify = true)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.DataDir);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, JsonOptions));
            File.Move(tmp, FilePath, overwrite: true);
        }
        catch (Exception ex)
        {
            // settings are a convenience; never crash over them, but leave a trace
            AppLog.Event(AppLogLevel.Warning, "settings.save-failed", ("exception", ex.GetType().Name), ("message", ex.Message));
        }

        if (notify) Changed?.Invoke();
    }
}
