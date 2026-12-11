using System.Diagnostics;
using System.Numerics;
using ShadowHeist.Core;

namespace ShadowHeist.GuardAI.Pathfinding;

/// <summary>
/// Multi-algorithm 2D grid pathfinding solver (BFS, Dijkstra, Greedy Best-First, A* Octile, Theta*)
/// with search-frontier telemetry for live visualization and algorithmic benchmarking.
/// </summary>
public static class AStarPathfinder
{
    private const float DiagonalMinusTwo = 1.41421356f - 2f;
    private const double MicrosecondsPerSecond = 1_000_000.0;

    private static IReadOnlyList<RectangleBounds>? _cachedWalls;
    private static int _cachedWallCount;
    private static RectangleBounds _cachedLastWall;
    private static float _cachedCellSize;
    private static GridGraph? _cachedGraph;

    public static SearchAlgorithm ActiveAlgorithm { get; set; } = SearchAlgorithm.AStar;

    public static IReadOnlyList<Vector2> FindPath(
        Vector2 startWorld,
        Vector2 targetWorld,
        IReadOnlyList<RectangleBounds> walls,
        float cellSize = GridGraph.DefaultCellSize) =>
        FindPathDetailed(startWorld, targetWorld, walls, ActiveAlgorithm, cellSize).Waypoints;

    public static IReadOnlyList<Vector2> FindPath(GridGraph graph, Vector2 startWorld, Vector2 targetWorld) =>
        FindPathDetailed(graph, startWorld, targetWorld, ActiveAlgorithm).Waypoints;

    public static PathSearchResult FindPathDetailed(
        Vector2 startWorld,
        Vector2 targetWorld,
        IReadOnlyList<RectangleBounds> walls,
        SearchAlgorithm? algorithm = null,
        float cellSize = GridGraph.DefaultCellSize)
    {
        SearchAlgorithm chosenAlgorithm = algorithm ?? ActiveAlgorithm;
        if (walls.Count == 0)
        {
            var directWaypoints = new List<Vector2> { targetWorld };
            float directLength = Vector2.Distance(startWorld, targetWorld);
            var metrics = new PathSearchMetrics(chosenAlgorithm, PathFound: true, NodesExpanded: 1, FrontierPeakSize: 1, WaypointCount: 1, PathLengthWorld: directLength, ElapsedMicroseconds: 0d);
            return new PathSearchResult(directWaypoints, Array.Empty<GridCoord>(), Array.Empty<GridCoord>(), Array.Empty<Vector2>(), Array.Empty<Vector2>(), cellSize, metrics);
        }

        GridGraph graph = GetOrCreateGraph(walls, cellSize);
        return FindPathDetailed(graph, startWorld, targetWorld, chosenAlgorithm);
    }

    public static PathSearchResult FindPathDetailed(
        GridGraph graph,
        Vector2 startWorld,
        Vector2 targetWorld,
        SearchAlgorithm? algorithm = null)
    {
        ArgumentNullException.ThrowIfNull(graph);
        SearchAlgorithm chosenAlgorithm = algorithm ?? ActiveAlgorithm;
        long startTicks = Stopwatch.GetTimestamp();

        GridCoord start = graph.FindNearestWalkable(graph.WorldToGrid(startWorld));
        GridCoord goal = graph.FindNearestWalkable(graph.WorldToGrid(targetWorld));

        if (!graph.IsWalkable(start) || !graph.IsWalkable(goal))
        {
            return PathSearchResult.Empty(chosenAlgorithm, graph.CellSize, MeasureElapsedMicroseconds(startTicks));
        }

        if (start == goal)
        {
            Vector2 sameCellTarget = graph.IsWalkable(graph.WorldToGrid(targetWorld))
                ? targetWorld
                : graph.GridToWorld(goal);
            var waypoints = new List<Vector2> { sameCellTarget };
            float length = Vector2.Distance(startWorld, sameCellTarget);
            var explored = new List<GridCoord> { start };
            var exploredWorld = new List<Vector2> { graph.GridToWorld(start) };
            var metrics = new PathSearchMetrics(chosenAlgorithm, PathFound: true, NodesExpanded: 1, FrontierPeakSize: 1, WaypointCount: 1, PathLengthWorld: length, ElapsedMicroseconds: MeasureElapsedMicroseconds(startTicks));
            return new PathSearchResult(waypoints, explored, Array.Empty<GridCoord>(), exploredWorld, Array.Empty<Vector2>(), graph.CellSize, metrics);
        }

        return chosenAlgorithm == SearchAlgorithm.Bfs
            ? RunBreadthFirstSearch(graph, start, goal, startWorld, targetWorld, chosenAlgorithm, startTicks)
            : RunBestFirstSearch(graph, start, goal, startWorld, targetWorld, chosenAlgorithm, startTicks);
    }

