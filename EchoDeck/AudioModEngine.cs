namespace EchoDeck;

/// <summary>Where the engine takes the song's sound from: a file (NAudio) or, in tests, arrays. Two channels of float samples.</summary>
internal interface IFrameSource : IDisposable
{
    int SampleRate { get; }

    /// <summary>The length of the song in frames (one frame = one sample per channel).</summary>
    long Length { get; }

    void Seek(long frame);

    /// <summary>The next frames; fewer (or none) at the end.</summary>
    int Read(float[] left, float[] right, int count);
}

internal sealed class ArrayFrameSource : IFrameSource
{
    private readonly float[] _left, _right;
    private long _position;

    public ArrayFrameSource(float[] left, float[] right, int sampleRate)
    {
        _left = left;
        _right = right;
        SampleRate = sampleRate;
    }

    public int SampleRate { get; }
    public long Length => _left.Length;
    public void Seek(long frame) => _position = Math.Clamp(frame, 0, Length);

    public int Read(float[] left, float[] right, int count)
    {
        int n = (int)Math.Min(count, Length - _position);
        if (n <= 0) return 0;
        Array.Copy(_left, (int)_position, left, 0, n);
        Array.Copy(_right, (int)_position, right, 0, n);
        _position += n;
        return n;
    }

    public void Dispose() { }
}

/// <summary>
/// Audio Mod's sound processing, live: it hands out the song a block at a time with the effects of the moment on it, and the settings
/// can change between two blocks (<see cref="Configure"/>) without a click. The length of the song never changes (speed is LibVLC's job,
/// the pitch here keeps the length), so a position in the output is the same position in the song: the timeline, seeking and the lyrics
/// stay right. Order: pitch, low / high pass, distortion, echo, reverb, soft limiter. Everything that is switched on or off or moved is
/// eased over a few thousand samples, so nothing clicks.
/// </summary>
internal sealed class AudioModEngine : IDisposable
{
    private readonly IFrameSource _source;
    private readonly int _rate;
    private readonly InputWindow _window;
    private readonly StreamingPitch _pitch;
    private readonly Biquad[] _lowPass = new Biquad[4];    // left x2, right x2
    private readonly Biquad[] _highPass = new Biquad[4];
    private readonly EchoLine _echoLeft, _echoRight;
    private readonly ReverbState _reverbLeft, _reverbRight;
    private readonly float[] _wetL = new float[8192], _wetR = new float[8192];

    private volatile AudioModSettings _wanted;
    private AudioModSettings? _applied;
    private long _position;          // the next frame to hand out
    private bool _snap = true;       // the first settings are taken at once, later ones are eased in

    private bool _pitchActive;
    private float _pitchMix;
    private double _pitchRatio = 1.0;
    private int _lowPassValue, _highPassValue;
    private float _lowMix, _highMix;   // how much of the filtered sound is in the output: eased, so switching a filter on or off does not click
    private float _distortMix, _distortTarget;
    private float _echoWet, _echoFeedback, _echoWetTarget, _echoFeedbackTarget;
    private double _echoDelayTarget;
    private float _reverbGain, _reverbTarget;

    public AudioModEngine(IFrameSource source, AudioModSettings initial)
    {
        _source = source;
        _rate = source.SampleRate;
        _wanted = initial.Clamp();
        _window = new InputWindow(source);
        _pitch = new StreamingPitch(_window, _rate);
        for (int i = 0; i < 4; i++)
        {
            _lowPass[i] = new Biquad();
            _highPass[i] = new Biquad();
        }
        int echoLength = (int)(AudioModDsp.EchoSeconds(10) * _rate) + 8;
        _echoLeft = new EchoLine(echoLength);
        _echoRight = new EchoLine(echoLength);
        _reverbLeft = new ReverbState(_rate, 0);
        _reverbRight = new ReverbState(_rate, 23);
        _window.Reset(0);
    }

    public int SampleRate => _rate;

    /// <summary>For the log: whether the pitch shift is running, how far it is blended in (0..1) and the ratio it uses.</summary>
    internal (bool Active, float Mix, double Ratio) PitchState => (_pitchActive, _pitchMix, _pitchRatio);
    public long Length => _source.Length;

    /// <summary>The settings to use from the next block on. Can be called from any thread.</summary>
    public void Configure(AudioModSettings settings) => _wanted = settings.Clamp();

