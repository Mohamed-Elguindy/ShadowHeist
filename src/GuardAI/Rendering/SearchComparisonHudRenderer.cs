using System.Globalization;
using Raylib_cs;
using ShadowHeist.Core;
using ShadowHeist.Core.Rendering3D;
using ShadowHeist.GuardAI.Pathfinding;

namespace ShadowHeist.GuardAI.Rendering;

/// <summary>
/// Renders a compact corner status pill during gameplay and a paused centered session-average comparison modal on [F3].
/// </summary>
public static class SearchComparisonHudRenderer
{
    private const int MarginLeft = 20;
    private const int TopOffsetBelowSoundMeter = GameWindowChrome.HeaderHeight + 66;
    private const int PillHeight = 34;
    private const int PillFontSize = 15;
    private const int PillPaddingX = 14;

    private const int MaxModalWidth = 780;
    private const int ScreenHorizontalMargin = 64;
    private const int ModalPaddingX = 28;
    private const int ModalPaddingY = 22;
    private const int ModalTitleFontSize = 20;
    private const int ModalSubtitleFontSize = 14;
    private const int TableHeaderFontSize = 14;
    private const int TableRowFontSize = 16;
    private const int FooterFontSize = 14;
    private const int RowHeight = 36;
    private const int BarMaxWidth = 105;
    private const int BarHeight = 10;

    private static readonly Color ScrimColor = new(4, 8, 16, 165);
    private static readonly Color PanelBackground = new(12, 18, 32, 240);
    private static readonly Color PanelBorder = new(56, 189, 248, 195);
    private static readonly Color AccentCyan = new(56, 225, 255, 255);
    private static readonly Color MutedSlate = new(148, 163, 184, 255);
    private static readonly Color HeaderTextColor = new(226, 232, 240, 255);
    private static readonly Color ActiveRowFill = new(28, 60, 102, 215);
    private static readonly Color OptimalGreen = new(52, 211, 153, 255);
    private static readonly Color SuboptimalAmber = new(251, 191, 36, 255);
    private static readonly Color BarFillColor = new(56, 189, 248, 220);
    private static readonly Color BarTrackColor = new(30, 41, 59, 255);
    private static readonly Color DividerColor = new(51, 65, 85, 190);

    public static void Draw(SearchBenchmarkSession session, GameContext context)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(context);

        if (!Raylib.IsWindowReady() ||
            context.StateManager.CurrentState != GameFlowState.Playing ||
            context.Cutscene.IsActive)
        {
            return;
        }

        DrawCornerPill(session);