    public static IReadOnlyList<PathSearchMetrics> CompareAll(
        Vector2 startWorld,
        Vector2 targetWorld,
        IReadOnlyList<RectangleBounds> walls,
        float cellSize = GridGraph.DefaultCellSize)
    {
        if (walls.Count == 0)
        {
            return SearchAlgorithmMetadata.All
                .Select(algo => FindPathDetailed(startWorld, targetWorld, walls, algo, cellSize).Metrics)
                .ToList();
        }

        GridGraph graph = GetOrCreateGraph(walls, cellSize);
        return CompareAll(graph, startWorld, targetWorld);
    }

    public static IReadOnlyList<PathSearchMetrics> CompareAll(GridGraph graph, Vector2 startWorld, Vector2 targetWorld)
    {
        ArgumentNullException.ThrowIfNull(graph);
        return SearchAlgorithmMetadata.All
            .Select(algo => FindPathDetailed(graph, startWorld, targetWorld, algo).Metrics)
            .ToList();
    }

    private static PathSearchResult RunBreadthFirstSearch(
        GridGraph graph,
        GridCoord start,
        GridCoord goal,
        Vector2 startWorld,
        Vector2 targetWorld,
        SearchAlgorithm algorithm,
        long startTicks)
    {
        var queue = new Queue<GridCoord>();
        var cameFrom = new Dictionary<GridCoord, GridCoord>();
        var visited = new HashSet<GridCoord> { start };
        var exploredOrder = new List<GridCoord>();
        var frontierSet = new HashSet<GridCoord> { start };
        int frontierPeak = 1;

        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            GridCoord current = queue.Dequeue();
            frontierSet.Remove(current);
            exploredOrder.Add(current);

            if (current == goal)
            {
                List<Vector2> waypoints = ReconstructWorldPath(graph, cameFrom, start, goal, targetWorld);
                return BuildResult(graph, startWorld, waypoints, exploredOrder, frontierSet, frontierPeak, algorithm, startTicks);
            }

            foreach (GridCoord neighbor in graph.GetWalkableNeighbors(current))
            {
                if (!visited.Add(neighbor))
                {
                    continue;
                }

                cameFrom[neighbor] = current;
                queue.Enqueue(neighbor);
                frontierSet.Add(neighbor);
                frontierPeak = Math.Max(frontierPeak, frontierSet.Count);
            }
        }

