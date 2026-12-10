using Raylib_cs;
using ShadowHeist.Core;
using ShadowHeist.Core.Events;

namespace ShadowHeist.WorldLighting;

/// <summary>
/// Coordinates GameEventBus, cutscene, and outcome audio cues through CueSoundBank with headless test safety.
/// </summary>
public sealed class AudioManager : IDisposable
{
    private const float NeutralPitch = 1.0f;
    private const string LaserAlarmPrefix = "LaserTripwire:";

    public static IEnumerable<string> RequiredAudioFiles => SoundCueSpecs.All.Select(spec => spec.FileName);

    private readonly CueSoundBank _soundBank = new();
    private readonly NoiseAudioRouter _noiseRouter = new();
    private readonly CutsceneAudioTracker _cutsceneTracker = new();
    private readonly InteractableAudioTracker _interactableTracker = new();
    private readonly List<SoundCue> _triggeredCues = new();
    private readonly List<SoundCue> _stoppedCues = new();
    private HeistOutcome _lastOutcome = HeistOutcome.Playing;
    private bool _ownsAudioDevice;
    private bool _subscriptionProbeSeen;
    private bool _isDisposed;

    public bool IsInitialized { get; private set; }
    internal IReadOnlyList<SoundCue> TriggeredCues => _triggeredCues;
    internal IReadOnlyList<SoundCue> StoppedCues => _stoppedCues;
    internal float LastPlayedPitch { get; private set; } = NeutralPitch;
    internal bool IsNextStepLeft => _noiseRouter.IsNextStepLeft;

    public void Initialize(GameContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_isDisposed)
        {
            return;
        }

        _lastOutcome = context.Outcome;
        _triggeredCues.Clear();
        _stoppedCues.Clear();
        _noiseRouter.Reset();
        _cutsceneTracker.Reset();
        _interactableTracker.Reset();
        EnsureAudioLoaded();
        _soundBank.StopAll();
        SubscribeIfNeeded(context);
    }

    public void SyncState(GameContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_isDisposed)
        {
            return;
        }

        _cutsceneTracker.Update(context, cue => PlayCue(cue), StopCue);
        _interactableTracker.UpdateLoop(cue => PlayCue(cue), _soundBank.IsPlaying);
        if (context.Outcome == _lastOutcome)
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
        _soundBank.StopAll();
        _soundBank.UnloadAll();
        if (_ownsAudioDevice && Raylib.IsAudioDeviceReady())
        {
            Raylib.CloseAudioDevice();
            _ownsAudioDevice = false;
        }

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

        _soundBank.LoadAll();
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
        context.EventBus.Subscribe<EmpDetonatedEvent>(_ => PlayCue(SoundCue.EmpBlast));
        context.EventBus.Subscribe<PistolShotEvent>(_ => PlayCue(SoundCue.PistolShot));
        context.EventBus.Subscribe<KeypadHackStateEvent>(evt => _interactableTracker.OnKeypadHackState(evt, cue => PlayCue(cue), StopCue));
        context.EventBus.Subscribe<VaultDoorOpenedEvent>(evt => _interactableTracker.OnVaultDoorOpened(evt, cue => PlayCue(cue)));
    }

    private void OnNoiseEmitted(NoiseEmittedEvent evt, float elapsedSeconds)
    {
        if (!_isDisposed)
        {
            _noiseRouter.Route(evt, elapsedSeconds, PlayCue);
        }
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
        if (_isDisposed)
        {
            return;
        }

        LastPlayedPitch = pitch;
        _triggeredCues.Add(cue);
        _soundBank.Play(cue, pitch);
    }

    private void StopCue(SoundCue cue)
    {
        if (_isDisposed)
        {
            return;
        }

        _stoppedCues.Add(cue);
        _soundBank.Stop(cue);
    }

    private readonly struct AudioSubscriptionProbe { }
}