    /// <summary>Continues from another frame of the song (the effects' tails are dropped, the settings stay).</summary>
    public void Seek(long frame)
    {
        _position = Math.Clamp(frame, 0, Length);
        _window.Reset(_position);
        _pitchActive = false;
        _pitchMix = 0;
        _lowMix = 0f;    // the filters start empty after a jump: they fade in instead of ticking
        _highMix = 0f;
        foreach (var b in _lowPass) b.Clear();
        foreach (var b in _highPass) b.Clear();
        _echoLeft.Clear();
        _echoRight.Clear();
        _reverbLeft.Clear();
        _reverbRight.Clear();
    }

    /// <summary>The next <paramref name="count"/> frames with the effects on them; fewer at the end of the song.</summary>
    public int Read(float[] left, float[] right, int count)
    {
        count = (int)Math.Min(Math.Min(count, left.Length), Length - _position);
        if (count <= 0) return 0;

        var s = _wanted;
        if (!ReferenceEquals(s, _applied)) Apply(s);

        // the song itself
        _window.Ensure(_position + count);
        for (int i = 0; i < count; i++)
        {
            left[i] = _window.Left(_position + i);
            right[i] = _window.Right(_position + i);
        }

        // 1) pitch (the length stays): the shifted sound fades in over the plain one, and out again
        bool wantPitch = s.PitchSemitones != 0;
        if (wantPitch) _pitchRatio = Math.Pow(2, s.PitchSemitones / 12.0);
        if (wantPitch && !_pitchActive)
        {
            _pitch.Reset(_position);
            _pitchActive = true;
            _pitchMix = 0;
        }
        if (_pitchActive)
        {
            for (int done = 0; done < count; done += _wetL.Length)
            {
                int n = Math.Min(_wetL.Length, count - done);
                _pitch.Block(n, _pitchRatio, _wetL, _wetR);
                float target = wantPitch ? 1f : 0f;
                for (int i = 0; i < n; i++)
                {
                    _pitchMix = Approach(_pitchMix, target, 1f / 1024);
                    left[done + i] += (_wetL[i] - left[done + i]) * _pitchMix;
                    right[done + i] += (_wetR[i] - right[done + i]) * _pitchMix;
                }
            }
            if (!wantPitch && _pitchMix <= 0f) _pitchActive = false;
        }

        // 2) low / high pass, 3) distortion
        bool lowOn = _lowPassValue > 0 || _lowMix > 0, highOn = _highPassValue > 0 || _highMix > 0;
        bool distortOn = _distortTarget > 0 || _distortMix > 0;
        if (lowOn || highOn || distortOn)
        {
            const double drive = 3.0;
            double scale = 1.0 / Math.Tanh(drive);
            float lowTarget = _lowPassValue > 0 ? 1f : 0f, highTarget = _highPassValue > 0 ? 1f : 0f;
            for (int i = 0; i < count; i++)
            {
                float l = left[i], r = right[i];
                if (lowOn)
                {
                    _lowMix = Approach(_lowMix, lowTarget, 1f / 1024);
                    float fl = _lowPass[1].Process(_lowPass[0].Process(l)), fr = _lowPass[3].Process(_lowPass[2].Process(r));
                    l += (fl - l) * _lowMix;
                    r += (fr - r) * _lowMix;
                }
                if (highOn)
                {
                    _highMix = Approach(_highMix, highTarget, 1f / 1024);
                    float fl = _highPass[1].Process(_highPass[0].Process(l)), fr = _highPass[3].Process(_highPass[2].Process(r));
                    l += (fl - l) * _highMix;
                    r += (fr - r) * _highMix;
                }
                if (distortOn)
                {
                    _distortMix = Approach(_distortMix, _distortTarget, 1f / 1024);
                    if (_distortMix > 0f)
                    {
                        float dl = (float)(Math.Tanh(drive * l) * scale), dr = (float)(Math.Tanh(drive * r) * scale);
                        l += (dl - l) * _distortMix;
                        r += (dr - r) * _distortMix;
                    }
                }
                left[i] = l;
                right[i] = r;
            }
            if (_lowPassValue == 0 && _lowMix <= 0f) foreach (var b in _lowPass) b.Clear();
            if (_highPassValue == 0 && _highMix <= 0f) foreach (var b in _highPass) b.Clear();
        }

        // 4) echo
        if (_echoWetTarget > 0 || _echoWet > 0 || _echoFeedback > 0)
        {
            for (int i = 0; i < count; i++)
            {
                _echoWet = Approach(_echoWet, _echoWetTarget, 1f / 2048);
                _echoFeedback = Approach(_echoFeedback, _echoFeedbackTarget, 1f / 2048);
                left[i] = _echoLeft.Process(left[i], _echoDelayTarget, _echoFeedback, _echoWet);
                right[i] = _echoRight.Process(right[i], _echoDelayTarget, _echoFeedback, _echoWet);
            }
            if (_echoWetTarget <= 0 && _echoWet <= 0 && _echoFeedback <= 0)
            {
                _echoLeft.Clear();
                _echoRight.Clear();
            }
        }

        // 5) reverb
        if (_reverbTarget > 0 || _reverbGain > 0)
        {
            for (int i = 0; i < count; i++)
            {
                _reverbGain = Approach(_reverbGain, _reverbTarget, 1f / 4096);
                float input = (left[i] + right[i]) * 0.5f * 0.0411f;   // 0.0411: as loud as the sound itself at full amount, for the same sound in both channels
                left[i] += _reverbLeft.Process(input) * _reverbGain;
                right[i] += _reverbRight.Process(input) * _reverbGain;
            }
            if (_reverbTarget <= 0 && _reverbGain <= 0)
            {
                _reverbLeft.Clear();
                _reverbRight.Clear();
            }
        }

        // 6) a soft limiter, so a loud result is rounded off instead of clipping
        for (int i = 0; i < count; i++)
        {
            left[i] = Soft(left[i]);
            right[i] = Soft(right[i]);
        }

        _position += count;
        long keep = _position;
        if (_pitchActive) keep = Math.Min(keep, _pitch.OldestInputNeeded);
        _window.TrimBefore(keep - 16384);
        return count;
    }

