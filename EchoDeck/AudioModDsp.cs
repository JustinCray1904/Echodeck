namespace EchoDeck;

/// <summary>What the Audio Mod sliders mean in Hz and seconds (the processing itself is <see cref="AudioModEngine"/>).</summary>
internal static class AudioModDsp
{
    /// <summary>1 = barely muffled (18 kHz) ... 100 = very muffled (300 Hz), in even musical steps.</summary>
    internal static double LowPassHz(int value, int sampleRate) =>
        Math.Min(18000.0 * Math.Pow(300.0 / 18000.0, value / 100.0), sampleRate * 0.45);

    /// <summary>1 = barely thinner (about 23 Hz) ... 100 = thin (2 kHz).</summary>
    internal static double HighPassHz(int value, int sampleRate) =>
        Math.Min(20.0 * Math.Pow(2000.0 / 20.0, value / 100.0), sampleRate * 0.45);

    /// <summary>The echo's time knob (0..10) as seconds between the echoes.</summary>
    internal static double EchoSeconds(int knob) => 0.08 + knob * 0.09;
}
