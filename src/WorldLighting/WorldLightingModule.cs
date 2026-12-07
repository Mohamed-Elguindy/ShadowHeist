using System.Numerics;
using Raylib_cs;
using ShadowHeist.Core;
using ShadowHeist.Core.Events;
using ShadowHeist.Core.Interfaces;
using ShadowHeist.WorldLighting.Rendering;

namespace ShadowHeist.WorldLighting;

/// <summary>
/// Owned by: Ali (ShadowHeist.WorldLighting)
/// Loads level geometry, obstacles, broken glass hazards, and laser tripwires into GameContext and renders the 3D environment, mood lighting, furniture, lasers, glass hazards, bloom, and audio cues.
/// </summary>
public sealed class WorldLightingModule : IGameSystem, IDisposable
{
    private const string Level1MapPath = "assets/maps/level1_city_bank.json";
    private const string AllPowerGroupId = "all";
    private const string KeypadInteractableType = "KeypadTerminal";
    private const float AimDistanceEpsilonSquared = 0.001f;

    private readonly Architecture3DRenderer _architecture = new();
    private readonly Furniture3DRenderer _furniture = new();
    private readonly BankDecorRenderer _decor = new();
    private readonly LaserTripwire3DRenderer _laserRenderer = new();
    private readonly BrokenGlass3DRenderer _glassRenderer = new();
    private readonly ShadowMood3DRenderer _shadowMoodRenderer = new();
    private readonly ShadowLightingController _shadowLighting = new();
    private readonly BloomPostProcessor _bloomProcessor = new();
    private readonly AudioManager _audioManager = new();
    private readonly List<LaserTripwire> _lasers = new();
    private readonly List<BrokenGlassTile> _glassHazards = new();
    private readonly List<Vector2> _keypadPositions = new();
    private LevelVisualProfile _levelProfile = LevelVisualProfile.Bank;
    private IReadOnlyList<Vector2> _visionConeVertices = Array.Empty<Vector2>();
    private IReadOnlyList<RectangleBounds>? _visionBlockingWalls;
    private LevelMapData? _currentMap;
    private float _currentAimDegrees;
    private bool _modelsLoaded;

    public LevelMapData? CurrentMap => _currentMap;
    public IReadOnlyList<LaserTripwire> Lasers => _lasers;
    public IReadOnlyList<BrokenGlassTile> GlassHazards => _glassHazards;
    public ShadowLightingController ShadowLighting => _shadowLighting;
    public IReadOnlyList<Vector2> PlayerVisionCone => _visionConeVertices;

    public IReadOnlyList<RectangleBounds> GetVisionBlockingWalls(GameContext context) =>
        _visionBlockingWalls ?? CollisionHelper.FilterVisionBlockingWalls(context.Walls, _currentMap?.Obstacles);

    public void Init(GameContext context)
    {
        string mapPath = File.Exists(context.SelectedMapPath) ? context.SelectedMapPath : Level1MapPath;
        _currentMap = MapLoader.LoadFromFile(mapPath, context);
        _levelProfile = LevelVisualProfile.Resolve(mapPath, _currentMap);
        _visionBlockingWalls = CollisionHelper.FilterVisionBlockingWalls(context.Walls, _currentMap?.Obstacles);
        _shadowLighting.Reset();
        _shadowLighting.ConfigureLevel(_levelProfile.VaultShadowZone, _levelProfile.WarmLampPositions);
        EnsureModelsLoaded(context);
        PopulateLevelHazardsAndKeypads();
        _audioManager.Initialize(context);
        context.EventBus.Subscribe<PowerStateChangedEvent>(OnPowerStateChanged);
        context.EventBus.Subscribe<EmpDetonatedEvent>(OnEmpDetonated);
        context.EventBus.Subscribe<PistolShotEvent>(shot => _lasers.ForEach(l => l.TryDisableFromShot(shot.Origin, shot.EndPoint)));

        _currentAimDegrees = context.PlayerRotationDegrees;
        _visionConeVertices = VisionRaycaster.ComputeVisionCone(context.PlayerPosition, _currentAimDegrees, _visionBlockingWalls);
        UpdateLasers(context, _visionBlockingWalls);
    }

    public void Update(float deltaTime, GameContext context)
    {
        _audioManager.SyncState(context);
        if (context.Outcome != HeistOutcome.Playing)
        {
            return;
        }

        _shadowLighting.SetPowerState(context.AreLobbyLightsPowered);
        _shadowLighting.Update(deltaTime, context);

        Vector2 aimTarget = context.AimWorldOverride ?? context.CurrentInput.AimWorldPosition;
        UpdateAimAngle(context.PlayerPosition, aimTarget, context.PlayerRotationDegrees);

        IReadOnlyList<RectangleBounds> visionWalls = GetVisionBlockingWalls(context);
        _visionConeVertices = VisionRaycaster.ComputeVisionCone(context.PlayerPosition, _currentAimDegrees, visionWalls);

        UpdateLasers(context, visionWalls, deltaTime);
        foreach (BrokenGlassTile glassTile in _glassHazards)
        {
            glassTile.Update(context);
        }
    }

