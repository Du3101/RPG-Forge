using Godot;

namespace RpgForge.Presentation.Viewport;

public enum SceneCameraMode
{
    TopDownIsometric,
    Free3D
}

public partial class SceneCameraController : Node3D
{
    public event Action<SceneCameraMode>? ModeChanged;

    private Camera3D _camera = null!;
    private SceneCameraMode _mode = SceneCameraMode.TopDownIsometric;

    private Vector3 _isoTarget = new(0.0f, 0.0f, 0.0f);
    private float _isoYawDeg = 40.0f;
    private float _isoPitchDeg = 58.0f;
    private float _isoDistance = 20.0f;

    private Vector3 _freePos = new(10.0f, 8.0f, 12.0f);
    private float _freeYawDeg = 40.0f;
    private float _freePitchDeg = -28.0f;

    private bool _isPanning;
    private bool _isOrbiting;
    private bool _isLooking;
    private float _baseElevation;

    public SceneCameraMode Mode => _mode;
    public Camera3D Camera => _camera;

    public override void _Ready()
    {
        _camera = GetNodeOrNull<Camera3D>("Camera3D") ?? new Camera3D { Name = "Camera3D", Current = true, Far = 250.0f };
        if (_camera.GetParent() is null)
        {
            AddChild(_camera);
        }

        _camera.Current = true;
        _camera.Far = 250.0f;
        ApplyTransform();
    }

    public void SetActiveFloorElevation(float elevationY)
    {
        var delta = elevationY - _baseElevation;
        _baseElevation = elevationY;
        _isoTarget.Y = elevationY;
        _freePos.Y += delta;
        ApplyTransform();
    }

    public void ToggleMode()
    {
        if (_mode == SceneCameraMode.TopDownIsometric)
        {
            _freePos = _camera.GlobalPosition;
            _freeYawDeg = _isoYawDeg;
            _freePitchDeg = -Mathf.Clamp(_isoPitchDeg, 5.0f, 80.0f);
            _mode = SceneCameraMode.Free3D;
        }
        else
        {
            var forward = -_camera.GlobalBasis.Z;
            var hitTarget = _camera.GlobalPosition + forward * Mathf.Clamp(_isoDistance * 0.7f, 6.0f, 22.0f);
            _isoTarget = new Vector3(hitTarget.X, _baseElevation, hitTarget.Z);
            _isoYawDeg = _freeYawDeg;
            _isoPitchDeg = Mathf.Clamp(-_freePitchDeg, 45.0f, 85.0f);
            _mode = SceneCameraMode.TopDownIsometric;
        }

        _isPanning = _isOrbiting = _isLooking = false;
        ApplyTransform();
        ModeChanged?.Invoke(_mode);
    }

    public void ResetView(float floorElevationY = 0.0f, float planeSizeMeters = 30.0f)
    {
        _baseElevation = floorElevationY;
        _isoTarget = new Vector3(0.0f, floorElevationY, 0.0f);
        _isoYawDeg = 40.0f;
        _isoPitchDeg = 58.0f;
        _isoDistance = Mathf.Clamp(planeSizeMeters * 0.72f, 12.0f, 45.0f);
        _freeYawDeg = 40.0f;
        _freePitchDeg = -30.0f;
        var dist = _isoDistance * 0.75f;
        _freePos = _isoTarget + new Vector3(Mathf.Sin(Mathf.DegToRad(_freeYawDeg)) * dist, dist * 0.55f, Mathf.Cos(Mathf.DegToRad(_freeYawDeg)) * dist);
        ApplyTransform();
    }

