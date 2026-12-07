using ShadowHeist.Core;
using ShadowHeist.Core.Events;
using ShadowHeist.Core.Interfaces;
using ShadowHeist.PlayerSystem.Gadgets;
using ShadowHeist.PlayerSystem.Input;
using ShadowHeist.PlayerSystem.Inventory;
using ShadowHeist.PlayerSystem.Rendering;
using ShadowHeist.PlayerSystem.Stances;
using ShadowHeist.WorldLighting;

namespace ShadowHeist.PlayerSystem;

/// <summary>
/// Owned by: Mahmoud (ShadowHeist.PlayerSystem)
/// Manages player input, stance FSM, inventory weight slowdown, gadgets, SuppressedPistol, movement, noise events, and 3D rendering.
/// </summary>
public sealed class PlayerSystemModule : IGameSystem, IDisposable
{
    private readonly IInputProvider _input;
    private readonly PlayerSoundRippleRenderer _rippleRenderer = new();
    private readonly Gadget3DVfxRenderer _gadgetVfx = new();
    private readonly GadgetHudRenderer _gadgetHud = new();
    private readonly PistolTracer3DRenderer _tracerRenderer = new();
    private readonly SprintStamina _stamina = new();
    private readonly PlayerInventory _inventory = new();
    private readonly PlayerGadgetLoadout _gadgets = new();
    private SuppressedPistol _pistol = new();
    private IReadOnlyList<System.Numerics.Vector2> _mapLampTargets = Array.Empty<System.Numerics.Vector2>();
    private IReadOnlyList<System.Numerics.Vector2>? _lightTargets;
    private Player _player = null!;
    private PlayerRenderer? _renderer;

    public PlayerInventory Inventory => _inventory;
    public PlayerGadgetLoadout Gadgets => _gadgets;
    public SuppressedPistol Pistol => _pistol;

    public PlayerSystemModule(IInputProvider? input = null)
    {
        _input = input ?? new KeyboardInputProvider();
    }

    public void Init(GameContext context)
    {
        _stamina.Reset();
        _inventory.Clear();
        _gadgets.Reset();
        _gadgetVfx.Reset();
        _pistol = new SuppressedPistol();
        _tracerRenderer.Reset();
        _mapLampTargets = MapLoader.LoadLampPositionsFromFile(context.SelectedMapPath);
        _lightTargets = null;

        _player = new Player(context.PlayerPosition);
        _renderer ??= new PlayerRenderer();
        _renderer.Load(context.Models);
        _gadgetHud.Load(context.Models);
        _rippleRenderer.SubscribeEvents(context.EventBus);
        context.EventBus.Subscribe<NoiseEmittedEvent>(_inventory.TrackLootCrateNoise);

        context.PlayerRotationDegrees = _player.RotationDegrees;
        context.IsPlayerSneaking = _player.CurrentStance is SneakStance;
    }

    public void Update(float deltaTime, GameContext context)
    {
        _rippleRenderer.Update(deltaTime);
        _gadgetVfx.Update(deltaTime);
        _tracerRenderer.Update(deltaTime);
        if (context.Cutscene.IsBlockingPlayerControl)
        {
            System.Numerics.Vector2 animatedPosition = context.Cutscene.ResolvePlayerPosition(_player.Position);
            _renderer?.UpdateAnimation(animatedPosition, deltaTime);
            return;
        }

        if (context.Outcome != HeistOutcome.Playing)
        {
            return;
        }

        _inventory.SyncWithStolenCash(context.StolenCash);

        PlayerInputCommand input = ReadPlayerInput(context);
        context.CurrentInput = input;
        _gadgets.HandleInput(input.GadgetCommand);
        _gadgets.Update(deltaTime);

        _player.Update(input, deltaTime, context.Walls, context.EventBus, _inventory.MovementSpeedMultiplier);
        HandleGadgetUse(input, context);
        if (input.IsFirePistolPressed)
        {
            FireSuppressedPistol(input, context);
        }

        _stamina.Update(deltaTime, _player.CurrentStance is SprintStance && input.MoveDirection != System.Numerics.Vector2.Zero);
        _renderer?.UpdateAnimation(_player.Position, deltaTime);

        context.PlayerPosition = _player.Position;
        context.PlayerRotationDegrees = _player.RotationDegrees;
        context.IsPlayerSneaking = _player.CurrentStance is SneakStance;
    }

    public void Draw(GameContext context)
    {
        _rippleRenderer.Draw(context);
        _gadgetVfx.Draw(_gadgets.Emp, context.ElapsedSeconds);
        _tracerRenderer.Draw();
        PlayerAim3DRenderer.Draw(context);
        _renderer?.Draw(_player, context);
    }

    public void DrawHud(GameContext context)
    {
        if (context.StateManager.CurrentState != GameFlowState.Playing ||
            context.Outcome != HeistOutcome.Playing ||
            context.Cutscene.IsActive)
        {
            return;
        }

        SprintBarRenderer.Draw(_stamina.Ratio, _stamina.IsOnCooldown);
        InventoryHudRenderer.Draw(_inventory.Count, _inventory.TotalWeightKg, _inventory.MovementSpeedMultiplier);
        _gadgetHud.Draw(_gadgets);
        PistolHudRenderer.Draw(_pistol.RemainingCharges, _pistol.MaxRounds);
    }

    public void Dispose()
    {
        _gadgetHud.ClearCachedReferences();
        _renderer?.Dispose();
        _renderer = null;
    }

    private PlayerInputCommand ReadPlayerInput(GameContext context)
    {
        PlayerInputCommand input = _input.ReadInput();
        if (context.AimWorldOverride is System.Numerics.Vector2 aimOverride)
        {
            input = input with { AimWorldPosition = aimOverride };
        }

        if (!_stamina.CanSprint)
        {
            input = input with { IsSprintHeld = false };
        }

        return input;
    }

    private void FireSuppressedPistol(PlayerInputCommand input, GameContext context)
    {
        IReadOnlyList<System.Numerics.Vector2> targets = EnsureLightTargets(context);
        _pistol.SetEnvironment(context.Walls, targets);
        _pistol.FacingDegrees = _player.RotationDegrees;
        if (_pistol.TryUse(_player.Position, input.AimWorldPosition, context.EventBus))
        {
            _tracerRenderer.RecordShot(_pistol.LastShotOrigin, _pistol.LastShotEnd, _pistol.LastShotDisabledLight);
        }
    }

    private IReadOnlyList<System.Numerics.Vector2> EnsureLightTargets(GameContext context) =>
        _lightTargets ??= SuppressedPistol.ResolveLevelLightTargets(context, _mapLampTargets);

    private void HandleGadgetUse(PlayerInputCommand input, GameContext context)
    {
        if (!input.IsUseGadgetPressed)
        {
            return;
        }

        IGadget? usedGadget = _gadgets.TryUseActiveGadget(
            _player.Position,
            input.AimWorldPosition,
            context.Walls,
            context.EventBus);

        if (usedGadget is CoinGadget coin)
        {
            _gadgetVfx.RecordCoinThrow(coin.LastThrowOrigin, coin.LastLandingPoint);
        }
        else if (usedGadget is EmpGadget emp)
        {
            _gadgetVfx.RecordEmpThrow(emp.LastThrowOrigin, emp.LastLandingPoint, emp.EmpRadius);
        }
    }
}
