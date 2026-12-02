using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using EchoDeck;
using Xunit;

namespace EchoDeck.Tests;

/// <summary>Audio Mod's live engine, checked with plain tones: the length, the pitch, the filters, echo, reverb, seeking and live changes.</summary>
public class AudioModEngineTests
{
    private const int Rate = 22050;   // a lower rate keeps the tests quick

    private static float[] Sine(double hz, double seconds, double amplitude = 0.4)
    {
        var x = new float[(int)(seconds * Rate)];
        for (int i = 0; i < x.Length; i++) x[i] = (float)(amplitude * Math.Sin(2 * Math.PI * hz * i / Rate));
        return x;
    }

    /// <summary>The frequency of a clean tone, from the upward zero crossings in the middle of the sound.</summary>
    private static double Frequency(float[] x)
    {
        int begin = x.Length / 5, finish = x.Length * 4 / 5, crossings = 0;
        for (int i = begin + 1; i < finish; i++)
            if (x[i - 1] < 0 && x[i] >= 0) crossings++;
        return crossings / ((finish - begin) / (double)Rate);
    }

    private static float Peak(float[] x, int start = 0, int end = -1)
    {
        float peak = 0;
        for (int i = start; i < (end < 0 ? x.Length : end); i++) peak = Math.Max(peak, Math.Abs(x[i]));
        return peak;
    }

    private static double Rms(float[] x, int start, int end)
    {
        double sum = 0;
        for (int i = start; i < end; i++) sum += (double)x[i] * x[i];
        return Math.Sqrt(sum / (end - start));
    }

    private static float MaxJump(float[] x, int start = 0, int end = -1)
    {
        float jump = 0;
        for (int i = start + 1; i < (end < 0 ? x.Length : end); i++) jump = Math.Max(jump, Math.Abs(x[i] - x[i - 1]));
        return jump;
    }

    private static AudioModEngine Engine(float[] tone, AudioModSettings settings) =>
        new(new ArrayFrameSource((float[])tone.Clone(), (float[])tone.Clone(), Rate), settings);

    /// <summary>The whole song through the engine, in blocks.</summary>
    private static (float[] L, float[] R) Run(float[] tone, AudioModSettings settings, int block = 2048)
    {
        using var engine = Engine(tone, settings);
        var l = new float[tone.Length];
        var r = new float[tone.Length];
        var bl = new float[block];
        var br = new float[block];
        int done = 0;
        while (done < tone.Length)
        {
            int n = engine.Read(bl, br, block);
            if (n <= 0) break;
            Array.Copy(bl, 0, l, done, n);
            Array.Copy(br, 0, r, done, n);
            done += n;
        }
        Assert.Equal(tone.Length, done);   // the length of the song never changes
        return (l, r);
    }

    [Fact]
    public void Untouched_settings_leave_the_sound_as_it_is()
    {
        var tone = Sine(440, 1);
        var (l, r) = Run(tone, new AudioModSettings());
        Assert.Equal(tone, l);
        Assert.Equal(tone, r);
    }

    [Fact]
    public void Speed_is_the_players_job_so_the_engine_does_not_touch_the_sound_for_it()
    {
        var tone = Sine(440, 1);
        var (l, _) = Run(tone, new AudioModSettings { SpeedPercent = 150 });
        Assert.Equal(tone, l);
    }

    [Theory]
    [InlineData(12, 880.0)]
    [InlineData(-12, 220.0)]
    [InlineData(4, 554.4)]
    [InlineData(2, 493.9)]
    [InlineData(-2, 392.0)]
    [InlineData(-3, 370.0)]
    public void Pitch_moves_the_tone_and_keeps_the_length(int semitones, double expectedHz)
    {
        var (l, _) = Run(Sine(440, 3), new AudioModSettings { PitchSemitones = semitones });
        Assert.InRange(Frequency(l), expectedHz * 0.985, expectedHz * 1.015);
    }

