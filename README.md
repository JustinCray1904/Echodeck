<p align="center"><img src="EchoDeck/Assets/logo.svg" width="128" alt="Tempo"></p>

# Tempo

A modern Windows media player for video and music, built on LibVLC (WPF, .NET 8), with a private encrypted space called **Anonymous Mode**. The interface follows the community *VLC Redesign*, with a light-blue accent.

## Branding

`EchoDeck/Assets/`: `app.ico` (the program and installer icon, flat so it stays readable at 16 px), `logo.png` (the glossy logo on the splash, tour and About page), and the scalable vectors `logo.svg` (the icon) and `logo-mark.svg` (the mark alone). The faint watermark in empty places is the same mark as a WPF geometry (`TempoMark` in `Icons.xaml`), so it is sharp at any size.

## Get a build x
Push to GitHub: the **Build Tempo** workflow publishes a self-contained x64 app and compiles the Inno Setup installer. Download `Tempo-Setup-<version>.exe` from the run's **Artifacts**. Tag a commit `v2.0.1` to also attach a portable zip to a GitHub Release.

## Features
- Music page with Songs / Albums / Artists (read from file tags), Videos page, several library folders (Settings > Library), tick-box multi-select, equaliser with presets
- Recent page (first page by default), Home / Videos / Music browsing with four-per-row thumbnail tiles, hover play and ··· menus, playlists (create, rename, cover, shuffle, repeat, sort, search) and a queue panel (Q / P)
- Video mini-player while browsing, floating auto-hiding control bar in fullscreen, volume popup + on-screen indicators, rounded video corners
- Library-first layout from the Figma file: labelled nav, thumbnail grid / list, mini player, docked quick-settings panel (Video / Audio / Subtitles)
- Waveform seek bar for music, VLC-style wedge volume bar, shuffle + repeat, right-click menu
- Control bar with blue action bundles, blue seek and volume bars, audio/subtitle/settings buttons, play pill
- Dark, Light and System themes, 9 accent colours (default: Sky light blue)
- File browser + queue side panel, music view, subtitles, picture adjustments, speed, repeat
- First-run onboarding: media folder, theme, control tour, Anonymous Mode passcode, shortcuts
- Full Settings window; separate Anonymous Mode settings (import files or a whole folder, passcode, security)
- **Fast library scans**: song tags are read straight from the files (TagLib, in parallel) and cached in `%LOCALAPPDATA%\Tempo\library-cache.json`. The Music and Videos pages open instantly from the cache, a loading bar shows progress, and only new or changed files are read on later launches. An interrupted scan resumes where it stopped.
- **Anonymous Mode**: hold `Ctrl` and type your passcode (4-8 digits), or use the menu. A "going dark" animation plays, the UI turns violet-dark, and the encrypted library opens. `Esc` leaves instantly.

## Anonymous Mode
The lock icon in the title bar shows that the mode is on and holds **Import files / Import folder / Restore selected / Anonymous settings / Exit**. Recent, Home, Videos, Music, Playlists and the queue work as usual but show only vault files (normal files are never shown, and vault files never appear in normal mode).
- Song / video details (title, artist, album, genre, length) are read at import and stored in the encrypted file header; Home shows virtual folders built from each file's original folder.
- Playlists are kept in `vault.db` (AES-GCM, key derived from the master key). Thumbnails are small encrypted sidecar files (`.svt`): song covers are read from the tags by Tempo itself; video preview frames would have to come from Windows (which caches them in plaintext), so they are off unless you switch on "Preview pictures for videos" in the Anonymous settings.
- "Recent" in Anonymous Mode lives in memory only and is wiped on exit. Files imported by earlier builds have no stored details (shown as Unknown artist / album); import them again to add them.

## Lyrics, keys and Windows integration
- **Lyrics**: the Lyrics button in the music view loads the song's lyrics from the hidden `%LOCALAPPDATA%\Tempo\Lyrics` folder (or, for older files, a `.lrc` / `.txt` with the song's exact name next to it). New lyrics are never written into your music folders. The line being sung glows and the list glides to it; double-click a line to jump there. **Edit** opens the editor: paste text, press *Stamp line* (Ctrl+Enter) as each line starts, nudge all times, save.
- **AI lyrics** (optional, offline): put whisper.cpp's `whisper-cli.exe` and a `ggml-*.bin` model in `%LOCALAPPDATA%\Tempo\whisper` (or choose them in Settings > Lyrics), then *Generate with AI*. Nothing leaves the PC. Not available in Anonymous Mode.
- **System-wide keys**: the keyboard's media keys (and Ctrl+Alt+Space / arrows) control Tempo while it is minimised. Volume keys can optionally control Tempo's volume.
- **Taskbar**: Previous / Play-Pause / Next in the taskbar preview and progress on the taskbar icon (off in Anonymous Mode).
- **Default player**: Settings > General > "Open media files with Tempo" registers the common formats for the current user.
- **Shortcuts**: C crops the video (Default, 16:10, 16:9, 4:3 ...), volume goes up to 200 %, B shows / hides the side bar next to the player (the pages keep theirs), A cycles the audio track.