    private void Apply(AudioModSettings s)
    {
        _applied = s;

        if (s.LowPass != _lowPassValue)
        {
            _lowPassValue = s.LowPass;
            if (s.LowPass > 0)
            {
                double hz = AudioModDsp.LowPassHz(s.LowPass, _rate);
                foreach (var b in _lowPass) b.Set(lowPass: true, hz, _rate);
            }
        }
        if (s.HighPass != _highPassValue)
        {
            _highPassValue = s.HighPass;
            if (s.HighPass > 0)
            {
                double hz = AudioModDsp.HighPassHz(s.HighPass, _rate);
                foreach (var b in _highPass) b.Set(lowPass: false, hz, _rate);
            }
        }

        _distortTarget = s.Distort ? 1f : 0f;
        _echoWetTarget = s.DelayOn ? (float)(0.2 + s.DelayIntensity * 0.05) : 0f;
        _echoFeedbackTarget = s.DelayOn ? (float)(0.15 + s.DelayIntensity * 0.055) : 0f;
        _echoDelayTarget = AudioModDsp.EchoSeconds(s.DelayTime) * _rate;
        _reverbTarget = s.ReverbOn ? (float)Math.Sqrt(s.Reverb / 100.0) : 0f;   // measured: a straight 24 % was 12.5 dB under the song (not heard); this makes it 6.3 dB, and 100 % is still as loud as the song

        if (_snap)
        {
            // the first settings of a song are in place from its first sample
            _snap = false;
            _distortMix = _distortTarget;
            _lowMix = _lowPassValue > 0 ? 1f : 0f;
            _highMix = _highPassValue > 0 ? 1f : 0f;
            _echoWet = _echoWetTarget;
            _echoFeedback = _echoFeedbackTarget;
            _reverbGain = _reverbTarget;
            _echoLeft.Snap(_echoDelayTarget);
            _echoRight.Snap(_echoDelayTarget);
        }
    }

    private static float Approach(float value, float target, float step) =>
        value < target ? Math.Min(target, value + step) : Math.Max(target, value - step);

    private static float Soft(float x)
    {
        float a = Math.Abs(x);
        if (a <= 0.95f) return x;
        float y = 0.95f + 0.05f * (float)Math.Tanh((a - 0.95f) / 0.05f);
        return x < 0 ? -y : y;
    }

    public void Dispose() => _source.Dispose();

