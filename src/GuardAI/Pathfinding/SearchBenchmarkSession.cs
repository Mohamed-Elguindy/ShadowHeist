using System.Numerics;
using ShadowHeist.Core;
using ShadowHeist.GuardAI.States;

namespace ShadowHeist.GuardAI.Pathfinding;

/// <summary>
/// Session-wide average search statistics for one algorithm across multiple gameplay queries.
/// </summary>
public sealed record AlgorithmAverageMetrics(
    SearchAlgorithm Algorithm,
    int SampleCount,
    int PathFoundCount,
    float AvgNodesExpanded,
    float AvgPathLengthWorld,
    double AvgElapsedMicroseconds);

/// <summary>
/// Tracks the active pathfinding algorithm, 3D floor search overlay, pause state, and cumulative session averages.
/// </summary>
public sealed class SearchBenchmarkSession
{
    private sealed class Accumulator
    {
        public int SampleCount;
        public int PathFoundCount;
        public long TotalNodesExpanded;
        public double TotalPathLengthWorld;
        public double TotalElapsedMicroseconds;

        public void Add(PathSearchMetrics sample)
        {
            SampleCount++;
            TotalNodesExpanded += sample.NodesExpanded;
            TotalElapsedMicroseconds += sample.ElapsedMicroseconds;
            if (sample.PathFound)
            {
                PathFoundCount++;
                TotalPathLengthWorld += sample.PathLengthWorld;
            }
        }

        public AlgorithmAverageMetrics ToAverage(SearchAlgorithm algorithm)
        {
            if (SampleCount == 0)
            {
                return new AlgorithmAverageMetrics(algorithm, 0, 0, 0f, 0f, 0d);
            }

            float avgVisited = (float)(TotalNodesExpanded / (double)SampleCount);
            float avgLength = PathFoundCount > 0 ? (float)(TotalPathLengthWorld / PathFoundCount) : 0f;
            double avgUs = TotalElapsedMicroseconds / SampleCount;
            return new AlgorithmAverageMetrics(algorithm, SampleCount, PathFoundCount, avgVisited, avgLength, avgUs);
        }
    }

    private readonly Dictionary<SearchAlgorithm, Accumulator> _accumulators = CreateAccumulators();
    private PathSearchResult? _lastTrackedGuardResult;

    public bool IsVisualizerEnabled { get; set; } = true;
    public bool IsComparisonPopupOpen { get; private set; }
    public SearchAlgorithm SelectedAlgorithm { get; private set; } = AStarPathfinder.ActiveAlgorithm;
    public string ActiveSourceLabel { get; private set; } = "Waiting for guard path or [F5] Probe";
    public bool IsProbeActive { get; private set; }
    public Vector2 ProbeStartPosition { get; private set; }
    public Vector2 ProbeTargetPosition { get; private set; }
    public int TotalSampleQueries { get; private set; }
    public PathSearchResult? ActiveSearchResult { get; private set; }
    public IReadOnlyList<AlgorithmAverageMetrics> AverageMetrics { get; private set; } = Array.Empty<AlgorithmAverageMetrics>();

    public void ResetForMission()
    {
        ActiveSearchResult = null;
        AverageMetrics = Array.Empty<AlgorithmAverageMetrics>();
        ActiveSourceLabel = "Waiting for guard path or [F5] Probe";
        IsProbeActive = false;
        IsComparisonPopupOpen = false;
        TotalSampleQueries = 0;
        _lastTrackedGuardResult = null;
        ResetAccumulators();
        AStarPathfinder.ActiveAlgorithm = SelectedAlgorithm;
    }

    public void ToggleVisualizer() => IsVisualizerEnabled = !IsVisualizerEnabled;

    public void ToggleComparisonPopup(IReadOnlyList<Guard> guards, GameContext context)
    {
        ArgumentNullException.ThrowIfNull(guards);
        ArgumentNullException.ThrowIfNull(context);

        IsComparisonPopupOpen = !IsComparisonPopupOpen;
        context.IsSimulationPaused = IsComparisonPopupOpen;

        if (IsComparisonPopupOpen && TotalSampleQueries == 0)
        {
            ProbeNearestGuardToPlayer(guards, context);
        }
    }

    public void SetAlgorithm(SearchAlgorithm algorithm, IReadOnlyList<Guard> guards, GameContext context)
    {
        ArgumentNullException.ThrowIfNull(guards);
        ArgumentNullException.ThrowIfNull(context);

        SelectedAlgorithm = algorithm;
        AStarPathfinder.ActiveAlgorithm = algorithm;

        bool refreshedGuard = false;
        foreach (Guard guard in guards)
        {
            if (guard.CurrentState is IGuardPathState pathState)
            {
                pathState.RefreshPath(context.Walls);
                refreshedGuard = true;
            }
        }

        if (refreshedGuard)
        {
            IsProbeActive = false;
            (_, IGuardPathState? activeState) = FindPriorityPathingGuard(guards);
            if (activeState?.LastSearchResult is not null)
            {
                _lastTrackedGuardResult = activeState.LastSearchResult;
                ActiveSearchResult = activeState.LastSearchResult;
            }

            return;
        }

        if (IsProbeActive || ActiveSearchResult is not null)
        {
            Vector2 start = ProbeStartPosition;
            Vector2 target = ProbeTargetPosition;
            if (!IsProbeActive && guards.Count > 0)
            {
                Guard nearest = FindNearestGuard(guards, context.PlayerPosition);
                start = nearest.Position;
                target = context.PlayerPosition;
            }

            IsProbeActive = true;
            ProbeStartPosition = start;
            ProbeTargetPosition = target;
            ActiveSearchResult = AStarPathfinder.FindPathDetailed(start, target, context.Walls, SelectedAlgorithm);
        }
    }

