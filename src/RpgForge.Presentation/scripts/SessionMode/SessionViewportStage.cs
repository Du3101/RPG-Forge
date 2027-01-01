using Godot;
using RpgForge.Application.Abstractions;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Scenes;
using RpgForge.Domain.Sessions;
using RpgForge.Presentation.Characters;
using RpgForge.Presentation.SceneBuilder;
using RpgForge.Presentation.Viewport;

namespace RpgForge.Presentation.SessionMode;

public partial class SessionViewportStage : Node3D
{
    private const float DragThresholdPixels = 6.0f;

    public event Action<Guid?>? TokenSelected;
    public event Action<Guid, Vec3Value>? TokenDragFinished;
    public event Action<Guid, bool>? InteractiveElementClicked;
    public event Action<IReadOnlyList<WarningCode>>? MissingReferencesDetected;

    private IAssetCatalog _catalog = null!;
    private SceneAssetLoader _loader = null!;
    private Shader _psxSurfaceShader = null!;
    private SceneCameraController _cameraController = null!;

    private WorldEnvironment _worldEnv = null!;
    private Godot.Environment _env = null!;
    private ProceduralSkyMaterial _skyMat = null!;
    private DirectionalLight3D _sunLight = null!;
    private MeshInstance3D _basePlaneMesh = null!;
    private Node3D _objectsRoot = null!;
    private Node3D _lightsRoot = null!;
    private Node3D _tokensRoot = null!;
    private Node3D _selectionRing = null!;

    private readonly Dictionary<Guid, Node3D> _objectNodes = [];
    private readonly Dictionary<Guid, StaticBody3D> _objectColliders = [];
    private readonly Dictionary<Guid, Light3D> _embeddedLights = [];
    private readonly Dictionary<Guid, Node3D> _lightNodes = [];
    private readonly Dictionary<Guid, StaticBody3D> _lightColliders = [];
    private readonly Dictionary<Guid, Light3D> _standaloneLights = [];
    private readonly Dictionary<Guid, MeshInstance3D> _lightGizmos = [];
    private readonly Dictionary<Guid, TokenVisualEntry> _tokenNodes = [];
    private readonly Dictionary<Guid, CharacterDocument> _characterCache = [];

    private SessionDocument? _session;
    private SceneDocument? _scene;
    private bool _isSceneMissing;
    private Guid _activeFloorId;
    private bool _hideUpperFloors;
    private Guid? _selectedTokenId;
    private Guid? _loadedSceneId;
    private DateTimeOffset _loadedSceneUpdatedUtc;

    private bool _rulerModeActive;
    private Vector3? _rulerStartWorld;
    private Vector3? _rulerEndWorld;
    private Vector3? _rulerHoverWorld;

    private bool _leftButtonDown;
    private Vector2 _pressScreenPos;
    private Guid? _pressedTokenId;
    private Vec3Value _dragStartTokenPos;
    private Vector3 _dragStartWorld;
    private float _dragFloorElevation;
    private bool _isDraggingToken;
    private Guid? _pressedInteractiveId;
    private bool _pressedInteractiveIsLight;

    public SceneCameraController CameraController => _cameraController;
    public float BasePlaneSizeMeters => _scene is null ? 30.0f : (int)_scene.BasePlane.SizeMeters;
    public float ActiveFloorElevation => GetActiveFloorElevation();
    public bool RulerModeActive => _rulerModeActive;

    private sealed class TokenVisualEntry
    {
        public required Node3D Container { get; init; }
        public required StaticBody3D Collider { get; init; }
        public ModularCharacterView? HumanoidView { get; init; }
        public required string VisualKey { get; init; }
        public required bool IsMissing { get; init; }
        public required float HeadHeightLocal { get; init; }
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

        _objectsRoot = new Node3D { Name = "ObjectsRoot" };
        AddChild(_objectsRoot);

