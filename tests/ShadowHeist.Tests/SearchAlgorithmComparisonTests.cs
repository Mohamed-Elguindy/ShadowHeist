using System.Numerics;
using ShadowHeist.Core;
using ShadowHeist.Core.Events;
using ShadowHeist.GuardAI;
using ShadowHeist.GuardAI.Pathfinding;
using ShadowHeist.GuardAI.States;
using Xunit;

namespace ShadowHeist.Tests;

/// <summary>
/// Verifies BFS, Dijkstra, Greedy Best-First, A*, Theta*, frontier telemetry, and live benchmark switching.
/// </summary>
public sealed class SearchAlgorithmComparisonTests
{
    [Theory]
    [InlineData(SearchAlgorithm.Bfs)]
    [InlineData(SearchAlgorithm.Dijkstra)]
    [InlineData(SearchAlgorithm.GreedyBestFirst)]
    [InlineData(SearchAlgorithm.AStar)]
    [InlineData(SearchAlgorithm.ThetaStar)]
    public void AllAlgorithms_FindValidDetourPathAndRecordTelemetry(SearchAlgorithm algorithm)
    {
        var walls = new List<RectangleBounds> { new(224f, 64f, 32f, 256f) };
        var start = new Vector2(112f, 192f);
        var goal = new Vector2(368f, 192f);

        PathSearchResult result = AStarPathfinder.FindPathDetailed(start, goal, walls, algorithm);

        Assert.True(result.Metrics.PathFound);
        Assert.NotEmpty(result.Waypoints);
        Assert.Equal(goal, result.Waypoints[^1]);
        Assert.True(result.Metrics.NodesExpanded > 0);
        Assert.Equal(result.ExploredCells.Count, result.Metrics.NodesExpanded);
        Assert.Equal(result.ExploredCells.Count, result.ExploredWorldCenters.Count);
        Assert.Equal(result.FrontierCells.Count, result.FrontierWorldCenters.Count);
        Assert.True(result.Metrics.PathLengthWorld > Vector2.Distance(start, goal));
    }

    [Fact]
    public void AStar_ExpandsFewerNodesThanBfsAndDijkstra_OnOpenGrid()
    {
        var walls = new List<RectangleBounds> { new(0f, 0f, 32f, 32f) };
        var graph = new GridGraph(walls, cellSize: 32f, mapWidth: 640f, mapHeight: 640f);
        var start = new Vector2(80f, 80f);
        var goal = new Vector2(528f, 528f);

        PathSearchResult bfs = AStarPathfinder.FindPathDetailed(graph, start, goal, SearchAlgorithm.Bfs);
        PathSearchResult dijkstra = AStarPathfinder.FindPathDetailed(graph, start, goal, SearchAlgorithm.Dijkstra);
        PathSearchResult astar = AStarPathfinder.FindPathDetailed(graph, start, goal, SearchAlgorithm.AStar);

        Assert.True(bfs.Metrics.PathFound);
        Assert.True(dijkstra.Metrics.PathFound);
        Assert.True(astar.Metrics.PathFound);
        Assert.True(astar.Metrics.NodesExpanded < bfs.Metrics.NodesExpanded);
        Assert.True(astar.Metrics.NodesExpanded < dijkstra.Metrics.NodesExpanded);
    }

    [Fact]
    public void ThetaStar_ProducesShorterOrEqualAnyAnglePathWithFewerWaypoints()
    {
        var walls = new List<RectangleBounds> { new(256f, 128f, 32f, 160f) };
        var graph = new GridGraph(walls, cellSize: 32f, mapWidth: 640f, mapHeight: 640f);
        var start = new Vector2(80f, 208f);
        var goal = new Vector2(496f, 240f);

        PathSearchResult bfs = AStarPathfinder.FindPathDetailed(graph, start, goal, SearchAlgorithm.Bfs);
        PathSearchResult astar = AStarPathfinder.FindPathDetailed(graph, start, goal, SearchAlgorithm.AStar);
        PathSearchResult theta = AStarPathfinder.FindPathDetailed(graph, start, goal, SearchAlgorithm.ThetaStar);

        Assert.True(astar.Metrics.PathLengthWorld < bfs.Metrics.PathLengthWorld);
        Assert.True(theta.Metrics.PathLengthWorld <= astar.Metrics.PathLengthWorld + 0.5f);
        Assert.True(theta.Metrics.WaypointCount < astar.Metrics.WaypointCount);
    }

    [Fact]
    public void GridGraph_PreventsDiagonalCornerCutting_AndDetectsBlockedLineOfSight()
    {
        var walls = new List<RectangleBounds>
        {
            new(160f, 128f, 32f, 32f),
            new(128f, 160f, 32f, 32f)
        };
        var graph = new GridGraph(walls, cellSize: 32f, mapWidth: 320f, mapHeight: 320f, clearance: 2f);

        var origin = new GridCoord(4, 4);
        var diagonalBeyondCorner = new GridCoord(5, 5);
        List<GridCoord> neighbors = graph.GetWalkableNeighbors8(origin).Select(n => n.Coord).ToList();

        Assert.DoesNotContain(diagonalBeyondCorner, neighbors);
        Assert.False(graph.HasLineOfSight(origin, new GridCoord(6, 6)));
        Assert.True(graph.HasLineOfSight(new GridCoord(1, 1), new GridCoord(3, 2)));
    }