    // ------------------------------------------------------------------ the song's samples, a window of them

    /// <summary>The part of the song that is being worked on: read from the source as it is needed, and let go of as it falls behind.</summary>
    internal sealed class InputWindow
    {
        private readonly IFrameSource _source;
        private float[] _l = new float[1 << 16], _r = new float[1 << 16];
        private readonly float[] _tl = new float[8192], _tr = new float[8192];
        private long _base;
        private int _count;

        public InputWindow(IFrameSource source) => _source = source;

        private long End => _base + _count;

        public void Reset(long frame)
        {
            _base = frame;
            _count = 0;
            _source.Seek(frame);
        }

        /// <summary>Makes sure the frames up to (not including) <paramref name="end"/> are held, as far as the song goes.</summary>
        public void Ensure(long end)
        {
            end = Math.Min(end, _source.Length);
            while (End < end)
            {
                int want = (int)Math.Min(Math.Max(end - End, 4096), Math.Min(_tl.Length, _source.Length - End));
                if (want <= 0) break;
                int got = _source.Read(_tl, _tr, want);
                if (got <= 0) break;
                if (_count + got > _l.Length)
                {
                    int bigger = Math.Max(_count + got, _l.Length * 2);
                    Array.Resize(ref _l, bigger);
                    Array.Resize(ref _r, bigger);
                }
                Array.Copy(_tl, 0, _l, _count, got);
                Array.Copy(_tr, 0, _r, _count, got);
                _count += got;
            }
        }

        public void TrimBefore(long frame)
        {
            int drop = (int)Math.Clamp(frame - _base, 0, _count);
            if (drop < 16384) return;
            Array.Copy(_l, drop, _l, 0, _count - drop);
            Array.Copy(_r, drop, _r, 0, _count - drop);
            _base += drop;
            _count -= drop;
        }

        public float Left(long i) { long k = i - _base; return k >= 0 && k < _count ? _l[k] : 0f; }
        public float Right(long i) { long k = i - _base; return k >= 0 && k < _count ? _r[k] : 0f; }
        public float Mono(long i) => (Left(i) + Right(i)) * 0.5f;
    }

    // ------------------------------------------------------------------ pitch (length-preserving, streaming)

    /// <summary>
    /// WSOLA stretches the sound by the pitch ratio and the result is read at that speed: the pitch is moved and the length is not.
    /// Short overlapping pieces are laid at a fixed spacing, each taken from where it fits the previous piece best, and the
    /// input position advances by (spacing / ratio) per piece, so a change of the ratio takes effect at once without a break.
    /// </summary>
    internal sealed class StreamingPitch
    {
        private readonly InputWindow _in;
        private readonly int _n, _h, _delta;
        private readonly float[] _win, _firstWin, _reference;
        private double _nominal;
        private long _previous;
        private int _frameNumber;
        private float[] _sl = new float[1 << 15], _sr = new float[1 << 15], _norm = new float[1 << 15];
        private long _sBase;
        private int _sLength;
        private long _ready;
        private double _readPosition;

        public StreamingPitch(InputWindow input, int sampleRate)
        {
            _in = input;
            // About 41 ms. The first version used 23 ms and a low bass note (55 Hz = 18 ms a cycle) wobbled and smeared when shifted: on a chord
            // with a bass note only 58 % of the sound stayed on the notes it should be on (the rest was smear, heard as mud), and with 41 ms
            // 99.9 % does (measured in a Python port); a longer window gives up a little of the drums' sharpness, so no more than this.
            _n = Math.Max(512, (int)Math.Round(0.0408 * sampleRate / 2) * 2);
            _h = _n / 2;
            _delta = _n / 4;
            _win = new float[_n];
            for (int i = 0; i < _n; i++) _win[i] = (float)(0.5 - 0.5 * Math.Cos(2 * Math.PI * i / _n));
            _firstWin = (float[])_win.Clone();
            for (int i = 0; i < _h; i++) _firstWin[i] = 1f;   // the first piece does not fade in: a start or a seek must not click
            _reference = new float[_h / 4 + 1];
        }

        /// <summary>The oldest frame of the song this still needs.</summary>
        public long OldestInputNeeded => Math.Min(_previous, (long)_nominal - _delta) - _n;