    public void CycleAlgorithm(IReadOnlyList<Guard> guards, GameContext context) =>
        SetAlgorithm(SelectedAlgorithm.Next(), guards, context);

    public void ProbeNearestGuardToPlayer(IReadOnlyList<Guard> guards, GameContext context)
    {
        ArgumentNullException.ThrowIfNull(guards);
        ArgumentNullException.ThrowIfNull(context);

        if (guards.Count == 0)
        {
            return;
        }

        Guard nearestGuard = FindNearestGuard(guards, context.PlayerPosition);
        RunProbe(nearestGuard, context.PlayerPosition, context.Walls);
    }

    public void SyncFromGuards(IReadOnlyList<Guard> guards, IReadOnlyList<RectangleBounds> walls)
    {
        ArgumentNullException.ThrowIfNull(guards);
        ArgumentNullException.ThrowIfNull(walls);

        (Guard? guard, IGuardPathState? pathState) = FindPriorityPathingGuard(guards);
        if (guard is null || pathState is null || pathState.LastSearchResult is null)
        {
            if (!IsProbeActive)
            {
                ActiveSearchResult = null;
                _lastTrackedGuardResult = null;
            }

            return;
        }

        IsProbeActive = false;
        if (ReferenceEquals(pathState.LastSearchResult, _lastTrackedGuardResult))
        {
            return;
        }

        _lastTrackedGuardResult = pathState.LastSearchResult;
        ActiveSearchResult = pathState.LastSearchResult;
        ActiveSourceLabel = $"{guard.Id} ({pathState.StateName})";
        RecordSample(AStarPathfinder.CompareAll(guard.Position, pathState.TargetPosition, walls));
    }

    private void RunProbe(Guard guard, Vector2 targetPosition, IReadOnlyList<RectangleBounds> walls)
    {
        IsProbeActive = true;
        _lastTrackedGuardResult = null;
        ProbeStartPosition = guard.Position;
        ProbeTargetPosition = targetPosition;
        ActiveSearchResult = AStarPathfinder.FindPathDetailed(guard.Position, targetPosition, walls, SelectedAlgorithm);
        ActiveSourceLabel = $"Probe: {guard.Id} -> Player";
        RecordSample(AStarPathfinder.CompareAll(guard.Position, targetPosition, walls));
    }

    private void RecordSample(IReadOnlyList<PathSearchMetrics> sample)
    {
        foreach (PathSearchMetrics row in sample)
        {
            _accumulators[row.Algorithm].Add(row);
        }

        TotalSampleQueries++;
        AverageMetrics = SearchAlgorithmMetadata.All
            .Select(algo => _accumulators[algo].ToAverage(algo))
            .ToList();
    }

    private void ResetAccumulators()
    {
        foreach (Accumulator acc in _accumulators.Values)
        {
            acc.SampleCount = 0;
            acc.PathFoundCount = 0;
            acc.TotalNodesExpanded = 0;
            acc.TotalPathLengthWorld = 0d;
            acc.TotalElapsedMicroseconds = 0d;
        }
    }

    private static Dictionary<SearchAlgorithm, Accumulator> CreateAccumulators()
    {
        var map = new Dictionary<SearchAlgorithm, Accumulator>();
        foreach (SearchAlgorithm algo in SearchAlgorithmMetadata.All)
        {
            map[algo] = new Accumulator();
        }

        return map;
    }

    private static Guard FindNearestGuard(IReadOnlyList<Guard> guards, Vector2 target)
    {
        Guard best = guards[0];
        float bestDistSq = Vector2.DistanceSquared(best.Position, target);
        for (int i = 1; i < guards.Count; i++)
        {
            float distSq = Vector2.DistanceSquared(guards[i].Position, target);
            if (distSq < bestDistSq)
            {
                best = guards[i];
                bestDistSq = distSq;
            }
        }

        return best;
    }

    private static (Guard? Guard, IGuardPathState? State) FindPriorityPathingGuard(IReadOnlyList<Guard> guards)
    {
        Guard? suspiciousGuard = null;
        IGuardPathState? suspiciousState = null;

        foreach (Guard guard in guards)
        {
            if (guard.CurrentState is not IGuardPathState pathState || pathState.LastSearchResult is null)
            {
                continue;
            }

            if (pathState.StateName == "Alert")
            {
                return (guard, pathState);
            }

            suspiciousGuard ??= guard;
            suspiciousState ??= pathState;
        }

        return (suspiciousGuard, suspiciousState);
    }
}
