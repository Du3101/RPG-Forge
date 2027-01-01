using Godot;
using RpgForge.Application.Abstractions;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Scenes;
using RpgForge.Presentation.Viewport;

namespace RpgForge.Presentation.SceneBuilder;

public partial class SceneViewportStage : Node3D
{
    public event Action<IReadOnlyList<Guid>, Guid?>? SelectionChanged;
    public event Action<Vec3Value>? PlacementClicked;
    public event Action<Dictionary<Guid, Vec3Value>>? DragFinished;
    public event Action<Guid, Vec3Value>? LightDragFinished;
    public event Action<int>? MissingAssetsDetected;

    private SceneAssetLoader _loader = null!;
    private IAssetCatalog _catalog = null!;
    private Shader _psxSurfaceShader = null!;
    private SceneCameraController _cameraController = null!;

    private WorldEnvironment _worldEnv = null!;
    private Godot.Environment _env = null!;
    private ProceduralSkyMaterial _skyMat = null!;
    private DirectionalLight3D _sunLight = null!;
    private MeshInstance3D _basePlaneMesh = null!;
    private MeshInstance3D _gridLinesMesh = null!;
    private Node3D _objectsRoot = null!;
    private Node3D _lightsRoot = null!;
    private Node3D _selectionOverlay = null!;
    private MeshInstance3D _ghostPreview = null!;

    private readonly Dictionary<Guid, Node3D> _objectNodes = [];
    private readonly Dictionary<Guid, Node3D> _lightNodes = [];
    private readonly Dictionary<Guid, StaticBody3D> _objectColliders = [];
    private readonly Dictionary<Guid, StaticBody3D> _lightColliders = [];

    private SceneDocument? _scene;
    private Guid _activeFloorId;
    private bool _hideUpperFloors;
    private bool _gridSnapEnabled = true;
    private float _gridStepMeters = 1.0f;
    private float _rotationStepDeg = 90.0f;
    private float _ghostRotationDeg;
    private bool _hasPlacementAsset;

    private readonly HashSet<Guid> _selectedObjectIds = [];
    private Guid? _selectedLightId;

    private bool _isDraggingSelection;
    private Vector3 _dragStartWorld;
    private Vector2 _lastContainerSize = Vector2.Zero;
    private Vector2 _lastContainerMousePos = Vector2.Zero;
    private bool _hasLastMousePos;
    private readonly Dictionary<Guid, Vec3Value> _dragStartObjectPositions = [];
    private Vec3Value? _dragStartLightPosition;

    public SceneCameraController CameraController => _cameraController;
    public IReadOnlyList<Guid> SelectedObjectIds => _selectedObjectIds.ToArray();
    public Guid? SelectedLightId => _selectedLightId;
    public float GhostRotationDeg => _ghostRotationDeg;
    public bool GridVisible => _gridSnapEnabled && _scene is not null;
    public float GridStepMeters => _gridStepMeters;
    public float BasePlaneSizeMeters => _scene is null ? 0.0f : (int)_scene.BasePlane.SizeMeters;
    public float ActiveFloorElevation => GetActiveFloorElevation();

    public bool TryGetActiveGhostFootprint(out Vector3 centerOnFloor, out Vector2 sizeXZ, out float rotYDeg)
    {
        if (_hasPlacementAsset && _ghostPreview.Visible && _ghostPreview.Mesh is BoxMesh bm)
        {
            centerOnFloor = new Vector3(_ghostPreview.Position.X, GetActiveFloorElevation(), _ghostPreview.Position.Z);
            sizeXZ = new Vector2(bm.Size.X, bm.Size.Z);
            rotYDeg = _ghostRotationDeg;
            return true;
        }

        centerOnFloor = Vector3.Zero;
        sizeXZ = Vector2.Zero;
        rotYDeg = 0.0f;
        return false;
    }

    public void RefreshGhostAtLastPointer()
    {
        if (!_hasPlacementAsset || !_hasLastMousePos || _scene is null)
        {
            return;
        }

        var subPos = ToSubViewportPos(_lastContainerMousePos, _lastContainerSize);
        UpdateGhostFromSubPos(subPos);
    }