        public void Reset(long inputFrame)
        {
            _nominal = inputFrame;
            _previous = inputFrame;
            _frameNumber = 0;
            _sBase = 0;
            _sLength = 0;
            _ready = 0;
            _readPosition = 0;
        }

        public void Block(int count, double ratio, float[] outLeft, float[] outRight)
        {
            for (int j = 0; j < count; j++)
            {
                while (_ready < (long)_readPosition + 4) Frame(ratio);
                long i = (long)Math.Floor(_readPosition);
                float f = (float)(_readPosition - i);
                outLeft[j] = Cubic(Stage(_sl, i - 1), Stage(_sl, i), Stage(_sl, i + 1), Stage(_sl, i + 2), f);
                outRight[j] = Cubic(Stage(_sr, i - 1), Stage(_sr, i), Stage(_sr, i + 1), Stage(_sr, i + 2), f);
                _readPosition += ratio;
            }

            // let go of what has been read
            int drop = (int)((long)_readPosition - 8 - _sBase);
            if (drop > 4096)
            {
                int keep = _sLength - drop;
                Array.Copy(_sl, drop, _sl, 0, keep);
                Array.Copy(_sr, drop, _sr, 0, keep);
                Array.Copy(_norm, drop, _norm, 0, keep);
                _sBase += drop;
                _sLength = keep;
            }
        }

        private void Frame(double ratio)
        {
            long nominal = (long)Math.Round(_nominal);
            _in.Ensure(nominal + _delta + _n + 8);

            long pos;
            if (_frameNumber == 0)
            {
                pos = nominal;
            }
            else
            {
                long referenceStart = _previous + _h;
                for (int i = 0, k = 0; i < _h; i += 4, k++) _reference[k] = _in.Mono(referenceStart + i);
                long lo = nominal - _delta, hi = nominal + _delta;
                long best = lo;
                double bestValue = double.MinValue;
                for (long c = lo; c <= hi; c += 2)
                {
                    double v = Similarity(c);
                    if (v > bestValue) { bestValue = v; best = c; }
                }
                long around = best;
                for (long c = around - 1; c <= around + 1; c += 2)
                {
                    if (c < lo || c > hi) continue;
                    double v = Similarity(c);
                    if (v > bestValue) { bestValue = v; best = c; }
                }
                pos = best;
            }

            long outPos = (long)_frameNumber * _h;
            int need = (int)(outPos + _n - _sBase);
            if (need > _sLength)
            {
                if (need > _sl.Length)
                {
                    int bigger = Math.Max(need, _sl.Length * 2);
                    Array.Resize(ref _sl, bigger);
                    Array.Resize(ref _sr, bigger);
                    Array.Resize(ref _norm, bigger);
                }
                Array.Clear(_sl, _sLength, need - _sLength);
                Array.Clear(_sr, _sLength, need - _sLength);
                Array.Clear(_norm, _sLength, need - _sLength);
                _sLength = need;
            }

            var w = _frameNumber == 0 ? _firstWin : _win;
            int a = (int)(outPos - _sBase);
            for (int i = 0; i < _n; i++)
            {
                float wi = w[i];
                _sl[a + i] += _in.Left(pos + i) * wi;
                _sr[a + i] += _in.Right(pos + i) * wi;
                _norm[a + i] += wi;
            }
            _previous = pos;
            _frameNumber++;
            _ready = (long)_frameNumber * _h;
            _nominal += _h / ratio;
        }

        private double Similarity(long candidate)
        {
            double sum = 0;
            for (int i = 0, k = 0; i < _h; i += 4, k++) sum += (double)_in.Mono(candidate + i) * _reference[k];
            return sum;
        }

        private float Stage(float[] x, long i)
        {
            long j = i - _sBase;
            if (j < 0 || j >= _sLength) return 0f;
            float n = _norm[j];
            return n > 1e-3f ? x[j] / n : 0f;
        }

        private static float Cubic(float p0, float p1, float p2, float p3, float f) =>
            p1 + 0.5f * f * (p2 - p0 + f * (2 * p0 - 5 * p1 + 4 * p2 - p3 + f * (3 * (p1 - p2) + p3 - p0)));
    }

    // ------------------------------------------------------------------ the other effects, with the memory they need between blocks

    private sealed class Biquad
    {
        private double _b0, _b1, _b2, _a1, _a2, _z1, _z2;

