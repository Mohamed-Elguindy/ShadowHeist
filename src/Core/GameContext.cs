using System.Numerics;
using ShadowHeist.Core.Events;
using ShadowHeist.Core.Interfaces;
using ShadowHeist.Core.Rendering3D;

namespace ShadowHeist.Core;

/// <summary>
/// Shared dependency container, 3D graphics state, and game loop coordinator for all IGameSystem modules.
/// </summary>
public sealed class GameContext : IDisposable
{
    private const string LobbyLightsPowerGroupId = "lobby_lights";
    private const string AllPowerGroupId = "all";
    private static readonly Vector2 DefaultPlayerPosition = new(160f, 360f);

    private readonly List<IGameSystem> _systems = new();
    private bool _isCoreEventsSubscribed;

    public GameEventBus EventBus { get; } = new();
    public List<IInteractable> Interactables { get; } = new();
    public List<RectangleBounds> Walls { get; } = new();
    public TacticalCameraController Camera { get; } = new();
    public ToonModelLibrary Models { get; } = new();
    public GameStateManager StateManager { get; } = new();
    public HeistCutsceneController Cutscene { get; } = new();

    public string SelectedMapPath { get; set; } = HeistConstants.DefaultMapPath;
    public Vector2 PlayerPosition { get; set; } = DefaultPlayerPosition;
    public float PlayerRotationDegrees { get; set; }
    public bool IsPlayerSneaking { get; set; }
    public Vector2? AimWorldOverride { get; set; }
    public float ElapsedSeconds { get; private set; }
    public int StolenCash { get; set; }
    public bool IsAlarmTriggered { get; set; }
    public int AlarmCount { get; private set; }
    public bool AreLobbyLightsPowered { get; set; } = true;
    public bool IsSimulationPaused { get; set; }
    public HeistOutcome Outcome { get; set; } = HeistOutcome.Playing;
    public PlayerInputCommand CurrentInput { get; set; }

    public void RegisterSystem(IGameSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);
        _systems.Add(system);
    }

    public void InitializeAll()
    {
        SubscribeToCoreEvents();
        foreach (IGameSystem system in _systems)
        {
            system.Init(this);
        }
    }

    public void UpdateAll(float deltaTime)
    {
        if (IsSimulationPaused)
        {
            foreach (IGameSystem system in _systems)
            {
                system.UpdateOverlayInput(this);
            }

            return;
        }

        if (Outcome == HeistOutcome.Playing && !Cutscene.IsBlockingPlayerControl)
        {
            ElapsedSeconds += deltaTime;
        }

        foreach (IGameSystem system in _systems)
        {
            system.Update(deltaTime, this);
        }
    }

    public void DrawAll()
    {
        foreach (IGameSystem system in _systems)
        {
            system.Draw(this);
        }
    }

    public void DrawHudAll()
    {
        foreach (IGameSystem system in _systems)
        {
            system.DrawHud(this);
        }
    }

    public void RestartMission()
    {
        Interactables.Clear();
        Walls.Clear();
        EventBus.ClearSubscribers();
        _isCoreEventsSubscribed = false;
        ElapsedSeconds = 0f;
        StolenCash = 0;
        IsAlarmTriggered = false;
        AlarmCount = 0;
        AreLobbyLightsPowered = true;
        IsSimulationPaused = false;
        Outcome = HeistOutcome.Playing;
        CurrentInput = default;
        AimWorldOverride = null;
        PlayerPosition = DefaultPlayerPosition;
        PlayerRotationDegrees = 0f;
        IsPlayerSneaking = false;
        Cutscene.Reset();
        InitializeAll();
        Camera.Reset(PlayerPosition);
    }

    public void Dispose()
    {
        foreach (IGameSystem system in _systems)
        {
            if (system is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }

        Models.Dispose();
    }

    private void SubscribeToCoreEvents()
    {
        if (_isCoreEventsSubscribed)
        {
            return;
        }

        EventBus.Subscribe<AlarmTriggeredEvent>(OnAlarmTriggered);
        EventBus.Subscribe<PowerStateChangedEvent>(OnPowerStateChanged);
        _isCoreEventsSubscribed = true;
    }

    private void OnAlarmTriggered(AlarmTriggeredEvent _)
    {
        AlarmCount++;
        Camera.TriggerAlarmShake();
    }

    private void OnPowerStateChanged(PowerStateChangedEvent evt)
    {
        if (MatchesLobbyLightsGroup(evt.TargetGroupId))
        {
            AreLobbyLightsPowered = evt.IsPowered;
        }
    }

    private static bool MatchesLobbyLightsGroup(string targetGroupId) =>
        string.Equals(targetGroupId, LobbyLightsPowerGroupId, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(targetGroupId, AllPowerGroupId, StringComparison.OrdinalIgnoreCase);
}
