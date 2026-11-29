# Changelog

All notable changes to Tempo. The newest are first. Versions are the git tags (`v2.x.y`).

## [2.1.0] - 2026-11-24

### Added
- **Audio Mod** (bottom-bar popup > Audio > "Audio mod…"), live: presets (Sped Up, Nightcore, Slowed & Reverb, Slowed, Daycore) and
  sliders for play speed, pitch (semitones), distort, reverb, delay (time, intensity), low pass and high pass. What you move is heard
  within a moment. An On switch, and **Stay on for the next songs** to keep it on for the songs that follow. Speed is LibVLC's own
  (its time stretch keeps the pitch); pitch and the effects are Tempo's `AudioModEngine`, which hands LibVLC the processed sound through
  a stream (the way the vault plays), so the timeline, seeking, volume, equaliser and lyrics all stay LibVLC's and in step. Music files
  only; not in Anonymous Mode; crossfade and gapless stand aside while it is on.
- **Mini player**: "Keep the video playing while I move it" (Settings > Interface); off, the picture is blank until the player is docked.
- **Saved waveforms**: each song is analysed once; the waveform and visualiser data load instantly the next time.
- **Tempo prompt** when a cover look-up has no internet connection.
- **PIN box**: Backspace erases the last digit, Delete clears; Esc, the new X, or a click outside the box closes it; digits work without
  holding Ctrl once it is open.
- **Delete on the selection bar**: tick one, several or all (the tick-box at the left of the bar) and press Delete. Normal mode moves the
  files to the Recycle Bin (after asking; the file that is playing is left out); Anonymous Mode deletes them permanently and securely.
- New vector logo and watermark (`Assets/logo.svg`, `logo-mark.svg`), new icon and logo images.
- `audit.yml` (dependency advisories), `CONTRIBUTING.md`, this file, `docker-compose.yml` (build and test in a Windows container) and a
  ready-to-import branch ruleset (`.github/rulesets`); tests for the cache, the queue rules, the PIN, sound filters, log formatting and the
  vault's failure logging.
- **Structured log lines** in `tempo.log` (`AppLog.Event`: level, event name, key=value fields) for settings, playlists, recent and
  waveform-cache save failures and for a vault original that could not be removed.

### Changed
- **Smart queue** queues the whole series, season after season, including seasons in folders next to each other (`Season 1`, `Season 2`),
  and also when an episode is double-clicked in the library.
- **Vault files** are named `.deex` (thumbnails `.deet`). Files from earlier builds (`.svv`, `.svt`) still open and are not renamed.
- **Faster vault**: larger sequential batches, one random block for the secure overwrite, vault headers read in parallel.
- **Anonymous Mode starts at once** after the passcode: the vault is read while the "going dark" animation plays.
- The light theme's music view is dark glass over the whole window, like the dark theme.
- Vault playlist failures are written to `tempo.log` (the kind of exception only, never a name or path).
- The large source files are split by topic: `MainWindow` is now 29 partial-class files, and `VaultService`, `WhisperService`,
  `SettingsWindow`, `ShellIntegration` and `SongResolver` are split too, so no file is over 500 lines (nothing else changed).
- Queue rules, stereo modes and time text moved out of the window code into `QueueNavigator`, `StereoModes` and `TimeFormat`.
- `build.yml` runs the tests before anything is published, and a version tag's GitHub Release uses its CHANGELOG section as the text.

### Fixed
- Crackling for a few seconds after pausing and resuming (and at the start of songs) when a channel mode such as Mono was chosen: the mode
  was set again and again, and every set makes LibVLC rebuild its audio filters. It is now read first and only set when it is not already on.
- A new song no longer starts at full volume for a few seconds.
- Changing the accent colours the moving background at once (it waited for the next song).
- "This cover is wrong - find another" returns the background to its default colours, and never returns a compilation's cover for a
  song whose file name names the artist.
- The mini player's video no longer leaves a trailing edge while it glides into its dock.

### Removed
- The AMOLED theme (an old `settings.json` that asks for it opens as Dark).
