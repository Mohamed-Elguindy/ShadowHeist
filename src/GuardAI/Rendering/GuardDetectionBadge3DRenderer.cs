using System.Numerics;
using Raylib_cs;

namespace ShadowHeist.GuardAI.Rendering;

/// <summary>
/// Renders 3D close-proximity awareness circles and overhead progressive ?/! detection gauges for guards (Ticket #22 — Hatem).
/// </summary>
public static class GuardDetectionBadge3DRenderer
{
    private const float ProximityRingGroundY = 1.4f;
    private const float ProximityRingHeight = 0.4f;
    private const int ProximityRingSides = 28;
    private const float BadgeBaseElevationY = 84f;
    private const float BadgeAlertBobSpeed = 10f;
    private const float BadgeIdleBobSpeed = 3f;
    private const float BadgeBobAmplitude = 2.5f;
    private const float BadgeAlertConeHeight = 13f;
    private const float BadgeIdleConeHeight = 6f;
    private const float BadgeAlertConeRadius = 4.6f;
    private const float BadgeIdleConeRadius = 3.2f;
    private const float BadgeConeTipRadius = 0.5f;
    private const int BadgeConeSides = 6;
    private const float BadgeDotOffsetY = -4f;
    private const float BadgeDotRadius = 2.5f;
    private const float GaugeOffsetY = 16f;
    private const float GaugeFullWidth = 22f;
    private const float GaugeHeight = 3.2f;
    private const float GaugeDepth = 3.2f;
    private const float GaugeFillPadding = 0.4f;
    private const float HalfFactor = 0.5f;
    private const float MinGaugeDisplayThreshold = 0.02f;
    private const float DetectingStartGreen = 204f;
    private const float DetectingGreenRange = 141f;
    private const byte DetectingRedByte = 250;
    private const byte DetectingBlueByte = 45;
    private const byte DetectingAlphaByte = 245;

    private static readonly Color ProximityIdleColor = new(255, 214, 78, 85);
    private static readonly Color ProximityDetectingColor = new(251, 146, 60, 165);
    private static readonly Color ProximityAlertColor = new(244, 63, 94, 195);
    private static readonly Color AlertBadgeColor = new(244, 63, 94, 245);
    private static readonly Color SuspiciousBadgeColor = new(250, 204, 21, 240);
    private static readonly Color PatrolBadgeColor = new(255, 214, 78, 175);
    private static readonly Color GaugeTrackColor = new(18, 24, 38, 220);

    public static void DrawProximityCircle(Guard guard, bool alarmActive)
    {
        bool isAlert = alarmActive || guard.CurrentState.StateName == "Alert" || guard.DetectionProgress >= DetectionMeter.MaxProgress;
        Color ringColor = isAlert
            ? ProximityAlertColor
            : guard.DetectionProgress > MinGaugeDisplayThreshold ? ProximityDetectingColor : ProximityIdleColor;

        var ringCenter = new Vector3(guard.Position.X, ProximityRingGroundY, guard.Position.Y);
        Raylib.DrawCylinderWires(
            ringCenter,
            GuardSensorHelper.ProximityAwarenessRadius,
            GuardSensorHelper.ProximityAwarenessRadius,
            ProximityRingHeight,
            ProximityRingSides,
            ringColor);
    }

    public static void DrawAwarenessBadgeAndGauge(Guard guard, float timeSeconds)
    {
        string stateName = guard.CurrentState.StateName;
        float progress = guard.DetectionProgress;
        bool isAlert = stateName == "Alert" || progress >= DetectionMeter.MaxProgress;
        bool isSuspicious = stateName == "Suspicious" || progress > MinGaugeDisplayThreshold;

        float bobSpeed = isAlert ? BadgeAlertBobSpeed : BadgeIdleBobSpeed;
        float bobY = BadgeBaseElevationY + (MathF.Sin(timeSeconds * bobSpeed) * BadgeBobAmplitude);
        var badgeBase = new Vector3(guard.Position.X, bobY, guard.Position.Y);
        Color badgeColor = ResolveBadgeColor(isAlert, isSuspicious, progress);

        float scaleFactor = isAlert ? DetectionMeter.MaxProgress : progress;
        float coneHeight = BadgeIdleConeHeight + ((BadgeAlertConeHeight - BadgeIdleConeHeight) * scaleFactor);
        float coneRadius = BadgeIdleConeRadius + ((BadgeAlertConeRadius - BadgeIdleConeRadius) * scaleFactor);
        Raylib.DrawCylinderEx(badgeBase, badgeBase + new Vector3(0f, coneHeight, 0f), BadgeConeTipRadius, coneRadius, BadgeConeSides, badgeColor);

        if (isAlert || isSuspicious)
        {
            Raylib.DrawSphere(badgeBase + new Vector3(0f, BadgeDotOffsetY, 0f), BadgeDotRadius, badgeColor);
        }

        if (progress > MinGaugeDisplayThreshold && progress < DetectionMeter.MaxProgress)
        {
            DrawDetectionMeterBar(badgeBase + new Vector3(0f, GaugeOffsetY, 0f), progress, badgeColor);
        }
    }

    public static void DrawDetectionMeterBar(Vector3 barCenter, float progress, Color fillColor, float fullWidth = GaugeFullWidth)
    {
        float clamped = Math.Clamp(progress, 0f, DetectionMeter.MaxProgress);
        float fillWidth = fullWidth * clamped;
        float leftEdgeX = barCenter.X - (fullWidth * HalfFactor);
        var fillCenter = new Vector3(leftEdgeX + (fillWidth * HalfFactor), barCenter.Y, barCenter.Z);

        Raylib.DrawCube(barCenter, fullWidth, GaugeHeight, GaugeDepth, GaugeTrackColor);
        Raylib.DrawCube(fillCenter, fillWidth, GaugeHeight + GaugeFillPadding, GaugeDepth + GaugeFillPadding, fillColor);
    }

    private static Color ResolveBadgeColor(bool isAlert, bool isSuspicious, float progress)
    {
        if (isAlert)
        {
            return AlertBadgeColor;
        }

        if (progress > MinGaugeDisplayThreshold)
        {
            byte green = (byte)(DetectingStartGreen - (DetectingGreenRange * progress));
            return new Color(DetectingRedByte, green, DetectingBlueByte, DetectingAlphaByte);
        }

        return isSuspicious ? SuspiciousBadgeColor : PatrolBadgeColor;
    }
}