    [Fact]
    public void A_low_bass_note_shifted_down_does_not_wobble()
    {
        // measured (Python port, 22.05 kHz): with the first 23 ms window the peaks of a 55 Hz note differed by 0.076 at -3 semitones (heard as
        // mud); with the 41 ms window by 0.001
        var (l, _) = Run(Sine(55, 4), new AudioModSettings { PitchSemitones = -3 });
        Assert.True(PeakSpread(l) < 0.02, "peak spread " + PeakSpread(l));
    }

    /// <summary>How much the peaks of a bass tone differ from each other, (largest - smallest) / average, over the middle of the sound.</summary>
    private static double PeakSpread(float[] x)
    {
        int begin = x.Length / 5, finish = x.Length * 4 / 5, start = -1, count = 0;
        double max = double.MinValue, min = double.MaxValue, sum = 0;
        for (int i = begin + 1; i < finish; i++)
        {
            if (x[i - 1] < 0 && x[i] >= 0) start = i;
            if (start >= 0 && x[i - 1] >= 0 && x[i] < 0)
            {
                float peak = float.MinValue;
                for (int k = start; k < i; k++) peak = Math.Max(peak, x[k]);
                max = Math.Max(max, peak);
                min = Math.Min(min, peak);
                sum += peak;
                count++;
                start = -1;
            }
        }
        return count == 0 ? double.MaxValue : (max - min) / (sum / count);
    }

    [Fact]
    public void Low_pass_removes_high_tones_and_keeps_low_ones()
    {
        var (high, _) = Run(Sine(4000, 1), new AudioModSettings { LowPass = 100 });   // 300 Hz cut-off
        var (low, _) = Run(Sine(100, 1), new AudioModSettings { LowPass = 100 });
        Assert.True(Peak(high, Rate / 4) < 0.02f, "4 kHz should be gone");
        Assert.True(Peak(low, Rate / 4) > 0.3f, "100 Hz should stay");
    }

    [Fact]
    public void High_pass_removes_low_tones_and_keeps_high_ones()
    {
        var (low, _) = Run(Sine(100, 1), new AudioModSettings { HighPass = 100 });    // 2 kHz cut-off
        var (high, _) = Run(Sine(6000, 1), new AudioModSettings { HighPass = 100 });
        Assert.True(Peak(low, Rate / 4) < 0.02f, "100 Hz should be gone");
        Assert.True(Peak(high, Rate / 4) > 0.3f, "6 kHz should stay");
    }

    [Fact]
    public void Slider_values_map_to_rising_cut_off_frequencies_inside_the_audible_range()
    {
        Assert.True(AudioModDsp.LowPassHz(1, 44100) > AudioModDsp.LowPassHz(50, 44100));
        Assert.True(AudioModDsp.LowPassHz(50, 44100) > AudioModDsp.LowPassHz(100, 44100));
        Assert.InRange(AudioModDsp.LowPassHz(100, 44100), 290, 310);
        Assert.True(AudioModDsp.HighPassHz(1, 44100) < AudioModDsp.HighPassHz(50, 44100));
        Assert.InRange(AudioModDsp.HighPassHz(100, 44100), 1990, 2010);
        Assert.True(AudioModDsp.LowPassHz(1, 8000) <= 8000 * 0.45 + 0.01);   // never above what the sample rate can carry
    }

    [Fact]
    public void Distortion_makes_quiet_sound_louder_and_rounds_the_peaks()
    {
        var (l, _) = Run(Sine(300, 1, amplitude: 0.2), new AudioModSettings { Distort = true });
        Assert.True(Peak(l, Rate / 4) > 0.4f);
        Assert.True(Peak(l) <= 1.0001f);
    }