        return BuildResult(graph, startWorld, Array.Empty<Vector2>(), exploredOrder, frontierSet, frontierPeak, algorithm, startTicks);
    }

    private static PathSearchResult RunBestFirstSearch(
        GridGraph graph,
        GridCoord start,
        GridCoord goal,
        Vector2 startWorld,
        Vector2 targetWorld,
        SearchAlgorithm algorithm,
        long startTicks)
    {
        var openSet = new PriorityQueue<GridCoord, float>();
        var cameFrom = new Dictionary<GridCoord, GridCoord>();
        var gScore = new Dictionary<GridCoord, float> { [start] = 0f };
        var closedSet = new HashSet<GridCoord>();
        var exploredOrder = new List<GridCoord>();
        var frontierSet = new HashSet<GridCoord> { start };
        int frontierPeak = 1;

        openSet.Enqueue(start, ComputePriority(algorithm, 0f, start, goal));

        while (openSet.Count > 0)
        {
            GridCoord current = openSet.Dequeue();
            if (!closedSet.Add(current))
            {
                continue;
            }

            frontierSet.Remove(current);
            exploredOrder.Add(current);

            if (current == goal)
            {
                List<Vector2> waypoints = ReconstructWorldPath(graph, cameFrom, start, goal, targetWorld);
                return BuildResult(graph, startWorld, waypoints, exploredOrder, frontierSet, frontierPeak, algorithm, startTicks);
            }

            ExpandBestFirstNeighbors(graph, current, goal, algorithm, gScore, cameFrom, closedSet, openSet, frontierSet, ref frontierPeak);
        }

        return BuildResult(graph, startWorld, Array.Empty<Vector2>(), exploredOrder, frontierSet, frontierPeak, algorithm, startTicks);
    }

    private static void ExpandBestFirstNeighbors(
        GridGraph graph,
        GridCoord current,
        GridCoord goal,
        SearchAlgorithm algorithm,
        Dictionary<GridCoord, float> gScore,
        Dictionary<GridCoord, GridCoord> cameFrom,
        HashSet<GridCoord> closedSet,
        PriorityQueue<GridCoord, float> openSet,
        HashSet<GridCoord> frontierSet,
        ref int frontierPeak)
    {
        float currentCost = gScore[current];
        bool useThetaShortcut = algorithm == SearchAlgorithm.ThetaStar;

        foreach ((GridCoord neighbor, float stepCost) in graph.GetWalkableNeighbors8(current))
        {
            if (closedSet.Contains(neighbor))
            {
                continue;
            }

            GridCoord candidateParent = current;
            float tentativeG = currentCost + stepCost;

            if (useThetaShortcut &&
                cameFrom.TryGetValue(current, out GridCoord grandParent) &&
                graph.HasLineOfSight(grandParent, neighbor))
            {
                float shortcutG = gScore[grandParent] + EuclideanGridDistance(grandParent, neighbor);
                if (shortcutG < tentativeG)
                {
                    candidateParent = grandParent;
                    tentativeG = shortcutG;
                }
            }

            if (gScore.TryGetValue(neighbor, out float existingG) && tentativeG >= existingG)
            {
                continue;
            }

            cameFrom[neighbor] = candidateParent;
            gScore[neighbor] = tentativeG;
            openSet.Enqueue(neighbor, ComputePriority(algorithm, tentativeG, neighbor, goal));
            frontierSet.Add(neighbor);
            frontierPeak = Math.Max(frontierPeak, frontierSet.Count);
        }
    }

    private static float ComputePriority(SearchAlgorithm algorithm, float gCost, GridCoord node, GridCoord goal) =>
        algorithm switch
        {
            SearchAlgorithm.Dijkstra => gCost,
            SearchAlgorithm.GreedyBestFirst => ComputeOctileHeuristic(node, goal),
            SearchAlgorithm.AStar => gCost + ComputeOctileHeuristic(node, goal),
            SearchAlgorithm.ThetaStar => gCost + EuclideanGridDistance(node, goal),
            _ => gCost + ComputeOctileHeuristic(node, goal)
        };

    private static float ComputeOctileHeuristic(GridCoord firstCoord, GridCoord secondCoord)
    {
        int dx = Math.Abs(firstCoord.Col - secondCoord.Col);
        int dy = Math.Abs(firstCoord.Row - secondCoord.Row);
        return (dx + dy) + (DiagonalMinusTwo * Math.Min(dx, dy));
    }

    private static float EuclideanGridDistance(GridCoord firstCoord, GridCoord secondCoord)
    {
        float dx = firstCoord.Col - secondCoord.Col;
        float dy = firstCoord.Row - secondCoord.Row;
        return MathF.Sqrt((dx * dx) + (dy * dy));
    }

    private static PathSearchResult BuildResult(
        GridGraph graph,
        Vector2 startWorld,
        IReadOnlyList<Vector2> waypoints,
        List<GridCoord> exploredCells,
        HashSet<GridCoord> frontierSet,
        int frontierPeak,
        SearchAlgorithm algorithm,
        long startTicks)
    {
        var frontierCells = frontierSet.ToList();
        var exploredWorld = new List<Vector2>(exploredCells.Count);
        foreach (GridCoord cell in exploredCells)
        {
            exploredWorld.Add(graph.GridToWorld(cell));
        }

        var frontierWorld = new List<Vector2>(frontierCells.Count);
        foreach (GridCoord cell in frontierCells)
        {
            frontierWorld.Add(graph.GridToWorld(cell));
        }

        float pathLength = ComputeWorldPathLength(startWorld, waypoints);
        double elapsedUs = MeasureElapsedMicroseconds(startTicks);
        var metrics = new PathSearchMetrics(
            algorithm,
            PathFound: waypoints.Count > 0,
            NodesExpanded: exploredCells.Count,
            FrontierPeakSize: frontierPeak,
            WaypointCount: waypoints.Count,
            PathLengthWorld: pathLength,
            ElapsedMicroseconds: elapsedUs);

        return new PathSearchResult(waypoints, exploredCells, frontierCells, exploredWorld, frontierWorld, graph.CellSize, metrics);
    }

    private static float ComputeWorldPathLength(Vector2 startWorld, IReadOnlyList<Vector2> waypoints)
    {
        if (waypoints.Count == 0)
        {
            return 0f;
        }

        float total = 0f;
        Vector2 previous = startWorld;
        foreach (Vector2 waypoint in waypoints)
        {
            total += Vector2.Distance(previous, waypoint);
            previous = waypoint;
        }

        return total;
    }

    private static double MeasureElapsedMicroseconds(long startTicks) =>
        (Stopwatch.GetTimestamp() - startTicks) * MicrosecondsPerSecond / Stopwatch.Frequency;

    private static GridGraph GetOrCreateGraph(IReadOnlyList<RectangleBounds> walls, float cellSize)
    {
        RectangleBounds lastWall = walls[^1];
        if (_cachedGraph is not null &&
            ReferenceEquals(_cachedWalls, walls) &&
            _cachedWallCount == walls.Count &&
            _cachedLastWall == lastWall &&
            MathF.Abs(_cachedCellSize - cellSize) < float.Epsilon)
        {
            return _cachedGraph;
        }

        _cachedWalls = walls;
        _cachedWallCount = walls.Count;
        _cachedLastWall = lastWall;
        _cachedCellSize = cellSize;
        _cachedGraph = new GridGraph(walls, cellSize);
        return _cachedGraph;
    }

    private static List<Vector2> ReconstructWorldPath(
        GridGraph graph,
        Dictionary<GridCoord, GridCoord> cameFrom,
        GridCoord start,
        GridCoord goal,
        Vector2 exactTargetWorld)
    {
        var gridNodes = new List<GridCoord>();
        GridCoord cursor = goal;

        while (cursor != start)
        {
            gridNodes.Add(cursor);
            cursor = cameFrom[cursor];
        }

        gridNodes.Reverse();

        var worldWaypoints = new List<Vector2>(gridNodes.Count);
        for (int nodeIndex = 0; nodeIndex < gridNodes.Count - 1; nodeIndex++)
        {
            worldWaypoints.Add(graph.GridToWorld(gridNodes[nodeIndex]));
        }

        Vector2 finalTarget = graph.IsWalkable(graph.WorldToGrid(exactTargetWorld))
            ? exactTargetWorld
            : graph.GridToWorld(goal);
        worldWaypoints.Add(finalTarget);
        return worldWaypoints;
    }
}
