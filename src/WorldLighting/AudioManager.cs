using Raylib_cs;
using ShadowHeist.Core;
using ShadowHeist.Core.Events;

namespace ShadowHeist.WorldLighting;

/// <summary>
/// Loads CC0 stealth audio clips from assets/audio/ (with procedural fallback) via GameEventBus and disposes them before CloseWindow().
/// </summary>
public sealed class AudioManager : IDisposable
{
    private const float FootstepCooldownSeconds = 0.22f;
    private const float GlassCrunchCooldownSeconds = 0.44f;
    private const float NeutralPitch = 1.0f;
    private const float MinStepPitch = 0.90f;
    private const float StepPitchSpan = 0.20f;
    private const string AudioFolder = "assets/audio";
    private const string BrokenGlassPrefix = "BrokenGlass:";
    private const string SprintStepToken = "Sprint";
    private const string LootCratePrefix = "LootCrate:";
    private const string LaserAlarmPrefix = "LaserTripwire:";

    public static IEnumerable<string> RequiredAudioFiles => SecurityCueSynth.CueSpecs.Select(spec => spec.FileName);

    private readonly Dictionary<SoundCue, Sound> _sounds = new();
    private readonly Random _pitchRandom = new();
    private readonly CutsceneAudioTracker _cutsceneTracker = new();
    private readonly InteractableAudioTracker _interactableTracker = new();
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
        _cutsceneTracker.Reset();
        _interactableTracker.Reset();
        EnsureAudioLoaded();
        ProceduralSoundSynth.StopAndUnloadAll(_sounds, unload: false);
        SubscribeIfNeeded(context);
    }

    public void SyncState(GameContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_isDisposed)
        {
            return;
        }

        _cutsceneTracker.Update(context, cue => PlayCue(cue));
        _interactableTracker.Update(context, cue => PlayCue(cue), cue => ProceduralSoundSynth.StopCue(_sounds, cue), cue => ProceduralSoundSynth.IsCuePlaying(_sounds, cue));
        if (context.Outcome == _lastOutcome)
        {
            return;
        }
        _lastOutcome = context.Outcome;
        SoundCue? outcomeCue = context.Outcome == HeistOutcome.Escaped ? SoundCue.Victory : (context.Outcome == HeistOutcome.Caught ? SoundCue.Caught : null);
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
        ProceduralSoundSynth.StopAndUnloadAll(_sounds, unload: true);
        if (_ownsAudioDevice && Raylib.IsAudioDeviceReady())
        {
            Raylib.CloseAudioDevice();
            _ownsAudioDevice = false;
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
            if (!_ownsAudioDevice)
            {
                return;
            }
        }

        ProceduralSoundSynth.LoadAllCues(_sounds, AudioFolder);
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
        PlayCue(cue, MinStepPitch + (float)_pitchRandom.NextDouble() * StepPitchSpan);
    }

    private void OnAlarmTriggered(AlarmTriggeredEvent evt)
    {
        if (evt.Reason.StartsWith(LaserAlarmPrefix, StringComparison.Ordinal))
        {
            PlayCue(SoundCue.LaserAlarm);
        }
        PlayCue(SoundCue.AlarmSiren);
    }

    private void PlayCue(SoundCue cue, float pitch = NeutralPitch)
    {
        if (!_isDisposed)
        {
            ProceduralSoundSynth.PlayCue(_sounds, cue, pitch);
        }
    }

    private readonly struct AudioSubscriptionProbe { }
}
