using ShadowHeist.Core.Events;

namespace ShadowHeist.WorldLighting;

/// <summary>
/// Tracks keypad hacking and vault door events emitted onto GameEventBus.
/// </summary>
internal sealed class InteractableAudioTracker
{
    private readonly HashSet<string> _activeHackTerminals = new(StringComparer.Ordinal);
    private readonly HashSet<string> _hackedTerminals = new(StringComparer.Ordinal);
    private readonly HashSet<string> _openedVaultDoors = new(StringComparer.Ordinal);

    public void Reset()
    {
        _activeHackTerminals.Clear();
        _hackedTerminals.Clear();
        _openedVaultDoors.Clear();
    }

    public void OnKeypadHackState(
        KeypadHackStateEvent evt,
        Action<SoundCue> playCue,
        Action<SoundCue> stopCue)
    {
        if (evt.IsCompleted)
        {
            _activeHackTerminals.Remove(evt.TerminalId);
            if (_hackedTerminals.Add(evt.TerminalId))
            {
                if (_activeHackTerminals.Count == 0)
                {
                    stopCue(SoundCue.HackActive);
                }
                playCue(SoundCue.HackComplete);
            }
            return;
        }

        if (evt.IsHacking)
        {
            bool wasIdle = _activeHackTerminals.Count == 0;
            _activeHackTerminals.Add(evt.TerminalId);
            if (wasIdle)
            {
                playCue(SoundCue.HackActive);
            }
            return;
        }

        if (_activeHackTerminals.Remove(evt.TerminalId) && _activeHackTerminals.Count == 0)
        {
            stopCue(SoundCue.HackActive);
        }
    }

    public void OnVaultDoorOpened(VaultDoorOpenedEvent evt, Action<SoundCue> playCue)
    {
        if (_openedVaultDoors.Add(evt.DoorId))
        {
            playCue(SoundCue.VaultDoorOpen);
        }
    }

    public void UpdateLoop(Action<SoundCue> playCue, Func<SoundCue, bool> isCuePlaying)
    {
        if (_activeHackTerminals.Count > 0 && !isCuePlaying(SoundCue.HackActive))
        {
            playCue(SoundCue.HackActive);
        }
    }
}
