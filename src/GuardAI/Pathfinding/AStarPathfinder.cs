using System.Numerics;
using ShadowHeist.Core;
using ShadowHeist.WorldLighting;

namespace ShadowHeist.GuardAI.Pathfinding;

/// <summary>
/// 2D A* shortest-path solver over a GridGraph so guards navigate cleanly around walls and rooms (Ticket #14 — Hatem).
/// </summary>
public static class AStarPathfinder
{
    private const float StepCost = 1f;
    private const float ShoulderClearanceScale = 0.85f;
    private const float MinStartCenterDistanceSquared = 16f;
    private const float MinPerpendicularLengthSquared = 0.0001f;

    private static readonly object GraphCacheLock = new();
    private static readonly List<RectangleBounds> _cachedWallSnapshot = new();
    private static float _cachedCellSize;
    private static GridGraph? _cachedGraph;

    public static IReadOnlyList<Vector2> FindPath(
        Vector2 startWorld,
        Vector2 targetWorld,
        IReadOnlyList<RectangleBounds> walls,
        float cellSize = GridGraph.DefaultCellSize)
    {
        if (walls.Count == 0)
        {
            return new List<Vector2> { targetWorld };
        }

        GridGraph graph = GetOrCreateGraph(walls, cellSize);
        return FindPath(graph, startWorld, targetWorld);
    }

    public static IReadOnlyList<Vector2> FindPath(GridGraph graph, Vector2 startWorld, Vector2 targetWorld)
    {
        GridCoord start = graph.FindNearestWalkableWithLineOfSight(startWorld);
        GridCoord goal = graph.FindNearestWalkableWithLineOfSight(targetWorld);
        if (!graph.IsWalkable(start) || !graph.IsWalkable(goal)) return Array.Empty<Vector2>();
        if (start == goal) return ResolveSameCellPath(graph, goal, startWorld, targetWorld);

        var openSet = new PriorityQueue<GridCoord, float>();
        var cameFrom = new Dictionary<GridCoord, GridCoord>();
        var gScore = new Dictionary<GridCoord, float> { [start] = 0f };
        openSet.Enqueue(start, ComputeHeuristic(start, goal));

        while (openSet.Count > 0)
        {
            GridCoord current = openSet.Dequeue();
            if (current == goal) return ReconstructWorldPath(graph, cameFrom, start, goal, startWorld, targetWorld);
            ExpandNeighbors(graph, current, goal, gScore, cameFrom, openSet);
        }

        return Array.Empty<Vector2>();
    }

    private static IReadOnlyList<Vector2> ResolveSameCellPath(GridGraph graph, GridCoord cell, Vector2 startWorld, Vector2 targetWorld)
    {
        Vector2 cellCenter = graph.GridToWorld(cell);
        if (!graph.HasLineOfSight(startWorld, targetWorld))
        {
            return graph.HasLineOfSight(startWorld, cellCenter) && graph.HasLineOfSight(cellCenter, targetWorld)
                ? new List<Vector2> { cellCenter, targetWorld }
                : Array.Empty<Vector2>();
        }

        bool targetWalkable = graph.IsWalkable(graph.WorldToGrid(targetWorld));
        if (targetWalkable && HasCorridorClearance(startWorld, targetWorld, graph.Walls)) return new List<Vector2> { targetWorld };

        return targetWalkable && graph.HasLineOfSight(cellCenter, targetWorld)
            ? new List<Vector2> { cellCenter, targetWorld }
            : new List<Vector2> { cellCenter };
    }

    private static GridGraph GetOrCreateGraph(IReadOnlyList<RectangleBounds> walls, float cellSize)
    {
        lock (GraphCacheLock)
        {
            if (AreWallsCached(walls, cellSize))
            {
                return _cachedGraph!;
            }

            _cachedWallSnapshot.Clear();
            for (int i = 0; i < walls.Count; i++)
            {
                _cachedWallSnapshot.Add(walls[i]);
            }

            _cachedCellSize = cellSize;
            _cachedGraph = new GridGraph(_cachedWallSnapshot.ToArray(), cellSize);
            return _cachedGraph;
        }
    }