        public void Set(bool lowPass, double hz, int sampleRate)
        {
            double w0 = 2 * Math.PI * hz / sampleRate, cos = Math.Cos(w0), alpha = Math.Sin(w0) / (2 * 0.7071);
            double b0, b1, b2;
            if (lowPass) { b0 = (1 - cos) / 2; b1 = 1 - cos; b2 = (1 - cos) / 2; }
            else { b0 = (1 + cos) / 2; b1 = -(1 + cos); b2 = (1 + cos) / 2; }
            double a0 = 1 + alpha;
            _b0 = b0 / a0; _b1 = b1 / a0; _b2 = b2 / a0;
            _a1 = -2 * cos / a0; _a2 = (1 - alpha) / a0;
        }

        public void Clear() { _z1 = 0; _z2 = 0; }

        public float Process(float x)
        {
            double o = _b0 * x + _z1;
            _z1 = _b1 * x - _a1 * o + _z2;
            _z2 = _b2 * x - _a2 * o;
            return (float)o;
        }
    }

    private sealed class EchoLine
    {
        private readonly float[] _buffer;
        private int _write;
        private double _delay = -1;

        public EchoLine(int length) => _buffer = new float[Math.Max(16, length)];

        public void Snap(double delay) => _delay = Math.Min(delay, _buffer.Length - 2);
        public void Clear() { Array.Clear(_buffer); _write = 0; }

        public float Process(float x, double target, float feedback, float wet)
        {
            target = Math.Min(target, _buffer.Length - 2);
            if (_delay < 0) _delay = target;
            // a moved time glides (like a tape delay) instead of jumping, which would click
            _delay = _delay < target ? Math.Min(target, _delay + 0.125) : Math.Max(target, _delay - 0.125);

            double read = _write - _delay;
            while (read < 0) read += _buffer.Length;
            int i0 = (int)read;
            int i1 = i0 + 1 == _buffer.Length ? 0 : i0 + 1;
            float frac = (float)(read - i0);
            float echo = _buffer[i0] * (1 - frac) + _buffer[i1] * frac;

            _buffer[_write] = x + feedback * echo;
            if (++_write == _buffer.Length) _write = 0;
            return x + wet * echo;
        }
    }

    private sealed class ReverbState
    {
        private static readonly int[] CombTuning = { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 };
        private static readonly int[] AllPassTuning = { 556, 441, 341, 225 };
        private const float Feedback = 0.7f * 0.28f + 0.7f, Damp = 0.5f * 0.4f;

        private readonly float[][] _combs, _allPasses;
        private readonly int[] _combIndex, _allPassIndex;
        private readonly float[] _combStore;

        public ReverbState(int sampleRate, int spread)
        {
            double scale = sampleRate / 44100.0;
            _combs = CombTuning.Select(t => new float[Math.Max(1, (int)Math.Round((t + spread) * scale))]).ToArray();
            _allPasses = AllPassTuning.Select(t => new float[Math.Max(1, (int)Math.Round((t + spread) * scale))]).ToArray();
            _combIndex = new int[_combs.Length];
            _allPassIndex = new int[_allPasses.Length];
            _combStore = new float[_combs.Length];
        }

        public void Clear()
        {
            foreach (var b in _combs) Array.Clear(b);
            foreach (var b in _allPasses) Array.Clear(b);
            Array.Clear(_combIndex);
            Array.Clear(_allPassIndex);
            Array.Clear(_combStore);
        }

        public float Process(float input)
        {
            float sum = 0f;
            for (int c = 0; c < _combs.Length; c++)
            {
                var buffer = _combs[c];
                int index = _combIndex[c];
                float v = buffer[index];
                _combStore[c] = v * (1 - Damp) + _combStore[c] * Damp;
                buffer[index] = input + _combStore[c] * Feedback;
                sum += v;
                if (++index >= buffer.Length) index = 0;
                _combIndex[c] = index;
            }
            for (int a = 0; a < _allPasses.Length; a++)
            {
                var buffer = _allPasses[a];
                int index = _allPassIndex[a];
                float stored = buffer[index];
                float v = sum;
                sum = -v + stored;
                buffer[index] = v + stored * 0.5f;
                if (++index >= buffer.Length) index = 0;
                _allPassIndex[a] = index;
            }
            return sum;
        }
    }
}
