using Raylib_cs;

namespace ShadowHeist.WorldLighting;

/// <summary>
/// Synthesizes procedural fallback stealth SFX (footsteps, broken glass, loot, coin toss, EMP blast, alarms, breaker switches, and outcomes).
/// </summary>
public static class ProceduralSoundSynth
{
    private const float AttackSeconds = 0.004f;
    private const float TailSeconds = 0.025f;
    private const float SprintDuration = 0.115f;
    private const float WalkDuration = 0.095f;
    private const float SprintStartHz = 185f;
    private const float WalkStartHz = 135f;
    private const float SprintEndHz = 50f;
    private const float WalkEndHz = 44f;
    private const float SprintGritMix = 0.34f;
    private const float WalkGritMix = 0.20f;
    private const float SprintGain = 0.85f;
    private const float WalkGain = 0.60f;
    private const float StepDecayRate = 36f;
    private const float SweepDecayRate = 48f;
    private const float ScuffFilterAlpha = 0.26f;

    private const float GlassDuration = 0.25f;
    private const float GlassAttackSeconds = 0.002f;
    private const float GlassCrackleDecay = 68f;
    private const float GlassToneDecay = 30f;
    private const float GlassCrackleWeight = 0.68f;
    private const float GlassToneWeight = 0.32f;
    private const float GlassPhaseOffset = 0.01f;
    private const float HalfScale = 0.5f;
    private const uint GlassSeedMask = 0xA5A5u;

    private const float LootDuration = 0.26f;
    private const float LootClickHz = 920f;
    private const float LootNote1Hz = 880f;
    private const float LootNote2Hz = 1318.5f;
    private const float LootNote2Delay = 0.065f;
    private const float LootClickDecay = 95f;
    private const float LootNote1Decay = 16f;
    private const float LootNote2Decay = 13f;
    private const uint LootSeedMask = 0x3C3Cu;

    private const float CoinDuration = 0.24f;
    private const float CoinBounceDelaySeconds = 0.085f;
    private const float CoinRingDecay = 22f;
    private const float EmpDuration = 0.42f;
    private const float EmpThumpStartHz = 150f;
    private const float EmpThumpEndHz = 38f;
    private const float EmpThumpDecay = 9f;
    private const float EmpArcDecay = 26f;
    private const uint EmpSeedMask = 0xE1E1u;

    private static readonly float[] GlassBurstTimes = [0.00f, 0.032f, 0.075f, 0.130f];
    private static readonly float[] GlassBurstGains = [1.00f, 0.72f, 0.48f, 0.28f];
    private static readonly float[] GlassResonanceHz = [2650f, 4120f, 5880f];
    private static readonly float[] CoinPartialHz = [3180f, 4920f, 6840f];

    public static Sound CreateSound(byte[] wavBytes) =>
        WavBufferEncoder.CreateSound(wavBytes);

    public static byte[] BuildFootstepWav(bool isSprint)
    {
        float duration = isSprint ? SprintDuration : WalkDuration;
        float startHz = isSprint ? SprintStartHz : WalkStartHz;
        float endHz = isSprint ? SprintEndHz : WalkEndHz;
        float gritMix = isSprint ? SprintGritMix : WalkGritMix;
        float gain = isSprint ? SprintGain : WalkGain;

        float[] samples = WavBufferEncoder.AllocateSamples(duration);
        uint rng = WavBufferEncoder.InitialRngSeed;
        float phase = 0f;
        float filteredNoise = 0f;

        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / WavBufferEncoder.SampleRateHz;
            float env = MathF.Exp(-t * StepDecayRate) * WavBufferEncoder.AttackWindow(t, AttackSeconds);
            float sweepHz = endHz + ((startHz - endHz) * MathF.Exp(-t * SweepDecayRate));
            phase += WavBufferEncoder.TwoPi * sweepHz / WavBufferEncoder.SampleRateHz;

            float rawNoise = WavBufferEncoder.NextNoise(ref rng);
            filteredNoise += ScuffFilterAlpha * (rawNoise - filteredNoise);
            samples[i] = ((MathF.Sin(phase) * env) + (filteredNoise * MathF.Exp(-t * SweepDecayRate) * gritMix)) * gain;
        }

