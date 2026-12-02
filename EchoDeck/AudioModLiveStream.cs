using System.Diagnostics;
using System.Text;
using NAudio.Wave;

namespace EchoDeck;

/// <summary>A song read with NAudio (Media Foundation), as two channels of float samples.</summary>
internal sealed class NAudioFrameSource : IFrameSource
{
    private readonly MediaFoundationReader _reader;
    private readonly ISampleProvider _samples;
    private readonly int _channels;
    private readonly int _blockAlign;
    private float[] _buffer = new float[16384];

    public NAudioFrameSource(string path)
    {
        _reader = new MediaFoundationReader(path);
        _samples = _reader.ToSampleProvider();
        _channels = Math.Max(1, _samples.WaveFormat.Channels);
        _blockAlign = Math.Max(1, _reader.WaveFormat.BlockAlign);
        SampleRate = _samples.WaveFormat.SampleRate;
        Length = _reader.Length / _blockAlign;
    }

    public int SampleRate { get; }
    public long Length { get; }

    public void Seek(long frame) => _reader.Position = Math.Clamp(frame, 0, Length) * _blockAlign;

    public int Read(float[] left, float[] right, int count)
    {
        int wanted = count * _channels;
        if (_buffer.Length < wanted) _buffer = new float[wanted];
        int read = _samples.Read(_buffer, 0, wanted);
        int frames = read / _channels;
        for (int i = 0; i < frames; i++)
        {
            float a = _buffer[i * _channels];
            left[i] = a;
            right[i] = _channels > 1 ? _buffer[i * _channels + 1] : a;
        }
        return frames;
    }

    public void Dispose() => _reader.Dispose();
}

/// <summary>
/// The song with Audio Mod on it, as a 16-bit stereo WAV that LibVLC reads like a file (through a StreamMediaInput, the way the vault
/// plays): a 44-byte header and then the sound, made by <see cref="AudioModEngine"/> as it is asked for. LibVLC keeps its own speed
/// (the Audio Mod speed slider), volume, equaliser, channel mode and seek bar; the stream can be read from any place (seeking).
/// </summary>
internal sealed class AudioModLiveStream : Stream
{
    private const int ChunkFrames = 2048;   // about 46 ms: small, so a moved slider is heard soon

    /// <summary>
    /// LibVLC may read a stream far ahead of what it plays (its own read-ahead), and then a moved slider is only heard once all of that
    /// has been played. So a read waits while the sound already made is more than this far ahead of the playing position.
    /// </summary>
    internal const int DefaultLeadMs = 1000;

    /// <summary>
    /// The most one read hands over. LibVLC's own read-ahead asks for far more than it needs at a time (tempo.log showed it about 87 seconds
    /// ahead of what was playing), and a read that big would be answered all at once, before any waiting could hold it back. A read may
    /// return less than asked for, so LibVLC just comes back for the rest.
    /// </summary>
    internal const int MaxReadBytes = 16384;   // about 93 ms of sound
    private const int StepMs = 10;

    private readonly AudioModEngine _engine;
    private readonly byte[] _header;
    private readonly long _dataBytes;
    private readonly byte[] _chunk = new byte[ChunkFrames * 4];
    private readonly float[] _left = new float[ChunkFrames], _right = new float[ChunkFrames];
    private readonly object _gate = new();
    private long _position;
    private long _chunkStart = -1;
    private int _chunkLength;
    private long _enginePosition = -1;
    private bool _disposed;
    private long _playerMs = -1;    // where the player is in the song (set by the window as the player reports it); -1 = not known
    private long _burstUntilSongMs; // right after a seek the player has not reported its new position yet: no waiting up to here
    private long _waits, _timeouts;

    public AudioModLiveStream(AudioModEngine engine)
    {
        _engine = engine;
        _dataBytes = engine.Length * 4;
        _header = BuildHeader(engine.SampleRate, _dataBytes);
    }

    public AudioModEngine Engine => _engine;

    /// <summary>How far ahead of the playing position the sound may be made (ms). 0 or less: no limit.</summary>
    public int LeadMs { get; set; } = DefaultLeadMs;

    /// <summary>The longest one read waits for the player to catch up (ms), so a seek or a pause can never stall LibVLC for long.</summary>
    public int MaxWaitMs { get; set; } = 300;

    /// <summary>The playing position in the song (ms), from the player. Can be set from any thread.</summary>
    public long PlayerMs
    {
        get => Volatile.Read(ref _playerMs);
        set => Volatile.Write(ref _playerMs, value);
    }

    /// <summary>How far the sound made so far is ahead of the playing position (ms); null while the position is not known.</summary>
    public long? AheadMs
    {
        get
        {
            long player = PlayerMs;
            if (player < 0) return null;
            return SongMs(Volatile.Read(ref _position)) - player;
        }
    }

    /// <summary>How often a read had to wait for the player, and how often it gave up waiting (for the log).</summary>
    public (long Waits, long Timeouts) WaitCounts => (Interlocked.Read(ref _waits), Interlocked.Read(ref _timeouts));