    [Fact]
    public void Echo_repeats_the_sound_after_the_set_time()
    {
        var impulse = new float[Rate * 2];
        impulse[0] = 0.5f;

        var (l, _) = Run(impulse, new AudioModSettings { DelayOn = true, DelayTime = 4, DelayIntensity = 2 });

        int expected = (int)(AudioModDsp.EchoSeconds(4) * Rate);
        int found = 0;
        float best = 0;
        for (int i = 1000; i < l.Length; i++)
            if (Math.Abs(l[i]) > best) { best = Math.Abs(l[i]); found = i; }
        Assert.InRange(found, expected - 3, expected + 3);
        Assert.InRange(best, 0.1f, 0.2f);   // 0.5 x the echo level (0.2 + 2 x 0.05)
    }

    [Fact]
    public void Reverb_keeps_the_sound_and_rings_on_after_it()
    {
        var impulse = new float[Rate * 2];
        impulse[0] = 0.5f;

        var (l, _) = Run(impulse, new AudioModSettings { ReverbOn = true, Reverb = 100 });

        Assert.InRange(l[0], 0.45f, 0.55f);                 // the sound itself is still there
        Assert.True(Peak(l, Rate / 10) > 0.005f);           // and the room rings on after it
    }

    [Fact]
    public void Full_reverb_is_about_as_loud_as_the_sound_it_is_added_to()
    {
        var rng = new Random(7);
        var noise = new float[Rate * 2];
        for (int i = 0; i < noise.Length; i++) noise[i] = (float)((rng.NextDouble() * 2 - 1) * 0.1);

        var (l, _) = Run(noise, new AudioModSettings { ReverbOn = true, Reverb = 100 });

        double ratio = Rms(l, Rate / 2, noise.Length) / Rms(noise, Rate / 2, noise.Length);
        Assert.InRange(ratio, 1.25, 1.6);   // dry + wet of the same level: about 1.41 times
    }

    [Fact]
    public void The_pitch_state_says_when_the_shift_is_running()
    {
        var tone = Sine(440, 1);
        var engine = new AudioModEngine(new ArrayFrameSource((float[])tone.Clone(), (float[])tone.Clone(), Rate), new AudioModSettings { PitchSemitones = -3 });
        Assert.False(engine.PitchState.Active);   // nothing has been read yet

        engine.Read(new float[4096], new float[4096], 4096);

        var state = engine.PitchState;
        Assert.True(state.Active);
        Assert.Equal(Math.Pow(2, -3 / 12.0), state.Ratio, 3);
        Assert.InRange(state.Mix, 0.99f, 1.0f);   // blended in fully after about 1000 frames
    }

    [Fact]
    public void The_slowed_and_reverb_amount_is_clearly_heard()
    {
        var rng = new Random(7);
        var noise = new float[Rate * 2];
        for (int i = 0; i < noise.Length; i++) noise[i] = (float)((rng.NextDouble() * 2 - 1) * 0.1);

        var (l, _) = Run(noise, new AudioModSettings { ReverbOn = true, Reverb = 24 });

        // measured (Python port): the preset's 24 gives the reverb 6.3 dB under the song, so song + reverb is about 1.11 times as loud as the
        // song alone. A straight 24 % (12.5 dB under, 1.03 times) was not heard on real music.
        double ratio = Rms(l, Rate / 2, noise.Length) / Rms(noise, Rate / 2, noise.Length);
        Assert.InRange(ratio, 1.08, 1.14);
    }

    [Fact]
    public void A_loud_result_is_rounded_off_below_full_scale_instead_of_clipping()
    {
        var (l, r) = Run(Sine(440, 1, amplitude: 1.5), new AudioModSettings());
        Assert.InRange(Peak(l), 0.95f, 1.0001f);
        Assert.InRange(Peak(r), 0.95f, 1.0001f);
    }

    [Fact]
    public void Seeking_continues_from_the_same_place_in_the_song()
    {
        var tone = Sine(440, 2);
        using var engine = Engine(tone, new AudioModSettings());
        var l = new float[1000];
        var r = new float[1000];

        engine.Seek(12345);
        Assert.Equal(1000, engine.Read(l, r, 1000));

        Assert.Equal(tone.Skip(12345).Take(1000), l);
    }

