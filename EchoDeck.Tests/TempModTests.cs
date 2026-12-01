using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using EchoDeck;
using Xunit;

namespace EchoDeck.Tests;

/// <summary>The .tempmod file: what is written, what is accepted, what is refused, and how a folder of them behaves.</summary>
public class TempModTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "tempmod-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true); }
        catch (IOException) { /* a temp folder left behind is harmless */ }
    }

    private static TempMod Mod(string name, int speed = 90, int pitch = -2) =>
        new(name, new AudioModSettings { SpeedPercent = speed, PitchSemitones = pitch, ReverbOn = true, Reverb = 40, LowPass = 12 });

    // ------------------------------------------------------------------ the text of a file

    [Fact]
    public void A_mod_comes_back_as_it_was_saved()
    {
        var mod = Mod("My mod", speed: 77, pitch: -5);
        var back = TempModFile.TryParse(TempModFile.ToJson(mod));

        Assert.NotNull(back);
        Assert.Equal("My mod", back!.Name);
        Assert.Equal(mod.Settings.Key(), back.Settings.Key());
    }

    [Fact]
    public void The_file_says_what_it_is_and_which_version()
    {
        using var document = JsonDocument.Parse(TempModFile.ToJson(Mod("x")));
        Assert.Equal("tempmod", document.RootElement.GetProperty("format").GetString());
        Assert.Equal(1, document.RootElement.GetProperty("version").GetInt32());
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{\"format\":\"other\",\"name\":\"x\",\"settings\":{}}")]
    [InlineData("{\"format\":\"tempmod\",\"settings\":{}}")]
    [InlineData("{\"format\":\"tempmod\",\"name\":\"   \",\"settings\":{}}")]
    [InlineData("{\"format\":\"tempmod\",\"name\":\"x\"}")]
    [InlineData("{\"format\":\"tempmod\",\"name\":\"x\",\"settings\":{\"SpeedPercent\":\"fast\"}}")]
    public void Anything_that_is_not_a_mod_is_refused(string text)
    {
        Assert.Null(TempModFile.TryParse(text));
    }

    [Fact]
    public void Values_from_a_file_are_kept_in_range()
    {
        var mod = TempModFile.TryParse("{\"format\":\"tempmod\",\"version\":1,\"name\":\"Wild\",\"settings\":{\"SpeedPercent\":999,\"PitchSemitones\":-99}}");

        Assert.NotNull(mod);
        Assert.Equal(AudioModSettings.MaxSpeed, mod!.Settings.SpeedPercent);
        Assert.Equal(-12, mod.Settings.PitchSemitones);
    }

    // ------------------------------------------------------------------ names

    [Fact]
    public void A_name_is_cleaned_and_kept_short()
    {
        Assert.Equal("My   mod", TempModFile.CleanName("  My   mod  "));
        Assert.Equal("", TempModFile.CleanName(null));
        Assert.Equal("", TempModFile.CleanName("   "));
        Assert.Equal(TempModFile.MaxNameLength, TempModFile.CleanName(new string('a', 100)).Length);
    }

    [Fact]
    public void A_file_name_never_has_a_character_windows_refuses()
    {
        Assert.Equal("a_b_c__", TempModFile.SafeFileName("a/b:c*?"));
        Assert.Equal("CON_", TempModFile.SafeFileName("CON"));
        Assert.Equal("mod", TempModFile.SafeFileName("   "));
        Assert.Equal("name", TempModFile.SafeFileName("name."));
    }

    [Fact]
    public void A_suggested_name_is_one_that_is_not_taken()
    {
        Assert.Equal("My mod", TempModFile.SuggestName(new string[0]));
        Assert.Equal("My mod 2", TempModFile.SuggestName(new[] { "My mod" }));
        Assert.Equal("My mod 3", TempModFile.SuggestName(new[] { "my MOD", "My mod 2" }));
    }

    [Fact]
    public void The_built_in_names_are_recognised_whatever_the_case()
    {
        Assert.True(TempModFile.IsBuiltInName("daycore"));
        Assert.True(TempModFile.IsBuiltInName("SLOWED & REVERB"));
        Assert.False(TempModFile.IsBuiltInName("Mine"));
    }

    [Fact]
    public void Only_a_preset_or_a_saved_mod_counts_as_saved()
    {
        var saved = new[] { Mod("Mine", speed: 77, pitch: -5) };

        Assert.True(TempModFile.IsSaved(AudioModPresets.All[0].Settings, saved));          // a built-in preset
        Assert.True(TempModFile.IsSaved(saved[0].Settings, saved));                         // a saved mod
        Assert.False(TempModFile.IsSaved(Mod("Unsaved", speed: 65, pitch: 7).Settings, saved));
        Assert.False(TempModFile.IsSaved(Mod("Mine", speed: 77, pitch: -5).Settings, new TempMod[0]));   // saved once, deleted since
    }

    // ------------------------------------------------------------------ a folder of mods

    [Fact]
    public void Saved_mods_load_by_name_and_a_mod_of_the_same_name_is_replaced()
    {
        TempModFile.Save(_dir, Mod("Zed"));
        TempModFile.Save(_dir, Mod("alpha"));
        TempModFile.Save(_dir, Mod("ZED", speed: 70));   // the same mod again, with other settings

        var all = TempModFile.LoadAll(_dir);

        Assert.Equal(new[] { "alpha", "ZED" }, all.Select(m => m.Name).ToArray());
        Assert.Equal(70, all.First(m => m.Name == "ZED").Settings.SpeedPercent);
        Assert.Equal(2, Directory.GetFiles(_dir, "*" + TempModFile.Extension).Length);
    }

    [Fact]
    public void Two_names_that_make_the_same_file_name_keep_both_mods()
    {
        TempModFile.Save(_dir, Mod("a/b"));
        TempModFile.Save(_dir, Mod("a:b"));

        Assert.Equal(2, TempModFile.LoadAll(_dir).Count);
        Assert.Equal(2, Directory.GetFiles(_dir, "*" + TempModFile.Extension).Length);
    }

    [Fact]
    public void Broken_and_foreign_files_in_the_folder_are_skipped()
    {
        TempModFile.Save(_dir, Mod("Good"));
        File.WriteAllText(Path.Combine(_dir, "broken" + TempModFile.Extension), "{");
        File.WriteAllText(Path.Combine(_dir, "notes.txt"), "hello");

        Assert.Equal(new[] { "Good" }, TempModFile.LoadAll(_dir).Select(m => m.Name).ToArray());
    }

    [Fact]
    public void A_missing_folder_has_no_mods()
    {
        Assert.Empty(TempModFile.LoadAll(Path.Combine(_dir, "nothing-here")));
    }

    [Fact]
    public void Deleting_a_mod_removes_its_file_once()
    {
        TempModFile.Save(_dir, Mod("Keep"));
        TempModFile.Save(_dir, Mod("Drop"));

        Assert.True(TempModFile.Delete(_dir, "drop"));
        Assert.False(TempModFile.Delete(_dir, "drop"));
        Assert.Equal(new[] { "Keep" }, TempModFile.LoadAll(_dir).Select(m => m.Name).ToArray());
    }

    [Fact]
    public void A_file_can_be_written_anywhere_and_read_back()
    {
        Directory.CreateDirectory(_dir);
        string path = Path.Combine(_dir, "shared" + TempModFile.Extension);

        TempModFile.WriteFile(path, Mod("Shared", speed: 66));
        var back = TempModFile.ReadFile(path);

        Assert.NotNull(back);
        Assert.Equal("Shared", back!.Name);
        Assert.Equal(66, back.Settings.SpeedPercent);
    }

    [Fact]
    public void A_huge_file_is_not_read_as_a_mod()
    {
        Directory.CreateDirectory(_dir);
        string path = Path.Combine(_dir, "huge" + TempModFile.Extension);
        File.WriteAllText(path, new string(' ', 70 * 1024) + TempModFile.ToJson(Mod("Huge")));

        Assert.Null(TempModFile.ReadFile(path));
    }

    [Fact]
    public void A_missing_file_is_not_a_mod()
    {
        Assert.Null(TempModFile.ReadFile(Path.Combine(_dir, "gone" + TempModFile.Extension)));
    }
}
