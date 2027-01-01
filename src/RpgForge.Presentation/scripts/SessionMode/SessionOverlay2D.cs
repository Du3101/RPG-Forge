using Godot;
using RpgForge.Domain.Sessions;

namespace RpgForge.Presentation.SessionMode;

public partial class SessionOverlay2D : Control
{
    private const float NearClipDistance = 0.2f;

    private SessionViewportStage? _stage;
    private SessionDocument? _session;
    private Guid? _selectedTokenId;

    public void Initialize(SessionViewportStage stage)
    {
        _stage = stage;
        QueueRedraw();
    }

    public void UpdateState(SessionDocument? session, Guid? selectedTokenId)
    {
        _session = session;
        _selectedTokenId = selectedTokenId;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (Visible && _stage is not null)
        {
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (_stage?.CameraController?.Camera is not Camera3D cam || _session is null)
        {
            return;
        }

        var vpSize = cam.GetViewport().GetVisibleRect().Size;
        if (vpSize.X <= 0.0f || vpSize.Y <= 0.0f || Size.X <= 0.0f || Size.Y <= 0.0f)
        {
            return;
        }

        var scale = new Vector2(Size.X / vpSize.X, Size.Y / vpSize.Y);
        var invCam = cam.GlobalTransform.AffineInverse();
        var font = ThemeDB.FallbackFont;

        DrawTacticalGrid(cam, invCam, scale);
        DrawTokenPlaques(cam, invCam, scale, font);
        DrawRuler(cam, invCam, scale, font);
    }

    private void DrawTacticalGrid(Camera3D cam, Transform3D invCam, Vector2 scale)
    {
        var grid = _session!.TacticalGrid;
        if (!grid.IsVisible)
        {
            return;
        }

        var sizeMeters = _stage!.BasePlaneSizeMeters;
        if (sizeMeters <= 0.0f)
        {
            return;
        }

        var half = sizeMeters * 0.5f;
        var step = MathF.Max(0.5f, grid.CellSizeMeters);
        var y = _stage.ActiveFloorElevation + 0.015f;
        var alpha = Mathf.Clamp(grid.Opacity, TacticalGridConfig.MinOpacity, TacticalGridConfig.MaxOpacity);
        var regularColor = new Color(0.82f, 0.90f, 1.0f, alpha * 0.72f);
        var majorColor = new Color(0.55f, 0.85f, 1.0f, MathF.Min(1.0f, alpha * 1.15f));

        for (var p = -half; p <= half + 0.001f; p += step)
        {
            var isBorder = MathF.Abs(MathF.Abs(p) - half) < 0.01f;
            var isAxis = MathF.Abs(p) < 0.001f;
            var color = (isBorder || isAxis) ? majorColor : regularColor;
            var width = isBorder ? 1.6f : (isAxis ? 1.4f : 1.0f);

            DrawWorldSegment(cam, invCam, scale, new Vector3(p, y, -half), new Vector3(p, y, half), color, width);
            DrawWorldSegment(cam, invCam, scale, new Vector3(-half, y, p), new Vector3(half, y, p), color, width);
        }
    }

    private void DrawRuler(Camera3D cam, Transform3D invCam, Vector2 scale, Font font)
    {
        if (!_stage!.TryGetRulerPoints(out var a, out var b))
        {
            return;
        }

        var rulerColor = new Color(1.0f, 0.84f, 0.28f, 0.95f);
        var projColor = new Color(0.45f, 0.88f, 1.0f, 0.75f);

        DrawWorldSegment(cam, invCam, scale, a, b, rulerColor, 2.5f);

        var dy = MathF.Abs(b.Y - a.Y);
        if (dy > 0.05f)
        {
            var horizEnd = new Vector3(b.X, a.Y, b.Z);
            DrawWorldSegment(cam, invCam, scale, a, horizEnd, projColor, 1.5f);
            DrawWorldSegment(cam, invCam, scale, horizEnd, b, projColor, 1.2f);
        }

        DrawWorldPoint(cam, invCam, scale, a, rulerColor, 5.0f);
        DrawWorldPoint(cam, invCam, scale, b, rulerColor, 5.0f);

        var directDist = a.DistanceTo(b);
        var horizDist = new Vector2(b.X - a.X, b.Z - a.Z).Length();
        var grid = _session!.TacticalGrid;
        var hasElev = dy > 0.05f;
        var label = (hasElev, grid.IsVisible) switch
        {
            (false, false) => string.Format(Tr("session.ruler_label_direct"), directDist),
            (true, false) => string.Format(Tr("session.ruler_label_horiz"), directDist, horizDist),
            (false, true) => string.Format(Tr("session.ruler_label_sq"), directDist, directDist / grid.CellSizeMeters),
            (true, true) => string.Format(Tr("session.ruler_label_full"), directDist, horizDist, horizDist / grid.CellSizeMeters)
        };

        var mid = a.Lerp(b, 0.5f) + Vector3.Up * 0.25f;
        if (TryProjectPoint(cam, invCam, scale, mid, out var screenMid))
        {
            var fontSize = 13;
            var textSize = font.GetStringSize(label, HorizontalAlignment.Center, -1, fontSize);
            var pad = new Vector2(8, 4);
            var rect = new Rect2(screenMid - new Vector2(textSize.X * 0.5f + pad.X, textSize.Y + pad.Y), textSize + pad * 2.0f);
            DrawRect(rect, new Color(0.06f, 0.08f, 0.12f, 0.90f), filled: true);
            DrawRect(rect, rulerColor, filled: false, width: 1.5f);
            DrawString(font, new Vector2(rect.Position.X + pad.X, rect.End.Y - pad.Y - 2.0f), label, HorizontalAlignment.Left, -1, fontSize, Colors.White);
        }
    }

    private void DrawTokenPlaques(Camera3D cam, Transform3D invCam, Vector2 scale, Font font)
    {
        var density = _session!.HudDensityMode;
        if (density == TokenHudDensityMode.Hidden)
        {
            return;
        }

        Guid? activeTurnTokenId = null;
        if (_session.Initiative.ActiveEntryId is Guid activeEntryId)
        {
            activeTurnTokenId = _session.Initiative.Entries
                .FirstOrDefault(e => e.Id == activeEntryId)?.LinkedTokenId;
        }

        foreach (var token in _session.Tokens)
        {
            if (!token.IsVisible) continue;
            if (!_stage!.TryGetTokenHeadWorldPosition(token.Id, out var headWorld)) continue;

            var isSelected = _selectedTokenId == token.Id;
            var isActiveTurn = activeTurnTokenId == token.Id;
            if (density == TokenHudDensityMode.SelectedOrActiveTurn && !isSelected && !isActiveTurn)
            {
                continue;
            }

            if (!TryProjectPoint(cam, invCam, scale, headWorld, out var anchor))
            {
                continue;
            }

            var visibleBars = token.TrackerBars.Where(b => b.ShowOnMap).Take(2).ToArray();
            var visibleConds = token.Conditions.Take(2).ToArray();
            var overflowConds = Math.Max(0, token.Conditions.Count - 2);

            var shortName = token.DisplayName.Length > 18
                ? token.DisplayName[..17] + "…"
                : token.DisplayName;

            var nameFontSize = 12;
            var smallFontSize = 10;
            var nameWidth = font.GetStringSize(shortName, HorizontalAlignment.Center, -1, nameFontSize).X;
            var plaqueW = Mathf.Clamp(Mathf.Max(nameWidth + 16.0f, visibleBars.Length > 0 ? 116.0f : 72.0f), 72.0f, 168.0f);
            var barHeight = visibleBars.Length * 13.0f;
            var condHeight = visibleConds.Length > 0 ? 16.0f : 0.0f;
            var plaqueH = 22.0f + barHeight + condHeight + (barHeight > 0 || condHeight > 0 ? 4.0f : 0.0f);

            var topLeft = new Vector2(anchor.X - plaqueW * 0.5f, anchor.Y - plaqueH - 10.0f);
            if (topLeft.X + plaqueW < 0 || topLeft.X > Size.X || topLeft.Y + plaqueH < 0 || topLeft.Y > Size.Y)
            {
                continue;
            }

            var rect = new Rect2(topLeft, new Vector2(plaqueW, plaqueH));
            var borderColor = isActiveTurn
                ? new Color(1.0f, 0.80f, 0.22f, 1.0f)
                : (isSelected ? new Color(0.35f, 0.85f, 1.0f, 1.0f) : new Color(0.28f, 0.34f, 0.44f, 0.85f));
            var borderWidth = isActiveTurn ? 2.2f : (isSelected ? 1.8f : 1.0f);

            DrawRect(rect, new Color(0.06f, 0.08f, 0.12f, 0.88f), filled: true);
            DrawRect(rect, borderColor, filled: false, width: borderWidth);

            DrawString(
                font,
                new Vector2(topLeft.X + 6.0f, topLeft.Y + 15.0f),
                shortName,
                HorizontalAlignment.Center,
                plaqueW - 12.0f,
                nameFontSize,
                isActiveTurn ? new Color(1.0f, 0.94f, 0.72f) : Colors.White);

            var cursorY = topLeft.Y + 21.0f;
            for (var b = 0; b < visibleBars.Length; b++)
            {
                var bar = visibleBars[b];
                var ratio = Mathf.Clamp((float)bar.CurrentValue / Math.Max(1, bar.MaxValue), 0.0f, 1.0f);
                var barRect = new Rect2(topLeft.X + 6.0f, cursorY, plaqueW - 12.0f, 10.0f);
                var barFillColor = b == 0
                    ? new Color(0.26f, 0.74f, 0.42f, 0.92f)
                    : new Color(0.30f, 0.62f, 0.92f, 0.92f);

                DrawRect(barRect, new Color(0.14f, 0.16f, 0.22f, 0.95f), filled: true);
                if (ratio > 0.0f)
                {
                    DrawRect(new Rect2(barRect.Position, new Vector2(barRect.Size.X * ratio, barRect.Size.Y)), barFillColor, filled: true);
                }

                var barText = $"{bar.Label} {bar.CurrentValue}/{bar.MaxValue}";
                DrawString(font, new Vector2(barRect.Position.X + 3.0f, barRect.End.Y - 1.0f), barText, HorizontalAlignment.Center, barRect.Size.X - 6.0f, smallFontSize, Colors.White);
                cursorY += 13.0f;
            }

            if (visibleConds.Length > 0)
            {
                var chipX = topLeft.X + 6.0f;
                var maxChipX = topLeft.X + plaqueW - 6.0f;
                foreach (var cond in visibleConds)
                {
                    var chipLabel = cond.Length > 10 ? cond[..9] + "…" : cond;
                    var w = font.GetStringSize(chipLabel, HorizontalAlignment.Left, -1, smallFontSize).X + 8.0f;
                    if (chipX + w > maxChipX && chipX > topLeft.X + 6.0f) break;
                    var chipRect = new Rect2(chipX, cursorY + 1.0f, MathF.Min(w, maxChipX - chipX), 13.0f);
                    DrawRect(chipRect, new Color(0.42f, 0.22f, 0.28f, 0.92f), filled: true);
                    DrawString(font, new Vector2(chipRect.Position.X + 4.0f, chipRect.End.Y - 2.0f), chipLabel, HorizontalAlignment.Left, chipRect.Size.X - 6.0f, smallFontSize, new Color(1.0f, 0.88f, 0.90f));
                    chipX += chipRect.Size.X + 4.0f;
                }

                if (overflowConds > 0 && chipX + 18.0f <= maxChipX)
                {
                    DrawString(font, new Vector2(chipX, cursorY + 12.0f), $"+{overflowConds}", HorizontalAlignment.Left, -1, smallFontSize, new Color(0.95f, 0.85f, 0.55f));
                }
            }
        }
    }

    private void DrawWorldSegment(
        Camera3D cam,
        Transform3D invCam,
        Vector2 scale,
        Vector3 worldA,
        Vector3 worldB,
        Color color,
        float width)
    {
        var la = invCam * worldA;
        var lb = invCam * worldB;

        if (la.Z > -NearClipDistance && lb.Z > -NearClipDistance)
        {
            return;
        }

        if (la.Z > -NearClipDistance)
        {
            var t = (-NearClipDistance - la.Z) / (lb.Z - la.Z);
            worldA = cam.GlobalTransform * la.Lerp(lb, t);
        }
        else if (lb.Z > -NearClipDistance)
        {
            var t = (-NearClipDistance - lb.Z) / (la.Z - lb.Z);
            worldB = cam.GlobalTransform * lb.Lerp(la, t);
        }

        var sa = cam.UnprojectPosition(worldA) * scale;
        var sb = cam.UnprojectPosition(worldB) * scale;
        DrawLine(sa, sb, color, width, antialiased: true);
    }

    private void DrawWorldPoint(Camera3D cam, Transform3D invCam, Vector2 scale, Vector3 worldP, Color color, float radius)
    {
        if (TryProjectPoint(cam, invCam, scale, worldP, out var sp))
        {
            DrawCircle(sp, radius, color);
        }
    }

    private static bool TryProjectPoint(Camera3D cam, Transform3D invCam, Vector2 scale, Vector3 worldP, out Vector2 screenP)
    {
        var local = invCam * worldP;
        if (local.Z > -NearClipDistance)
        {
            screenP = Vector2.Zero;
            return false;
        }

        screenP = cam.UnprojectPosition(worldP) * scale;
        return true;
    }
}
