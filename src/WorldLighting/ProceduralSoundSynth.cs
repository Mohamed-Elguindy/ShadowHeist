using Raylib_cs;

namespace ShadowHeist.WorldLighting;

/// <summary>
/// Synthesizes layered procedural stealth sound effects (footsteps, broken glass crunch, loot pickup, alarms, breaker switches, and mission outcome cues).
/// </summary>
public static class ProceduralSoundSynth
{
    private const float AttackSeconds = 0.004f;
    private const float TailSeconds = 0.025f;

    private static readonly float[] GlassBurstTimes = [0.00f, 0.032f, 0.075f, 0.130f];
    private static readonly float[] GlassBurstGains = [1.00f, 0.72f, 0.48f, 0.28f];
    private static readonly float[] GlassResonanceHz = [2650f, 4120f, 5880f];
    private static readonly float[] VictoryChordHz = [523.25f, 659.25f, 783.99f];

    public static Sound CreateSound(byte[] wavBytes) =>
        WavBufferEncoder.CreateSound(wavBytes);

    public static byte[] BuildFootstepWav(bool isSprint)
    {
        float duration = isSprint ? 0.115f : 0.095f;
        float startHz = isSprint ? 185f : 135f;
        float endHz = isSprint ? 50f : 44f;
        float gritMix = isSprint ? 0.34f : 0.20f;
        float gain = isSprint ? 0.85f : 0.60f;

        float[] samples = WavBufferEncoder.AllocateSamples(duration);
        uint rng = WavBufferEncoder.InitialRngSeed;
        float phase = 0f;
        float filteredNoise = 0f;

        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / WavBufferEncoder.SampleRateHz;
            float env = MathF.Exp(-t * 36f) * WavBufferEncoder.AttackWindow(t, AttackSeconds);
            float sweepHz = endHz + ((startHz - endHz) * MathF.Exp(-t * 48f));
            phase += WavBufferEncoder.TwoPi * sweepHz / WavBufferEncoder.SampleRateHz;

            float rawNoise = WavBufferEncoder.NextNoise(ref rng);
            filteredNoise += 0.26f * (rawNoise - filteredNoise);
            samples[i] = ((MathF.Sin(phase) * env) + (filteredNoise * MathF.Exp(-t * 48f) * gritMix)) * gain;
        }

