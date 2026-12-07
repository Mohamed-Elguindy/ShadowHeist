using System.Numerics;
using ShadowHeist.Core;
using ShadowHeist.Core.Events;
using ShadowHeist.Core.Interfaces;
using ShadowHeist.HeistWorld.UI;
using ShadowHeist.PlayerSystem;
using ShadowHeist.PlayerSystem.Gadgets;
using ShadowHeist.WorldLighting;
using Xunit;

namespace ShadowHeist.Tests;

public sealed class GadgetTests
{
    private const float FloatTolerance = 0.01f;

    [Fact]
    public void CoinGadget_TryUse_PublishesDistractionNoiseWithoutSpikingSoundMeter()
    {
        var eventBus = new GameEventBus();
        var soundMeter = new SoundMeter(eventBus);
        NoiseEmittedEvent? capturedNoise = null;
        eventBus.Subscribe<NoiseEmittedEvent>(evt => capturedNoise = evt);

        var coin = new CoinGadget(initialCharges: 1, maxThrowDistance: 200f, noiseRadius: 280f);

        Assert.True(coin.TryUse(new Vector2(100f, 100f), new Vector2(220f, 100f), eventBus));
        soundMeter.Update(0.1f);

        Assert.Equal(0, coin.RemainingCharges);
        Assert.NotNull(capturedNoise);
        Assert.Equal(NoiseCategory.Distraction, capturedNoise!.Value.Category);
        Assert.Equal(280f, capturedNoise.Value.Radius, FloatTolerance);
        Assert.Equal(0f, soundMeter.Level, FloatTolerance);
        Assert.False(coin.TryUse(new Vector2(100f, 100f), new Vector2(220f, 100f), eventBus));
    }

    [Fact]
    public void CoinGadget_TryUse_StopsInFrontOfBlockingWallOnAnyMap()
    {
        var eventBus = new GameEventBus();
        var walls = new[] { new RectangleBounds(200f, 0f, 32f, 300f) };
        var coin = new CoinGadget(initialCharges: 2, maxThrowDistance: 300f);
        coin.SetWalls(walls);

        Assert.True(coin.TryUse(new Vector2(100f, 150f), new Vector2(350f, 150f), eventBus));

        Assert.True(coin.LastLandingPoint.X < 200f);
    }

    [Fact]
    public void EmpGadget_TryUse_PublishesLocalizedEmpEvent_WithoutGlobalBlackout()
    {
        using var context = new GameContext();
        context.InitializeAll();
        EmpDetonatedEvent? capturedEmp = null;
        context.EventBus.Subscribe<EmpDetonatedEvent>(evt => capturedEmp = evt);

        var emp = new EmpGadget(initialCharges: 2, empRadius: 220f, disableDurationSeconds: 6f);

        Assert.True(emp.TryUse(Vector2.Zero, new Vector2(150f, 0f), context.EventBus));
        Assert.False(emp.TryUse(Vector2.Zero, Vector2.Zero, context.EventBus));
        Assert.Equal(1, emp.RemainingCharges);
        Assert.Equal(150f, emp.LastLandingPoint.X, FloatTolerance);
        Assert.True(context.AreLobbyLightsPowered);
        Assert.True(emp.IsActivePulse);

        Assert.NotNull(capturedEmp);
        Assert.Equal(emp.LastLandingPoint, capturedEmp!.Value.Origin);
        Assert.Equal(220f, capturedEmp.Value.Radius, FloatTolerance);
        Assert.Equal(6f, capturedEmp.Value.DurationSeconds, FloatTolerance);

        emp.Update(3.0f);
        Assert.True(emp.IsActivePulse);

        emp.Update(3.5f);
        Assert.False(emp.IsActivePulse);
    }

    [Fact]
    public void EmpGadget_TryUse_ThrowsTowardAimAndStopsAtBlockingWall()
    {
        var eventBus = new GameEventBus();
        var walls = new[] { new RectangleBounds(210f, 0f, 32f, 300f) };
        var emp = new EmpGadget(initialCharges: 1, maxThrowDistance: 240f);
        emp.SetWalls(walls);

        Assert.True(emp.TryUse(new Vector2(100f, 150f), new Vector2(360f, 150f), eventBus));

        Assert.Equal(new Vector2(100f, 150f), emp.LastThrowOrigin);
        Assert.True(emp.LastLandingPoint.X > 100f && emp.LastLandingPoint.X < 210f);
    }

