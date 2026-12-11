using System.Numerics;
using Raylib_cs;
using ShadowHeist.Core;
using ShadowHeist.Core.Events;
using ShadowHeist.Core.Interfaces;
using ShadowHeist.GuardAI.Pathfinding;
using ShadowHeist.GuardAI.Rendering;
using ShadowHeist.WorldLighting;

namespace ShadowHeist.GuardAI;

/// <summary>
/// Owned by: Hatem (ShadowHeist.GuardAI)
/// Spawns guards, handles acoustic/alarm investigation via A* pathfinding, updates guard FSMs, and renders 3D guards.
/// </summary>
public sealed class GuardAiModule : IGameSystem, IDisposable
{
    private const float AlphaGuardSpeed = 90f;
    private const float BetaGuardSpeed = 78f;
    private const float MapGuardSpeedMultiplier = 1.15f;

    private static readonly Vector2[] PatrolRouteAlpha =
    {
        new(320f, 200f),
        new(860f, 200f),
        new(860f, 380f),
        new(320f, 380f)
    };

    private static readonly Vector2[] PatrolRouteBeta =
    {
        new(980f, 160f),
        new(980f, 540f)
    };

    private readonly List<Guard> _guards = new();
    private readonly WorldLightingModule? _world;
    private readonly SearchBenchmarkSession _searchBenchmark = new();
    private GuardRenderer? _renderer;

    public IReadOnlyList<Guard> Guards => _guards;
    public SearchBenchmarkSession SearchBenchmark => _searchBenchmark;

    public GuardAiModule(WorldLightingModule? world = null)
    {
        _world = world;
    }

    public void Init(GameContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _guards.Clear();
        _searchBenchmark.ResetForMission();
        _renderer ??= new GuardRenderer();
        _renderer.Load(context.Models);
        SpawnInitialGuards();

        context.EventBus.Subscribe<NoiseEmittedEvent>(evt => HandleNoiseEmitted(evt, context.Walls));
        context.EventBus.Subscribe<AlarmTriggeredEvent>(evt => HandleAlarmTriggered(evt, context.Walls));
        context.EventBus.Subscribe<PistolShotEvent>(HandlePistolShot);
    }

    public void Update(float deltaTime, GameContext context)
    {
        if (context.Outcome != HeistOutcome.Playing || context.Cutscene.IsBlockingPlayerControl)
        {
            return;
        }

        HandleVisualizerHotkeys(context);
        if (context.IsSimulationPaused)
        {
            return;
        }

        foreach (Guard guard in _guards)
        {
            guard.Update(deltaTime, context);
        }

        _searchBenchmark.SyncFromGuards(_guards, context.Walls);
        _renderer?.Update(deltaTime, _guards, context.Models);
    }

    public void UpdateOverlayInput(GameContext context)
    {
        if (context.Outcome == HeistOutcome.Playing && !context.Cutscene.IsBlockingPlayerControl)
        {
            HandleVisualizerHotkeys(context);
        }
    }

    public void Draw(GameContext context)
    {
        IReadOnlyList<RectangleBounds> visionBlockers = _world?.GetVisionBlockingWalls(context) ?? context.Walls;
        _renderer?.Draw(_guards, visionBlockers, context, _searchBenchmark);
    }

    public void DrawHud(GameContext context) =>
        SearchComparisonHudRenderer.Draw(_searchBenchmark, context);

    private void HandleVisualizerHotkeys(GameContext context)
    {
        if (!Raylib.IsWindowReady())
        {
            return;
        }

        if (Raylib.IsKeyPressed(KeyboardKey.F3))
        {
            _searchBenchmark.ToggleComparisonPopup(_guards, context);
        }

        if (Raylib.IsKeyPressed(KeyboardKey.F4))
        {
            _searchBenchmark.CycleAlgorithm(_guards, context);
        }

        if (Raylib.IsKeyPressed(KeyboardKey.F5))
        {
            _searchBenchmark.ProbeNearestGuardToPlayer(_guards, context);
        }
    }

    public void Dispose()
    {
        _renderer?.Dispose();
        _renderer = null;
        _guards.Clear();
    }

    private void HandlePistolShot(PistolShotEvent shot)
    {
        foreach (Guard guard in _guards)
        {
            guard.TryApplyShotStun(shot.Origin, shot.EndPoint);
        }
    }

    private void HandleNoiseEmitted(NoiseEmittedEvent noiseEvent, IReadOnlyList<RectangleBounds> walls)
    {
        _renderer?.RecordNoisePulse(noiseEvent.Origin, noiseEvent.Radius);

        foreach (Guard guard in _guards)
        {
            guard.OnNoiseEmitted(noiseEvent, walls);
        }
    }

    private void HandleAlarmTriggered(AlarmTriggeredEvent alarmEvent, IReadOnlyList<RectangleBounds> walls)
    {
        if (!alarmEvent.Reason.StartsWith("LaserTripwire:", StringComparison.Ordinal))
        {
            return;
        }

        foreach (Guard guard in _guards)
        {
            guard.NotifyNoise(alarmEvent.TriggerPosition, walls);
        }
    }

    private void SpawnInitialGuards()
    {
        IReadOnlyList<MapGuardDto>? mapGuards = _world?.CurrentMap?.Guards;
        if (mapGuards is { Count: > 0 })
        {
            foreach (MapGuardDto guardDto in mapGuards)
            {
                float tunedSpeed = guardDto.MoveSpeed * MapGuardSpeedMultiplier;
                _guards.Add(new Guard(guardDto.Name, guardDto.Waypoints[0], guardDto.Waypoints, tunedSpeed));
            }

            return;
        }

        _guards.Add(new Guard("guard_vault_patrol_alpha", PatrolRouteAlpha[0], PatrolRouteAlpha, moveSpeed: AlphaGuardSpeed));
        _guards.Add(new Guard("guard_corridor_patrol_beta", PatrolRouteBeta[0], PatrolRouteBeta, moveSpeed: BetaGuardSpeed));
    }
}