    [Fact]
    public void A_seek_with_pitch_on_starts_cleanly_and_at_the_right_pitch()
    {
        var tone = Sine(440, 4);
        using var engine = Engine(tone, new AudioModSettings { PitchSemitones = 4 });
        var l = new float[Rate * 2];
        var r = new float[Rate * 2];

        engine.Seek(Rate);
        int got = 0;
        var bl = new float[2048];
        var br = new float[2048];
        while (got < l.Length)
        {
            int n = engine.Read(bl, br, Math.Min(2048, l.Length - got));
            Array.Copy(bl, 0, l, got, n);
            got += n;
        }

        Assert.InRange(Frequency(l), 554.4 * 0.985, 554.4 * 1.015);
        Assert.True(MaxJump(l) < 0.09f, "no click at the seek or anywhere after it");
    }

    /// <summary>Plays a tone through the engine, changing the settings at every block as the plan says; returns the largest step between two samples.</summary>
    private static float LargestStepWhileChanging(AudioModSettings[] plan)
    {
        var tone = Sine(440, 6);
        using var engine = Engine(tone, new AudioModSettings());
        var l = new float[tone.Length];
        var bl = new float[2048];
        var br = new float[2048];
        int done = 0, block = 0;
        while (done < tone.Length)
        {
            engine.Configure(plan[Math.Min(block, plan.Length - 1)]);
            int n = engine.Read(bl, br, 2048);
            if (n <= 0) break;
            Array.Copy(bl, 0, l, done, n);
            done += n;
            block++;
        }
        return MaxJump(l, 0, done);
    }

    [Fact]
    public void Changing_pitch_filter_and_reverb_while_playing_does_not_click()
    {
        var plain = new AudioModSettings();
        var plan = new[]
        {
            plain, plain, plain,
            new AudioModSettings { PitchSemitones = 4 }, new AudioModSettings { PitchSemitones = 4 },
            new AudioModSettings { PitchSemitones = -3 }, new AudioModSettings { PitchSemitones = -3 },
            new AudioModSettings { PitchSemitones = -3, LowPass = 60, ReverbOn = true, Reverb = 40 },
            new AudioModSettings { PitchSemitones = -3, LowPass = 60, ReverbOn = true, Reverb = 40 },
            new AudioModSettings { HighPass = 50 }, new AudioModSettings { HighPass = 50 }, plain, plain, plain, plain, plain,
        };

        // a 440 Hz tone of 0.4 moves at most 0.05 per sample, the one shifted up 4 semitones 0.063: a click would be several times that
        float step = LargestStepWhileChanging(plan);
        Assert.True(step < 0.09f, "largest step " + step);
    }

    [Fact]
    public void Switching_every_effect_on_and_off_does_not_click()
    {
        var plain = new AudioModSettings();
        var all = new AudioModSettings { PitchSemitones = -3, LowPass = 60, Distort = true, ReverbOn = true, Reverb = 40, DelayOn = true };
        var plan = new[] { plain, plain, plain, all, all, all, all, plain, plain, plain, plain, plain, plain, plain, plain, plain };

        // distortion makes the tone steeper on purpose (about 3 times), so the limit is higher; a click would still be far above it
        float step = LargestStepWhileChanging(plan);
        Assert.True(step < 0.25f, "largest step " + step);
    }

    [Fact]
    public void Switching_a_filter_on_and_off_is_smooth()
    {
        var tone = Sine(440, 3);
        using var engine = Engine(tone, new AudioModSettings());
        var l = new float[tone.Length];
        var r = new float[tone.Length];
        var bl = new float[2048];
        var br = new float[2048];
        int done = 0, block = 0;
        while (done < tone.Length)
        {
            engine.Configure(block >= 4 && block < 14 ? new AudioModSettings { LowPass = 80 } : new AudioModSettings());
            int n = engine.Read(bl, br, 2048);
            if (n <= 0) break;
            Array.Copy(bl, 0, l, done, n);
            done += n;
            block++;
        }
        Assert.True(MaxJump(l, 0, done) < 0.08f, "largest step " + MaxJump(l, 0, done));
    }
}

