using System.Numerics;
using ShadowHeist.Core;
using ShadowHeist.Core.Events;

namespace ShadowHeist.HeistWorld.Interactables;

public sealed class KeypadTerminal : WorldObject, IHoldInteractable
{
    public const float HackDurationSeconds = 3f;
    private const float DefaultInteractRadius = 55f;

    public string TargetId { get; }
    public float HoldProgress { get; private set; }
    public bool IsHacked { get; private set; }
    private GameEventBus? _activeEventBus;

    public string PromptText => HoldProgress > 0f
        ? $"Hacking... {HoldProgress:P0}"
        : "[Hold E] Hack Keypad";

    public KeypadTerminal(string id, Vector2 position, string targetId, float interactRadius = DefaultInteractRadius)
        : base(id, position, interactRadius)
    {
        TargetId = targetId;
    }

    public bool CanInteract(Vector2 playerPosition) =>
        !IsHacked && IsPlayerInRange(playerPosition);

    public void Hold(float deltaTime, GameContext context, GameEventBus eventBus)
    {
        if (IsHacked)
        {
            return;
        }

        _activeEventBus = eventBus;
        bool startedHacking = HoldProgress <= 0f;
        AdvanceHoldProgress(deltaTime);
        if (IsHoldComplete)
        {
            OnInteract(context, eventBus);
            return;
        }

        if (startedHacking)
        {
            eventBus.Publish(new KeypadHackStateEvent(Id, IsHacking: true, IsCompleted: false));
        }
    }

    public void OnInteract(GameContext context, GameEventBus eventBus)
    {
        if (IsHacked)
        {
            return;
        }

        IsHacked = true;
        HoldProgress = 1f;
        _activeEventBus = null;
        FindTargetDoor(context)?.Unlock();
        eventBus.Publish(new KeypadHackStateEvent(Id, IsHacking: false, IsCompleted: true));
    }

    public void Release()
    {
        if (!IsHacked && HoldProgress > 0f)
        {
            HoldProgress = 0f;
            _activeEventBus?.Publish(new KeypadHackStateEvent(Id, IsHacking: false, IsCompleted: false));
        }

        _activeEventBus = null;
    }

    private bool IsHoldComplete => HoldProgress >= 1f;

    private void AdvanceHoldProgress(float deltaTime) =>
        HoldProgress = Math.Min(1f, HoldProgress + deltaTime / HackDurationSeconds);

    private VaultDoor? FindTargetDoor(GameContext context) =>
        context.Interactables.OfType<VaultDoor>().FirstOrDefault(door => door.Id == TargetId);
}