        if (session.IsComparisonPopupOpen)
        {
            DrawCenteredComparisonModal(session);
        }
    }

    private static void DrawCornerPill(SearchBenchmarkSession session)
    {
        string algoName = session.SelectedAlgorithm.GetDisplayName();
        AlgorithmAverageMetrics? selectedAvg = session.AverageMetrics.FirstOrDefault(m => m.Algorithm == session.SelectedAlgorithm);

        string pillText = selectedAvg is { SampleCount: > 0, PathFoundCount: > 0 }
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"[F4] {algoName}  |  Avg {selectedAvg.AvgNodesExpanded:0.#} cells  |  {selectedAvg.AvgPathLengthWorld:0} px (N={session.TotalSampleQueries})  |  [F3] COMPARE")
            : $"[F4] {algoName}  |  [F5] SAMPLE  |  [F3] COMPARE";

        int width = UiTypography.MeasureTextWidth(pillText, PillFontSize, bold: true) + (PillPaddingX * 2);
        var bounds = new Rectangle(MarginLeft, TopOffsetBelowSoundMeter, width, PillHeight);
        int textY = TopOffsetBelowSoundMeter + ((PillHeight - PillFontSize) / 2);

        UiPanelDrawer.DrawTacticalCard(bounds, PanelBackground, PanelBorder, AccentCyan);
        UiTypography.DrawText(pillText, MarginLeft + PillPaddingX, textY, PillFontSize, HeaderTextColor, bold: true);
    }

    private static void DrawCenteredComparisonModal(SearchBenchmarkSession session)
    {
        int screenWidth = Raylib.GetScreenWidth();
        int screenHeight = Raylib.GetScreenHeight();
        Raylib.DrawRectangle(0, GameWindowChrome.HeaderHeight, screenWidth, screenHeight - GameWindowChrome.HeaderHeight, ScrimColor);

        IReadOnlyList<AlgorithmAverageMetrics> metrics = session.AverageMetrics;
        int modalWidth = Math.Min(MaxModalWidth, Math.Max(500, screenWidth - ScreenHorizontalMargin));
        int tableHeight = metrics.Count > 0 ? RowHeight * (metrics.Count + 1) : 48;
        int modalHeight = (ModalPaddingY * 2) + 74 + tableHeight + 42;

        int modalX = (screenWidth - modalWidth) / 2;
        int modalY = Math.Max(GameWindowChrome.HeaderHeight + 20, (screenHeight - modalHeight) / 2);
        var bounds = new Rectangle(modalX, modalY, modalWidth, modalHeight);

        UiPanelDrawer.DrawTacticalCard(bounds, PanelBackground, PanelBorder, AccentCyan);
        UiPanelDrawer.DrawBriefingCorners(bounds, AccentCyan);

        int contentX = modalX + ModalPaddingX;
        int contentWidth = modalWidth - (ModalPaddingX * 2);
        int y = modalY + ModalPaddingY;

        UiTypography.DrawText("PATHFINDING COMPARISON (GAME PAUSED)", contentX, y, ModalTitleFontSize, AccentCyan, bold: true);
        const string closeHint = "[F3] RESUME";
        int closeWidth = UiTypography.MeasureTextWidth(closeHint, ModalSubtitleFontSize, bold: true);
        UiTypography.DrawText(closeHint, contentX + contentWidth - closeWidth, y + 3, ModalSubtitleFontSize, OptimalGreen, bold: true);

        y += 30;
        string queryWord = session.TotalSampleQueries == 1 ? "query" : "queries";
        string subtitle = string.Create(
            CultureInfo.InvariantCulture,
            $"Session Avg ({session.TotalSampleQueries} {queryWord})  |  Active: {session.SelectedAlgorithm.GetDisplayName()} ({session.SelectedAlgorithm.GetFormulaTag()})");
        UiTypography.DrawText(subtitle, contentX, y, ModalSubtitleFontSize, MutedSlate);

        y += 28;
        Raylib.DrawRectangle(contentX, y, contentWidth, 1, DividerColor);
        y += 14;

        if (metrics.Count == 0)
        {
            UiTypography.DrawText("No search data yet. Press [F5] to sample nearest guard to player.", contentX, y + 8, TableRowFontSize, SuboptimalAmber);
            y += 48;
        }
        else
        {
            y = DrawComparisonTable(contentX, y, contentWidth, session.SelectedAlgorithm, metrics);
        }

        Raylib.DrawRectangle(contentX, y + 4, contentWidth, 1, DividerColor);
        y += 16;
        const string footer = "[F4] Switch Algorithm   |   [F5] Add Probe Sample   |   [F3] Resume Game";
        int footerX = UiTypography.CenterTextX(footer, contentX, contentWidth, FooterFontSize);
        UiTypography.DrawText(footer, footerX, y, FooterFontSize, HeaderTextColor);
    }

    private static int DrawComparisonTable(
        int x,
        int y,
        int width,
        SearchAlgorithm selectedAlgorithm,
        IReadOnlyList<AlgorithmAverageMetrics> metrics)
    {
        int colAlgoX = x + 8;
        int colVisitedX = x + 225;
        int colBarX = x + 315;
        int colLengthX = x + 442;
        int colTimeX = x + width - 92;

        UiTypography.DrawText("ALGORITHM", colAlgoX, y + 4, TableHeaderFontSize, MutedSlate, bold: true);
        UiTypography.DrawText("AVG VISITED", colVisitedX, y + 4, TableHeaderFontSize, MutedSlate, bold: true);
        UiTypography.DrawText("AVG LENGTH", colLengthX, y + 4, TableHeaderFontSize, MutedSlate, bold: true);
        UiTypography.DrawText("AVG TIME", colTimeX, y + 4, TableHeaderFontSize, MutedSlate, bold: true);
        y += RowHeight;

        float maxExpanded = MathF.Max(1f, metrics.Max(m => m.AvgNodesExpanded));
        float shortestLength = ResolveShortestAverageLength(metrics);

        foreach (AlgorithmAverageMetrics row in metrics)
        {
            bool isSelected = row.Algorithm == selectedAlgorithm;
            if (isSelected)
            {
                var rowRect = new Rectangle(x, y - 2, width, RowHeight - 4);
                Raylib.DrawRectangleRounded(rowRect, 0.14f, 6, ActiveRowFill);
                Raylib.DrawRectangleRoundedLines(rowRect, 0.14f, 6, 1.2f, AccentCyan);
            }

            Color nameColor = isSelected ? AccentCyan : HeaderTextColor;
            string prefix = isSelected ? "> " : "  ";
            int textY = y + 7;

            UiTypography.DrawText($"{prefix}{row.Algorithm.GetDisplayName()}", colAlgoX, textY, TableRowFontSize, nameColor, bold: isSelected);
            string visitedText = string.Create(CultureInfo.InvariantCulture, $"{row.AvgNodesExpanded:0.#}");
            UiTypography.DrawText(visitedText, colVisitedX, textY, TableRowFontSize, nameColor, bold: isSelected);
            DrawExpansionBar(colBarX, y + 11, row.AvgNodesExpanded, maxExpanded, isSelected ? AccentCyan : BarFillColor);

            (string lengthText, Color lengthColor) = FormatLengthCell(row, shortestLength);
            UiTypography.DrawText(lengthText, colLengthX, textY, TableRowFontSize, lengthColor, bold: isSelected);

            string timeText = string.Create(CultureInfo.InvariantCulture, $"{row.AvgElapsedMicroseconds:0} us");
            UiTypography.DrawText(timeText, colTimeX, textY, TableRowFontSize, MutedSlate);

            y += RowHeight;
        }

        return y;
    }

    private static void DrawExpansionBar(int x, int y, float avgExpanded, float maxExpanded, Color fillColor)
    {
        float ratio = Math.Clamp(avgExpanded / maxExpanded, 0f, 1f);
        Raylib.DrawRectangle(x, y, BarMaxWidth, BarHeight, BarTrackColor);
        int fillWidth = Math.Max(3, (int)MathF.Round(BarMaxWidth * ratio));
        Raylib.DrawRectangle(x, y, fillWidth, BarHeight, fillColor);
    }

    private static (string Text, Color Color) FormatLengthCell(AlgorithmAverageMetrics row, float shortestLength)
    {
        if (row.PathFoundCount == 0)
        {
            return ("NO PATH", SuboptimalAmber);
        }

        if (shortestLength <= 0f)
        {
            return (string.Create(CultureInfo.InvariantCulture, $"{row.AvgPathLengthWorld:0} px"), HeaderTextColor);
        }

        float deltaPercent = ((row.AvgPathLengthWorld - shortestLength) / shortestLength) * 100f;
        if (deltaPercent <= 2f)
        {
            return (string.Create(CultureInfo.InvariantCulture, $"{row.AvgPathLengthWorld:0} px  (OPT)"), OptimalGreen);
        }

        return (string.Create(CultureInfo.InvariantCulture, $"{row.AvgPathLengthWorld:0} px  (+{deltaPercent:0}%)"), SuboptimalAmber);
    }

    private static float ResolveShortestAverageLength(IReadOnlyList<AlgorithmAverageMetrics> metrics)
    {
        float best = float.MaxValue;
        foreach (AlgorithmAverageMetrics row in metrics)
        {
            if (row.PathFoundCount > 0 && row.AvgPathLengthWorld > 0f && row.AvgPathLengthWorld < best)
            {
                best = row.AvgPathLengthWorld;
            }
        }

        return best == float.MaxValue ? 0f : best;
    }
}
