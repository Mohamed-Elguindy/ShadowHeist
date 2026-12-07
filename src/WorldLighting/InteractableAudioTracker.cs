using ShadowHeist.Core;
using ShadowHeist.Core.Interfaces;
using ShadowHeist.HeistWorld.Interactables;

namespace ShadowHeist.WorldLighting;

/// <summary>
/// Emits keypad hacking loop/completion cues and vault door open cues from interactable state transitions.
/// </summary>
internal sealed class InteractableAudioTracker
{
    private readonly HashSet<string> _hackedTerminals = new(StringComparer.Ordinal);
    private readonly HashSet<string> _openedVaultDoors = new(StringComparer.Ordinal);
    private bool _wasHacking;

    public void Reset()
    {
        _hackedTerminals.Clear();
        _openedVaultDoors.Clear();
        _wasHacking = false;
    }

    public void Update(
        GameContext context,
        Action<SoundCue> playCue,
        Action<SoundCue> stopCue,
        Func<SoundCue, bool> isCuePlaying)
    {
        bool isActivelyHacking = UpdateKeypads(context.Interactables, playCue, stopCue);
        UpdateHackingLoopState(isActivelyHacking, playCue, stopCue, isCuePlaying);
        UpdateVaultDoors(context.Interactables, playCue);
    }

    private bool UpdateKeypads(
        IReadOnlyList<IInteractable> interactables,
        Action<SoundCue> playCue,
        Action<SoundCue> stopCue)
    {
        bool isActivelyHacking = false;
        foreach (IInteractable item in interactables)
        {
            if (item is not KeypadTerminal terminal)
            {
                continue;
            }

            if (terminal.IsHacked)
            {
                if (_hackedTerminals.Add(terminal.Id))
                {
                    stopCue(SoundCue.HackActive);
                    playCue(SoundCue.HackComplete);
                }
                continue;
            }

            if (terminal.HoldProgress > 0f)
            {
                isActivelyHacking = true;
            }
        }

        return isActivelyHacking;
    }

    private void UpdateHackingLoopState(
        bool isActivelyHacking,
        Action<SoundCue> playCue,
        Action<SoundCue> stopCue,
        Func<SoundCue, bool> isCuePlaying)
    {
        if (isActivelyHacking)
        {
            if (!_wasHacking || !isCuePlaying(SoundCue.HackActive))
            {
                playCue(SoundCue.HackActive);
            }
        }
        else if (_wasHacking)
        {
            stopCue(SoundCue.HackActive);
        }

        _wasHacking = isActivelyHacking;
    }

    private void UpdateVaultDoors(IReadOnlyList<IInteractable> interactables, Action<SoundCue> playCue)
    {
        foreach (IInteractable item in interactables)
        {
            if (item is VaultDoor door && door.IsOpen && _openedVaultDoors.Add(door.Id))
            {
                playCue(SoundCue.VaultDoorOpen);
            }
        }
    }
}
