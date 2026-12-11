using System.Globalization;
using Raylib_cs;
using ShadowHeist.Core.Rendering3D;

namespace ShadowHeist.PlayerSystem.Rendering;

/// <summary>
/// Renders remaining Suppressed Pistol rounds in the bottom-left HUD during active gameplay.
/// </summary>
public static class PistolHudRenderer
{
    private const int MarginLeft = 20;
    private const int BottomOffset = 134;
    private const int BoxHeight = 32;
    private const int HorizontalPadding = 12;
    private const int FontSize = 14;
    private const int CenterDivisor = 2;

    private static readonly Color PanelBackground = new(15, 23, 42, 224);
    private static readonly Color PanelBorder = new(56, 189, 248, 190);
    private static readonly Color ActiveTextColor = new(224, 242, 254, 255);
    private static readonly Color EmptyTextColor = new(148, 163, 184, 255);

    public static void Draw(int remainingRounds, int maxRounds)
    {
        string text = string.Create(
            CultureInfo.InvariantCulture,
            $"[LMB] SUPPRESSED PISTOL: {remainingRounds} / {maxRounds}");

        int textWidth = UiTypography.MeasureTextWidth(text, FontSize, bold: true);
        int boxWidth = textWidth + (HorizontalPadding * CenterDivisor);
        int boxY = Raylib.GetScreenHeight() - BottomOffset;
        Color textColor = remainingRounds > 0 ? ActiveTextColor : EmptyTextColor;

        UiPanelDrawer.DrawTacticalCard(new Rectangle(MarginLeft, boxY, boxWidth, BoxHeight), PanelBackground, PanelBorder, PanelBorder);
        UiTypography.DrawText(text, MarginLeft + HorizontalPadding, boxY + ((BoxHeight - FontSize) / CenterDivisor), FontSize, textColor, bold: true);
    }
}