    public void HideGhost()
    {
        _ghostPreview.Visible = false;
    }

    public void Initialize(IAssetCatalog catalog, SceneAssetLoader loader, Shader psxSurfaceShader)
    {
        _catalog = catalog;
        _loader = loader;
        _psxSurfaceShader = psxSurfaceShader;

        _skyMat = new ProceduralSkyMaterial();
        _env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = _skyMat },
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            TonemapMode = Godot.Environment.ToneMapper.Filmic
        };
        _worldEnv = new WorldEnvironment { Environment = _env };
        AddChild(_worldEnv);

        _sunLight = new DirectionalLight3D { ShadowEnabled = true };
        AddChild(_sunLight);

        _basePlaneMesh = new MeshInstance3D { Name = "BasePlane" };
        AddChild(_basePlaneMesh);

        _gridLinesMesh = new MeshInstance3D { Name = "GridOverlay", Visible = false };
        AddChild(_gridLinesMesh);

        _objectsRoot = new Node3D { Name = "ObjectsRoot" };
        AddChild(_objectsRoot);

        _lightsRoot = new Node3D { Name = "LightsRoot" };
        AddChild(_lightsRoot);

        _selectionOverlay = new Node3D { Name = "SelectionOverlay" };
        AddChild(_selectionOverlay);

        _ghostPreview = new MeshInstance3D
        {
            Name = "PlacementGhost",
            Visible = false,
            Mesh = new BoxMesh { Size = new Vector3(1.0f, 0.25f, 1.0f) },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.35f, 0.78f, 1.0f, 0.45f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            }
        };
        AddChild(_ghostPreview);

        _cameraController = new SceneCameraController { Name = "SceneCameraController" };
        AddChild(_cameraController);
    }

    public void SetPlacementMode(bool active, AssetFootprint? footprint = null)
    {
        _hasPlacementAsset = active;
        _ghostPreview.Visible = false;
        if (footprint is not null)
        {
            _ghostPreview.Mesh = new BoxMesh { Size = new Vector3(footprint.WidthX, Math.Max(0.15f, footprint.HeightY), footprint.DepthZ) };
        }
        else
        {
            _ghostPreview.Mesh = new BoxMesh { Size = new Vector3(1.0f, 1.0f, 1.0f) };
        }
    }

    public void RotateGhost(int dir)
    {
        _ghostRotationDeg = SceneTransform.NormalizeAngle(_ghostRotationDeg + dir * _rotationStepDeg);
        _ghostPreview.RotationDegrees = new Vector3(0.0f, _ghostRotationDeg, 0.0f);
    }

    public void SetGridSettings(bool snapEnabled, float positionStepMeters, float rotationStepDeg)
    {
        _gridSnapEnabled = snapEnabled;
        _gridStepMeters = positionStepMeters;
        _rotationStepDeg = rotationStepDeg;
        if (_scene is not null)
        {
            RebuildGridOverlay(_scene.BasePlane, GetActiveFloorElevation());
        }

        RefreshGhostAtLastPointer();
    }

    public void SetSelection(IEnumerable<Guid> objectIds, Guid? lightId)
    {
        _selectedObjectIds.Clear();
        foreach (var id in objectIds) _selectedObjectIds.Add(id);
        _selectedLightId = lightId;
        RebuildSelectionOverlay();
    }

    public void SyncState(SceneEditorState state, bool resetCamera = false)
    {
        _scene = state.CurrentScene;
        _activeFloorId = state.ActiveFloorId;
        _hideUpperFloors = state.HideUpperFloors;

        if (_scene is null)
        {
            ClearDynamicNodes();
            return;
        }

        var activeElevation = GetActiveFloorElevation();
        _cameraController.SetActiveFloorElevation(activeElevation);
        if (resetCamera)
        {
            _cameraController.ResetView(activeElevation, (int)_scene.BasePlane.SizeMeters);
        }

        ApplyAtmosphere(_scene.Atmosphere);
        RebuildBasePlane(_scene.BasePlane);
        RebuildGridOverlay(_scene.BasePlane, activeElevation);
        var missingCount = RebuildObjectsAndLights(_scene);
        MissingAssetsDetected?.Invoke(missingCount);

        // Drop deleted items from selection.
        _selectedObjectIds.RemoveWhere(id => _scene.Objects.All(o => o.Id != id));
        if (_selectedLightId is not null && _scene.Lights.All(l => l.Id != _selectedLightId.Value))
        {
            _selectedLightId = null;
        }

        RebuildSelectionOverlay();
    }

    public void HandleViewportInput(InputEvent @event, Vector2 containerSize)
    {
        _lastContainerSize = containerSize;
        _cameraController.HandleViewportInput(@event);

        if (_scene is null) return;

        if (@event is InputEventMouseMotion motion)
        {
            _lastContainerMousePos = motion.Position;
            _hasLastMousePos = true;
            var subPos = ToSubViewportPos(motion.Position, containerSize);
            if (_hasPlacementAsset)
            {
                UpdateGhostFromSubPos(subPos);
            }
            else if (_isDraggingSelection)
            {
                var hit = RaycastActiveFloorPlane(subPos);
                if (hit is null) return;

                var delta = hit.Value - _dragStartWorld;
                if (_selectedLightId is not null && _dragStartLightPosition is not null &&
                    _lightNodes.TryGetValue(_selectedLightId.Value, out var lightNode))
                {
                    var raw = _dragStartLightPosition.Value.Add(new Vec3Value(delta.X, 0.0f, delta.Z));
                    var snapped = SnapIfEnabled(new Vector3(raw.X, raw.Y, raw.Z));
                    var clamped = SceneTransform.ClampPosition(new Vec3Value(snapped.X, _dragStartLightPosition.Value.Y, snapped.Z));
                    var light = _scene.Lights.FirstOrDefault(l => l.Id == _selectedLightId.Value);
                    var elev = light is null ? 0.0f : _scene.GetFloorElevation(light.FloorId);
                    lightNode.Position = new Vector3(clamped.X, elev + clamped.Y, clamped.Z);
                    RebuildSelectionOverlay();
                }
                else
                {
                    foreach (var (objId, startPos) in _dragStartObjectPositions)
                    {
                        if (!_objectNodes.TryGetValue(objId, out var node)) continue;
                        var raw = new Vector3(startPos.X + delta.X, startPos.Y, startPos.Z + delta.Z);
                        var snapped = SnapIfEnabled(raw);
                        var clamped = SceneTransform.ClampPosition(new Vec3Value(snapped.X, startPos.Y, snapped.Z));
                        var obj = _scene.Objects.FirstOrDefault(o => o.Id == objId);
                        var elev = obj is null ? 0.0f : _scene.GetFloorElevation(obj.FloorId);
                        node.Position = new Vector3(clamped.X, elev + clamped.Y, clamped.Z);
                    }

                    RebuildSelectionOverlay();
                }
            }
        }
        else if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            var subPos = ToSubViewportPos(mb.Position, containerSize);
            if (mb.Pressed)
            {
                if (_hasPlacementAsset)
                {
                    var hit = RaycastActiveFloorPlane(subPos);
                    if (hit is not null)
                    {
                        var p = SnapIfEnabled(hit.Value);
                        var elev = GetActiveFloorElevation();
                        PlacementClicked?.Invoke(SceneTransform.ClampPosition(new Vec3Value(p.X, p.Y - elev, p.Z)));
                    }

                    return;
                }

                var picked = RaycastPickable(subPos);
                if (picked is null)
                {
                    if (!mb.ShiftPressed)
                    {
                        _selectedObjectIds.Clear();
                        _selectedLightId = null;
                        RebuildSelectionOverlay();
                        SelectionChanged?.Invoke([], null);
                    }

                    return;
                }

                if (picked.Value.IsLight)
                {
                    _selectedObjectIds.Clear();
                    _selectedLightId = picked.Value.Id;
                    SelectionChanged?.Invoke([], _selectedLightId);
                    BeginDrag(subPos);
                }
                else
                {
                    _selectedLightId = null;
                    var obj = _scene.Objects.FirstOrDefault(o => o.Id == picked.Value.Id);
                    if (obj is null) return;

                    var idsToToggle = obj.GroupId is not null
                        ? _scene.Objects.Where(o => o.GroupId == obj.GroupId).Select(o => o.Id).ToArray()
                        : [obj.Id];

                    if (mb.ShiftPressed)
                    {
                        if (_selectedObjectIds.Contains(obj.Id))
                            foreach (var id in idsToToggle) _selectedObjectIds.Remove(id);
                        else
                            foreach (var id in idsToToggle) _selectedObjectIds.Add(id);
                    }
                    else
                    {
                        if (!_selectedObjectIds.Contains(obj.Id))
                        {
                            _selectedObjectIds.Clear();
                            foreach (var id in idsToToggle) _selectedObjectIds.Add(id);
                        }
                    }

                    SelectionChanged?.Invoke(_selectedObjectIds.ToArray(), null);
                    BeginDrag(subPos);
                }

                RebuildSelectionOverlay();
            }
            else if (_isDraggingSelection)
            {
                EndDrag();
            }
        }
    }

    private Vector2 ToSubViewportPos(Vector2 containerPos, Vector2 containerSize)
    {
        var vpSize = _cameraController.Camera.GetViewport().GetVisibleRect().Size;
        if (containerSize.X <= 0.0f || containerSize.Y <= 0.0f || vpSize.X <= 0.0f || vpSize.Y <= 0.0f)
        {
            return containerPos;
        }

        return new Vector2(
            containerPos.X * (vpSize.X / containerSize.X),
            containerPos.Y * (vpSize.Y / containerSize.Y));
    }

    private void UpdateGhostFromSubPos(Vector2 subPos)
    {
        var hit = RaycastActiveFloorPlane(subPos);
        if (hit is null)
        {
            _ghostPreview.Visible = false;
            return;
        }

        var p = SnapIfEnabled(hit.Value);
        _ghostPreview.Visible = true;
        _ghostPreview.Position = new Vector3(p.X, p.Y + (_ghostPreview.Mesh is BoxMesh bm ? bm.Size.Y * 0.5f : 0.5f), p.Z);
        _ghostPreview.RotationDegrees = new Vector3(0.0f, _ghostRotationDeg, 0.0f);
    }

    private void BeginDrag(Vector2 screenPos)
    {
        var hit = RaycastActiveFloorPlane(screenPos);
        if (hit is null || _scene is null) return;

        _dragStartWorld = hit.Value;
        _dragStartObjectPositions.Clear();
        _dragStartLightPosition = null;

        if (_selectedLightId is not null)
        {
            var l = _scene.Lights.FirstOrDefault(x => x.Id == _selectedLightId.Value);
            if (l is not null) _dragStartLightPosition = l.Position;
        }
        else
        {
            foreach (var id in _selectedObjectIds)
            {
                var o = _scene.Objects.FirstOrDefault(x => x.Id == id);
                if (o is not null) _dragStartObjectPositions[id] = o.Transform.Position;
            }
        }

        _isDraggingSelection = _dragStartLightPosition is not null || _dragStartObjectPositions.Count > 0;
    }

    private void EndDrag()
    {
        _isDraggingSelection = false;
        if (_scene is null) return;

        if (_selectedLightId is not null && _dragStartLightPosition is not null &&
            _lightNodes.TryGetValue(_selectedLightId.Value, out var lightNode))
        {
            var l = _scene.Lights.FirstOrDefault(x => x.Id == _selectedLightId.Value);
            var elev = l is null ? 0.0f : _scene.GetFloorElevation(l.FloorId);
            var endPos = SceneTransform.ClampPosition(new Vec3Value(lightNode.Position.X, lightNode.Position.Y - elev, lightNode.Position.Z));
            if (endPos != _dragStartLightPosition.Value)
            {
                LightDragFinished?.Invoke(_selectedLightId.Value, endPos);
            }
        }
        else if (_dragStartObjectPositions.Count > 0)
        {
            var changed = new Dictionary<Guid, Vec3Value>();
            foreach (var (id, startPos) in _dragStartObjectPositions)
            {
                if (!_objectNodes.TryGetValue(id, out var node)) continue;
                var o = _scene.Objects.FirstOrDefault(x => x.Id == id);
                var elev = o is null ? 0.0f : _scene.GetFloorElevation(o.FloorId);
                var endPos = SceneTransform.ClampPosition(new Vec3Value(node.Position.X, node.Position.Y - elev, node.Position.Z));
                if (MathF.Abs(endPos.X - startPos.X) > 0.001f || MathF.Abs(endPos.Z - startPos.Z) > 0.001f)
                {
                    changed[id] = endPos;
                }
            }

            if (changed.Count > 0)
            {
                DragFinished?.Invoke(changed);
            }
        }

        _dragStartObjectPositions.Clear();
        _dragStartLightPosition = null;
    }

    private Vector3 SnapIfEnabled(Vector3 pos)
    {
        if (!_gridSnapEnabled || _gridStepMeters <= 0.001f) return pos;
        return new Vector3(
            MathF.Round(pos.X / _gridStepMeters) * _gridStepMeters,
            pos.Y,
            MathF.Round(pos.Z / _gridStepMeters) * _gridStepMeters);
    }

    private Vector3? RaycastActiveFloorPlane(Vector2 screenPos)
    {
        var cam = _cameraController.Camera;
        var origin = cam.ProjectRayOrigin(screenPos);
        var dir = cam.ProjectRayNormal(screenPos);
        var plane = new Plane(Vector3.Up, GetActiveFloorElevation());
        return plane.IntersectsRay(origin, dir);
    }

    private (Guid Id, bool IsLight)? RaycastPickable(Vector2 screenPos)
    {
        var spaceState = GetWorld3D().DirectSpaceState;
        var cam = _cameraController.Camera;
        var origin = cam.ProjectRayOrigin(screenPos);
        var target = origin + cam.ProjectRayNormal(screenPos) * 200.0f;
        var query = PhysicsRayQueryParameters3D.Create(origin, target);
        var result = spaceState.IntersectRay(query);
        if (result.Count == 0 || !result.TryGetValue("collider", out var colVar))
        {
            return null;
        }

        if (colVar.Obj is StaticBody3D body && body.HasMeta("entity_id"))
        {
            var idStr = body.GetMeta("entity_id").AsString();
            var isLight = body.GetMeta("is_light").AsBool();
            if (Guid.TryParse(idStr, out var id))
            {
                return (id, isLight);
            }
        }

        return null;
    }

    private float GetActiveFloorElevation() =>
        _scene is null ? 0.0f : _scene.GetFloorElevation(_activeFloorId);

    private int GetActiveFloorIndex() =>
        _scene?.Floors.FirstOrDefault(f => f.Id == _activeFloorId)?.Index ?? 0;

    private void ApplyAtmosphere(AtmosphereConfig atmo)
    {
        _skyMat.SkyTopColor = Color.FromHtml(atmo.SkyTopColorHex.Value);
        _skyMat.SkyHorizonColor = Color.FromHtml(atmo.SkyHorizonColorHex.Value);
        _skyMat.GroundHorizonColor = Color.FromHtml(atmo.SkyHorizonColorHex.Value).Darkened(0.35f);
        _skyMat.GroundBottomColor = Color.FromHtml(atmo.SkyTopColorHex.Value).Darkened(0.65f);

        _env.AmbientLightColor = Color.FromHtml(atmo.AmbientColorHex.Value);
        _env.AmbientLightEnergy = atmo.AmbientEnergy;
        _env.FogEnabled = atmo.FogEnabled;
        _env.FogLightColor = Color.FromHtml(atmo.FogColorHex.Value);
        _env.FogDensity = atmo.FogDensity;

        _sunLight.LightColor = Color.FromHtml(atmo.SunColorHex.Value);
        _sunLight.LightEnergy = atmo.SunEnergy;
        _sunLight.RotationDegrees = new Vector3(atmo.SunPitchDeg, atmo.SunYawDeg, 0.0f);
    }

    private void RebuildBasePlane(BasePlaneConfig basePlane)
    {
        var size = (int)basePlane.SizeMeters;
        _basePlaneMesh.Mesh = new PlaneMesh { Size = new Vector2(size, size) };
        var color = basePlane.Surface switch
        {
            BasePlaneSurface.Grass => new Color(0.24f, 0.36f, 0.21f),
            BasePlaneSurface.DirtStone => new Color(0.36f, 0.30f, 0.25f),
            BasePlaneSurface.UrbanAsphalt => new Color(0.20f, 0.21f, 0.24f),
            _ => new Color(0.16f, 0.17f, 0.21f)
        };
        var mat = new ShaderMaterial { Shader = _psxSurfaceShader };
        mat.SetShaderParameter("albedo_color", color);
        _basePlaneMesh.SetSurfaceOverrideMaterial(0, mat);
    }

    private void RebuildGridOverlay(BasePlaneConfig basePlane, float elevationY)
    {
        // Grid is now rendered at native resolution in SceneGridOverlay above PostOverlay.
        _gridLinesMesh.Visible = false;
    }

    private void ClearDynamicNodes()
    {
        foreach (var child in _objectsRoot.GetChildren()) child.QueueFree();
        foreach (var child in _lightsRoot.GetChildren()) child.QueueFree();
        foreach (var child in _selectionOverlay.GetChildren()) child.QueueFree();
        _objectNodes.Clear();
        _lightNodes.Clear();
        _objectColliders.Clear();
        _lightColliders.Clear();
    }

    private int RebuildObjectsAndLights(SceneDocument doc)
    {
        ClearDynamicNodes();
        var missingCount = 0;
        var activeIdx = GetActiveFloorIndex();
        var floorById = doc.Floors.ToDictionary(f => f.Id);

        foreach (var obj in doc.Objects)
        {
            if (!floorById.TryGetValue(obj.FloorId, out var floor)) continue;
            var hiddenByFloor = _hideUpperFloors && floor.Index > activeIdx;
            var visible = obj.IsVisibleInEditor && !hiddenByFloor;
            var elev = FloorDefinition.ComputeElevation(doc.Floors, floor.Index);

            var (visual, isMissing, def) = _loader.InstantiateSceneObject(obj);
            if (isMissing) missingCount++;

            var container = new Node3D
            {
                Name = $"Obj_{obj.Id:N}",
                Position = new Vector3(obj.Transform.Position.X, elev + obj.Transform.Position.Y, obj.Transform.Position.Z),
                RotationDegrees = new Vector3(0.0f, obj.Transform.RotationYDeg, 0.0f),
                Scale = Vector3.One * obj.Transform.Scale,
                Visible = visible
            };
            container.AddChild(visual);

            // Attach embedded light for physical light fixtures resolving OffsetY from catalog metadata.
            if (obj.LightEmission is not null)
            {
                var offsetY = def?.DefaultLight?.OffsetY ?? LightEmissionDefaults.DefaultOffsetY;
                var lightNode = CreateGodotLight(obj.LightEmission, new Vector3(0.0f, offsetY, 0.0f), -45.0f, 0.0f);
                container.AddChild(lightNode);
            }

            var bounds = SceneAssetLoader.ComputeCombinedLocalAabb(visual);
            var body = new StaticBody3D { Name = "PickCollider" };
            body.SetMeta("entity_id", obj.Id.ToString("D"));
            body.SetMeta("is_light", false);
            var shape = new CollisionShape3D
            {
                Shape = new BoxShape3D { Size = new Vector3(Math.Max(0.4f, bounds.Size.X), Math.Max(0.4f, bounds.Size.Y), Math.Max(0.4f, bounds.Size.Z)) },
                Position = bounds.Position + bounds.Size * 0.5f,
                Disabled = !visible
            };
            body.AddChild(shape);
            container.AddChild(body);

            _objectsRoot.AddChild(container);
            _objectNodes[obj.Id] = container;
            _objectColliders[obj.Id] = body;
        }

        foreach (var light in doc.Lights)
        {
            if (!floorById.TryGetValue(light.FloorId, out var floor)) continue;
            var hiddenByFloor = _hideUpperFloors && floor.Index > activeIdx;
            var visible = light.IsVisibleInEditor && !hiddenByFloor;
            var elev = FloorDefinition.ComputeElevation(doc.Floors, floor.Index);

            var container = new Node3D
            {
                Name = $"Light_{light.Id:N}",
                Position = new Vector3(light.Position.X, elev + light.Position.Y, light.Position.Z),
                Visible = visible
            };

            container.AddChild(CreateGodotLight(light.Emission, Vector3.Zero, light.PitchDeg, light.YawDeg));

            var gizmo = new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.22f, Height = 0.44f, RadialSegments = 8, Rings = 4 },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = Color.FromHtml(light.Emission.ColorHex.Value),
                    EmissionEnabled = light.Emission.IsDefaultOn,
                    Emission = Color.FromHtml(light.Emission.ColorHex.Value),
                    EmissionEnergyMultiplier = light.Emission.IsDefaultOn ? 1.4f : 0.2f,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
                }
            };
            container.AddChild(gizmo);

            var body = new StaticBody3D { Name = "PickCollider" };
            body.SetMeta("entity_id", light.Id.ToString("D"));
            body.SetMeta("is_light", true);
            var shape = new CollisionShape3D
            {
                Shape = new SphereShape3D { Radius = 0.38f },
                Disabled = !visible
            };
            body.AddChild(shape);
            container.AddChild(body);

            _lightsRoot.AddChild(container);
            _lightNodes[light.Id] = container;
            _lightColliders[light.Id] = body;
        }

        return missingCount;
    }

    private static Light3D CreateGodotLight(LightEmissionConfig emission, Vector3 localPos, float pitchDeg, float yawDeg)
    {
        var color = Color.FromHtml(emission.ColorHex.Value);
        if (emission.Kind == SceneLightKind.Spot)
        {
            return new SpotLight3D
            {
                Position = localPos,
                RotationDegrees = new Vector3(pitchDeg, yawDeg, 0.0f),
                LightColor = color,
                LightEnergy = emission.Intensity,
                SpotRange = emission.RangeMeters,
                SpotAngle = emission.SpotAngleDeg,
                ShadowEnabled = emission.CastShadow,
                Visible = emission.IsDefaultOn
            };
        }

        return new OmniLight3D
        {
            Position = localPos,
            LightColor = color,
            LightEnergy = emission.Intensity,
            OmniRange = emission.RangeMeters,
            ShadowEnabled = emission.CastShadow,
            Visible = emission.IsDefaultOn
        };
    }

    private void RebuildSelectionOverlay()
    {
        foreach (var child in _selectionOverlay.GetChildren()) child.QueueFree();

        var wireMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.28f, 0.85f, 1.0f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
        };

        foreach (var id in _selectedObjectIds)
        {
            if (!_objectNodes.TryGetValue(id, out var node) || !node.Visible) continue;
            AddWireBoxForNode(node, wireMat);
        }

        if (_selectedLightId is not null && _lightNodes.TryGetValue(_selectedLightId.Value, out var lightNode) && lightNode.Visible)
        {
            AddWireBoxForNode(lightNode, wireMat);
        }
    }

    private void AddWireBoxForNode(Node3D node, Material mat)
    {
        var bounds = SceneAssetLoader.ComputeCombinedLocalAabb(node);
        var min = bounds.Position;
        var max = bounds.Position + bounds.Size;
        var mesh = new ImmediateMesh();
        mesh.SurfaceBegin(Mesh.PrimitiveType.Lines, mat);

        Vector3[] c =
        [
            new(min.X, min.Y, min.Z), new(max.X, min.Y, min.Z),
            new(max.X, min.Y, max.Z), new(min.X, min.Y, max.Z),
            new(min.X, max.Y, min.Z), new(max.X, max.Y, min.Z),
            new(max.X, max.Y, max.Z), new(min.X, max.Y, max.Z)
        ];
        int[] edges = [0, 1, 1, 2, 2, 3, 3, 0, 4, 5, 5, 6, 6, 7, 7, 4, 0, 4, 1, 5, 2, 6, 3, 7];
        for (var i = 0; i < edges.Length; i++) mesh.SurfaceAddVertex(c[edges[i]]);
        mesh.SurfaceEnd();

        _selectionOverlay.AddChild(new MeshInstance3D { Mesh = mesh });
    }
}