## Look and layout
- **Themes**: Dark, Light, System, plus **Midnight**. While a song plays, the side bar, queue and bottom bar become dark glass in the cover's hue, and their text, hover, selection and icon colours adapt to the cover so they stay readable.
- **Visualiser**: Ripples, Radial bars or Wave ring, with *intensity* and *sensitivity* sliders in Settings > Interface. The whole visualiser always fits: the cover, rings and title scale down together in a small window.
- **Small player**: drag it by its grip or title; it snaps to the left (inside the side bar) or the right and remembers which. Previous / Next appear over its video on hover. It has no right-click menu.
- **Panels** (side bar, queue / playlists) slide the video area open and shut. For the instant the video's native window is resized it is covered by a curtain, so no flash, squeeze or black strip shows; key-mashing is ignored while a panel is moving. *Settings > Interface > Smooth panel resizing* turns the slide off (the layout then changes in one step with a fade).
- **Popups** (volume, video / audio / subtitles) open above their own button and clear of the control bar, at a fixed size, and slide + fade both ways.

## Lyrics generation
- **Download Whisper for me** (Settings > Lyrics): choose a model with its speed and accuracy shown, and Tempo fetches it plus the whisper.cpp program.
- **Cloud (optional)**: any OpenAI-compatible service (OpenAI, Groq ...). Off by default; the song's audio is uploaded only when you press Generate, and the API key is stored encrypted for your Windows account.
- **Batch**: tick songs, More > Generate lyrics. It runs in the background at low priority; a card in the side bar shows "Song n of N" and progress, and each result is saved in the hidden lyrics folder. **More > Find lyrics online** does the same for all ticked songs using lrclib.net (only title, artist, album and length are sent).

## Crossfade and gapless (Settings > Audio > Between songs)
- **Crossfade between songs**: the end of a song fades out while the next fades in (equal-power curves, 2-12 s). **Gapless playback**: the next song starts just before the current one ends, so there is no silence; Tempo learns how long a song takes to start on your PC and starts it that much early. Crossfade wins when both are on. Both are off by default, songs only (never videos, repeat-one or Anonymous Mode). Two LibVLC players are used, because LibVLC plays one song per player; seeking, pausing or skipping during the overlap ends it at once.

