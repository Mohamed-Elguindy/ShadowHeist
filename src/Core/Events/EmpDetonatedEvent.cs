using System.Numerics;

namespace ShadowHeist.Core.Events;

/// <summary>
/// Published when an EMP grenade detonates, temporarily disabling powered security devices within its blast radius.
/// </summary>
public readonly record struct EmpDetonatedEvent(Vector2 Origin, float Radius, float DurationSeconds);
