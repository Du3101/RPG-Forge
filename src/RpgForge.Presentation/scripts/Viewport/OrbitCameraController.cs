using Godot;

namespace RpgForge.Presentation.Viewport;

public partial class OrbitCameraController : Node3D
{
    public static readonly Vector3 DefaultTarget = new(0.0f, 0.95f, 0.0f);
    public const float DefaultDistance = 2.8f;
    public const float MinDistance = 1.2f;
    public const float MaxDistance = 6.0f;
    public const float MinPitchDegrees = 5.0f;
    public const float MaxPitchDegrees = 80.0f;
    public const float DefaultYawDegrees = 18.0f;
    public const float DefaultPitchDegrees = 16.0f;

    [Export] public float OrbitSensitivity { get; set; } = 0.32f;
    [Export] public float ZoomStep { get; set; } = 0.28f;

    private Camera3D? _camera;
    private float _yawDegrees = DefaultYawDegrees;
    private float _pitchDegrees = DefaultPitchDegrees;
    private float _distance = DefaultDistance;
    private bool _isDragging;

    public override void _Ready()
    {
        _camera = GetNodeOrNull<Camera3D>("Camera3D");
        UpdateCameraTransform();
    }

    public void HandleViewportInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex is MouseButton.Left or MouseButton.Right or MouseButton.Middle)
            {
                _isDragging = mb.Pressed;
            }
            else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelUp)
            {
                _distance = Mathf.Clamp(_distance - ZoomStep, MinDistance, MaxDistance);
                UpdateCameraTransform();
            }
            else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelDown)
            {
                _distance = Mathf.Clamp(_distance + ZoomStep, MinDistance, MaxDistance);
                UpdateCameraTransform();
            }
        }
        else if (@event is InputEventMouseMotion motion && _isDragging)
        {
            _yawDegrees = Mathf.Wrap(_yawDegrees - motion.Relative.X * OrbitSensitivity, 0.0f, 360.0f);
            _pitchDegrees = Mathf.Clamp(_pitchDegrees + motion.Relative.Y * OrbitSensitivity, MinPitchDegrees, MaxPitchDegrees);
            UpdateCameraTransform();
        }
    }

    public void ResetView()
    {
        _yawDegrees = DefaultYawDegrees;
        _pitchDegrees = DefaultPitchDegrees;
        _distance = DefaultDistance;
        _isDragging = false;
        UpdateCameraTransform();
    }

    private void UpdateCameraTransform()
    {
        if (_camera is null)
        {
            return;
        }

        var yaw = Mathf.DegToRad(_yawDegrees);
        var pitch = Mathf.DegToRad(_pitchDegrees);

        var offset = new Vector3(
            Mathf.Sin(yaw) * Mathf.Cos(pitch),
            Mathf.Sin(pitch),
            Mathf.Cos(yaw) * Mathf.Cos(pitch)) * _distance;

        _camera.Position = DefaultTarget + offset;
        _camera.LookAt(DefaultTarget, Vector3.Up);
    }
}
