using System.Globalization;
using Raylib_cs;
using ShadowHeist.Core.Interfaces;
using ShadowHeist.Core.Rendering3D;
using ShadowHeist.PlayerSystem.Gadgets;

namespace ShadowHeist.PlayerSystem.Rendering;

/// <summary>
/// Renders the active gadget slots, remaining charges, and EMP countdown in the bottom-left HUD.
/// </summary>
public static class GadgetHudRenderer
{
    private const int MarginLeft = 20;
    private const int BottomOffset = 76;
    private const int BoxHeight = 32;
    private const int HorizontalPadding = 12;
    private const int FontSize = 14;
    private const int CenterDivisor = 2;

    private static readonly Color PanelBackground = new(15, 23, 42, 224);
    private static readonly Color IdleBorder = new(56, 189, 248, 190);
    private static readonly Color EmpActiveBorder = new(167, 139, 250, 230);
    private static readonly Color ActiveTextColor = new(224, 242, 254, 255);
    private static readonly Color EmptyTextColor = new(148, 163, 184, 255);

    public static void Draw(PlayerGadgetLoadout loadout)
    {
        IGadget active = loadout.ActiveGadget;
        string empSuffix = loadout.Emp.IsActivePulse
            ? string.Create(CultureInfo.InvariantCulture, $" ({loadout.Emp.ActiveRemainingSeconds:0.0}s)")
            : string.Empty;

        string text = string.Create(
            CultureInfo.InvariantCulture,
            $"[1] COIN x{loadout.Coin.RemainingCharges}   |   [2] EMP x{loadout.Emp.RemainingCharges}{empSuffix}   |   [Q] USE {active.Name.ToUpperInvariant()}   |   [TAB] SWAP");

        int textWidth = UiTypography.MeasureTextWidth(text, FontSize, bold: true);
        int boxWidth = textWidth + (HorizontalPadding * CenterDivisor);
        int boxY = Raylib.GetScreenHeight() - BottomOffset;
        Color border = loadout.Emp.IsActivePulse ? EmpActiveBorder : IdleBorder;
        Color textColor = active.RemainingCharges > 0 ? ActiveTextColor : EmptyTextColor;

        UiPanelDrawer.DrawTacticalCard(new Rectangle(MarginLeft, boxY, boxWidth, BoxHeight), PanelBackground, border, border);
        UiTypography.DrawText(text, MarginLeft + HorizontalPadding, boxY + ((BoxHeight - FontSize) / CenterDivisor), FontSize, textColor, bold: true);
    }
}
