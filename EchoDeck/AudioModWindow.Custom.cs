using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;

namespace EchoDeck;

/// <summary>
/// The custom mods of the Audio Mod window: "Save mod" keeps the sliders as they are under a name (a .tempmod file in the mods folder),
/// the card appears next to the built-in ones, and right-clicking it offers Export and Delete. "Import" reads .tempmod files from anywhere.
/// What is on the sliders stays active (and, with "Stay on", for the next songs) whether it was saved or not.
/// </summary>
public partial class AudioModWindow
{
    private const string CustomFrom = "#2F8F83", CustomTo = "#0F2B28";
    private const string Caption = "Audio Mod";
    private const string FileFilter = "Tempo mod (*.tempmod)|*.tempmod";

    private readonly List<(Border Card, TempMod Mod)> _custom = new();

    private void LoadCustomCards()
    {
        foreach (var mod in TempModFile.LoadAll(AppPaths.ModsDir)) AddCustomCard(mod);
    }

    private void AddCustomCard(TempMod mod)
    {
        int old = _custom.FindIndex(c => string.Equals(c.Mod.Name, mod.Name, StringComparison.OrdinalIgnoreCase));
        if (old >= 0) RemoveCustomCard(old);

        var card = AddPresetCard(new AudioModPreset(mod.Name, mod.Settings, CustomFrom, CustomTo));
        card.ToolTip = "Right-click for Export and Delete";

        var export = new MenuItem { Header = "Export…" };
        export.Click += (_, _) => ExportMod(mod);
        var delete = new MenuItem { Header = "Delete" };
        delete.Click += (_, _) => DeleteMod(mod);
        var menu = new ContextMenu();
        menu.Items.Add(export);
        menu.Items.Add(delete);
        card.ContextMenu = menu;

        _custom.Add((card, mod));
    }

    private void RemoveCustomCard(int index)
    {
        var card = _custom[index].Card;
        PresetPanel.Children.Remove(card);
        _cards.RemoveAll(c => ReferenceEquals(c.Card, card));
        _custom.RemoveAt(index);
    }

    private void Problem(string text, Exception ex, string note)
    {
        AppLog.Write(Caption, ex, note);
        TempoDialog.Show(this, text, Caption, MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    // ------------------------------------------------------------------ save

    private void SaveMod_Click(object sender, RoutedEventArgs e)
    {
        var settings = ReadSettings();
        var taken = _custom.Select(c => c.Mod.Name).Concat(AudioModPresets.All.Select(p => p.Name));
        var prompt = new TextPromptWindow("Save these settings as a mod", TempModFile.SuggestName(taken), "Save") { Owner = this };
        if (prompt.ShowDialog() != true) return;

        string name = TempModFile.CleanName(prompt.Value);
        if (name.Length == 0) return;
        if (TempModFile.IsBuiltInName(name))
        {
            TempoDialog.Show(this, "\"" + name + "\" is one of the built-in mods. Pick another name.", Caption,
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        bool replacing = _custom.Any(c => string.Equals(c.Mod.Name, name, StringComparison.OrdinalIgnoreCase));
        if (replacing && TempoDialog.Show(this, "A mod called \"" + name + "\" already exists. Replace it?", Caption,
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        var mod = new TempMod(name, settings);
        try { TempModFile.Save(AppPaths.ModsDir, mod); }
        catch (Exception ex)
        {
            Problem("The mod couldn't be saved. The sliders keep their settings.", ex, "could not save a mod");
            return;
        }

        AddCustomCard(mod);
        HighlightPreset(settings);
        StatusText.Text = "Saved as \"" + name + "\". Right-click it to export or delete it.";
    }

    // ------------------------------------------------------------------ export, import, delete

    private void ExportMod(TempMod mod)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export mod",
            Filter = FileFilter,
            DefaultExt = TempModFile.Extension,
            AddExtension = true,
            FileName = TempModFile.SafeFileName(mod.Name) + TempModFile.Extension,
        };
        if (dialog.ShowDialog(this) != true) return;

        try { TempModFile.WriteFile(dialog.FileName, mod); }
        catch (Exception ex)
        {
            Problem("The mod couldn't be exported there.", ex, "could not export a mod");
            return;
        }
        StatusText.Text = "Exported \"" + mod.Name + "\".";
    }

    private void ImportMod_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Import mods", Filter = FileFilter, Multiselect = true };
        if (dialog.ShowDialog(this) != true) return;

        int added = 0, skipped = 0;
        foreach (var file in dialog.FileNames)
        {
            var mod = TempModFile.ReadFile(file);
            if (mod == null || TempModFile.IsBuiltInName(mod.Name))
            {
                skipped++;   // not a readable .tempmod, or named like a built-in mod
                continue;
            }

            try
            {
                TempModFile.Save(AppPaths.ModsDir, mod);   // a mod of the same name is replaced
                AddCustomCard(mod);
                added++;
            }
            catch (Exception ex)
            {
                AppLog.Write(Caption, ex, "could not import a mod");
                skipped++;
            }
        }

        HighlightPreset(ReadSettings());
        string text = added == 1 ? "Imported 1 mod." : "Imported " + added + " mods.";
        if (skipped > 0) text += " " + skipped + (skipped == 1 ? " file" : " files") + " couldn't be read as a mod.";
        StatusText.Text = text;
    }

    private void DeleteMod(TempMod mod)
    {
        if (TempoDialog.Show(this, "Delete the mod \"" + mod.Name + "\"? Its file is removed.", Caption,
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        try { TempModFile.Delete(AppPaths.ModsDir, mod.Name); }
        catch (Exception ex)
        {
            Problem("The mod couldn't be deleted.", ex, "could not delete a mod");
            return;
        }

        int index = _custom.FindIndex(c => string.Equals(c.Mod.Name, mod.Name, StringComparison.OrdinalIgnoreCase));
        if (index >= 0) RemoveCustomCard(index);
        StatusText.Text = "Deleted \"" + mod.Name + "\". The sliders keep what they are now.";
    }
}
