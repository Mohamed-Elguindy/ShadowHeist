namespace ShadowHeist.WorldLighting;

internal enum SoundCue
{
    WalkStep,
    SprintStep,
    GlassCrunch,
    LootPickup,
    CoinToss,
    EmpBlast,
    AlarmSiren,
    LaserAlarm,
    PowerDown,
    PowerUp,
    Victory,
    Caught,
    CarArrive,
    CarEscape,
    CarDoorOpen,
    CarDoorClose,
    HackActive,
    HackComplete,
    VaultDoorOpen
}

/// <summary>
/// Synthesizes procedural fallback security sirens, keypad telemetry, breaker switch clacks, and non-instrument outcome cues.
/// </summary>
internal static class SecurityCueSynth
{
    private const float WalkStepVolume = 0.26f;
    private const float SprintStepVolume = 0.44f;
    private const float CoinTossVolume = 0.78f;
    private const float LootVolume = 0.86f;
    private const float HackVolume = 0.65f;
    private const float GlassVolume = 0.90f;
    private const float DefaultCueVolume = 0.75f;
    private const float AlarmVolume = 0.65f;
    private const float HighCueVolume = 0.80f;

    public static readonly (SoundCue Cue, string FileName, float Volume, Func<byte[]> Fallback)[] CueSpecs =
    [
        (SoundCue.WalkStep, "footstep_walk.wav", WalkStepVolume, () => ProceduralSoundSynth.BuildFootstepWav(false)),
        (SoundCue.SprintStep, "footstep_sprint.wav", SprintStepVolume, () => ProceduralSoundSynth.BuildFootstepWav(true)),
        (SoundCue.GlassCrunch, "glass_crunch.wav", GlassVolume, ProceduralSoundSynth.BuildBrokenGlassWav),
        (SoundCue.LootPickup, "loot_pickup.wav", LootVolume, ProceduralSoundSynth.BuildLootPickupWav),
        (SoundCue.CoinToss, "coin_toss.wav", CoinTossVolume, ProceduralSoundSynth.BuildCoinTossWav),
        (SoundCue.EmpBlast, "emp_blast.wav", HighCueVolume, ProceduralSoundSynth.BuildEmpBlastWav),
        (SoundCue.AlarmSiren, "alarm_siren.wav", AlarmVolume, () => BuildAlarmSirenWav(false)),
        (SoundCue.LaserAlarm, "laser_alarm.wav", HighCueVolume, () => BuildAlarmSirenWav(true)),
        (SoundCue.PowerDown, "power_off.wav", DefaultCueVolume, () => BuildPowerSwitchWav(false)),
        (SoundCue.PowerUp, "power_on.wav", DefaultCueVolume, () => BuildPowerSwitchWav(true)),
        (SoundCue.Victory, "mission_victory.wav", HighCueVolume, () => BuildOutcomeWav(true)),
        (SoundCue.Caught, "mission_caught.wav", HighCueVolume, () => BuildOutcomeWav(false)),
        (SoundCue.CarArrive, "car_arrive.wav", HighCueVolume, () => BuildPowerSwitchWav(true)),
        (SoundCue.CarEscape, "car_escape.wav", HighCueVolume, () => BuildPowerSwitchWav(false)),
        (SoundCue.CarDoorOpen, "car_door_open.wav", HighCueVolume, () => BuildPowerSwitchWav(true)),
        (SoundCue.CarDoorClose, "car_door_close.wav", HighCueVolume, () => BuildPowerSwitchWav(false)),
        (SoundCue.HackActive, "hack_active.wav", HackVolume, BuildHackActiveWav),
        (SoundCue.HackComplete, "hack_complete.wav", HighCueVolume, () => BuildOutcomeWav(true)),
        (SoundCue.VaultDoorOpen, "vault_door_open.wav", HighCueVolume, () => BuildPowerSwitchWav(true))
    ];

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
