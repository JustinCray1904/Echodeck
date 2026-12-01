using System.Text;
using System.Text.Json;

namespace EchoDeck;

/// <summary>A custom Audio Mod: a name and the settings it sets.</summary>
internal sealed record TempMod(string Name, AudioModSettings Settings);

/// <summary>
/// The .tempmod file: a small JSON text file, one per custom mod, kept in %LOCALAPPDATA%\Tempo\mods
/// (<c>{"format":"tempmod","version":1,"name":"...","settings":{...}}</c>). A file can be exported to share and imported again from the
/// Audio Mod window. Anything that is not a readable .tempmod is refused, never half-read.
/// </summary>
internal static class TempModFile
{
    public const string Extension = ".tempmod";
    public const int MaxNameLength = 30;      // what fits on a card
    private const long MaxFileBytes = 64 * 1024;
    private const string FormatName = "tempmod";
    private const int Version = 1;

    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    // ------------------------------------------------------------------ the text of a file

    public static string ToJson(TempMod mod) => JsonSerializer.Serialize(
        new { format = FormatName, version = Version, name = CleanName(mod.Name), settings = mod.Settings.Clamp() }, Pretty);

    /// <summary>The mod in this text, or null when it is not a .tempmod (wrong format, no name, no settings, unreadable values).</summary>
    public static TempMod? TryParse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            if (!root.TryGetProperty("format", out var format) || format.ValueKind != JsonValueKind.String
                || format.GetString() != FormatName) return null;
            if (!root.TryGetProperty("name", out var nameElement) || nameElement.ValueKind != JsonValueKind.String) return null;
            string name = CleanName(nameElement.GetString());
            if (name.Length == 0) return null;
            if (!root.TryGetProperty("settings", out var settings) || settings.ValueKind != JsonValueKind.Object) return null;
            var parsed = JsonSerializer.Deserialize<AudioModSettings>(settings);
            return parsed is null ? null : new TempMod(name, parsed.Clamp());
        }
        catch
        {
            return null;   // not JSON, or values of the wrong kind: simply not a mod
        }
    }

    // ------------------------------------------------------------------ names

    /// <summary>The name as it is shown: no control characters, trimmed, at most <see cref="MaxNameLength"/> long. Empty when nothing is left.</summary>
    public static string CleanName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        string s = new string(name.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return s.Length > MaxNameLength ? s[..MaxNameLength].TrimEnd() : s;
    }

    /// <summary>A file name (without the extension) for a mod name: characters Windows does not allow become "_".</summary>
    public static string SafeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        string s = new string(CleanName(name).Select(c => Array.IndexOf(invalid, c) >= 0 ? '_' : c).ToArray()).Trim().TrimEnd('.');
        if (s.Length == 0) return "mod";
        return ReservedNames.Contains(s) ? s + "_" : s;
    }

    public static bool IsBuiltInName(string name) =>
        AudioModPresets.All.Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>True when these settings are a built-in preset or one of these saved mods (the same effect). Unsaved custom settings are not.</summary>
    public static bool IsSaved(AudioModSettings settings, IEnumerable<TempMod> saved)
    {
        string key = settings.Key();
        return AudioModPresets.All.Any(p => p.Settings.Key() == key) || saved.Any(m => m.Settings.Key() == key);
    }

    /// <summary>"My mod", or "My mod 2", "My mod 3" ... the first one that is not taken.</summary>
    public static string SuggestName(IEnumerable<string> taken)
    {
        var used = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase);
        if (!used.Contains("My mod")) return "My mod";
        for (int n = 2; ; n++)
            if (!used.Contains("My mod " + n)) return "My mod " + n;
    }

    // ------------------------------------------------------------------ files

    /// <summary>The mod in this file, or null (not a .tempmod, too big, or the file could not be read).</summary>
    public static TempMod? ReadFile(string path)
    {
        try
        {
            if (new FileInfo(path).Length > MaxFileBytes) return null;
            return TryParse(File.ReadAllText(path));
        }
        catch (IOException) { return null; }                 // in use, gone, not readable: not a mod we can load
        catch (UnauthorizedAccessException) { return null; }
    }

    /// <summary>Writes the mod to exactly this path (used for Export).</summary>
    public static void WriteFile(string path, TempMod mod) => File.WriteAllText(path, ToJson(mod), new UTF8Encoding(false));

    /// <summary>
    /// Saves the mod in the folder and returns the file. A mod of the same name is replaced; two different names that make the same file
    /// name (a/b and a:b) get their own files.
    /// </summary>
    public static string Save(string folder, TempMod mod)
    {
        Directory.CreateDirectory(folder);
        string path = PathFor(folder, mod.Name);
        WriteFile(path, mod);
        return path;
    }

    private static string PathFor(string folder, string name)
    {
        string baseName = SafeFileName(name);
        string wanted = CleanName(name);
        for (int n = 1; n < 100; n++)
        {
            string path = Path.Combine(folder, (n == 1 ? baseName : baseName + " (" + n + ")") + Extension);
            if (!File.Exists(path)) return path;
            var existing = ReadFile(path);
            if (existing != null && string.Equals(existing.Name, wanted, StringComparison.OrdinalIgnoreCase)) return path;   // the same mod: replaced
        }
        return Path.Combine(folder, baseName + " (" + Guid.NewGuid().ToString("N")[..6] + ")" + Extension);
    }

    /// <summary>Every readable mod in the folder, by name. Unreadable files, other files and a second file of the same name are skipped.</summary>
    public static List<TempMod> LoadAll(string folder)
    {
        var found = new List<TempMod>();
        try
        {
            if (!Directory.Exists(folder)) return found;
            foreach (var file in Directory.EnumerateFiles(folder, "*" + Extension))
            {
                var mod = ReadFile(file);
                if (mod != null) found.Add(mod);
            }
        }
        catch (IOException) { /* the folder could not be listed: no custom mods this time */ }
        catch (UnauthorizedAccessException) { /* same */ }

        return found
            .GroupBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Removes the file(s) of the mod with this name. False when there was none.</summary>
    public static bool Delete(string folder, string name)
    {
        if (!Directory.Exists(folder)) return false;
        bool any = false;
        foreach (var file in Directory.EnumerateFiles(folder, "*" + Extension))
        {
            var mod = ReadFile(file);
            if (mod == null || !string.Equals(mod.Name, CleanName(name), StringComparison.OrdinalIgnoreCase)) continue;
            File.Delete(file);
            any = true;
        }
        return any;
    }
}