        _lightsRoot = new Node3D { Name = "LightsRoot" };
        AddChild(_lightsRoot);

        _tokensRoot = new Node3D { Name = "TokensRoot" };
        AddChild(_tokensRoot);

        _selectionRing = new Node3D { Name = "SelectionRing" };
        AddChild(_selectionRing);

        _cameraController = new SceneCameraController { Name = "SceneCameraController" };
        AddChild(_cameraController);
    }

    public void SetCharacterCache(IEnumerable<CharacterDocument> characters)
    {
        _characterCache.Clear();
        foreach (var ch in characters)
        {
            _characterCache[ch.Id] = ch;
        }
    }

    public void UpsertCachedCharacter(CharacterDocument character)
    {
        _characterCache[character.Id] = character;
        if (_session is not null)
        {
            RebuildTokens(_session);
        }
    }

    public void SetRulerMode(bool active)
    {
        _rulerModeActive = active;
        _leftButtonDown = false;
        _isDraggingToken = false;
        _pressedTokenId = null;
        _pressedInteractiveId = null;
        if (!active)
        {
            ClearRuler();
        }
    }

    public void ClearRuler()
    {
        _rulerStartWorld = null;
        _rulerEndWorld = null;
        _rulerHoverWorld = null;
    }

    public bool TryGetRulerPoints(out Vector3 start, out Vector3 end)
    {
        if (_rulerStartWorld is Vector3 a)
        {
            if (_rulerEndWorld is Vector3 b)
            {
                start = a;
                end = b;
                return true;
            }

            if (_rulerHoverWorld is Vector3 h)
            {
                start = a;
                end = h;
                return true;
            }
        }

        start = Vector3.Zero;
        end = Vector3.Zero;
        return false;
    }

    public bool TryGetTokenHeadWorldPosition(Guid tokenId, out Vector3 worldPos)
    {
        if (_tokenNodes.TryGetValue(tokenId, out var entry) && entry.Container.Visible)
        {
            worldPos = entry.Container.GlobalPosition + Vector3.Up * (entry.HeadHeightLocal * entry.Container.Scale.Y);
            return true;
        }

        worldPos = Vector3.Zero;
        return false;
    }

    public void SetSelectedToken(Guid? tokenId)
    {
        _selectedTokenId = tokenId;
        UpdateSelectionRing();
    }

    public void SyncState(SessionModeState state, bool resetCamera = false)
    {
        _session = state.CurrentSession;
        _scene = state.ActiveScene;
        _isSceneMissing = state.IsActiveSceneMissing;
        _activeFloorId = state.ActiveFloorId;
        _hideUpperFloors = state.HideUpperFloors;

        if (_session is null)
        {
            ClearSceneNodes();
            ClearTokenNodes();
            _loadedSceneId = null;
            return;
        }

        var activeElev = GetActiveFloorElevation();
        _cameraController.SetActiveFloorElevation(activeElev);
        if (resetCamera)
        {
            _cameraController.ResetView(activeElev, BasePlaneSizeMeters);
        }

        var effectiveAtmosphere = _session.SceneOverrides.AtmosphereOverride
            ?? _scene?.Atmosphere
            ?? AtmosphereConfig.FromPreset(AtmospherePreset.Day);
        ApplyAtmosphere(effectiveAtmosphere);

        var needsSceneRebuild =
            (_isSceneMissing && _loadedSceneId is not null) ||
            (!_isSceneMissing && _scene is not null && (_loadedSceneId != _scene.Id || _loadedSceneUpdatedUtc != _scene.UpdatedAtUtc)) ||
            (!_isSceneMissing && _scene is not null && _objectNodes.Count != _scene.Objects.Count);

        if (needsSceneRebuild)
        {
            RebuildBasePlane();
            RebuildSceneGeometry();
        }
        else if (_loadedSceneId is null && _isSceneMissing)
        {
            RebuildBasePlane();
            ClearSceneNodes();
        }

        ApplySceneOverridesAndFloors();
        var missingWarnings = RebuildTokens(_session);
        if (_isSceneMissing)
        {
            missingWarnings.Add(WarningCode.MissingSessionBaseScene);
        }

        UpdateSelectionRing();
        MissingReferencesDetected?.Invoke(missingWarnings);
    }

