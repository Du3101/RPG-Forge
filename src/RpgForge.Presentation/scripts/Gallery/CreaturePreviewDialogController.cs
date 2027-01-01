using Godot;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Projects;
using RpgForge.Domain.Scenes;
using RpgForge.Presentation.Localization;
using RpgForge.Presentation.SceneBuilder;
using RpgForge.Presentation.Viewport;

namespace RpgForge.Presentation.Gallery;

public partial class CreaturePreviewDialogController : Window
{
    private const string PsxSurfaceShaderPath = "res://shaders/psx_surface.gdshader";

    private SubViewportContainer _viewportContainer = null!;
    private ColorRect _postOverlay = null!;
    private Node3D _previewStage = null!;
    private Node3D _modelAnchor = null!;
    private OrbitCameraController _orbitCamera = null!;
    private Label _creatureSelectLabel = null!;
    private OptionButton _creatureSelectOption = null!;
    private Label _nameLabel = null!;
    private Label _inspectionOnlyLabel = null!;
    private Label _tagsLabel = null!;
    private Label _dimensionsLabel = null!;
    private Label _licenseLabel = null!;
    private Label _authorLabel = null!;
    private Label _profileLabel = null!;
    private OptionButton _profileOption = null!;
    private Label _scaleRefHintLabel = null!;
    private Button _resetViewButton = null!;
    private Button _closeButton = null!;

    private AppServices? _services;
    private SceneAssetLoader? _loader;
    private Shader? _psxSurfaceShader;
    private bool _stageBuilt;
    private bool _isBindingSelector;
    private VisualProfile _currentProfile = VisualProfile.Clean;
    private readonly List<(string Id, bool IsImport)> _selectorEntries = [];

    public override void _Ready()
    {
        _viewportContainer = GetNode<SubViewportContainer>("%PreviewViewportContainer");
        _postOverlay = GetNode<ColorRect>("%PostOverlay");
        _previewStage = GetNode<Node3D>("%PreviewStage");
        _modelAnchor = GetNode<Node3D>("%ModelAnchor");
        _orbitCamera = GetNode<OrbitCameraController>("%PreviewOrbitCamera");
        _creatureSelectLabel = GetNode<Label>("%CreatureSelectLabel");
        _creatureSelectOption = GetNode<OptionButton>("%CreatureSelectOption");
        _nameLabel = GetNode<Label>("%NameLabel");
        _inspectionOnlyLabel = GetNode<Label>("%InspectionOnlyLabel");
        _tagsLabel = GetNode<Label>("%TagsLabel");
        _dimensionsLabel = GetNode<Label>("%DimensionsLabel");
        _licenseLabel = GetNode<Label>("%LicenseLabel");
        _authorLabel = GetNode<Label>("%AuthorLabel");
        _profileLabel = GetNode<Label>("%ProfileLabel");
        _profileOption = GetNode<OptionButton>("%ProfileOption");
        _scaleRefHintLabel = GetNode<Label>("%ScaleRefHintLabel");
        _resetViewButton = GetNode<Button>("%ResetViewButton");
        _closeButton = GetNode<Button>("%CloseButton");

        Title = Tr("creature_preview.title");
        _creatureSelectLabel.Text = Tr("creature_preview.selector_label");
        _inspectionOnlyLabel.Text = Tr("creature_preview.inspection_only");
        _profileLabel.Text = Tr("workspace.section_visual_profile");
        _scaleRefHintLabel.Text = Tr("creature_preview.scale_ref_hint");
        _resetViewButton.Text = Tr("workspace.reset_camera");
        _closeButton.Text = Tr("home.close_button");

        _creatureSelectOption.ItemSelected += OnCreatureSelectorChanged;

        _profileOption.Clear();
        _profileOption.AddItem(Tr("visual_profile.clean"), (int)VisualProfile.Clean);
        _profileOption.AddItem(Tr("visual_profile.psx_soft"), (int)VisualProfile.PsxSoft);
        _profileOption.AddItem(Tr("visual_profile.psx_classic"), (int)VisualProfile.PsxClassic);
        _profileOption.ItemSelected += idx =>
        {
            _currentProfile = (VisualProfile)_profileOption.GetItemId((int)idx);
            PsxVisualHelper.ApplyProfile(_viewportContainer, _postOverlay, _currentProfile);
        };

        _viewportContainer.GuiInput += @event => _orbitCamera.HandleViewportInput(@event);
        _resetViewButton.Pressed += () => _orbitCamera.ResetView();
        _closeButton.Pressed += Hide;
        CloseRequested += Hide;

        BuildPreviewEnvironment();
    }

