namespace ShadowHeist.WorldLighting;

/// <summary>
/// Synthesizes procedural fallback security sirens, keypad telemetry, breaker switch clacks, and non-instrument outcome cues.
/// </summary>
internal static class SecurityCueSynth
{

    private const float AlarmDuration = 0.58f;
    private const float AlarmCenterHz = 660f;
    private const float AlarmSweepHz = 150f;
    private const float AlarmModRateHz = 4.6f;
    private const float AlarmGain = 0.52f;
    private const float AlarmAttack = 0.015f;
    private const float AlarmTail = 0.05f;
    private const float LaserZapDuration = 0.055f;
    private const float LaserZapStartHz = 1800f;
    private const float LaserZapSpanHz = 1400f;
    private const float LaserZapDecay = 45f;
    private const uint AlarmSeedMask = 0xF00Du;

    private const float SwitchDuration = 0.25f;
    private const float SwitchPowerOnStartHz = 70f;
    private const float SwitchPowerOnEndHz = 225f;
    private const float SwitchPowerOffStartHz = 210f;
    private const float SwitchPowerOffEndHz = 52f;
    private const float SwitchClickHz = 240f;
    private const float SwitchClickDecay = 85f;
    private const float SwitchHumDecay = 7f;
    private const float SwitchTail = 0.025f;
    private const uint SwitchSeedMask = 0x7777u;

    private const float HackDuration = 0.32f;
    private const float HackPulseHz = 1320f;
    private const float HackStepSeconds = 0.08f;
    private const float HackPulseLength = 0.032f;
    private const float HackAttack = 0.004f;
    private const float HackTail = 0.025f;
    private const uint HackSeedMask = 0x4C4Cu;

    private const float OutcomeDuration = 0.34f;
    private const float OutcomeAttack = 0.006f;
    private const float OutcomeTail = 0.04f;
    private const float ExtractionPulseGapSeconds = 0.11f;
    private const float ExtractionPulseWidthSeconds = 0.07f;
    private const float ExtractionPulse1Hz = 1420f;
    private const float ExtractionPulse2Hz = 1860f;
    private const float ExtractionSquelchGain = 0.14f;
    private const float CaughtStartHz = 185f;
    private const float CaughtDropHz = 125f;
    private const float CaughtFifthRatio = 1.498f;
    private const float CaughtDecay = 4f;
    private const uint ExtractionSeedMask = 0x5252u;

    private const float PistolDuration = 0.22f;
    private const float PistolPunchStartHz = 280f;
    private const float PistolPunchEndHz = 65f;
    private const float PistolPunchDecay = 32f;
    private const float PistolPuffDecay = 19f;
    private const float PistolAttackSeconds = 0.002f;
    private const float PistolTailSeconds = 0.025f;
    private const float PistolFilterAlpha = 0.26f;
    private const uint PistolSeedMask = 0x5757u;

    public static byte[] BuildAlarmSirenWav(bool withLaserZap)
    {
        float[] samples = WavBufferEncoder.AllocateSamples(AlarmDuration);
        uint rng = WavBufferEncoder.InitialRngSeed ^ AlarmSeedMask;
        float phase = 0f;

        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / WavBufferEncoder.SampleRateHz;
            float sirenHz = AlarmCenterHz + (AlarmSweepHz * MathF.Sin(WavBufferEncoder.TwoPi * AlarmModRateHz * t));
            phase += WavBufferEncoder.TwoPi * sirenHz / WavBufferEncoder.SampleRateHz;
            float klaxon = (MathF.Sin(phase) + (0.24f * MathF.Sin(2f * phase)) + (0.12f * MathF.Sin(3f * phase))) * AlarmGain;

            float zap = 0f;
            if (withLaserZap && t < LaserZapDuration)
            {
                float zapHz = LaserZapStartHz - (LaserZapSpanHz * (t / LaserZapDuration));
                zap = ((MathF.Sin(WavBufferEncoder.TwoPi * zapHz * t) * 0.5f) + (WavBufferEncoder.NextNoise(ref rng) * 0.4f)) * MathF.Exp(-t * LaserZapDecay);
            }

            samples[i] = (klaxon + zap) * WavBufferEncoder.AttackWindow(t, AlarmAttack) * WavBufferEncoder.FadeOutWindow(t, AlarmDuration, AlarmTail);
        }

