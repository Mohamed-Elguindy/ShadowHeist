namespace ShadowHeist.WorldLighting;

internal enum SoundCue
{
    WalkStep,
    SprintStep,
    GlassCrunch,
    LootPickup,
    CoinToss,
    EmpBlast,
    PistolShot,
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
/// Maps every SoundCue to its CC0 WAV filename, default mix volume, and procedural fallback builder.
/// </summary>
internal static class SoundCueSpecs
{
    private const float WalkStepVolume = 0.26f;
    private const float SprintStepVolume = 0.44f;
    private const float CoinTossVolume = 0.78f;
    private const float PistolVolume = 0.80f;
    private const float LootVolume = 0.86f;
    private const float HackVolume = 0.65f;
    private const float GlassVolume = 0.90f;
    private const float DefaultCueVolume = 0.75f;
    private const float AlarmVolume = 0.65f;
    private const float HighCueVolume = 0.80f;

    public static readonly (SoundCue Cue, string FileName, float Volume, Func<byte[]> Fallback)[] All =
    [
        (SoundCue.WalkStep, "footstep_walk.wav", WalkStepVolume, () => ProceduralSoundSynth.BuildFootstepWav(false)),
        (SoundCue.SprintStep, "footstep_sprint.wav", SprintStepVolume, () => ProceduralSoundSynth.BuildFootstepWav(true)),
        (SoundCue.GlassCrunch, "glass_crunch.wav", GlassVolume, ProceduralSoundSynth.BuildBrokenGlassWav),
        (SoundCue.LootPickup, "loot_pickup.wav", LootVolume, ProceduralSoundSynth.BuildLootPickupWav),
        (SoundCue.CoinToss, "coin_toss.wav", CoinTossVolume, ProceduralSoundSynth.BuildCoinTossWav),
        (SoundCue.EmpBlast, "emp_blast.wav", HighCueVolume, ProceduralSoundSynth.BuildEmpBlastWav),
        (SoundCue.PistolShot, "pistol_shot.wav", PistolVolume, ProceduralSoundSynth.BuildPistolShotWav),
        (SoundCue.AlarmSiren, "alarm_siren.wav", AlarmVolume, () => SecurityCueSynth.BuildAlarmSirenWav(false)),
        (SoundCue.LaserAlarm, "laser_alarm.wav", HighCueVolume, () => SecurityCueSynth.BuildAlarmSirenWav(true)),
        (SoundCue.PowerDown, "power_off.wav", DefaultCueVolume, () => SecurityCueSynth.BuildPowerSwitchWav(false)),
        (SoundCue.PowerUp, "power_on.wav", DefaultCueVolume, () => SecurityCueSynth.BuildPowerSwitchWav(true)),
        (SoundCue.Victory, "mission_victory.wav", HighCueVolume, () => SecurityCueSynth.BuildOutcomeWav(true)),
        (SoundCue.Caught, "mission_caught.wav", HighCueVolume, () => SecurityCueSynth.BuildOutcomeWav(false)),
        (SoundCue.CarArrive, "car_arrive.wav", HighCueVolume, () => SecurityCueSynth.BuildPowerSwitchWav(true)),
        (SoundCue.CarEscape, "car_escape.wav", HighCueVolume, () => SecurityCueSynth.BuildPowerSwitchWav(false)),
        (SoundCue.CarDoorOpen, "car_door_open.wav", HighCueVolume, () => SecurityCueSynth.BuildPowerSwitchWav(true)),
        (SoundCue.CarDoorClose, "car_door_close.wav", HighCueVolume, () => SecurityCueSynth.BuildPowerSwitchWav(false)),
        (SoundCue.HackActive, "hack_active.wav", HackVolume, SecurityCueSynth.BuildHackActiveWav),
        (SoundCue.HackComplete, "hack_complete.wav", HighCueVolume, () => SecurityCueSynth.BuildOutcomeWav(true)),
        (SoundCue.VaultDoorOpen, "vault_door_open.wav", HighCueVolume, () => SecurityCueSynth.BuildPowerSwitchWav(true))
    ];
}