    public void Initialize(AppServices services)
    {
        _services = services;
        _psxSurfaceShader ??= ResourceLoader.Load<Shader>(PsxSurfaceShaderPath);
        if (services.AssetCatalog is not null)
        {
            _loader = new SceneAssetLoader(
                services.AssetCatalog,
                _psxSurfaceShader,
                services.ProjectImports,
                services.ImportRepository,
                () => services.Workspace.CurrentState.ProjectDirectory);
        }
    }

    public void OpenInternalCreature(AssetDefinition creature, VisualProfile initialProfile)
    {
        if (_loader is null) return;
        PopulateSelector(creature.Id, currentIsImport: false);
        DisplayInternalCreature(creature);
        ApplyProfileAndShow(initialProfile);
    }

    public void OpenImportedCreature(ImportedAssetDefinition imported, SceneAssetLoader loader, VisualProfile initialProfile)
    {
        _loader = loader;
        PopulateSelector(imported.Id.ToString("D"), currentIsImport: true);
        DisplayImportedCreature(imported, loader);
        ApplyProfileAndShow(initialProfile);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (Visible && @event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == Key.Escape)
            {
                Hide();
                GetViewport().SetInputAsHandled();
            }
            else if (key.Keycode == Key.R)
            {
                _orbitCamera.ResetView();
                GetViewport().SetInputAsHandled();
            }
        }
    }

    private void OnCreatureSelectorChanged(long index)
    {
        if (_isBindingSelector || _services is null || _loader is null) return;
        if (index < 0 || index >= _selectorEntries.Count) return;

        var (id, isImport) = _selectorEntries[(int)index];
        if (!isImport)
        {
            var creature = _services.AssetCatalog?.FindById(id);
            if (creature is not null)
            {
                DisplayInternalCreature(creature);
                _orbitCamera.ResetView();
            }
        }
        else if (Guid.TryParse(id, out var impId))
        {
            var imported = _services.ProjectImports.CurrentItems.FirstOrDefault(i => i.Id == impId);
            if (imported is not null)
            {
                DisplayImportedCreature(imported, _loader);
                _orbitCamera.ResetView();
            }
        }
    }

    private void PopulateSelector(string currentId, bool currentIsImport)
    {
        _isBindingSelector = true;
        try
        {
            _creatureSelectOption.Clear();
            _selectorEntries.Clear();
            var selectedIdx = 0;

            if (_services?.AssetCatalog is not null)
            {
                foreach (var c in _services.AssetCatalog.GetCreatures())
                {
                    var idx = _selectorEntries.Count;
                    _selectorEntries.Add((c.Id, false));
                    _creatureSelectOption.AddItem(Tr(c.DisplayNameKey), idx);
                    if (!currentIsImport && string.Equals(c.Id, currentId, StringComparison.Ordinal))
                    {
                        selectedIdx = idx;
                    }
                }
            }

            if (_services is not null)
            {
                var importedBadge = Tr("catalog.origin_imported");
                foreach (var imp in _services.ProjectImports.CurrentItems.Where(i => i.Classification == ImportedAssetClassification.ReadyCreature))
                {
                    var idStr = imp.Id.ToString("D");
                    var idx = _selectorEntries.Count;
                    _selectorEntries.Add((idStr, true));
                    _creatureSelectOption.AddItem($"{imp.Name} ({importedBadge})", idx);
                    if (currentIsImport && string.Equals(idStr, currentId, StringComparison.OrdinalIgnoreCase))
                    {
                        selectedIdx = idx;
                    }
                }
            }

            if (_creatureSelectOption.ItemCount > 0)
            {
                _creatureSelectOption.Selected = selectedIdx;
            }
        }
        finally
        {
            _isBindingSelector = false;
        }
    }

    private void DisplayInternalCreature(AssetDefinition creature)
    {
        if (_loader is null) return;
        ClearModel();
        var model = _loader.InstantiateCreaturePreview(creature.Id, isProjectImport: false);
        if (model is not null)
        {
            _modelAnchor.AddChild(model);
        }

        _nameLabel.Text = Tr(creature.DisplayNameKey);
        _tagsLabel.Text = string.Format(
            Tr("creature_preview.tags"),
            SettingTagLocalizer.FormatTags(creature.SettingTags, key => Tr(key), ", "));
        if (creature.Footprint is not null)
        {
            _dimensionsLabel.Text = string.Format(
                Tr("creature_preview.dimensions"),
                creature.Footprint.WidthX,
                creature.Footprint.HeightY,
                creature.Footprint.DepthZ);
        }
        else
        {
            _dimensionsLabel.Text = string.Empty;
        }

        _licenseLabel.Text = string.Format(Tr("creature_preview.license"), creature.License);
        _authorLabel.Text = string.Format(Tr("creature_preview.author"), creature.Author);
    }

    private void DisplayImportedCreature(ImportedAssetDefinition imported, SceneAssetLoader loader)
    {
        ClearModel();
        var model = loader.InstantiateCreaturePreview(imported.Id.ToString("D"), isProjectImport: true);
        if (model is not null)
        {
            _modelAnchor.AddChild(model);
        }

        _nameLabel.Text = imported.Name;
        _tagsLabel.Text = string.Format(
            Tr("creature_preview.tags"),
            SettingTagLocalizer.FormatTags(imported.SettingTags, key => Tr(key), ", "));
        _dimensionsLabel.Text = string.Format(Tr("creature_preview.tris_info"), imported.TriangleCount, imported.TextureCount);
        _licenseLabel.Text = string.Format(Tr("creature_preview.source_format"), imported.SourceFormat.ToUpperInvariant());
        _authorLabel.Text = string.Empty;
    }

    private void ApplyProfileAndShow(VisualProfile profile)
    {
        _currentProfile = profile;
        for (var i = 0; i < _profileOption.ItemCount; i++)
        {
            if (_profileOption.GetItemId(i) == (int)profile)
            {
                _profileOption.Selected = i;
                break;
            }
        }

        PsxVisualHelper.ApplyProfile(_viewportContainer, _postOverlay, profile);
        _orbitCamera.ResetView();
        PopupCentered();
    }

    private void ClearModel()
    {
        foreach (var child in _modelAnchor.GetChildren())
        {
            child.QueueFree();
        }
    }

    private void BuildPreviewEnvironment()
    {
        if (_stageBuilt) return;
        _stageBuilt = true;

        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(0.11f, 0.13f, 0.17f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.75f, 0.80f, 0.90f),
            AmbientLightEnergy = 0.65f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic
        };
        _previewStage.AddChild(new WorldEnvironment { Environment = env });

        _previewStage.AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-42.0f, 35.0f, 0.0f),
            LightEnergy = 1.4f,
            ShadowEnabled = true
        });

        var floor = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 2.6f, BottomRadius = 2.6f, Height = 0.08f, RadialSegments = 16 },
            Position = new Vector3(0.0f, -0.04f, 0.0f),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.20f, 0.23f, 0.28f), Roughness = 0.92f }
        };
        _previewStage.AddChild(floor);

        // 1.0 m scale reference column beside the creature.
        var scaleRef = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.12f, 1.0f, 0.12f) },
            Position = new Vector3(1.15f, 0.5f, 0.0f),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.35f, 0.78f, 0.55f), Roughness = 0.75f }
        };
        _previewStage.AddChild(scaleRef);
    }
}
