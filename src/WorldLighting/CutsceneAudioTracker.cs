using ShadowHeist.Core;

namespace ShadowHeist.WorldLighting;

/// <summary>
/// Emits getaway V8 car engine and car door open/close sound cues aligned with cutscene timeline transitions.
/// </summary>
internal sealed class CutsceneAudioTracker
{
    private const float EntryDoorCloseSeconds = 1.90f;
    private const float EscapeDoorCloseSeconds = 0.52f;

    private CutsceneMode _lastMode = CutsceneMode.None;
    private bool _entryDoorOpened;
    private bool _entryDoorClosed;
    private bool _escapeDoorClosed;
    private bool _escapeEngineStarted;

    public void Reset()
    {
        _lastMode = CutsceneMode.None;
        _entryDoorOpened = false;
        _entryDoorClosed = false;
        _escapeDoorClosed = false;
        _escapeEngineStarted = false;
    }

    public void Update(GameContext context, Action<SoundCue> playCue, Action<SoundCue> stopCue)
    {
        CutsceneMode mode = context.Cutscene.Mode;
        float elapsed = context.Cutscene.ElapsedSeconds;

        if (mode != _lastMode)
        {
            HandleModeTransition(context, mode, playCue, stopCue);
            _lastMode = mode;
        }

        if (mode == CutsceneMode.EntryArrival)
        {
            UpdateEntryCues(elapsed, playCue);
        }
        else if (mode == CutsceneMode.EscapeGetaway)
        {
            UpdateEscapeCues(elapsed, playCue);
        }
    }

    private void HandleModeTransition(
        GameContext context,
        CutsceneMode newMode,
        Action<SoundCue> playCue,
        Action<SoundCue> stopCue)
    {
        if (_lastMode == CutsceneMode.EntryArrival && newMode == CutsceneMode.None)
        {
            if (context.Cutscene.WasEntrySkipped)
            {
                stopCue(SoundCue.CarArrive);
                stopCue(SoundCue.CarDoorOpen);
            }
            else if (!_entryDoorClosed)
            {
                _entryDoorClosed = true;
                playCue(SoundCue.CarDoorClose);
            }
        }

        if (newMode == CutsceneMode.EntryArrival)
        {
            _entryDoorOpened = false;
            _entryDoorClosed = false;
            playCue(SoundCue.CarArrive);
        }
        else if (newMode == CutsceneMode.EscapeGetaway)
        {
            _escapeDoorClosed = false;
            _escapeEngineStarted = false;
            playCue(SoundCue.CarDoorOpen);
        }
    }

    private void UpdateEntryCues(float elapsed, Action<SoundCue> playCue)
    {
        if (!_entryDoorOpened && elapsed >= HeistCutsceneController.EntryDriveDurationSeconds)
        {
            _entryDoorOpened = true;
            playCue(SoundCue.CarDoorOpen);
        }

        if (!_entryDoorClosed && elapsed >= EntryDoorCloseSeconds)
        {
            _entryDoorClosed = true;
            playCue(SoundCue.CarDoorClose);
        }
    }

    private void UpdateEscapeCues(float elapsed, Action<SoundCue> playCue)
    {
        if (!_escapeDoorClosed && elapsed >= EscapeDoorCloseSeconds)
        {
            _escapeDoorClosed = true;
            playCue(SoundCue.CarDoorClose);
        }

        if (!_escapeEngineStarted && elapsed >= HeistCutsceneController.EscapeBoardDurationSeconds)
        {
            _escapeEngineStarted = true;
            playCue(SoundCue.CarEscape);
        }
    }
}