    [Fact]
    public void CompareAll_ReturnsMetricsForAllFiveAlgorithms_WithMatchingDijkstraAndAStarGridLength()
    {
        var walls = new List<RectangleBounds>
        {
            new(224f, 128f, 192f, 32f),
            new(224f, 352f, 192f, 32f),
            new(384f, 128f, 32f, 256f)
        };
        var graph = new GridGraph(walls, cellSize: 32f, mapWidth: 640f, mapHeight: 512f);
        var start = new Vector2(304f, 240f);
        var goal = new Vector2(528f, 240f);

        IReadOnlyList<PathSearchMetrics> comparisons = AStarPathfinder.CompareAll(graph, start, goal);

        Assert.Equal(5, comparisons.Count);
        Assert.All(comparisons, m => Assert.True(m.PathFound));

        PathSearchMetrics dijkstra = comparisons.Single(m => m.Algorithm == SearchAlgorithm.Dijkstra);
        PathSearchMetrics astar = comparisons.Single(m => m.Algorithm == SearchAlgorithm.AStar);
        Assert.Equal(dijkstra.PathLengthWorld, astar.PathLengthWorld, precision: 2);
    }

    [Fact]
    public void SearchBenchmarkSession_SwitchesAlgorithm_RefreshesActiveGuards_AndProbesPatrollingGuards()
    {
        SearchAlgorithm original = AStarPathfinder.ActiveAlgorithm;
        try
        {
            using var context = new GameContext { PlayerPosition = new Vector2(464f, 200f) };
            context.Walls.Add(new RectangleBounds(256f, 96f, 32f, 224f));

            using var module = new GuardAiModule();
            module.Init(context);

            // Opening comparison popup with no data automatically runs 1 probe and pauses simulation.
            Assert.False(module.SearchBenchmark.IsComparisonPopupOpen);
            Assert.False(context.IsSimulationPaused);

            module.SearchBenchmark.ToggleComparisonPopup(module.Guards, context);
            Assert.True(module.SearchBenchmark.IsComparisonPopupOpen);
            Assert.True(context.IsSimulationPaused);
            Assert.True(module.SearchBenchmark.IsProbeActive);
            Assert.NotNull(module.SearchBenchmark.ActiveSearchResult);
            Assert.Equal(1, module.SearchBenchmark.TotalSampleQueries);
            Assert.Equal(5, module.SearchBenchmark.AverageMetrics.Count);

            // While paused, UpdateAll freezes ElapsedSeconds and guard positions.
            context.RegisterSystem(module);
            Vector2 frozenGuardPos = module.Guards[0].Position;
            float frozenTime = context.ElapsedSeconds;
            context.UpdateAll(1.0f);
            Assert.Equal(frozenTime, context.ElapsedSeconds);
            Assert.Equal(frozenGuardPos, module.Guards[0].Position);

            // Switching algorithm updates floor preview without changing frozen session averages.
            IReadOnlyList<AlgorithmAverageMetrics> frozenAverages = module.SearchBenchmark.AverageMetrics;
            module.SearchBenchmark.SetAlgorithm(SearchAlgorithm.ThetaStar, module.Guards, context);
            Assert.Equal(1, module.SearchBenchmark.TotalSampleQueries);
            Assert.Same(frozenAverages, module.SearchBenchmark.AverageMetrics);

            // Closing popup resumes simulation.
            module.SearchBenchmark.ToggleComparisonPopup(module.Guards, context);
            Assert.False(module.SearchBenchmark.IsComparisonPopupOpen);
            Assert.False(context.IsSimulationPaused);

            // Trigger a guard into SuspiciousState, then verify sample count increments and algorithm switches.
            Vector2 guardPos = module.Guards[0].Position;
            context.EventBus.Publish(new NoiseEmittedEvent(guardPos + new Vector2(96f, 0f), Radius: 200f, SourceName: "Coin"));
            module.Update(0.016f, context);

            var suspicious = Assert.IsType<SuspiciousState>(module.Guards[0].CurrentState);
            Assert.NotNull(suspicious.LastSearchResult);
            Assert.False(module.SearchBenchmark.IsProbeActive);
            Assert.Equal(2, module.SearchBenchmark.TotalSampleQueries);

            module.SearchBenchmark.SetAlgorithm(SearchAlgorithm.Dijkstra, module.Guards, context);

            Assert.Equal(SearchAlgorithm.Dijkstra, AStarPathfinder.ActiveAlgorithm);
            Assert.Equal(SearchAlgorithm.Dijkstra, suspicious.LastSearchResult!.Metrics.Algorithm);
            Assert.Equal(SearchAlgorithm.Dijkstra, module.SearchBenchmark.ActiveSearchResult!.Metrics.Algorithm);
            Assert.Equal(2, module.SearchBenchmark.TotalSampleQueries);
        }
        finally
        {
            AStarPathfinder.ActiveAlgorithm = original;
        }
    }
}