    public void HandleViewportInput(InputEvent @event, Vector2 containerSize)
    {
        _cameraController.HandleViewportInput(@event);
        if (_session is null) return;

        if (@event is InputEventMouseButton mb)
        {
            var subPos = ToSubViewportPos(mb.Position, containerSize);

            if (_rulerModeActive)
            {
                if (mb.Pressed && mb.ButtonIndex == MouseButton.Right)
                {
                    ClearRuler();
                    return;
                }

                if (mb.Pressed && mb.ButtonIndex == MouseButton.Left)
                {
                    var hit = RaycastRulerPoint(subPos);
                    if (hit is Vector3 p)
                    {
                        if (_rulerStartWorld is null || _rulerEndWorld is not null)
                        {
                            _rulerStartWorld = p;
                            _rulerEndWorld = null;
                            _rulerHoverWorld = p;
                        }
                        else
                        {
                            _rulerEndWorld = p;
                        }
                    }
                }

                return;
            }

            if (mb.ButtonIndex == MouseButton.Left)
            {
                if (mb.Pressed)
                {
                    _leftButtonDown = true;
                    _pressScreenPos = mb.Position;
                    _isDraggingToken = false;
                    _pressedTokenId = null;
                    _pressedInteractiveId = null;

                    var picked = RaycastPickable(subPos);
                    if (picked is null)
                    {
                        return;
                    }

                    if (picked.Value.Kind == "token")
                    {
                        _pressedTokenId = picked.Value.Id;
                        var tok = _session.Tokens.FirstOrDefault(t => t.Id == picked.Value.Id);
                        if (tok is not null)
                        {
                            _dragStartTokenPos = tok.Position;
                            _dragFloorElevation = GetFloorElevation(tok.FloorId);
                            _dragStartWorld = RaycastFloorPlane(subPos, _dragFloorElevation)
                                ?? new Vector3(tok.Position.X, _dragFloorElevation, tok.Position.Z);
                        }
                    }
                    else if (picked.Value.Kind is "door" or "light")
                    {
                        _pressedInteractiveId = picked.Value.Id;
                        _pressedInteractiveIsLight = picked.Value.Kind == "light";
                    }
                }
                else
                {
                    if (_isDraggingToken && _pressedTokenId is Guid draggedId && _tokenNodes.TryGetValue(draggedId, out var entry))
                    {
                        var tok = _session.Tokens.FirstOrDefault(t => t.Id == draggedId);
                        var elev = tok is null ? 0.0f : GetFloorElevation(tok.FloorId);
                        var endPos = SessionToken.ClampPosition(new Vec3Value(
                            entry.Container.Position.X,
                            entry.Container.Position.Y - elev,
                            entry.Container.Position.Z));
                        if (MathF.Abs(endPos.X - _dragStartTokenPos.X) > 0.001f ||
                            MathF.Abs(endPos.Z - _dragStartTokenPos.Z) > 0.001f)
                        {
                            TokenDragFinished?.Invoke(draggedId, endPos);
                        }
                    }
                    else if (_pressedTokenId is Guid clickedTokenId)
                    {
                        _selectedTokenId = clickedTokenId;
                        UpdateSelectionRing();
                        TokenSelected?.Invoke(clickedTokenId);
                    }
                    else if (_pressedInteractiveId is Guid interId)
                    {
                        InteractiveElementClicked?.Invoke(interId, _pressedInteractiveIsLight);
                    }
                    else if (_leftButtonDown && mb.Position.DistanceTo(_pressScreenPos) < DragThresholdPixels)
                    {
                        _selectedTokenId = null;
                        UpdateSelectionRing();
                        TokenSelected?.Invoke(null);
                    }

                    _leftButtonDown = false;
                    _isDraggingToken = false;
                    _pressedTokenId = null;
                    _pressedInteractiveId = null;
                }
            }
        }
        else if (@event is InputEventMouseMotion mm)
        {
            var subPos = ToSubViewportPos(mm.Position, containerSize);
            if (_rulerModeActive && _rulerStartWorld is not null && _rulerEndWorld is null)
            {
                _rulerHoverWorld = RaycastRulerPoint(subPos);
                return;
            }

            if (_leftButtonDown && _pressedTokenId is Guid tokId && _tokenNodes.TryGetValue(tokId, out var entry))
            {
                if (!_isDraggingToken && mm.Position.DistanceTo(_pressScreenPos) >= DragThresholdPixels)
                {
                    _isDraggingToken = true;
                    _selectedTokenId = tokId;
                    TokenSelected?.Invoke(tokId);
                }

                if (_isDraggingToken)
                {
                    var hit = RaycastFloorPlane(subPos, _dragFloorElevation);
                    if (hit is not Vector3 p) return;

                    var delta = p - _dragStartWorld;
                    var rawX = _dragStartTokenPos.X + delta.X;
                    var rawZ = _dragStartTokenPos.Z + delta.Z;
                    if (_session.TacticalGrid.SnapTokensToGrid)
                    {
                        rawX = _session.TacticalGrid.SnapToCellCenter(rawX);
                        rawZ = _session.TacticalGrid.SnapToCellCenter(rawZ);
                    }

                    var tok = _session.Tokens.FirstOrDefault(t => t.Id == tokId);
                    var elev = tok is null ? 0.0f : GetFloorElevation(tok.FloorId);
                    var clamped = SessionToken.ClampPosition(new Vec3Value(rawX, _dragStartTokenPos.Y, rawZ));
                    entry.Container.Position = new Vector3(clamped.X, elev + clamped.Y, clamped.Z);
                    UpdateSelectionRing();
                }
            }
        }
    }