        return WavBufferEncoder.EncodePcmWav(samples);
    }

    public static byte[] BuildPowerSwitchWav(bool powerOn)
    {
        float[] samples = WavBufferEncoder.AllocateSamples(SwitchDuration);
        uint rng = WavBufferEncoder.InitialRngSeed ^ SwitchSeedMask;
        float startHz = powerOn ? SwitchPowerOnStartHz : SwitchPowerOffStartHz;
        float endHz = powerOn ? SwitchPowerOnEndHz : SwitchPowerOffEndHz;
        float phase = 0f;

        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / WavBufferEncoder.SampleRateHz;
            float progress = Math.Clamp(t / SwitchDuration, 0f, 1f);
            float clack = ((WavBufferEncoder.NextNoise(ref rng) * 0.55f) + MathF.Sin(WavBufferEncoder.TwoPi * SwitchClickHz * t)) * MathF.Exp(-t * SwitchClickDecay);
            float humHz = startHz + ((endHz - startHz) * progress);
            phase += WavBufferEncoder.TwoPi * humHz / WavBufferEncoder.SampleRateHz;
            float hum = MathF.Sin(phase) * MathF.Exp(-t * SwitchHumDecay) * 0.50f;
            samples[i] = (clack + hum) * WavBufferEncoder.FadeOutWindow(t, SwitchDuration, SwitchTail);
        }

        return WavBufferEncoder.EncodePcmWav(samples);
    }

    public static byte[] BuildHackActiveWav()
    {
        float[] samples = WavBufferEncoder.AllocateSamples(HackDuration);
        uint rng = WavBufferEncoder.InitialRngSeed ^ HackSeedMask;

        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / WavBufferEncoder.SampleRateHz;
            float slot = t % HackStepSeconds;
            float pulse = slot < HackPulseLength ? MathF.Sin(WavBufferEncoder.TwoPi * HackPulseHz * slot) * 0.35f : 0f;
            float tick = WavBufferEncoder.NextNoise(ref rng) * MathF.Exp(-slot * SwitchClickDecay) * 0.25f;
            samples[i] = (pulse + tick) * WavBufferEncoder.AttackWindow(t, HackAttack) * WavBufferEncoder.FadeOutWindow(t, HackDuration, HackTail);
        }

        return WavBufferEncoder.EncodePcmWav(samples);
    }

    public static byte[] BuildPistolShotWav()
    {
        float[] samples = WavBufferEncoder.AllocateSamples(PistolDuration);
        uint rng = WavBufferEncoder.InitialRngSeed ^ PistolSeedMask;
        float phase = 0f;
        float filteredPuff = 0f;

        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / WavBufferEncoder.SampleRateHz;
            float thumpHz = PistolPunchEndHz + ((PistolPunchStartHz - PistolPunchEndHz) * MathF.Exp(-t * PistolPunchDecay));
            phase += WavBufferEncoder.TwoPi * thumpHz / WavBufferEncoder.SampleRateHz;
            float punch = MathF.Sin(phase) * MathF.Exp(-t * PistolPunchDecay) * 0.72f;
            float rawNoise = WavBufferEncoder.NextNoise(ref rng);
            filteredPuff += PistolFilterAlpha * (rawNoise - filteredPuff);
            float puff = filteredPuff * MathF.Exp(-t * PistolPuffDecay) * 0.65f;
            samples[i] = (punch + puff) * WavBufferEncoder.AttackWindow(t, PistolAttackSeconds) * WavBufferEncoder.FadeOutWindow(t, PistolDuration, PistolTailSeconds);
        }

        return WavBufferEncoder.EncodePcmWav(samples);
    }

    public static byte[] BuildOutcomeWav(bool isVictory)
    {
        float[] samples = WavBufferEncoder.AllocateSamples(OutcomeDuration);
        uint rng = WavBufferEncoder.InitialRngSeed ^ ExtractionSeedMask;

        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / WavBufferEncoder.SampleRateHz;
            float value = isVictory ? EvaluateExtractionChirp(t, ref rng) : EvaluateCaughtBass(t);
            samples[i] = value * WavBufferEncoder.AttackWindow(t, OutcomeAttack) * WavBufferEncoder.FadeOutWindow(t, OutcomeDuration, OutcomeTail);
        }

        return WavBufferEncoder.EncodePcmWav(samples);
    }

    private static float EvaluateExtractionChirp(float t, ref uint rng)
    {
        float squelch = WavBufferEncoder.NextNoise(ref rng) * MathF.Exp(-t * SwitchClickDecay) * ExtractionSquelchGain;
        float chirp1 = t < ExtractionPulseWidthSeconds
            ? MathF.Sin(WavBufferEncoder.TwoPi * ExtractionPulse1Hz * t) * MathF.Exp(-t * 18f) * 0.48f
            : 0f;
        float dt2 = t - ExtractionPulseGapSeconds;
        float chirp2 = dt2 >= 0f && dt2 < (ExtractionPulseWidthSeconds * 1.4f)
            ? MathF.Sin(WavBufferEncoder.TwoPi * ExtractionPulse2Hz * dt2) * MathF.Exp(-dt2 * 14f) * 0.56f
            : 0f;
        return squelch + chirp1 + chirp2;
    }

    private static float EvaluateCaughtBass(float t)
    {
        float ratio = Math.Clamp(t / OutcomeDuration, 0f, 1f);
        float bassHz = CaughtStartHz - (CaughtDropHz * ratio);
        return ((MathF.Sin(WavBufferEncoder.TwoPi * bassHz * t) * 0.6f) + (MathF.Sin(WavBufferEncoder.TwoPi * bassHz * CaughtFifthRatio * t) * 0.3f)) * MathF.Exp(-t * CaughtDecay);
    }
}
