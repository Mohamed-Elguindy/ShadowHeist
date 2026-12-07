using System.Numerics;
using ShadowHeist.Core;
using ShadowHeist.Core.Events;
using ShadowHeist.Core.Interfaces;

namespace ShadowHeist.PlayerSystem.Gadgets;

/// <summary>
/// Thrown EMP grenade gadget that detonates at its wall-clipped landing point and disables powered security devices within EmpRadius.
/// </summary>
public sealed class EmpGadget : IGadget
{
    public const int DefaultCharges = 2;
    public const float DefaultMaxThrowDistance = 240f;
    public const float DefaultEmpRadius = 220f;
    public const float DefaultDisableDurationSeconds = 6f;

    private const float GrenadeCollisionRadius = 10f;

    private IReadOnlyList<RectangleBounds>? _walls;

    public string Name => "EMP";
    public int RemainingCharges { get; private set; }
    public float MaxThrowDistance { get; }
    public float EmpRadius { get; }
    public float DisableDurationSeconds { get; }
    public float ActiveRemainingSeconds { get; private set; }
    public bool IsActivePulse => ActiveRemainingSeconds > 0f;
    public Vector2 LastThrowOrigin { get; private set; }
    public Vector2 LastLandingPoint { get; private set; }

    public EmpGadget(
        int initialCharges = DefaultCharges,
        float maxThrowDistance = DefaultMaxThrowDistance,
        float empRadius = DefaultEmpRadius,
        float disableDurationSeconds = DefaultDisableDurationSeconds)
    {
        RemainingCharges = Math.Max(0, initialCharges);
        MaxThrowDistance = MathF.Max(0f, maxThrowDistance);
        EmpRadius = MathF.Max(0f, empRadius);
        DisableDurationSeconds = MathF.Max(0f, disableDurationSeconds);
    }

    public void SetWalls(IReadOnlyList<RectangleBounds>? walls) => _walls = walls;

    public bool TryUse(Vector2 origin, Vector2 target, GameEventBus eventBus)
    {
        ArgumentNullException.ThrowIfNull(eventBus);
        if (RemainingCharges <= 0 || IsActivePulse)
        {
            return false;
        }

        RemainingCharges--;
        LastThrowOrigin = origin;
        LastLandingPoint = GadgetThrowHelper.ResolveLandingPoint(
            origin,
            target,
            MaxThrowDistance,
            GrenadeCollisionRadius,
            _walls);
        ActiveRemainingSeconds = DisableDurationSeconds;
        eventBus.Publish(new EmpDetonatedEvent(LastLandingPoint, EmpRadius, DisableDurationSeconds));
        return true;
    }

    public void Update(float deltaTime)
    {
        if (ActiveRemainingSeconds <= 0f || deltaTime <= 0f)
        {
            return;
        }

        ActiveRemainingSeconds = MathF.Max(0f, ActiveRemainingSeconds - deltaTime);
    }

    public void ClearExternalStates() => ActiveRemainingSeconds = 0f;
}