    private void RebuildBasePlane()
    {
        var size = BasePlaneSizeMeters;
        _basePlaneMesh.Mesh = new PlaneMesh { Size = new Vector2(size, size) };
        var surface = _scene?.BasePlane.Surface ?? BasePlaneSurface.NeutralGrid;
        var color = surface switch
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

    private void RebuildSceneGeometry()
    {
        ClearSceneNodes();
        if (_scene is null)
        {
            _loadedSceneId = null;
            return;
        }

        _loadedSceneId = _scene.Id;
        _loadedSceneUpdatedUtc = _scene.UpdatedAtUtc;
        var floorById = _scene.Floors.ToDictionary(f => f.Id);

        foreach (var obj in _scene.Objects)
        {
            if (!floorById.TryGetValue(obj.FloorId, out var floor)) continue;
            var elev = FloorDefinition.ComputeElevation(_scene.Floors, floor.Index);
            var (visual, _, def) = _loader.InstantiateSceneObject(obj);

            var container = new Node3D
            {
                Name = $"Obj_{obj.Id:N}",
                Position = new Vector3(obj.Transform.Position.X, elev + obj.Transform.Position.Y, obj.Transform.Position.Z),
                RotationDegrees = new Vector3(0.0f, obj.Transform.RotationYDeg, 0.0f),
                Scale = Vector3.One * obj.Transform.Scale
            };
            container.AddChild(visual);

            if (obj.LightEmission is not null)
            {
                var offsetY = def?.DefaultLight?.OffsetY ?? LightEmissionDefaults.DefaultOffsetY;
                var lightNode = CreateGodotLight(obj.LightEmission, new Vector3(0.0f, offsetY, 0.0f), -45.0f, 0.0f);
                container.AddChild(lightNode);
                _embeddedLights[obj.Id] = lightNode;
            }

            var isDoor = obj.InteractiveState?.DefaultDoorOpen is not null;
            var isLightFixture = obj.LightEmission is not null || obj.InteractiveState?.DefaultLightOn is not null;
            if (isDoor || isLightFixture)
            {
                var bounds = SceneAssetLoader.ComputeCombinedLocalAabb(visual);
                var body = new StaticBody3D { Name = "InteractCollider" };
                body.SetMeta("pick_kind", isDoor ? "door" : "light");
                body.SetMeta("entity_id", obj.Id.ToString("D"));
                body.AddChild(new CollisionShape3D
                {
                    Shape = new BoxShape3D
                    {
                        Size = new Vector3(
                            Math.Max(0.5f, bounds.Size.X),
                            Math.Max(0.6f, bounds.Size.Y),
                            Math.Max(0.5f, bounds.Size.Z))
                    },
                    Position = bounds.Position + bounds.Size * 0.5f
                });
                container.AddChild(body);
                _objectColliders[obj.Id] = body;
            }

            _objectsRoot.AddChild(container);
            _objectNodes[obj.Id] = container;
        }

        foreach (var light in _scene.Lights)
        {
            if (!floorById.TryGetValue(light.FloorId, out var floor)) continue;
            var elev = FloorDefinition.ComputeElevation(_scene.Floors, floor.Index);

            var container = new Node3D
            {
                Name = $"Light_{light.Id:N}",
                Position = new Vector3(light.Position.X, elev + light.Position.Y, light.Position.Z)
            };

            var lightNode = CreateGodotLight(light.Emission, Vector3.Zero, light.PitchDeg, light.YawDeg);
            container.AddChild(lightNode);
            _standaloneLights[light.Id] = lightNode;

            var gizmoMat = new StandardMaterial3D
            {
                AlbedoColor = Color.FromHtml(light.Emission.ColorHex.Value),
                EmissionEnabled = light.Emission.IsDefaultOn,
                Emission = Color.FromHtml(light.Emission.ColorHex.Value),
                EmissionEnergyMultiplier = 1.4f,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            };
            var gizmo = new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 0.20f, Height = 0.40f, RadialSegments = 8, Rings = 4 },
                MaterialOverride = gizmoMat
            };
            container.AddChild(gizmo);
            _lightGizmos[light.Id] = gizmo;

            var body = new StaticBody3D { Name = "InteractCollider" };
            body.SetMeta("pick_kind", "light");
            body.SetMeta("entity_id", light.Id.ToString("D"));
            body.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.40f } });
            container.AddChild(body);
            _lightColliders[light.Id] = body;

            _lightsRoot.AddChild(container);
            _lightNodes[light.Id] = container;
        }
    }

    private void ApplySceneOverridesAndFloors()
    {
        if (_scene is null || _session is null) return;

        var ov = _session.SceneOverrides;
        var activeIdx = GetActiveFloorIndex();
        var floorById = _scene.Floors.ToDictionary(f => f.Id);

        foreach (var obj in _scene.Objects)
        {
            if (!_objectNodes.TryGetValue(obj.Id, out var node)) continue;
            if (!floorById.TryGetValue(obj.FloorId, out var floor)) continue;

            var hiddenByFloor = _hideUpperFloors && floor.Index > activeIdx;
            var hiddenRoof = _hideUpperFloors && floor.Index >= activeIdx && _loader.IsRoofObject(obj);
            var hiddenByObj = ov.HiddenObjectIds.Contains(obj.Id);
            var hiddenByGrp = obj.GroupId is Guid gid && ov.HiddenGroupIds.Contains(gid);
            var visible = obj.IsVisibleInEditor && !hiddenByFloor && !hiddenRoof && !hiddenByObj && !hiddenByGrp;
            node.Visible = visible;

            if (_objectColliders.TryGetValue(obj.Id, out var col))
            {
                SetColliderDisabled(col, !visible);
            }

            if (obj.InteractiveState?.DefaultDoorOpen is bool defaultOpen)
            {
                var open = ov.DoorStates.TryGetValue(obj.Id, out var overOpen) ? overOpen : defaultOpen;
                SceneAssetLoader.ApplyDoorPreviewRotation(node, open);
            }

            if (_embeddedLights.TryGetValue(obj.Id, out var lightNode))
            {
                var defaultOn = obj.InteractiveState?.DefaultLightOn ?? obj.LightEmission?.IsDefaultOn ?? true;
                var isOn = ov.LightStates.TryGetValue(obj.Id, out var overOn) ? overOn : defaultOn;
                lightNode.Visible = visible && isOn;
            }
        }

        foreach (var light in _scene.Lights)
        {
            if (!_lightNodes.TryGetValue(light.Id, out var node)) continue;
            if (!floorById.TryGetValue(light.FloorId, out var floor)) continue;

            var hiddenByFloor = _hideUpperFloors && floor.Index > activeIdx;
            var visible = light.IsVisibleInEditor && !hiddenByFloor;
            node.Visible = visible;

            var isOn = ov.LightStates.TryGetValue(light.Id, out var overOn) ? overOn : light.Emission.IsDefaultOn;
            if (_standaloneLights.TryGetValue(light.Id, out var lnode))
            {
                lnode.Visible = visible && isOn;
            }

            if (_lightGizmos.TryGetValue(light.Id, out var gizmo) && gizmo.MaterialOverride is StandardMaterial3D mat)
            {
                mat.EmissionEnabled = isOn;
                mat.EmissionEnergyMultiplier = isOn ? 1.4f : 0.15f;
            }

            if (_lightColliders.TryGetValue(light.Id, out var col))
            {
                SetColliderDisabled(col, !visible);
            }
        }
    }

    private List<WarningCode> RebuildTokens(SessionDocument session)
    {
        var missingWarnings = new List<WarningCode>();
        var keepIds = session.Tokens.Select(t => t.Id).ToHashSet();

        foreach (var staleId in _tokenNodes.Keys.Where(id => !keepIds.Contains(id)).ToArray())
        {
            _tokenNodes[staleId].Container.QueueFree();
            _tokenNodes.Remove(staleId);
        }

        var activeIdx = GetActiveFloorIndex();
        var floorIdxById = _scene?.Floors.ToDictionary(f => f.Id, f => f.Index);

        foreach (var token in session.Tokens)
        {
            var desiredKey = BuildTokenVisualKey(token);
            if (!_tokenNodes.TryGetValue(token.Id, out var entry) || entry.VisualKey != desiredKey)
            {
                if (entry is not null)
                {
                    entry.Container.QueueFree();
                }

                entry = CreateTokenVisual(token, desiredKey);
                _tokensRoot.AddChild(entry.Container);
                _tokenNodes[token.Id] = entry;
            }

            if (entry.IsMissing)
            {
                var warn = token.SourceKind == SessionTokenSourceKind.ProjectCharacter
                    ? WarningCode.MissingSessionCharacterReference
                    : WarningCode.MissingSessionCreatureReference;
                if (!missingWarnings.Contains(warn))
                {
                    missingWarnings.Add(warn);
                }
            }

            var elev = GetFloorElevation(token.FloorId);
            var hiddenByFloor = _hideUpperFloors && floorIdxById is not null &&
                floorIdxById.TryGetValue(token.FloorId, out var fIdx) && fIdx > activeIdx;
            var visible = token.IsVisible && !hiddenByFloor;

            entry.Container.Position = new Vector3(token.Position.X, elev + token.Position.Y, token.Position.Z);
            entry.Container.RotationDegrees = new Vector3(0.0f, token.RotationYDeg, 0.0f);
            entry.Container.Scale = Vector3.One * token.Scale;
            entry.Container.Visible = visible;
            SetColliderDisabled(entry.Collider, !visible);

            if (entry.HumanoidView is not null &&
                token.SourceKind == SessionTokenSourceKind.ProjectCharacter &&
                Guid.TryParse(token.SourceId, out var cid) &&
                _characterCache.TryGetValue(cid, out var ch))
            {
                entry.HumanoidView.ApplyAppearance(ch.Appearance, token.Pose);
            }
        }

        return missingWarnings;
    }

    private TokenVisualEntry CreateTokenVisual(SessionToken token, string visualKey)
    {
        var container = new Node3D { Name = $"Token_{token.Id:N}" };
        ModularCharacterView? humanoidView = null;
        var isMissing = false;
        var headHeight = 2.05f;

        if (token.SourceKind == SessionTokenSourceKind.ProjectCharacter)
        {
            if (Guid.TryParse(token.SourceId, out var charId) && _characterCache.TryGetValue(charId, out var character))
            {
                humanoidView = new ModularCharacterView { Name = "HumanoidRig" };
                container.AddChild(humanoidView);
                humanoidView.Initialize(_catalog, AppBootstrap.CorePackResourceRoot);
                humanoidView.ApplyPsxShader(_psxSurfaceShader);
                humanoidView.ApplyAppearance(character.Appearance, token.Pose);
                headHeight = 1.95f * character.Appearance.HeightScale;
            }
            else
            {
                container.AddChild(SceneAssetLoader.CreateMissingAssetMarker(token.Id));
                isMissing = true;
                headHeight = 1.35f;
            }
        }
        else
        {
            Color? tint = token.TintColorHex is null ? null : Color.FromHtml(token.TintColorHex.Value);
            var (node, missing) = _loader.InstantiateCreatureToken(
                token.Id,
                token.SourceId,
                token.SourceKind == SessionTokenSourceKind.ImportedCreature,
                tint);
            container.AddChild(node);
            isMissing = missing;
            var aabb = SceneAssetLoader.ComputeCombinedLocalAabb(node);
            headHeight = Math.Max(1.2f, aabb.Position.Y + aabb.Size.Y + 0.25f);
        }

        var collider = new StaticBody3D { Name = "TokenCollider" };
        collider.SetMeta("pick_kind", "token");
        collider.SetMeta("entity_id", token.Id.ToString("D"));
        collider.AddChild(new CollisionShape3D
        {
            Shape = new CapsuleShape3D { Radius = 0.42f, Height = Math.Max(1.1f, headHeight * 0.85f) },
            Position = new Vector3(0.0f, Math.Max(0.55f, headHeight * 0.45f), 0.0f)
        });
        container.AddChild(collider);

        return new TokenVisualEntry
        {
            Container = container,
            Collider = collider,
            HumanoidView = humanoidView,
            VisualKey = visualKey,
            IsMissing = isMissing,
            HeadHeightLocal = headHeight
        };
    }

    private string BuildTokenVisualKey(SessionToken token)
    {
        if (token.SourceKind == SessionTokenSourceKind.ProjectCharacter)
        {
            if (Guid.TryParse(token.SourceId, out var cid) && _characterCache.TryGetValue(cid, out var ch))
            {
                return $"char:{cid:N}:{ch.UpdatedAtUtc.Ticks}";
            }

            return $"char_missing:{token.SourceId}";
        }

        return $"creature:{token.SourceKind}:{token.SourceId}:{token.TintColorHex?.Value ?? "none"}";
    }

    private void UpdateSelectionRing()
    {
        foreach (var child in _selectionRing.GetChildren())
        {
            child.QueueFree();
        }

        if (_selectedTokenId is not Guid tid || !_tokenNodes.TryGetValue(tid, out var entry) || !entry.Container.Visible)
        {
            return;
        }

        var radius = MathF.Max(0.55f, 0.55f * entry.Container.Scale.X);
        var ring = new MeshInstance3D
        {
            Position = entry.Container.Position + Vector3.Up * 0.04f,
            Mesh = new TorusMesh { InnerRadius = radius - 0.07f, OuterRadius = radius, Rings = 24, RingSegments = 6 },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.32f, 0.88f, 1.0f),
                EmissionEnabled = true,
                Emission = new Color(0.32f, 0.88f, 1.0f),
                EmissionEnergyMultiplier = 1.2f,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            }
        };
        _selectionRing.AddChild(ring);
    }

    private void ClearSceneNodes()
    {
        foreach (var child in _objectsRoot.GetChildren()) child.QueueFree();
        foreach (var child in _lightsRoot.GetChildren()) child.QueueFree();
        _objectNodes.Clear();
        _objectColliders.Clear();
        _embeddedLights.Clear();
        _lightNodes.Clear();
        _lightColliders.Clear();
        _standaloneLights.Clear();
        _lightGizmos.Clear();
    }

    private void ClearTokenNodes()
    {
        foreach (var child in _tokensRoot.GetChildren()) child.QueueFree();
        foreach (var child in _selectionRing.GetChildren()) child.QueueFree();
        _tokenNodes.Clear();
    }

    private static void SetColliderDisabled(StaticBody3D body, bool disabled)
    {
        foreach (var child in body.GetChildren())
        {
            if (child is CollisionShape3D shape)
            {
                shape.Disabled = disabled;
            }
        }
    }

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

    private Vector2 ToSubViewportPos(Vector2 containerPos, Vector2 containerSize)
    {
        var vpSize = _cameraController.Camera.GetViewport().GetVisibleRect().Size;
        if (containerSize.X <= 0.0f || containerSize.Y <= 0.0f) return containerPos;
        return new Vector2(containerPos.X * (vpSize.X / containerSize.X), containerPos.Y * (vpSize.Y / containerSize.Y));
    }

    private Vector3? RaycastActiveFloorPlane(Vector2 screenPos) =>
        RaycastFloorPlane(screenPos, ActiveFloorElevation);

    private Vector3? RaycastFloorPlane(Vector2 screenPos, float elevationY)
    {
        var cam = _cameraController.Camera;
        var origin = cam.ProjectRayOrigin(screenPos);
        var dir = cam.ProjectRayNormal(screenPos);
        var plane = new Plane(Vector3.Up, elevationY);
        return plane.IntersectsRay(origin, dir);
    }

    private Vector3? RaycastRulerPoint(Vector2 screenPos)
    {
        var spaceState = GetWorld3D().DirectSpaceState;
        var cam = _cameraController.Camera;
        var origin = cam.ProjectRayOrigin(screenPos);
        var target = origin + cam.ProjectRayNormal(screenPos) * 200.0f;
        var query = PhysicsRayQueryParameters3D.Create(origin, target);
        var result = spaceState.IntersectRay(query);
        if (result.Count > 0 && result.TryGetValue("position", out var posVar))
        {
            return posVar.AsVector3();
        }

        return RaycastActiveFloorPlane(screenPos);
    }

    private (Guid Id, string Kind)? RaycastPickable(Vector2 screenPos)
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

        if (colVar.Obj is StaticBody3D body && body.HasMeta("entity_id") && body.HasMeta("pick_kind"))
        {
            var idStr = body.GetMeta("entity_id").AsString();
            var kind = body.GetMeta("pick_kind").AsString();
            if (Guid.TryParse(idStr, out var id))
            {
                return (id, kind);
            }
        }

        return null;
    }

    private float GetFloorElevation(Guid floorId) =>
        _scene is null ? 0.0f : _scene.GetFloorElevation(floorId);

    private float GetActiveFloorElevation() =>
        GetFloorElevation(_activeFloorId);

    private int GetActiveFloorIndex() =>
        _scene?.Floors.FirstOrDefault(f => f.Id == _activeFloorId)?.Index ?? 0;
}
