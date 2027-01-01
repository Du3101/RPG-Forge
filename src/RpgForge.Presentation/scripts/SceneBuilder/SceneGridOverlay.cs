using Godot;

namespace RpgForge.Presentation.SceneBuilder;

public partial class SceneGridOverlay : Control
{
    private const float NearClipDistance = 0.2f;

    private SceneViewportStage? _stage;

    public void Initialize(SceneViewportStage stage)
    {
        _stage = stage;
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
        if (_stage?.CameraController?.Camera is not Camera3D cam)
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

        if (_stage.GridVisible && _stage.BasePlaneSizeMeters > 0.0f)
        {
            var half = _stage.BasePlaneSizeMeters * 0.5f;
            var step = MathF.Max(0.5f, _stage.GridStepMeters);
            var y = _stage.ActiveFloorElevation + 0.01f;

            for (var p = -half; p <= half + 0.001f; p += step)
            {
                Color color;
                float width;
                if (MathF.Abs(p) < 0.001f)
                {
                    color = new Color(0.55f, 0.82f, 1.0f, 0.52f);
                    width = 1.4f;
                }
                else if (MathF.Abs(p % 5.0f) < 0.01f || MathF.Abs(MathF.Abs(p) - half) < 0.01f)
                {
                    color = new Color(0.78f, 0.86f, 0.96f, 0.42f);
                    width = 1.2f;
                }
                else
                {
                    color = new Color(0.72f, 0.78f, 0.88f, 0.24f);
                    width = 1.0f;
                }

                DrawWorldSegment(cam, invCam, scale, new Vector3(p, y, -half), new Vector3(p, y, half), color, width);
                DrawWorldSegment(cam, invCam, scale, new Vector3(-half, y, p), new Vector3(half, y, p), color, width);
            }
        }

        if (_stage.TryGetActiveGhostFootprint(out var center, out var sizeXZ, out var rotYDeg))
        {
            var hx = sizeXZ.X * 0.5f;
            var hz = sizeXZ.Y * 0.5f;
            var rad = Mathf.DegToRad(rotYDeg);
            var cos = Mathf.Cos(rad);
            var sin = Mathf.Sin(rad);

            Vector3 Corner(float lx, float lz) => new(
                center.X + lx * cos + lz * sin,
                center.Y + 0.02f,
                center.Z - lx * sin + lz * cos);

            var c0 = Corner(-hx, -hz);
            var c1 = Corner(hx, -hz);
            var c2 = Corner(hx, hz);
            var c3 = Corner(-hx, hz);
            var ghostColor = new Color(0.35f, 0.90f, 1.0f, 0.85f);

            DrawWorldSegment(cam, invCam, scale, c0, c1, ghostColor, 1.8f);
            DrawWorldSegment(cam, invCam, scale, c1, c2, ghostColor, 1.8f);
            DrawWorldSegment(cam, invCam, scale, c2, c3, ghostColor, 1.8f);
            DrawWorldSegment(cam, invCam, scale, c3, c0, ghostColor, 1.8f);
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

        // Godot camera forward is -Z, so points in front have z <= -NearClipDistance.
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
}