    public void HandleViewportInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Right)
            {
                if (_mode == SceneCameraMode.TopDownIsometric)
                {
                    if (mb.ShiftPressed) _isOrbiting = mb.Pressed;
                    else _isPanning = mb.Pressed;
                }
                else
                {
                    _isLooking = mb.Pressed;
                }
            }
            else if (mb.ButtonIndex == MouseButton.Middle)
            {
                _isPanning = mb.Pressed;
            }
            else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelUp)
            {
                Zoom(-1.0f);
            }
            else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelDown)
            {
                Zoom(1.0f);
            }
        }
        else if (@event is InputEventMouseMotion mm)
        {
            if (_mode == SceneCameraMode.TopDownIsometric)
            {
                if (_isOrbiting)
                {
                    _isoYawDeg = Mathf.Wrap(_isoYawDeg - mm.Relative.X * 0.35f, 0.0f, 360.0f);
                    _isoPitchDeg = Mathf.Clamp(_isoPitchDeg + mm.Relative.Y * 0.30f, 45.0f, 85.0f);
                    ApplyTransform();
                }
                else if (_isPanning)
                {
                    var panSpeed = _isoDistance * 0.0018f;
                    var right = _camera.GlobalBasis.X;
                    var forward = new Vector3(-_camera.GlobalBasis.Z.X, 0.0f, -_camera.GlobalBasis.Z.Z).Normalized();
                    _isoTarget -= right * mm.Relative.X * panSpeed;
                    _isoTarget += forward * mm.Relative.Y * panSpeed;
                    _isoTarget.X = Mathf.Clamp(_isoTarget.X, -100.0f, 100.0f);
                    _isoTarget.Z = Mathf.Clamp(_isoTarget.Z, -100.0f, 100.0f);
                    ApplyTransform();
                }
            }
            else if (_isLooking)
            {
                _freeYawDeg = Mathf.Wrap(_freeYawDeg - mm.Relative.X * 0.25f, 0.0f, 360.0f);
                _freePitchDeg = Mathf.Clamp(_freePitchDeg - mm.Relative.Y * 0.25f, -80.0f, 80.0f);
                ApplyTransform();
            }
            else if (_isPanning)
            {
                var right = _camera.GlobalBasis.X;
                var up = _camera.GlobalBasis.Y;
                _freePos -= right * mm.Relative.X * 0.02f;
                _freePos += up * mm.Relative.Y * 0.02f;
                ApplyTransform();
            }
        }
    }

    public void UpdateKeyboardMovement(double delta, bool textInputFocused)
    {
        if (textInputFocused)
        {
            return;
        }

        var dt = (float)delta;
        var moveForward = (Input.IsKeyPressed(Key.W) ? 1.0f : 0.0f) - (Input.IsKeyPressed(Key.S) ? 1.0f : 0.0f);
        var moveRight = (Input.IsKeyPressed(Key.D) ? 1.0f : 0.0f) - (Input.IsKeyPressed(Key.A) ? 1.0f : 0.0f);
        var verticalOrYaw = (Input.IsKeyPressed(Key.E) ? 1.0f : 0.0f) - (Input.IsKeyPressed(Key.Q) ? 1.0f : 0.0f);

        if (Mathf.IsZeroApprox(moveForward) && Mathf.IsZeroApprox(moveRight) && Mathf.IsZeroApprox(verticalOrYaw))
        {
            return;
        }

        var speedMult = Input.IsKeyPressed(Key.Shift) ? 2.2f : 1.0f;

        if (_mode == SceneCameraMode.TopDownIsometric)
        {
            var panSpeed = Mathf.Max(6.0f, _isoDistance * 0.7f) * speedMult * dt;
            var right = new Vector3(_camera.GlobalBasis.X.X, 0.0f, _camera.GlobalBasis.X.Z).Normalized();
            var forward = new Vector3(-_camera.GlobalBasis.Z.X, 0.0f, -_camera.GlobalBasis.Z.Z).Normalized();
            _isoTarget += (forward * moveForward + right * moveRight) * panSpeed;
            _isoTarget.X = Mathf.Clamp(_isoTarget.X, -100.0f, 100.0f);
            _isoTarget.Z = Mathf.Clamp(_isoTarget.Z, -100.0f, 100.0f);
            _isoYawDeg = Mathf.Wrap(_isoYawDeg + verticalOrYaw * 65.0f * dt, 0.0f, 360.0f);
        }
        else
        {
            var flySpeed = 10.0f * speedMult * dt;
            var dir = (-_camera.GlobalBasis.Z * moveForward + _camera.GlobalBasis.X * moveRight + Vector3.Up * verticalOrYaw);
            _freePos += dir * flySpeed;
            _freePos.X = Mathf.Clamp(_freePos.X, -120.0f, 120.0f);
            _freePos.Y = Mathf.Clamp(_freePos.Y, -5.0f, 80.0f);
            _freePos.Z = Mathf.Clamp(_freePos.Z, -120.0f, 120.0f);
        }

        ApplyTransform();
    }

    private void Zoom(float direction)
    {
        if (_mode == SceneCameraMode.TopDownIsometric)
        {
            _isoDistance = Mathf.Clamp(_isoDistance + direction * Mathf.Max(1.2f, _isoDistance * 0.12f), 6.0f, 65.0f);
        }
        else
        {
            _freePos += _camera.GlobalBasis.Z * (direction * 1.4f);
        }

        ApplyTransform();
    }

    private void ApplyTransform()
    {
        if (_camera is null) return;

        if (_mode == SceneCameraMode.TopDownIsometric)
        {
            var yaw = Mathf.DegToRad(_isoYawDeg);
            var pitch = Mathf.DegToRad(_isoPitchDeg);
            var offset = new Vector3(
                Mathf.Sin(yaw) * Mathf.Cos(pitch),
                Mathf.Sin(pitch),
                Mathf.Cos(yaw) * Mathf.Cos(pitch)) * _isoDistance;
            _camera.Position = _isoTarget + offset;
            _camera.LookAt(_isoTarget, Vector3.Up);
        }
        else
        {
            _camera.Position = _freePos;
            _camera.RotationDegrees = new Vector3(_freePitchDeg, _freeYawDeg, 0.0f);
        }
    }
}
