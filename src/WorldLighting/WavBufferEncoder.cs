using System.Text;
using Raylib_cs;

namespace ShadowHeist.WorldLighting;

/// <summary>
/// Provides 16-bit PCM WAV encoding, envelope windows, and deterministic PRNG noise for procedural sound synthesis.
/// </summary>
public static class WavBufferEncoder
{
    public const int SampleRateHz = 22050;
    public const float TwoPi = 2f * MathF.PI;
    public const uint InitialRngSeed = 0x9E3779B9u;

    private const short BitsPerSample = 16;
    private const int BitsPerByte = 8;
    private const short ChannelCount = 1;
    private const int BytesPerSample = BitsPerSample / BitsPerByte;
    private const int WavRiffChunkBaseSize = 36;
    private const int FmtSubchunkSize = 16;
    private const short PcmAudioFormat = 1;
    private const int WavHeaderBytes = 44;
    private const float MaxPcmAmplitude = 15000f;
    private const float MinWindowSeconds = 0.001f;
    private const int XorshiftLeftA = 13;
    private const int XorshiftRightB = 17;
    private const int XorshiftLeftC = 5;
    private const uint NoiseSampleMask = 0xFFFFu;
    private const float NoiseHalfScale = 32767.5f;

    public static Sound CreateSound(byte[] wavBytes)
    {
        Wave wave = Raylib.LoadWaveFromMemory(".wav", wavBytes);
        Sound sound = Raylib.LoadSoundFromWave(wave);
        Raylib.UnloadWave(wave);
        return sound;
    }

    public static float[] AllocateSamples(float durationSeconds) =>
        new float[Math.Max(1, (int)(SampleRateHz * durationSeconds))];

    public static float AttackWindow(float time, float attackSeconds) =>
        Math.Clamp(time / MathF.Max(MinWindowSeconds, attackSeconds), 0f, 1f);

    public static float FadeOutWindow(float time, float duration, float tailSeconds) =>
        Math.Clamp((duration - time) / MathF.Max(MinWindowSeconds, tailSeconds), 0f, 1f);

    public static float NextNoise(ref uint state)
    {
        state ^= state << XorshiftLeftA;
        state ^= state >> XorshiftRightB;
        state ^= state << XorshiftLeftC;
        return ((state & NoiseSampleMask) / NoiseHalfScale) - 1f;
    }

    public static float ComputeHarmonicSum(float[] frequencies, float time)
    {
        float sum = 0f;
        for (int i = 0; i < frequencies.Length; i++)
        {
            sum += MathF.Sin(TwoPi * frequencies[i] * time);
        }

        return sum / frequencies.Length;
    }

    public static byte[] EncodePcmWav(float[] samples)
    {
        int dataBytes = samples.Length * BytesPerSample;
        using var stream = new MemoryStream(WavHeaderBytes + dataBytes);
        using var writer = new BinaryWriter(stream, Encoding.ASCII);

        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(WavRiffChunkBaseSize + dataBytes);
        writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        writer.Write(FmtSubchunkSize);
        writer.Write(PcmAudioFormat);
        writer.Write(ChannelCount);
        writer.Write(SampleRateHz);
        writer.Write(SampleRateHz * ChannelCount * BytesPerSample);
        writer.Write((short)(ChannelCount * BytesPerSample));
        writer.Write(BitsPerSample);
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(dataBytes);

        for (int i = 0; i < samples.Length; i++)
        {
            writer.Write((short)(Math.Clamp(samples[i], -1f, 1f) * MaxPcmAmplitude));
        }

        return stream.ToArray();
    }
}