    private long SongMs(long streamPosition)
    {
        long dataPosition = Math.Max(0, streamPosition - _header.Length);
        return dataPosition / 4 * 1000L / Math.Max(1, _engine.SampleRate);
    }

    /// <summary>
    /// Holds a read back while the sound is far enough ahead of what is playing (see <see cref="DefaultLeadMs"/>). LibVLC's read-ahead was
    /// measured at about 88 seconds, so there is no "too far to be read-ahead" limit: how far ahead the sound is never excuses a read.
    /// Only the moment right after a seek is let through (the player has not reported where it jumped to yet).
    /// </summary>
    private void WaitForPlayer()
    {
        if (LeadMs <= 0 || PlayerMs < 0) return;
        long songMs = SongMs(Volatile.Read(ref _position));
        if (songMs <= Volatile.Read(ref _burstUntilSongMs)) return;
        long ahead = songMs - PlayerMs;
        if (ahead <= LeadMs) return;

        Interlocked.Increment(ref _waits);
        var waited = Stopwatch.StartNew();
        while (!Volatile.Read(ref _disposed) && waited.ElapsedMilliseconds < MaxWaitMs)
        {
            Thread.Sleep(StepMs);
            if (songMs - PlayerMs <= LeadMs) return;
        }
        if (!Volatile.Read(ref _disposed)) Interlocked.Increment(ref _timeouts);
    }

    internal static byte[] BuildHeader(int sampleRate, long dataBytes)
    {
        using var memory = new MemoryStream(44);
        using (var writer = new BinaryWriter(memory, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write((uint)(36 + dataBytes));
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16u);
            writer.Write((ushort)1);             // PCM
            writer.Write((ushort)2);             // channels
            writer.Write((uint)sampleRate);
            writer.Write((uint)(sampleRate * 4));
            writer.Write((ushort)4);             // bytes per frame
            writer.Write((ushort)16);            // bits per sample
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write((uint)dataBytes);
        }
        return memory.ToArray();
    }

    public override bool CanRead => true;
    public override bool CanSeek => true;
    public override bool CanWrite => false;
    public override long Length => 44 + _dataBytes;

    public override long Position
    {
        get { lock (_gate) return _position; }
        set { lock (_gate) _position = Math.Clamp(value, 0, Length); }
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        if (count > MaxReadBytes) count = MaxReadBytes;
        WaitForPlayer();   // outside the lock: Position, Seek and Dispose are never held up by the wait
        lock (_gate)
        {
            if (_disposed || count <= 0) return 0;
            int total = 0;
            while (total < count && _position < Length)
            {
                if (_position < _header.Length)
                {
                    int n = (int)Math.Min(_header.Length - _position, count - total);
                    Array.Copy(_header, (int)_position, buffer, offset + total, n);
                    _position += n;
                    total += n;
                    continue;
                }

                long dataPosition = _position - _header.Length;
                if (dataPosition >= _dataBytes) break;
                if (_chunkStart < 0 || dataPosition < _chunkStart || dataPosition >= _chunkStart + _chunkLength) FillChunk(dataPosition);
                if (_chunkLength == 0) break;

                int inChunk = (int)(dataPosition - _chunkStart);
                int copy = Math.Min(_chunkLength - inChunk, count - total);
                Array.Copy(_chunk, inChunk, buffer, offset + total, copy);
                _position += copy;
                total += copy;
            }
            return total;
        }
    }

    /// <summary>Makes the sound for the frames from <paramref name="dataPosition"/> on (the engine only moves when this is not the next frame).</summary>
    private void FillChunk(long dataPosition)
    {
        long frame = dataPosition / 4;
        if (_enginePosition != frame)
        {
            _engine.Seek(frame);
            _enginePosition = frame;
        }

        int want = (int)Math.Min(ChunkFrames, _engine.Length - frame);
        int got = want > 0 ? _engine.Read(_left, _right, want) : 0;
        for (int i = 0; i < got; i++)
        {
            WriteSample(_chunk, i * 4, _left[i]);
            WriteSample(_chunk, i * 4 + 2, _right[i]);
        }
        _chunkStart = frame * 4;
        _chunkLength = got * 4;
        _enginePosition = frame + got;
    }

    private static void WriteSample(byte[] target, int index, float value)
    {
        short s = (short)Math.Clamp((int)Math.Round(value * 32767f), -32768, 32767);
        target[index] = (byte)(s & 0xFF);
        target[index + 1] = (byte)((s >> 8) & 0xFF);
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        lock (_gate)
        {
            long target = origin switch
            {
                SeekOrigin.Begin => offset,
                SeekOrigin.Current => _position + offset,
                _ => Length + offset,
            };
            _position = Math.Clamp(target, 0, Length);
            Volatile.Write(ref _burstUntilSongMs, SongMs(_position) + Math.Max(0, LeadMs));
            return _position;
        }
    }

    public override void Flush() { }
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            lock (_gate)
            {
                _disposed = true;
                _engine.Dispose();
            }
        }
        base.Dispose(disposing);
    }
}
