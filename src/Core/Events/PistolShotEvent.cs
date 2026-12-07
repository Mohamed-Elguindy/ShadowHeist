using System.Numerics;

namespace ShadowHeist.Core.Events;

/// <summary>
/// Published when the suppressed pistol fires along a wall-clipped segment.
/// </summary>
public readonly record struct PistolShotEvent(Vector2 Origin, Vector2 EndPoint);