        return WavBufferEncoder.EncodePcmWav(samples);
    }

    public static byte[] BuildBrokenGlassWav()
    {
        float[] samples = WavBufferEncoder.AllocateSamples(GlassDuration);
        uint rng = WavBufferEncoder.InitialRngSeed ^ GlassSeedMask;
        float prevRawNoise = 0f;

        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / WavBufferEncoder.SampleRateHz;
            float rawNoise = WavBufferEncoder.NextNoise(ref rng);
            float highPassNoise = (rawNoise - prevRawNoise) * HalfScale;
            prevRawNoise = rawNoise;

            float sum = 0f;
            for (int b = 0; b < GlassBurstTimes.Length; b++)
            {
                float dt = t - GlassBurstTimes[b];
                if (dt < 0f)
                {
                    continue;
                }

                float crackle = highPassNoise * MathF.Exp(-dt * GlassCrackleDecay);
                float shardTone = WavBufferEncoder.ComputeHarmonicSum(GlassResonanceHz, dt + (b * GlassPhaseOffset)) * MathF.Exp(-dt * GlassToneDecay);
                sum += GlassBurstGains[b] * ((crackle * GlassCrackleWeight) + (shardTone * GlassToneWeight));
            }

            samples[i] = sum * WavBufferEncoder.AttackWindow(t, GlassAttackSeconds) * WavBufferEncoder.FadeOutWindow(t, GlassDuration, TailSeconds);
        }

        return WavBufferEncoder.EncodePcmWav(samples);
    }

    public static byte[] BuildLootPickupWav()
    {
        float[] samples = WavBufferEncoder.AllocateSamples(LootDuration);
        uint rng = WavBufferEncoder.InitialRngSeed ^ LootSeedMask;

        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / WavBufferEncoder.SampleRateHz;
            float click = ((WavBufferEncoder.NextNoise(ref rng) * 0.35f) + (MathF.Sin(WavBufferEncoder.TwoPi * LootClickHz * t) * HalfScale)) * MathF.Exp(-t * LootClickDecay);
            float note1 = MathF.Sin(WavBufferEncoder.TwoPi * LootNote1Hz * t) * MathF.Exp(-t * LootNote1Decay);
            float dt2 = MathF.Max(0f, t - LootNote2Delay);
            float note2 = t >= LootNote2Delay ? MathF.Sin(WavBufferEncoder.TwoPi * LootNote2Hz * dt2) * MathF.Exp(-dt2 * LootNote2Decay) : 0f;
            samples[i] = ((click * 0.45f) + (note1 * 0.40f) + (note2 * 0.55f)) * WavBufferEncoder.FadeOutWindow(t, LootDuration, TailSeconds);
        }

        return WavBufferEncoder.EncodePcmWav(samples);
    }

    public static byte[] BuildCoinTossWav()
    {
        float[] samples = WavBufferEncoder.AllocateSamples(CoinDuration);
        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / WavBufferEncoder.SampleRateHz;
            float primary = WavBufferEncoder.ComputeHarmonicSum(CoinPartialHz, t) * MathF.Exp(-t * CoinRingDecay);
            float dt2 = t - CoinBounceDelaySeconds;
            float bounce = dt2 >= 0f ? WavBufferEncoder.ComputeHarmonicSum(CoinPartialHz, dt2 * 1.03f) * MathF.Exp(-dt2 * CoinRingDecay) * 0.55f : 0f;
            samples[i] = (primary + bounce) * WavBufferEncoder.AttackWindow(t, GlassAttackSeconds) * WavBufferEncoder.FadeOutWindow(t, CoinDuration, TailSeconds);
        }

        return WavBufferEncoder.EncodePcmWav(samples);
    }

    public static byte[] BuildEmpBlastWav()
    {
        float[] samples = WavBufferEncoder.AllocateSamples(EmpDuration);
        uint rng = WavBufferEncoder.InitialRngSeed ^ EmpSeedMask;
        float phase = 0f;

        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / WavBufferEncoder.SampleRateHz;
            float thumpHz = EmpThumpEndHz + ((EmpThumpStartHz - EmpThumpEndHz) * MathF.Exp(-t * EmpThumpDecay));
            phase += WavBufferEncoder.TwoPi * thumpHz / WavBufferEncoder.SampleRateHz;
            float thump = MathF.Sin(phase) * MathF.Exp(-t * EmpThumpDecay) * 0.7f;
            float spark = WavBufferEncoder.NextNoise(ref rng) * MathF.Exp(-t * EmpArcDecay) * 0.45f;
            samples[i] = (thump + spark) * WavBufferEncoder.AttackWindow(t, AttackSeconds) * WavBufferEncoder.FadeOutWindow(t, EmpDuration, TailSeconds);
        }

        return WavBufferEncoder.EncodePcmWav(samples);
    }

    public static byte[] BuildPistolShotWav() =>
        SecurityCueSynth.BuildPistolShotWav();

    public static byte[] BuildAlarmSirenWav(bool withLaserZap) =>
        SecurityCueSynth.BuildAlarmSirenWav(withLaserZap);

    public static byte[] BuildPowerSwitchWav(bool powerOn) =>
        SecurityCueSynth.BuildPowerSwitchWav(powerOn);

    public static byte[] BuildOutcomeWav(bool isVictory) =>
        SecurityCueSynth.BuildOutcomeWav(isVictory);
}