    private static bool AreWallsCached(IReadOnlyList<RectangleBounds> walls, float cellSize)
    {
        if (_cachedGraph is null || _cachedWallSnapshot.Count != walls.Count || MathF.Abs(_cachedCellSize - cellSize) >= float.Epsilon)
            return false;

        for (int i = 0; i < walls.Count; i++)
        {
            if (_cachedWallSnapshot[i] != walls[i]) return false;
        }

        return true;
    }

    private static void ExpandNeighbors(
        GridGraph graph,
        GridCoord current,
        GridCoord goal,
        Dictionary<GridCoord, float> gScore,
        Dictionary<GridCoord, GridCoord> cameFrom,
        PriorityQueue<GridCoord, float> openSet)
    {
        float currentCost = gScore[current];
        foreach (GridCoord neighbor in graph.GetWalkableNeighbors(current))
        {
            float tentativeG = currentCost + StepCost;
            if (gScore.TryGetValue(neighbor, out float existingG) && tentativeG >= existingG) continue;

            cameFrom[neighbor] = current;
            gScore[neighbor] = tentativeG;
            openSet.Enqueue(neighbor, tentativeG + ComputeHeuristic(neighbor, goal));
        }
    }

    private static float ComputeHeuristic(GridCoord firstCoord, GridCoord secondCoord) =>
        Math.Abs(firstCoord.Col - secondCoord.Col) + Math.Abs(firstCoord.Row - secondCoord.Row);

    private static List<Vector2> ReconstructWorldPath(
        GridGraph graph,
        Dictionary<GridCoord, GridCoord> cameFrom,
        GridCoord start,
        GridCoord goal,
        Vector2 startWorld,
        Vector2 exactTargetWorld)
    {
        var gridNodes = new List<GridCoord>();
        for (GridCoord cursor = goal; cursor != start; cursor = cameFrom[cursor]) gridNodes.Add(cursor);
        gridNodes.Reverse();

        var worldWaypoints = new List<Vector2>(gridNodes.Count + 1);
        Vector2 goalCenter = graph.GridToWorld(goal);
        bool targetWalkable = graph.IsWalkable(graph.WorldToGrid(exactTargetWorld));
        Vector2 firstTarget = gridNodes.Count > 1 ? graph.GridToWorld(gridNodes[0]) : (targetWalkable ? exactTargetWorld : goalCenter);
        Vector2 startCenter = graph.GridToWorld(start);

        if (Vector2.DistanceSquared(startWorld, startCenter) > MinStartCenterDistanceSquared &&
            !HasCorridorClearance(startWorld, firstTarget, graph.Walls))
        {
            worldWaypoints.Add(startCenter);
        }

        for (int i = 0; i < gridNodes.Count - 1; i++) worldWaypoints.Add(graph.GridToWorld(gridNodes[i]));

        Vector2 previousPoint = worldWaypoints.Count > 0 ? worldWaypoints[^1] : startWorld;
        if (targetWalkable && !HasCorridorClearance(previousPoint, exactTargetWorld, graph.Walls) && graph.HasLineOfSight(goalCenter, exactTargetWorld))
        {
            worldWaypoints.Add(goalCenter);
        }

        worldWaypoints.Add(targetWalkable ? exactTargetWorld : goalCenter);
        return worldWaypoints;
    }

    private static bool HasCorridorClearance(Vector2 from, Vector2 to, IReadOnlyList<RectangleBounds> walls)
    {
        if (walls.Count == 0) return true;
        if (!CollisionHelper.HasLineOfSight(from, to, walls)) return false;

        Vector2 delta = to - from;
        float lengthSq = delta.LengthSquared();
        if (lengthSq < MinPerpendicularLengthSquared) return true;

        Vector2 dir = delta / MathF.Sqrt(lengthSq);
        Vector2 offset = new Vector2(-dir.Y, dir.X) * (CollisionHelper.DefaultActorRadius * ShoulderClearanceScale);
        return CollisionHelper.HasLineOfSight(from + offset, to + offset, walls) &&
               CollisionHelper.HasLineOfSight(from - offset, to - offset, walls);
    }
}