public class AudioModSettingsTests
{
    [Fact]
    public void Values_are_kept_in_range()
    {
        var c = new AudioModSettings
        {
            SpeedPercent = 999, PitchSemitones = -99, Reverb = 500, DelayTime = -4, DelayIntensity = 77, LowPass = 1000, HighPass = -1
        }.Clamp();

        Assert.Equal(200, c.SpeedPercent);
        Assert.Equal(-12, c.PitchSemitones);
        Assert.Equal(100, c.Reverb);
        Assert.Equal(0, c.DelayTime);
        Assert.Equal(10, c.DelayIntensity);
        Assert.Equal(100, c.LowPass);
        Assert.Equal(0, c.HighPass);
    }

    [Fact]
    public void Untouched_settings_are_neutral_and_any_change_is_not()
    {
        Assert.True(new AudioModSettings().IsNeutral);
        Assert.True(new AudioModSettings { ReverbOn = true, Reverb = 0 }.IsNeutral);          // reverb on but none of it
        Assert.True(new AudioModSettings { Reverb = 80, DelayTime = 9 }.IsNeutral);           // amounts of things that are off
        Assert.False(new AudioModSettings { SpeedPercent = 99 }.IsNeutral);
        Assert.False(new AudioModSettings { PitchSemitones = 1 }.IsNeutral);
        Assert.False(new AudioModSettings { Distort = true }.IsNeutral);
        Assert.False(new AudioModSettings { DelayOn = true }.IsNeutral);
        Assert.False(new AudioModSettings { LowPass = 1 }.IsNeutral);
        Assert.False(new AudioModSettings { HighPass = 1 }.IsNeutral);
    }

    [Fact]
    public void The_key_ignores_settings_that_are_switched_off()
    {
        Assert.Equal(new AudioModSettings { Reverb = 10 }.Key(), new AudioModSettings { Reverb = 90 }.Key());
        Assert.Equal(new AudioModSettings { DelayTime = 1 }.Key(), new AudioModSettings { DelayTime = 8 }.Key());
        Assert.NotEqual(new AudioModSettings { ReverbOn = true, Reverb = 10 }.Key(), new AudioModSettings { ReverbOn = true, Reverb = 90 }.Key());
        Assert.NotEqual(new AudioModSettings { SpeedPercent = 90 }.Key(), new AudioModSettings { SpeedPercent = 91 }.Key());
    }