    [Fact]
    public void LaserTripwire_EmpDisablesOnlyLasersInRadius_AndPreservesManualSwitchOff()
    {
        using var context = new GameContext();
        context.Walls.Add(new RectangleBounds(0f, 600f, 1280f, 32f));

        var nearLaser = new LaserTripwire("laser_near", new Vector2(200f, 100f), Vector2.UnitY);
        var switchedOffLaser = new LaserTripwire("laser_switched_off", new Vector2(250f, 100f), Vector2.UnitY)
        {
            IsPowered = false
        };
        var farLaser = new LaserTripwire("laser_far", new Vector2(900f, 100f), Vector2.UnitY);

        nearLaser.Update(context);
        switchedOffLaser.Update(context);
        farLaser.Update(context);

        var empOrigin = new Vector2(210f, 150f);
        const float empRadius = 220f;
        const float empDuration = 4f;

        Assert.True(nearLaser.TryApplyEmp(empOrigin, empRadius, empDuration));
        Assert.True(switchedOffLaser.TryApplyEmp(empOrigin, empRadius, empDuration));
        Assert.False(farLaser.TryApplyEmp(empOrigin, empRadius, empDuration));

        Assert.False(nearLaser.IsActive);
        Assert.False(switchedOffLaser.IsActive);
        Assert.True(farLaser.IsActive);

        nearLaser.UpdateEmpTimer(4.5f);
        switchedOffLaser.UpdateEmpTimer(4.5f);

        Assert.True(nearLaser.IsActive);
        Assert.False(switchedOffLaser.IsActive);
    }

    [Fact]
    public void PlayerGadgetLoadout_HandleInput_SwitchesSlotsViaSwitchCommand()
    {
        var loadout = new PlayerGadgetLoadout();
        Assert.Same(loadout.Coin, loadout.ActiveGadget);

        loadout.HandleInput(GadgetSlotCommand.SelectSecondary);
        Assert.Same(loadout.Emp, loadout.ActiveGadget);

        loadout.HandleInput(GadgetSlotCommand.SelectPrimary);
        Assert.Same(loadout.Coin, loadout.ActiveGadget);

        loadout.HandleInput(GadgetSlotCommand.CycleNext);
        Assert.Same(loadout.Emp, loadout.ActiveGadget);

        loadout.HandleInput(GadgetSlotCommand.None);
        Assert.Same(loadout.Emp, loadout.ActiveGadget);
    }

    [Fact]
    public void PlayerSystemModule_GadgetInputViaProvider_SwitchesAndDisablesNearbyWorldLaser()
    {
        using var context = new GameContext { PlayerPosition = new Vector2(200f, 450f) };
        var worldModule = new WorldLightingModule();
        var stubInput = new MutableStubInputProvider();
        using var playerModule = new PlayerSystemModule(stubInput);
        context.RegisterSystem(worldModule);
        context.RegisterSystem(playerModule);
        context.InitializeAll();

        context.PlayerPosition = new Vector2(200f, 450f);
        LaserTripwire hallLaser = Assert.Single(worldModule.Lasers);
        Assert.True(hallLaser.IsActive);

        stubInput.NextCommand = new PlayerInputCommand(
            MoveDirection: Vector2.Zero,
            AimWorldPosition: hallLaser.Origin,
            IsSneakToggled: false,
            IsSprintHeld: false,
            IsInteractPressed: false,
            IsUseGadgetPressed: true,
            IsInteractHeld: false,
            GadgetCommand: GadgetSlotCommand.None);

        context.UpdateAll(0.016f);
        Assert.Equal(CoinGadget.DefaultCharges - 1, playerModule.Gadgets.Coin.RemainingCharges);

        stubInput.NextCommand = stubInput.NextCommand with
        {
            GadgetCommand = GadgetSlotCommand.CycleNext,
            IsUseGadgetPressed = true
        };

        context.UpdateAll(0.016f);
        Assert.Same(playerModule.Gadgets.Emp, playerModule.Gadgets.ActiveGadget);
        Assert.Equal(EmpGadget.DefaultCharges - 1, playerModule.Gadgets.Emp.RemainingCharges);
        Assert.False(hallLaser.IsActive);
        Assert.True(context.AreLobbyLightsPowered);
    }

    private sealed class MutableStubInputProvider : IInputProvider
    {
        public PlayerInputCommand NextCommand { get; set; }
        public PlayerInputCommand ReadInput() => NextCommand;
    }
}
