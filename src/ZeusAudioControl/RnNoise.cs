using System.IO;
using System.Runtime.InteropServices;
using NAudio.Wave;

namespace ZeusAudioControl;

/// <summary>
/// Optional RNNoise (BSD-3-Clause, vendored in third_party/rnnoise) native
/// library. When rnnoise.dll is missing the AI stage is skipped and the
/// classic Smart Voice chain keeps working unchanged.
/// </summary>
internal static class RnNoiseNative
{
    private static readonly Lazy<bool> Loaded = new(TryLoad);

    public static bool Available => Loaded.Value;

    internal delegate IntPtr Create(IntPtr model);
    internal delegate float ProcessFrame(IntPtr state, float[] output, float[] input);
    internal delegate void Destroy(IntPtr state);

    internal static Create? CreateState;
    internal static ProcessFrame? Process;
    internal static Destroy? DestroyState;

    private static bool TryLoad()
    {
        var candidates = new List<string>();
        if (Environment.GetEnvironmentVariable("ZEUS_RNNOISE_PATH") is { Length: > 0 } custom)
            candidates.Add(custom);
        candidates.Add(Path.Combine(AppContext.BaseDirectory,
            OperatingSystem.IsWindows() ? "rnnoise.dll" : "librnnoise.so"));
        candidates.Add("rnnoise");
        foreach (var candidate in candidates)
        {
            if (!NativeLibrary.TryLoad(candidate, out var handle)) continue;
            try
            {
                CreateState = Marshal.GetDelegateForFunctionPointer<Create>(
                    NativeLibrary.GetExport(handle, "rnnoise_create"));
                Process = Marshal.GetDelegateForFunctionPointer<ProcessFrame>(
                    NativeLibrary.GetExport(handle, "rnnoise_process_frame"));
                DestroyState = Marshal.GetDelegateForFunctionPointer<Destroy>(
                    NativeLibrary.GetExport(handle, "rnnoise_destroy"));
                return true;
            }
            catch (EntryPointNotFoundException)
            {
                CreateState = null; Process = null; DestroyState = null;
            }
        }
        return false;
    }
}

/// <summary>
/// AI noise reduction stage for the microphone chain. RNNoise works on mono
/// 48 kHz frames of 480 samples (10 ms) in int16 float range; this provider
/// deinterleaves channels, resamples when needed, buffers whole frames and
/// mixes wet/dry by intensity with the dry signal delayed by the RNNoise
/// look-ahead (960 samples) so partial intensity does not comb-filter.
/// Added latency is about 20-30 ms.
/// </summary>
internal sealed class AiNoiseProvider : ISampleProvider, IDisposable
{
    internal const int FrameSize = 480;
    internal const int LagSamples = 960;

    private readonly ISampleProvider source;
    private readonly float intensity;
    private readonly int channels;
    private readonly Channel[] states;
    private float[] work = [];

    private sealed class Channel
    {
        public IntPtr State;
        public readonly Queue<float> Input48 = new();
        public readonly Queue<float> Output48 = new();
        public readonly Queue<float> Output = new();
        public readonly float[] DryDelay = new float[LagSamples];
        public int DryCursor;
        public double InPhase;
        public double OutPhase;
        public float LastInput;
        public float LastOutput48;
    }

    public AiNoiseProvider(ISampleProvider source, double intensityPercent)
    {
        this.source = source;
        intensity = (float)Math.Clamp(intensityPercent / 100, 0, 1);
        channels = source.WaveFormat.Channels;
        states = new Channel[channels];
        for (var i = 0; i < channels; i++)
        {
            states[i] = new Channel
            {
                State = RnNoiseNative.Available ? RnNoiseNative.CreateState!(IntPtr.Zero) : IntPtr.Zero
            };
        }
    }

    public WaveFormat WaveFormat => source.WaveFormat;
    public float VoiceProbability { get; private set; }
    public bool Active => states.Length > 0 && states[0].State != IntPtr.Zero;

    public int Read(float[] buffer, int offset, int count)
    {
        var read = source.Read(buffer, offset, count);
        if (!Active || intensity <= 0) return read;
        if (work.Length < read) work = new float[read];
        Array.Copy(buffer, offset, work, 0, read);
        var frames = read / channels;
        var rate = WaveFormat.SampleRate;
        for (var c = 0; c < channels; c++)
        {
            var channel = states[c];
            for (var frame = 0; frame < frames; frame++)
                ResampleIn(channel, work[frame * channels + c], rate);
            ProcessFrames(channel);
            ResampleOut(channel, rate);
            for (var frame = 0; frame < frames; frame++)
                buffer[offset + frame * channels + c] =
                    channel.Output.Count > 0 ? channel.Output.Dequeue() : 0f;
        }
        return read;
    }

    private static void ResampleIn(Channel channel, float sample, int rate)
    {
        if (rate == 48000) { channel.Input48.Enqueue(sample); return; }
        var step = rate / 48000.0;
        while (channel.InPhase < 1)
        {
            channel.Input48.Enqueue(channel.LastInput + (sample - channel.LastInput) * (float)channel.InPhase);
            channel.InPhase += step;
        }
        channel.InPhase -= 1;
        channel.LastInput = sample;
    }

    private void ProcessFrames(Channel channel)
    {
        var input = new float[FrameSize];
        var output = new float[FrameSize];
        while (channel.Input48.Count >= FrameSize)
        {
            for (var i = 0; i < FrameSize; i++) input[i] = channel.Input48.Dequeue() * 32768f;
            VoiceProbability = RnNoiseNative.Process!(channel.State, output, input);
            for (var i = 0; i < FrameSize; i++)
            {
                var dry = channel.DryDelay[channel.DryCursor];
                channel.DryDelay[channel.DryCursor] = input[i] / 32768f;
                channel.DryCursor = (channel.DryCursor + 1) % LagSamples;
                var wet = output[i] / 32768f;
                channel.Output48.Enqueue(dry * (1 - intensity) + wet * intensity);
            }
        }
    }

    private static void ResampleOut(Channel channel, int rate)
    {
        if (rate == 48000)
        {
            while (channel.Output48.Count > 0) channel.Output.Enqueue(channel.Output48.Dequeue());
            return;
        }
        var step = 48000.0 / rate;
        while (channel.Output48.Count > 1)
        {
            var current = channel.Output48.Peek();
            channel.Output.Enqueue(channel.LastOutput48 + (current - channel.LastOutput48) * (float)Math.Min(1, channel.OutPhase));
            channel.OutPhase += step;
            while (channel.OutPhase >= 1 && channel.Output48.Count > 0)
            {
                channel.LastOutput48 = channel.Output48.Dequeue();
                channel.OutPhase -= 1;
            }
        }
    }

    public void Dispose()
    {
        foreach (var channel in states)
        {
            if (channel.State != IntPtr.Zero) RnNoiseNative.DestroyState?.Invoke(channel.State);
            channel.State = IntPtr.Zero;
        }
    }
}