        return WavBufferEncoder.EncodePcmWav(samples);
    }

    public static byte[] BuildBrokenGlassWav()
    {
        const float duration = 0.25f;
        float[] samples = WavBufferEncoder.AllocateSamples(duration);
        uint rng = WavBufferEncoder.InitialRngSeed ^ 0xA5A5u;
        float prevRawNoise = 0f;

        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / WavBufferEncoder.SampleRateHz;
            float rawNoise = WavBufferEncoder.NextNoise(ref rng);
            float highPassNoise = (rawNoise - prevRawNoise) * 0.5f;
            prevRawNoise = rawNoise;

            float sum = 0f;
            for (int b = 0; b < GlassBurstTimes.Length; b++)
            {
                float dt = t - GlassBurstTimes[b];
                if (dt < 0f)
                {
                    continue;
                }

                float crackle = highPassNoise * MathF.Exp(-dt * 68f);
                float shardTone = WavBufferEncoder.ComputeHarmonicSum(GlassResonanceHz, dt + (b * 0.01f)) * MathF.Exp(-dt * 30f);
                sum += GlassBurstGains[b] * ((crackle * 0.68f) + (shardTone * 0.32f));
            }

            samples[i] = sum * WavBufferEncoder.AttackWindow(t, 0.002f) * WavBufferEncoder.FadeOutWindow(t, duration, TailSeconds);
        }

        return WavBufferEncoder.EncodePcmWav(samples);
    }

    public static byte[] BuildLootPickupWav()
    {
        const float duration = 0.26f;
        float[] samples = WavBufferEncoder.AllocateSamples(duration);
        uint rng = WavBufferEncoder.InitialRngSeed ^ 0x3C3Cu;

        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / WavBufferEncoder.SampleRateHz;
            float latchClick = ((WavBufferEncoder.NextNoise(ref rng) * 0.35f) + (MathF.Sin(WavBufferEncoder.TwoPi * 920f * t) * 0.5f)) * MathF.Exp(-t * 95f);
            float note1 = MathF.Sin(WavBufferEncoder.TwoPi * 880f * t) * MathF.Exp(-t * 16f);
            float dt2 = MathF.Max(0f, t - 0.065f);
            float note2 = t >= 0.065f ? MathF.Sin(WavBufferEncoder.TwoPi * 1318.5f * dt2) * MathF.Exp(-dt2 * 13f) : 0f;
            samples[i] = ((latchClick * 0.45f) + (note1 * 0.40f) + (note2 * 0.55f)) * WavBufferEncoder.FadeOutWindow(t, duration, TailSeconds);
        }

        return WavBufferEncoder.EncodePcmWav(samples);
    }

    public static byte[] BuildAlarmSirenWav(bool withLaserZap)
    {
        const float duration = 0.58f;
        float[] samples = WavBufferEncoder.AllocateSamples(duration);
        uint rng = WavBufferEncoder.InitialRngSeed ^ 0xF00Du;
        float phase = 0f;

        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / WavBufferEncoder.SampleRateHz;
            float sirenHz = 660f + (150f * MathF.Sin(WavBufferEncoder.TwoPi * 4.6f * t));
            phase += WavBufferEncoder.TwoPi * sirenHz / WavBufferEncoder.SampleRateHz;
            float klaxon = (MathF.Sin(phase) + (0.24f * MathF.Sin(2f * phase)) + (0.12f * MathF.Sin(3f * phase))) * 0.52f;

            float zap = 0f;
            if (withLaserZap && t < 0.055f)
            {
                float zapHz = 1800f - (1400f * (t / 0.055f));
                zap = ((MathF.Sin(WavBufferEncoder.TwoPi * zapHz * t) * 0.5f) + (WavBufferEncoder.NextNoise(ref rng) * 0.4f)) * MathF.Exp(-t * 45f);
            }

            samples[i] = (klaxon + zap) * WavBufferEncoder.AttackWindow(t, 0.015f) * WavBufferEncoder.FadeOutWindow(t, duration, 0.05f);
        }

        return WavBufferEncoder.EncodePcmWav(samples);
    }

    public static byte[] BuildPowerSwitchWav(bool powerOn)
    {
        const float duration = 0.25f;
        float[] samples = WavBufferEncoder.AllocateSamples(duration);
        uint rng = WavBufferEncoder.InitialRngSeed ^ 0x7777u;
        float startHz = powerOn ? 70f : 210f;
        float endHz = powerOn ? 225f : 52f;
        float phase = 0f;

        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / WavBufferEncoder.SampleRateHz;
            float progress = Math.Clamp(t / duration, 0f, 1f);
            float clack = ((WavBufferEncoder.NextNoise(ref rng) * 0.55f) + MathF.Sin(WavBufferEncoder.TwoPi * 240f * t)) * MathF.Exp(-t * 85f);
            float humHz = startHz + ((endHz - startHz) * progress);
            phase += WavBufferEncoder.TwoPi * humHz / WavBufferEncoder.SampleRateHz;
            float hum = MathF.Sin(phase) * MathF.Exp(-t * 7f) * 0.50f;
            samples[i] = (clack + hum) * WavBufferEncoder.FadeOutWindow(t, duration, TailSeconds);
        }

        return WavBufferEncoder.EncodePcmWav(samples);
    }

    public static byte[] BuildOutcomeWav(bool isVictory)
    {
        const float duration = 0.36f;
        float[] samples = WavBufferEncoder.AllocateSamples(duration);

        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / WavBufferEncoder.SampleRateHz;
            float value = isVictory ? EvaluateVictoryChord(t) : EvaluateCaughtBass(t, duration);
            samples[i] = value * WavBufferEncoder.AttackWindow(t, 0.008f) * WavBufferEncoder.FadeOutWindow(t, duration, 0.04f);
        }

        return WavBufferEncoder.EncodePcmWav(samples);
    }

    private static float EvaluateVictoryChord(float t)
    {
        float sum = 0f;
        for (int idx = 0; idx < VictoryChordHz.Length; idx++)
        {
            float dt = t - (idx * 0.065f);
            if (dt >= 0f)
            {
                sum += MathF.Sin(WavBufferEncoder.TwoPi * VictoryChordHz[idx] * dt) * MathF.Exp(-dt * 9f) * 0.34f;
            }
        }

        return sum;
    }

    private static float EvaluateCaughtBass(float t, float duration)
    {
        float ratio = Math.Clamp(t / duration, 0f, 1f);
        float bassHz = 185f - (125f * ratio);
        return ((MathF.Sin(WavBufferEncoder.TwoPi * bassHz * t) * 0.6f) + (MathF.Sin(WavBufferEncoder.TwoPi * bassHz * 1.498f * t) * 0.3f)) * MathF.Exp(-t * 4f);
    }
}