## Smarter covers and lyrics
- **Names are cleaned first**: "Official Music Video", "Visualizer", "Lyric Video", "HD", "Audio", hashtags, track numbers and "- Topic" are removed (also when not in brackets), and the same clean name is shown and searched for.
- **Cross-checked online** (`SongResolver.cs`): Deezer and iTunes are asked at the same time and each result is scored against the file (every title word must be in the file's name, the artist must match, the length must be close, karaoke / tribute / remix versions are punished). The winner gives the real artist and title and the cover; if nothing matches, the tidy local name is used.
- **Covers**: cover from the match, then the album (iTunes), then MusicBrainz. "No cover" is remembered for 2 days, and only when a catalogue really answered (being offline is never remembered).
- **Lyrics**: matched on the verified name, and of the matching uploads the one whose length is closest to the song wins.

## Smart queue, queue drag and drop, Anonymous folders, bouncy lyrics
- **Smart queue** (Settings > Playback): open one episode (from Explorer, a drop, or a double-click in the library) and the whole series is queued in order, season after season, including seasons in folders next to each other (`Season 1`, `Season 2`). Matched by file name; quality tags and release groups are ignored. `SmartQueue.cs`.
- **Queue panel**: drop files or folders from Explorer onto it, and drag its items to reorder them.
- **Anonymous Mode**: the Videos page and the Music songs list are grouped by the folders the items came from; the selection bar has a **Restore** button; folders have "Restore this folder".
- **Bouncy lyrics** (Settings > Lyrics): the sung line springs up, the lines around it settle with a stretchy delay.
- **Covers**: YouTube thumbnails as a last resort and for unofficial remixes (Settings > Covers). Right click the cover in the music view: "This cover is wrong - find another" forgets it, never picks that picture again and takes the next best match. MusicBrainz results must now be credited to the song's artist.
- **Crossfade needs DirectSound**: with crossfade switched on, Tempo starts LibVLC with `--aout=directsound,any`, because the default WASAPI output gives all players one shared volume (restart Tempo after switching crossfade on).
- **Vault safety**: before a "delete originals" import destroys the original, the encrypted copy is read back in full and its SHA-256 must equal the original's; unfinished `.part` files are cleaned up at the next start; a restore is written to `.part` and renamed only when complete.
- **Playback rules** live in `PlaybackCoordinator.cs` (stop vs start, crossfade timing) and `OperationScope` (stale background results); `PlaybackCoordinatorTests` replays the races without a window.

## Handled problems
Things Tempo recovers from by itself (an unusable Whisper model, a blocked registry write, a visualiser hiccup, a damaged vault playlist file) are written to `%LOCALAPPDATA%\Tempo\tempo.log`. Anything about the vault is logged by the kind of exception only, never its message, so no file name or path is ever written down. `crash.log` stays reserved for real crashes.

## Continue where you left off
Videos remember how far you watched (`%LOCALAPPDATA%\Tempo\resume.json`, saved when you switch, stop or close, and every 15 s). Playing the same file again shows a small "Continue from 12:34?" card just above the control bar with **Continue** / **Start over**; it fades away on its own after 12 seconds. Videos watched to the end, clips under 90 s and music are not remembered, and nothing is ever stored in Anonymous Mode. Turn it off in Settings > Playback.

## First launch
A fresh install (the installer drops `fresh-install.flag`) shows the logo splash and then the onboarding tour. To see it again by hand, delete `%LOCALAPPDATA%\Tempo\settings.json` (never `vault.key`), or tick everything when uninstalling.

## Installing and uninstalling
`Tempo-Setup-<version>.exe` has Tempo's own pictures (drawn from the logo by `installer/make-wizard-images.py`) and closes Tempo first if it is open.
**Uninstall** (Start menu, or Windows Settings > Apps) closes Tempo if it is open, then asks what else to delete, with one tick box for each:

| Tick box | What it deletes |
|---|---|
| Anonymous Mode files | the encrypted vault, `%USERPROFILE%\.EchoDeckVault` |
| Encryption key and passcode | `vault.key` and `pin.dat` (also the copies the earlier EchoDeck builds left behind) |
| Settings and everything else | the rest of `%LOCALAPPDATA%\Tempo` (settings, playlists, history, covers, lyrics, caches, the log) and the earlier builds' data folders |

Nothing is ticked by default, so by default an uninstall keeps your data and a later install finds it again. **Select all** gives a clean slate:
the next install shows the welcome tour as on a brand-new PC. Deleting the key while keeping the vault files is allowed after a warning, but
those files can then never be opened. A silent uninstall (`/SILENT`, `/VERYSILENT`) asks nothing and deletes no data.

## Anonymous Mode security model
- Files are encrypted with AES-256-GCM under per-file keys, stored under random names in `%USERPROFILE%\.EchoDeckVault`; original names are encrypted too.
- The master key is wrapped with Windows DPAPI for your account and lives in `%LOCALAPPDATA%\Tempo\vault.key`, outside the vault folder.
- Playback is decrypted in memory (custom LibVLC media input); nothing is written to disk. No history, resume positions, or snapshots in Anonymous Mode.
- Deleting overwrites the file with random data before removal.
- The passcode only gates the UI (salted PBKDF2 hash, DPAPI-wrapped). It is not the encryption key.
- Data from the older "EchoDeck" and "Deefxult Media Player" builds (`%LOCALAPPDATA%\EchoDeck`, `.SecureVideoVault`, `DeefxultMediaPlayer\vault.key`) is copied over automatically on first launch (never moved or deleted). The vault folder keeps its name, `.EchoDeckVault`.

## Size
The publish step produces a ReadyToRun (fast-starting) self-contained app plus a trimmed `libvlc\win-x64` folder (Qt GUI, Lua, stream-out, locales and encoders removed, see `TrimLibVlc` in `EchoDeck/EchoDeck.csproj`). Opt out with `-p:TrimLibVlc=false`.

## LibVLC native architecture
The project is pinned to `win-x64`. The workflow verifies `libvlc\win-x64\libvlc.dll` exists and is an x64 binary, and at runtime `App.xaml.cs` locates the natives explicitly and shows a clear message if they are missing.

## Global key hook (optional)
Ctrl+passcode and Esc use WPF input by default. If they stop working after clicking the video, build with `-p:EnableGlobalKeyHook=true`. The hook callback only queues one dispatcher item and returns, so Windows never times it out. Signed builds avoid antivirus false positives.

## Build and test from a fresh clone
Needs Windows and the .NET 8 SDK (no other setup; there is no database or service to start).
```
dotnet restore EchoDeck/EchoDeck.csproj
dotnet build   EchoDeck/EchoDeck.csproj -c Release
dotnet test    EchoDeck.Tests/EchoDeck.Tests.csproj -c Release
```
No .NET installed? With Docker Desktop in Windows-containers mode, `docker compose run --rm tests` does the same in a clean container.
GitHub runs the tests on every push (`test.yml`, `build.yml`), checks formatting (`format-check.yml`) and package advisories
(`audit.yml`). See [CONTRIBUTING.md](CONTRIBUTING.md) for how to work on Tempo and [CHANGELOG.md](CHANGELOG.md) for what changed.

## Build locally
```
dotnet publish EchoDeck/EchoDeck.csproj -c Release -r win-x64 -o publish
iscc /DSourceDir=%CD%\publish installer\EchoDeck.iss
```