    public void Draw(GameContext context)
    {
        IReadOnlyList<RectangleBounds> architecturalWalls = _currentMap?.Walls ?? context.Walls;
        ExteriorStreet3DRenderer.Draw(context.ElapsedSeconds, context.IsAlarmTriggered);
        _architecture.Draw(architecturalWalls, _currentMap?.GetawayZone, context.ElapsedSeconds, context.PlayerPosition, context.Camera.Camera.Position, _levelProfile);
        _shadowMoodRenderer.Draw(_shadowLighting, architecturalWalls, _keypadPositions, context.ElapsedSeconds, _levelProfile);
        _furniture.Draw(_levelProfile);
        _decor.Draw(context, _levelProfile);
        _glassRenderer.Draw(_glassHazards, context.ElapsedSeconds);
        if (context.AreLobbyLightsPowered && _shadowLighting.IsMainPowerOnline)
        {
            VisionCone3DRenderer.DrawWarmLampGlows(_levelProfile);
        }

        AmbientAtmosphere3DRenderer.Draw(context.ElapsedSeconds, context.AreLobbyLightsPowered, _levelProfile);
        if (context.StateManager.CurrentState == GameFlowState.Playing && !context.Cutscene.IsActive)
        {
            VisionCone3DRenderer.DrawPlayerVisionCone(_visionConeVertices);
        }

        _laserRenderer.Draw(_lasers, context.ElapsedSeconds);
    }

    public void DrawHud(GameContext context)
    {
        if (context.StateManager.CurrentState is GameFlowState.Playing or GameFlowState.Paused)
        {
            _bloomProcessor.DrawBloomOverlay(context, _lasers, _keypadPositions, _levelProfile);
        }
    }

    public void Dispose()
    {
        _bloomProcessor.Dispose();
        _audioManager.Dispose();
        _modelsLoaded = false;
    }

    private void OnPowerStateChanged(PowerStateChangedEvent evt)
    {
        foreach (LaserTripwire laser in _lasers.Where(l => MatchesPowerGroup(evt.TargetGroupId, l.Id)))
        {
            laser.IsActive = evt.IsPowered;
        }
    }

    private void OnEmpDetonated(EmpDetonatedEvent evt) =>
        _lasers.ForEach(laser => laser.TryApplyEmp(evt.Origin, evt.Radius, evt.DurationSeconds));

    private static bool MatchesPowerGroup(string targetGroupId, string deviceId) =>
        string.Equals(targetGroupId, deviceId, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(targetGroupId, AllPowerGroupId, StringComparison.OrdinalIgnoreCase);

    private void EnsureModelsLoaded(GameContext context)
    {
        if (_modelsLoaded || !Raylib.IsWindowReady())
        {
            return;
        }

        context.Models.EnsureLoaded();
        _architecture.Load(context.Models);
        _furniture.Load(context.Models);
        _decor.Load(context.Models);
        _modelsLoaded = true;
    }

    private void PopulateLevelHazardsAndKeypads()
    {
        _lasers.Clear();
        if (_currentMap?.Lasers is not null)
        {
            _lasers.AddRange(_currentMap.Lasers.Select(s => new LaserTripwire(s.Id, s.Origin, s.Direction)));
        }

        _glassHazards.Clear();
        if (_currentMap?.GlassHazards is not null)
        {
            _glassHazards.AddRange(_currentMap.GlassHazards.Select(s => new BrokenGlassTile(s.Id, s.Bounds)));
        }

        _keypadPositions.Clear();
        if (_currentMap?.Interactables is not null)
        {
            _keypadPositions.AddRange(_currentMap.Interactables
                .Where(i => string.Equals(i.Type, KeypadInteractableType, StringComparison.OrdinalIgnoreCase))
                .Select(i => new Vector2(i.X, i.Y)));
        }
    }

    private void UpdateAimAngle(Vector2 playerPosition, Vector2 aimWorldPosition, float fallbackDegrees)
    {
        Vector2 toTarget = aimWorldPosition - playerPosition;
        _currentAimDegrees = toTarget.LengthSquared() < AimDistanceEpsilonSquared
            ? fallbackDegrees
            : MathF.Atan2(toTarget.Y, toTarget.X) * HeistConstants.RadToDeg;
    }

    private void UpdateLasers(GameContext context, IReadOnlyList<RectangleBounds>? visionWalls = null, float deltaTime = 0f)
    {
        IReadOnlyList<RectangleBounds> walls = visionWalls ?? GetVisionBlockingWalls(context);
        foreach (LaserTripwire laser in _lasers)
        {
            laser.UpdateEmpTimer(deltaTime);
            laser.Update(context, walls: walls);
        }
    }
}
