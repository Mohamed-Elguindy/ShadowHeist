using System.Numerics;
using Raylib_cs;
using ShadowHeist.Core.Interfaces;
using ShadowHeist.Core.Rendering3D;

namespace ShadowHeist.PlayerSystem.Input;

/// <summary>
/// Hardware keyboard and mouse implementation of IInputProvider (Ticket #3 - Mahmoud).
/// </summary>
public sealed class KeyboardInputProvider : IInputProvider
{
    public PlayerInputCommand ReadInput()
    {
        Vector2 moveDirection = ReadMoveDirection();
        Vector2 mousePosition = Raylib.GetMousePosition();

        bool isSneakToggled = Raylib.IsKeyPressed(KeyboardKey.LeftControl);
        bool isSprintHeld = Raylib.IsKeyDown(KeyboardKey.LeftShift);
        bool isInteractPressed = Raylib.IsKeyPressed(KeyboardKey.E);
        bool isInteractHeld = Raylib.IsKeyDown(KeyboardKey.E);
        bool isUseGadgetPressed = Raylib.IsKeyPressed(KeyboardKey.Q);
        GadgetSlotCommand gadgetCommand = ReadGadgetCommand();
        bool isFirePistolPressed = ReadPistolFirePressed();

        return new PlayerInputCommand(
            moveDirection,
            mousePosition,
            isSneakToggled,
            isSprintHeld,
            isInteractPressed,
            isUseGadgetPressed,
            isInteractHeld,
            gadgetCommand,
            isFirePistolPressed
        );
    }

    private static bool ReadPistolFirePressed() =>
        Raylib.GetMouseY() > GameWindowChrome.HeaderHeight &&
        Raylib.IsMouseButtonPressed(MouseButton.Left);

    private static GadgetSlotCommand ReadGadgetCommand()
    {
        if (Raylib.IsKeyPressed(KeyboardKey.One)) return GadgetSlotCommand.SelectPrimary;
        if (Raylib.IsKeyPressed(KeyboardKey.Two)) return GadgetSlotCommand.SelectSecondary;
        if (Raylib.IsKeyPressed(KeyboardKey.Tab)) return GadgetSlotCommand.CycleNext;
        return GadgetSlotCommand.None;
    }

    private static Vector2 ReadMoveDirection()
    {
        var direction = Vector2.Zero;

        if (Raylib.IsKeyDown(KeyboardKey.W) || Raylib.IsKeyDown(KeyboardKey.Up)) direction.Y -= 1f;
        if (Raylib.IsKeyDown(KeyboardKey.S) || Raylib.IsKeyDown(KeyboardKey.Down)) direction.Y += 1f;
        if (Raylib.IsKeyDown(KeyboardKey.A) || Raylib.IsKeyDown(KeyboardKey.Left)) direction.X -= 1f;
        if (Raylib.IsKeyDown(KeyboardKey.D) || Raylib.IsKeyDown(KeyboardKey.Right)) direction.X += 1f;

        if (direction != Vector2.Zero)
        {
            return Vector2.Normalize(direction);
        }

        return Vector2.Zero;
    }
}
