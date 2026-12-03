using Raylib_cs;
using ShadowHeist.Core;
using ShadowHeist.Core.Events;

namespace ShadowHeist.WorldLighting;

/// <summary>
/// Loads CC0 stealth audio clips from assets/audio/ (with procedural fallback) via GameEventBus and disposes them before CloseWindow().
/// </summary>
public sealed class AudioManager : IDisposable
{
    private const float FootstepCooldownSeconds = 0.28f;
    private const float GlassCrunchCooldownSeconds = 0.25f;
    private const string AudioFolder = "assets/audio";
    private const string BrokenGlassPrefix = "BrokenGlass:";
    private const string SprintStepToken = "Sprint";
    private const string LootCratePrefix = "LootCrate:";
    private const string LaserAlarmPrefix = "LaserTripwire:";

    public static IEnumerable<string> RequiredAudioFiles => SecurityCueSynth.CueSpecs.Select(spec => spec.FileName);

    private readonly Dictionary<SoundCue, Sound> _sounds = new();
    private float _lastFootstepPlayedTime = -1f;
    private float _lastGlassPlayedTime = -1f;
    private HeistOutcome _lastOutcome = HeistOutcome.Playing;
    private bool _ownsAudioDevice;
    private bool _subscriptionProbeSeen;
    private bool _isDisposed;

    public bool IsInitialized { get; private set; }

    public void Initialize(GameContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_isDisposed)
        {
            return;
        }

        _lastFootstepPlayedTime = -1f;
        _lastGlassPlayedTime = -1f;
        _lastOutcome = context.Outcome;
        EnsureAudioLoaded();
        StopAllPlayingSounds();
        SubscribeIfNeeded(context);
    }

    public void SyncState(GameContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_isDisposed || context.Outcome == _lastOutcome)
        {
            return;
        }

        _lastOutcome = context.Outcome;
        SoundCue? outcomeCue = context.Outcome == HeistOutcome.Escaped
            ? SoundCue.Victory
            : (context.Outcome == HeistOutcome.Caught ? SoundCue.Caught : null);
        if (outcomeCue is SoundCue cue)
        {
            PlayCue(cue);
        }
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        if (Raylib.IsAudioDeviceReady())
        {
            StopAllPlayingSounds();
            foreach (Sound sound in _sounds.Values)
            {
                Raylib.UnloadSound(sound);
            }

            if (_ownsAudioDevice)
            {
                Raylib.CloseAudioDevice();
                _ownsAudioDevice = false;
            }
        }

        _sounds.Clear();
        IsInitialized = false;
    }

    private void EnsureAudioLoaded()
    {
        if (IsInitialized || !Raylib.IsWindowReady())
        {
            return;
        }

        if (!Raylib.IsAudioDeviceReady())
        {
            Raylib.InitAudioDevice();
            _ownsAudioDevice = Raylib.IsAudioDeviceReady();
        }

        if (!Raylib.IsAudioDeviceReady())
        {
            return;
        }

        foreach (var spec in SecurityCueSynth.CueSpecs)
        {
            string assetPath = $"{AudioFolder}/{spec.FileName}";
            Sound sound = File.Exists(assetPath) ? Raylib.LoadSound(assetPath) : ProceduralSoundSynth.CreateSound(spec.Fallback());
            Raylib.SetSoundVolume(sound, spec.Volume);
            _sounds[spec.Cue] = sound;
        }

        IsInitialized = true;
    }

    private void SubscribeIfNeeded(GameContext context)
    {
        _subscriptionProbeSeen = false;
        context.EventBus.Publish(new AudioSubscriptionProbe());
        if (_subscriptionProbeSeen)
        {
            return;
        }

        context.EventBus.Subscribe<AudioSubscriptionProbe>(_ => _subscriptionProbeSeen = true);
        context.EventBus.Subscribe<NoiseEmittedEvent>(evt => OnNoiseEmitted(evt, context.ElapsedSeconds));
        context.EventBus.Subscribe<AlarmTriggeredEvent>(OnAlarmTriggered);
        context.EventBus.Subscribe<PowerStateChangedEvent>(evt => PlayCue(evt.IsPowered ? SoundCue.PowerUp : SoundCue.PowerDown));
    }

    private void OnNoiseEmitted(NoiseEmittedEvent evt, float elapsedSeconds)
    {
        if (_isDisposed)
        {
            return;
        }

        if (evt.SourceName.StartsWith(LootCratePrefix, StringComparison.Ordinal))
        {
            PlayCue(SoundCue.LootPickup);
            return;
        }

        bool isBrokenGlass = evt.SourceName.StartsWith(BrokenGlassPrefix, StringComparison.Ordinal);
        ref float lastTime = ref (isBrokenGlass ? ref _lastGlassPlayedTime : ref _lastFootstepPlayedTime);
        float cooldown = isBrokenGlass ? GlassCrunchCooldownSeconds : FootstepCooldownSeconds;
        if (elapsedSeconds - lastTime < cooldown)
        {
            return;
        }

        lastTime = elapsedSeconds;
        SoundCue cue = isBrokenGlass
            ? SoundCue.GlassCrunch
            : (evt.SourceName.Contains(SprintStepToken, StringComparison.OrdinalIgnoreCase) ? SoundCue.SprintStep : SoundCue.WalkStep);
        PlayCue(cue);
    }

    private void OnAlarmTriggered(AlarmTriggeredEvent evt)
    {
        if (evt.Reason.StartsWith(LaserAlarmPrefix, StringComparison.Ordinal))
        {
            PlayCue(SoundCue.LaserAlarm);
        }

        PlayCue(SoundCue.AlarmSiren);
    }

    private void PlayCue(SoundCue cue)
    {
        if (!_isDisposed && _sounds.TryGetValue(cue, out Sound sound) && Raylib.IsAudioDeviceReady())
        {
            Raylib.PlaySound(sound);
        }
    }

    private void StopAllPlayingSounds()
    {
        if (!Raylib.IsAudioDeviceReady())
        {
            return;
        }

        foreach (Sound sound in _sounds.Values.Where(s => Raylib.IsSoundPlaying(s)))
        {
            Raylib.StopSound(sound);
        }
    }

    private readonly struct AudioSubscriptionProbe { }
}
