using System.Numerics;

namespace ShadowHeist.GuardAI.Pathfinding;

/// <summary>
/// Quantitative performance and optimality metrics captured for a single pathfinding query.
/// </summary>
public sealed record PathSearchMetrics(
    SearchAlgorithm Algorithm,
    bool PathFound,
    int NodesExpanded,
    int FrontierPeakSize,
    int WaypointCount,
    float PathLengthWorld,
    double ElapsedMicroseconds);

/// <summary>
/// Complete search output including waypoints, explored/frontier grid cells for visualization, and metrics.
/// </summary>
public sealed class PathSearchResult
{
    public IReadOnlyList<Vector2> Waypoints { get; }
    public IReadOnlyList<GridCoord> ExploredCells { get; }
    public IReadOnlyList<GridCoord> FrontierCells { get; }
    public IReadOnlyList<Vector2> ExploredWorldCenters { get; }
    public IReadOnlyList<Vector2> FrontierWorldCenters { get; }
    public float CellSize { get; }
    public PathSearchMetrics Metrics { get; }

    public PathSearchResult(
        IReadOnlyList<Vector2> waypoints,
        IReadOnlyList<GridCoord> exploredCells,
        IReadOnlyList<GridCoord> frontierCells,
        IReadOnlyList<Vector2> exploredWorldCenters,
        IReadOnlyList<Vector2> frontierWorldCenters,
        float cellSize,
        PathSearchMetrics metrics)
    {
        Waypoints = waypoints;
        ExploredCells = exploredCells;
        FrontierCells = frontierCells;
        ExploredWorldCenters = exploredWorldCenters;
        FrontierWorldCenters = frontierWorldCenters;
        CellSize = cellSize;
        Metrics = metrics;
    }

    public static PathSearchResult Empty(SearchAlgorithm algorithm, float cellSize = GridGraph.DefaultCellSize, double elapsedMicroseconds = 0d) =>
        new(
            Array.Empty<Vector2>(),
            Array.Empty<GridCoord>(),
            Array.Empty<GridCoord>(),
            Array.Empty<Vector2>(),
            Array.Empty<Vector2>(),
            cellSize,
            new PathSearchMetrics(algorithm, PathFound: false, NodesExpanded: 0, FrontierPeakSize: 0, WaypointCount: 0, PathLengthWorld: 0f, ElapsedMicroseconds: elapsedMicroseconds));
}