    [Fact]
    public void Settings_survive_being_saved_as_json()
    {
        var s = new AudioModSettings { SpeedPercent = 84, PitchSemitones = -2, ReverbOn = true, Reverb = 24, LowPass = 7 };
        Assert.Equal(s, AudioModSettings.FromJson(s.ToJson()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[1,2,3]")]
    public void Unreadable_saved_settings_give_the_untouched_ones(string? json) =>
        Assert.True(AudioModSettings.FromJson(json).IsNeutral);

    [Fact]
    public void There_are_five_presets_each_does_something_and_is_found_again()
    {
        Assert.Equal(new[] { "Sped Up", "Nightcore", "Slowed & Reverb", "Slowed", "Daycore" }, AudioModPresets.All.Select(p => p.Name).ToArray());
        foreach (var preset in AudioModPresets.All)
        {
            Assert.False(preset.Settings.IsNeutral, preset.Name);
            Assert.Equal(preset, AudioModPresets.Match(preset.Settings));
        }
        Assert.Null(AudioModPresets.Match(new AudioModSettings()));
    }

    [Fact]
    public void The_presets_have_the_values_asked_for()
    {
        var slowedReverb = AudioModPresets.All.First(p => p.Name == "Slowed & Reverb").Settings;
        Assert.Equal(84, slowedReverb.SpeedPercent);
        Assert.Equal(-2, slowedReverb.PitchSemitones);
        Assert.True(slowedReverb.ReverbOn);
        Assert.Equal(24, slowedReverb.Reverb);
        Assert.Equal(7, slowedReverb.LowPass);

        var daycore = AudioModPresets.All.First(p => p.Name == "Daycore").Settings;
        Assert.Equal(84, daycore.SpeedPercent);
        Assert.Equal(-3, daycore.PitchSemitones);
    }
}

public class AudioModStreamTests
{
    private const int Rate = 22050;

    private static AudioModLiveStream Make(float[] tone, AudioModSettings? settings = null) =>
        new(new AudioModEngine(new ArrayFrameSource((float[])tone.Clone(), (float[])tone.Clone(), Rate), settings ?? new AudioModSettings()));

    private static float[] Sine(int frames)
    {
        var x = new float[frames];
        for (int i = 0; i < frames; i++) x[i] = (float)(0.4 * Math.Sin(2 * Math.PI * 440 * i / Rate));
        return x;
    }

    private static byte[] ReadAll(Stream s, int piece)
    {
        var all = new MemoryStream();
        var buffer = new byte[piece];
        int n;
        while ((n = s.Read(buffer, 0, piece)) > 0) all.Write(buffer, 0, n);
        return all.ToArray();
    }

    [Fact]
    public void The_stream_is_a_wav_file_of_the_right_size()
    {
        using var stream = Make(Sine(5000));
        var bytes = ReadAll(stream, 4096);

        Assert.Equal(44 + 5000 * 4, bytes.Length);
        Assert.Equal(bytes.Length, stream.Length);
        Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.Equal("WAVE", System.Text.Encoding.ASCII.GetString(bytes, 8, 4));
        Assert.Equal("data", System.Text.Encoding.ASCII.GetString(bytes, 36, 4));
        Assert.Equal(Rate, BitConverter.ToInt32(bytes, 24));
        Assert.Equal(2, BitConverter.ToInt16(bytes, 22));
        Assert.Equal(16, BitConverter.ToInt16(bytes, 34));
        Assert.Equal(5000 * 4, BitConverter.ToInt32(bytes, 40));
        Assert.Equal(36 + 5000 * 4, BitConverter.ToInt32(bytes, 4));
    }

    [Fact]
    public void Reading_in_odd_pieces_gives_the_same_bytes()
    {
        var tone = Sine(9000);
        using var a = Make(tone);
        using var b = Make(tone);
        Assert.Equal(ReadAll(a, 8192), ReadAll(b, 37));
    }

    [Fact]
    public void The_sound_is_the_song_converted_to_16_bit()
    {
        var tone = Sine(3000);
        using var stream = Make(tone);
        var bytes = ReadAll(stream, 1000);

        for (int i = 0; i < 3000; i += 97)
        {
            short expected = (short)Math.Round(tone[i] * 32767f);
            Assert.Equal(expected, BitConverter.ToInt16(bytes, 44 + i * 4));       // left
            Assert.Equal(expected, BitConverter.ToInt16(bytes, 44 + i * 4 + 2));   // right
        }
    }

    [Fact]
    public void Seeking_the_stream_reads_from_that_place()
    {
        var tone = Sine(9000);
        using var whole = Make(tone);
        var all = ReadAll(whole, 4096);

        using var stream = Make(tone);
        stream.Seek(44 + 5000 * 4, SeekOrigin.Begin);
        var rest = ReadAll(stream, 777);
        Assert.Equal(all.Skip(44 + 5000 * 4).ToArray(), rest);

        stream.Seek(44 + 100 * 4, SeekOrigin.Begin);     // and back again
        var again = new byte[400];
        Assert.Equal(400, stream.Read(again, 0, 400));
        Assert.Equal(all.Skip(44 + 100 * 4).Take(400).ToArray(), again);
    }

    [Fact]
    public void A_stream_that_is_let_go_of_gives_nothing_more()
    {
        var stream = Make(Sine(4000));
        stream.Dispose();
        Assert.Equal(0, stream.Read(new byte[100], 0, 100));
    }

    [Fact]
    public void Settings_changed_while_reading_are_in_the_sound_that_follows()
    {
        var tone = Sine(Rate * 2);
        using var stream = Make(tone);
        var buffer = new byte[Rate * 4];
        stream.Read(buffer, 0, 44);   // the header
        stream.Read(buffer, 0, 4096 * 4);

        stream.Engine.Configure(new AudioModSettings { HighPass = 100 });   // 2 kHz: the 440 Hz tone goes
        var later = new byte[Rate * 4];
        int got = 0, n;
        while (got < later.Length && (n = stream.Read(later, got, later.Length - got)) > 0) got += n;

        float peak = 0;
        for (int i = (got / 4) / 2; i < got / 4; i++) peak = Math.Max(peak, Math.Abs(BitConverter.ToInt16(later, i * 4) / 32767f));
        Assert.True(peak < 0.05f, "the 440 Hz tone should be gone after the change (peak " + peak + ")");
    }

    // ------------------------------------------------------------------ pacing: the stream does not run far ahead of the player

    private const int BytesPerSecond = Rate * 4;

    private static AudioModLiveStream Paced(int seconds, int leadMs, int maxWaitMs)
    {
        var stream = Make(Sine(Rate * seconds));
        stream.LeadMs = leadMs;
        stream.MaxWaitMs = maxWaitMs;
        return stream;
    }

    /// <summary>A seek, and the read that follows it: that first moment is let through (the player has not reported its new position yet).</summary>
    private static void SeekAndTakeTheBurst(AudioModLiveStream stream, int songSeconds)
    {
        stream.Seek(44 + (long)BytesPerSecond * songSeconds, SeekOrigin.Begin);
        var burst = new byte[16384];   // about 185 ms: longer than the 100 ms lead used here, so the next read is past it
        Assert.Equal(burst.Length, stream.Read(burst, 0, burst.Length));
    }

    [Fact]
    public void A_read_is_cut_short_so_LibVLC_cannot_pull_minutes_of_sound_at_once()
    {
        using var stream = Make(Sine(Rate * 10));
        var buffer = new byte[1 << 20];
        Assert.Equal(44, stream.Read(buffer, 0, 44));   // the header

        int n = stream.Read(buffer, 0, buffer.Length);   // LibVLC asks for far more than it needs

        Assert.InRange(n, 1, AudioModLiveStream.MaxReadBytes);
    }

    [Fact]
    public void Even_a_huge_ask_cannot_run_the_sound_far_ahead_of_the_player()
    {
        // tempo.log: the sound ran about 87 seconds ahead because a single big read was answered in one go.
        using var stream = Paced(10, leadMs: 100, maxWaitMs: 5000);
        stream.PlayerMs = 0;
        var buffer = new byte[1 << 20];
        long got = 0;
        while (true)
        {
            var read = Task.Run(() => stream.Read(buffer, 0, buffer.Length));
            if (!read.Wait(300)) break;   // it is waiting for the player: the sound is as far ahead as it may be
            Assert.NotEqual(0, read.Result);
            got += read.Result;
            Assert.True(got < BytesPerSecond * 2L, "the sound ran more than two seconds ahead of a player that has not moved");
        }
    }

    [Fact]
    public void A_read_far_ahead_of_the_player_waits_until_the_player_is_close()
    {
        using var stream = Paced(3, leadMs: 100, maxWaitMs: 5000);
        stream.PlayerMs = 0;
        SeekAndTakeTheBurst(stream, 1);   // one second into the song: a second ahead of the player
        var buffer = new byte[4096];

        var read = Task.Run(() => stream.Read(buffer, 0, buffer.Length));
        Assert.False(read.Wait(300), "the read should be waiting for the player");

        stream.PlayerMs = 1150;   // within the lead now
        Assert.True(read.Wait(3000), "the read should go on once the player has caught up");
        Assert.Equal(buffer.Length, read.Result);
    }

    [Fact]
    public void A_read_a_minute_ahead_of_the_player_is_held_back_too()
    {
        // The log showed LibVLC reading about 88 seconds ahead; an earlier version let anything over 20 seconds through as "a seek" and so
        // never held it back.
        using var stream = Paced(100, leadMs: 100, maxWaitMs: 5000);
        stream.PlayerMs = 0;
        SeekAndTakeTheBurst(stream, 60);
        var buffer = new byte[4096];

        var read = Task.Run(() => stream.Read(buffer, 0, buffer.Length));
        Assert.False(read.Wait(300), "a read a minute ahead of the player must wait");

        stream.PlayerMs = 60150;
        Assert.True(read.Wait(3000));
    }

    [Fact]
    public void A_read_gives_up_waiting_after_the_longest_wait()
    {
        using var stream = Paced(3, leadMs: 100, maxWaitMs: 200);
        stream.PlayerMs = 0;   // and it never moves (paused, or the player is slow to report a seek)
        SeekAndTakeTheBurst(stream, 1);
        var buffer = new byte[4096];

        var read = Task.Run(() => stream.Read(buffer, 0, buffer.Length));
        Assert.True(read.Wait(3000), "a read must never wait for ever");
        Assert.Equal(buffer.Length, read.Result);
        Assert.Equal(1, stream.WaitCounts.Timeouts);
    }

    [Fact]
    public void A_read_is_not_held_back_when_the_player_position_is_not_known()
    {
        using var stream = Paced(3, leadMs: 100, maxWaitMs: 5000);   // PlayerMs is still unknown
        SeekAndTakeTheBurst(stream, 1);
        var buffer = new byte[4096];

        var read = Task.Run(() => stream.Read(buffer, 0, buffer.Length));
        Assert.True(read.Wait(1000));
        Assert.Equal(0, stream.WaitCounts.Waits);
    }

    [Fact]
    public void The_first_read_after_a_seek_is_not_held_back_however_far_the_seek_went()
    {
        using var stream = Paced(40, leadMs: 100, maxWaitMs: 5000);
        stream.PlayerMs = 0;
        stream.Seek(44 + (long)BytesPerSecond * 30, SeekOrigin.Begin);   // 30 seconds on: the player is about to jump there
        var buffer = new byte[4096];

        var read = Task.Run(() => stream.Read(buffer, 0, buffer.Length));
        Assert.True(read.Wait(1000));
        Assert.Equal(0, stream.WaitCounts.Waits);
    }

    [Fact]
    public void Letting_go_of_the_stream_ends_a_wait()
    {
        var stream = Paced(3, leadMs: 100, maxWaitMs: 10000);
        stream.PlayerMs = 0;
        SeekAndTakeTheBurst(stream, 1);
        var buffer = new byte[4096];

        var read = Task.Run(() => stream.Read(buffer, 0, buffer.Length));
        Assert.False(read.Wait(200));
        stream.Dispose();
        Assert.True(read.Wait(3000), "the wait must end when the stream is let go of");
    }

    [Fact]
    public void The_sound_is_ahead_of_the_player_by_the_distance_between_them()
    {
        using var stream = Paced(3, leadMs: 0, maxWaitMs: 100);
        Assert.Null(stream.AheadMs);   // not known yet
        stream.PlayerMs = 200;
        stream.Seek(44 + BytesPerSecond, SeekOrigin.Begin);   // 1000 ms into the song
        Assert.Equal(800, stream.AheadMs);
    }
}
