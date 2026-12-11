using System.Numerics;
using ShadowHeist.Core;
using ShadowHeist.Core.Interfaces;
using ShadowHeist.GuardAI.Pathfinding;

namespace ShadowHeist.GuardAI.States;

/// <summary>
/// Capability interface for Guard AI states that navigate along a search path toward an active target.
/// </summary>
public interface IGuardPathState : IGuardState
{
    Vector2 TargetPosition { get; }
    IReadOnlyList<Vector2> PathWaypoints { get; }
    int CurrentPathIndex { get; }
    PathSearchResult? LastSearchResult { get; }
    void RefreshPath(IReadOnlyList<RectangleBounds> walls);
}
