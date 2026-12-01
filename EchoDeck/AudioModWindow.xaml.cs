using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace EchoDeck;

/// <summary>
/// Audio Mod, live: presets (Sped Up, Nightcore, Slowed &amp; Reverb ...) and sliders for speed, pitch, distortion, reverb, echo and low /
/// high pass. Whatever is moved goes to the player at once (<c>changed</c>) and is heard within a moment; the switch at the top turns
/// Audio Mod on and off, and "Stay on for the next songs" keeps it on for the songs that follow.
/// </summary>
public partial class AudioModWindow : Window
{
    private readonly Action<AudioModSettings, bool> _changed;
    private readonly Action<bool> _stayOnChanged;
    private readonly Action<AudioModSettings> _remember;
    private readonly List<(Border Card, AudioModPreset Preset)> _cards = new();
    private bool _loading;

    internal AudioModWindow(string songName, AudioModSettings start, bool isOn, bool stayOn,
        Action<AudioModSettings, bool> changed, Action<bool> stayOnChanged, Action<AudioModSettings> remember)
    {
        InitializeComponent();
        WindowHelper.AttachChrome(this);   // the X in the title strip closes the window, and the strip drags it
        _changed = changed;
        _stayOnChanged = stayOnChanged;
        _remember = remember;

        SongTitle.Text = songName;
        BuildPresetCards();
        ShowSettings(start);
        OnSwitch.IsChecked = isOn;
        StayOnSwitch.IsChecked = stayOn;
        ShowStatus();
        Closing += (_, _) => _remember(ReadSettings());   // what was last used is where it starts next time
    }

    // ------------------------------------------------------------------ presets

    private void BuildPresetCards()
    {
        foreach (var preset in AudioModPresets.All) AddPresetCard(preset);
        LoadCustomCards();   // the user's own mods, after the built-in ones (AudioModWindow.Custom.cs)
    }

    /// <summary>One card in the preset panel: a click puts the preset's settings on the sliders and on the song.</summary>
    private Border AddPresetCard(AudioModPreset preset)
    {
        var start = (Color)ColorConverter.ConvertFromString(preset.ColorFrom);
        var end = (Color)ColorConverter.ConvertFromString(preset.ColorTo);
        var card = new Border
        {
            Width = 112,
            Height = 56,
            CornerRadius = new CornerRadius(10),
            Margin = new Thickness(0, 0, 8, 8),
            Cursor = Cursors.Hand,
            BorderThickness = new Thickness(2),
            BorderBrush = Brushes.Transparent,
            Background = new LinearGradientBrush(start, end, 45),
            Child = new TextBlock
            {
                Text = preset.Name,
                Foreground = Brushes.White,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6)
            }
        };
        card.MouseLeftButtonUp += (_, _) =>
        {
            ShowSettings(preset.Settings);
            Push();
            StatusText.Text = preset.Name + " is on.";
        };
        _cards.Add((card, preset));
        PresetPanel.Children.Add(card);
        return card;
    }

    private void HighlightPreset(AudioModSettings settings)
    {
        string key = settings.Key();
        foreach (var (card, preset) in _cards)
            card.BorderBrush = preset.Settings.Key() == key ? (Brush)FindResource("AccentBrush") : Brushes.Transparent;
    }

    // ------------------------------------------------------------------ controls <-> settings

    private AudioModSettings ReadSettings() => new AudioModSettings
    {
        SpeedPercent = (int)Math.Round(SpeedSlider.Value),
        PitchSemitones = (int)Math.Round(PitchSlider.Value),
        Distort = DistortSwitch.IsChecked == true,
        ReverbOn = ReverbSwitch.IsChecked == true,
        Reverb = (int)Math.Round(ReverbSlider.Value),
        DelayOn = DelaySwitch.IsChecked == true,
        DelayTime = (int)Math.Round(DelayTimeSlider.Value),
        DelayIntensity = (int)Math.Round(DelayIntensitySlider.Value),
        LowPass = (int)Math.Round(LowPassSlider.Value),
        HighPass = (int)Math.Round(HighPassSlider.Value),
    }.Clamp();

    private void ShowSettings(AudioModSettings settings)
    {
        var s = settings.Clamp();
        _loading = true;
        SpeedSlider.Value = s.SpeedPercent;
        PitchSlider.Value = s.PitchSemitones;
        DistortSwitch.IsChecked = s.Distort;
        ReverbSwitch.IsChecked = s.ReverbOn;
        ReverbSlider.Value = s.Reverb;
        DelaySwitch.IsChecked = s.DelayOn;
        DelayTimeSlider.Value = s.DelayTime;
        DelayIntensitySlider.Value = s.DelayIntensity;
        LowPassSlider.Value = s.LowPass;
        HighPassSlider.Value = s.HighPass;
        _loading = false;
        Refresh();
    }

    /// <summary>The numbers next to the sliders, which sliders can be used, and the highlighted preset.</summary>
    private void Refresh()
    {
        var s = ReadSettings();
        SpeedValue.Text = s.SpeedPercent.ToString(CultureInfo.InvariantCulture) + "%";
        PitchValue.Text = (s.PitchSemitones > 0 ? "+" : "") + s.PitchSemitones.ToString(CultureInfo.InvariantCulture);
        ReverbValue.Text = s.ReverbOn ? s.Reverb.ToString(CultureInfo.InvariantCulture) : "";
        DelayTimeValue.Text = s.DelayTime.ToString(CultureInfo.InvariantCulture);
        DelayIntensityValue.Text = s.DelayIntensity.ToString(CultureInfo.InvariantCulture);
        LowPassValue.Text = s.LowPass.ToString(CultureInfo.InvariantCulture);
        HighPassValue.Text = s.HighPass.ToString(CultureInfo.InvariantCulture);

        ReverbSlider.IsEnabled = s.ReverbOn;
        ReverbSlider.Opacity = s.ReverbOn ? 1 : 0.4;
        DelayTimeSlider.IsEnabled = DelayIntensitySlider.IsEnabled = s.DelayOn;
        DelayTimeSlider.Opacity = DelayIntensitySlider.Opacity = s.DelayOn ? 1 : 0.4;
        HighlightPreset(s);
    }

    private void Slider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading || !IsLoaded) return;
        Refresh();
        Push();
    }

    private void Switch_Click(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        Refresh();
        Push();
    }

    // ------------------------------------------------------------------ live

    /// <summary>The controls as they are now go to the player. Moving anything turns Audio Mod on.</summary>
    private void Push()
    {
        _loading = true;
        OnSwitch.IsChecked = true;
        _loading = false;
        _changed(ReadSettings(), true);
        ShowStatus();
    }

    private void ShowStatus() =>
        StatusText.Text = OnSwitch.IsChecked == true
            ? "Audio Mod is on: what you move is heard within a moment."
            : "Audio Mod is off. Pick a preset or move something to turn it on.";

    private void OnSwitch_Click(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _changed(ReadSettings(), OnSwitch.IsChecked == true);
        ShowStatus();
    }

    private void StayOn_Click(object sender, RoutedEventArgs e) => _stayOnChanged(StayOnSwitch.IsChecked == true);

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        ShowSettings(new AudioModSettings());
        if (OnSwitch.IsChecked == true) _changed(ReadSettings(), true);   // the song plays as it is, still through Audio Mod
        StatusText.Text = "Everything is back to normal.";
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
