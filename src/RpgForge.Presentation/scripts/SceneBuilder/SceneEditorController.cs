using Godot;
using RpgForge.Application.Abstractions;
using RpgForge.Application.Commands;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using RpgForge.Domain.Scenes;
using RpgForge.Presentation.Gallery;
using RpgForge.Presentation.Localization;
using RpgForge.Presentation.Viewport;

namespace RpgForge.Presentation.SceneBuilder;

public partial class SceneEditorController : Control
{
    public event Action? RequestBackGallery;

    private const string PsxSurfaceShaderPath = "res://shaders/psx_surface.gdshader";

    private static readonly float[] PositionSteps = [0.25f, 0.5f, 1.0f, 2.0f];
    private static readonly float[] AngleSteps = [15.0f, 45.0f, 90.0f];

    private AppServices? _services;
    private SceneAssetLoader? _assetLoader;
    private SceneViewportStage _stage = null!;
    private Shader _psxSurfaceShader = null!;
    private bool _isBindingUi;
    private bool _needsCameraReset;
    private double _toastRemaining;
    private int _missingAssetsCount;
    private AppWarning? _favoritesWarning;
    private bool _isImporting;
    private Guid? _pendingDeleteFloorId;

    private bool _gridSnapEnabled = true;
    private float _gridStepMeters = 1.0f;
    private float _angleStepDeg = 90.0f;

    // Placement selection
    private string? _pendingAssetId;
    private SceneAssetSource _pendingAssetSource = SceneAssetSource.InternalCatalog;
    private AssetFootprint? _pendingAssetFootprint;

    // Selection synced from stage
    private readonly List<Guid> _selectedObjectIds = [];
    private Guid? _selectedLightId;

    // Top bar controls
    private Button _backButton = null!;
    private LineEdit _sceneNameEdit = null!;
    private Button _undoButton = null!;
    private Button _redoButton = null!;
    private CheckButton _gridSnapToggle = null!;
    private OptionButton _gridStepOption = null!;
    private OptionButton _angleStepOption = null!;
    private Button _cameraToggleButton = null!;
    private Button _resetCameraButton = null!;
    private Label _statusBadgeLabel = null!;
    private Button _saveButton = null!;

    // Feedback
    private PanelContainer _warningBanner = null!;
    private Label _warningLabel = null!;
    private Button _dismissWarningButton = null!;
    private PanelContainer _toastBanner = null!;
    private Label _toastLabel = null!;
    private ConfirmationDialog _deleteFloorDialog = null!;
    private AcceptDialog _errorDialog = null!;

    // Containers
    private TabContainer _leftTabs = null!;
    private VBoxContainer _catalogContent = null!;
    private VBoxContainer _floorsContent = null!;
    private VBoxContainer _envContent = null!;
    private VBoxContainer _inspectorContent = null!;
    private SubViewportContainer _viewportContainer = null!;
    private SubViewport _subViewport = null!;
    private ColorRect _postOverlay = null!;
    private SceneGridOverlay _gridOverlay = null!;

    // Catalog controls
    private LineEdit _catalogSearchEdit = null!;
    private OptionButton _catalogSlotOption = null!;
    private readonly HashSet<string> _catalogSelectedTags = new(StringComparer.OrdinalIgnoreCase);
    private CheckButton _catalogFavoritesOnlyToggle = null!;
    private CheckButton _catalogImportedOnlyToggle = null!;
    private Button _inspectCreaturesButton = null!;
    private Button _importModelButton = null!;
    private CreaturePreviewDialogController? _creaturePreviewDialog;
    private ImportModelDialogHelper _importDialogHelper = null!;
    private HashSet<string> _favoriteAssetIds = new(StringComparer.Ordinal);
    private Label _placementStatusLabel = null!;
    private Button _cancelPlacementButton = null!;
    private GridContainer _catalogGrid = null!;

    // Floor controls
    private CheckButton _hideUpperFloorsToggle = null!;
    private LineEdit _newFloorNameEdit = null!;
    private SpinBox _newFloorHeightSpin = null!;
    private Button _addFloorButton = null!;
    private LineEdit _activeFloorNameEdit = null!;
    private SpinBox _activeFloorHeightSpin = null!;
    private Button _deleteFloorButton = null!;
    private VBoxContainer _floorsListBox = null!;
    private VBoxContainer _floorItemsBox = null!;
    private Button _showAllHiddenButton = null!;

    // Environment & Lighting controls
    private OptionButton _basePlaneSizeOption = null!;
    private OptionButton _basePlaneSurfaceOption = null!;
    private OptionButton _visualProfileOption = null!;
    private OptionButton _atmospherePresetOption = null!;
    private SpinBox _sunEnergySpin = null!;
    private SpinBox _sunPitchSpin = null!;
    private SpinBox _sunYawSpin = null!;
    private ColorPickerButton _sunColorPicker = null!;
    private SpinBox _ambientEnergySpin = null!;
    private ColorPickerButton _ambientColorPicker = null!;
    private CheckButton _fogEnabledToggle = null!;
    private SpinBox _fogDensitySpin = null!;
    private ColorPickerButton _fogColorPicker = null!;
    private Label _lightingBudgetLabel = null!;
    private Button _addPointLightButton = null!;
    private Button _addSpotLightButton = null!;
    private VBoxContainer _freeLightsListBox = null!;

    // Inspector dynamic refs for flushing edits
    private LineEdit? _inspectorLabelEdit;
    private SpinBox? _inspectorPosX;
    private SpinBox? _inspectorPosY;
    private SpinBox? _inspectorPosZ;
    private SpinBox? _inspectorRotY;
    private SpinBox? _inspectorScale;
    private SpinBox? _inspectorPitch;
    private SpinBox? _inspectorYaw;
    private SpinBox? _inspectorLightIntensity;
    private SpinBox? _inspectorLightRange;
    private SpinBox? _inspectorSpotAngle;
    private SpinBox? _fixtureIntensitySpin;
    private SpinBox? _fixtureRangeSpin;

    public bool HasUnsavedChanges => _services?.SceneEditor.CurrentState.IsDirty ?? false;

    public override void _Ready()
    {
        _backButton = GetNode<Button>("%BackGalleryButton");
        _sceneNameEdit = GetNode<LineEdit>("%SceneNameEdit");
        _undoButton = GetNode<Button>("%UndoButton");
        _redoButton = GetNode<Button>("%RedoButton");
        _gridSnapToggle = GetNode<CheckButton>("%GridSnapToggle");
        _gridStepOption = GetNode<OptionButton>("%GridStepOption");
        _angleStepOption = GetNode<OptionButton>("%AngleStepOption");
        _cameraToggleButton = GetNode<Button>("%CameraToggleButton");
        _resetCameraButton = GetNode<Button>("%ResetCameraButton");
        _statusBadgeLabel = GetNode<Label>("%StatusBadgeLabel");
        _saveButton = GetNode<Button>("%SaveButton");

        _warningBanner = GetNode<PanelContainer>("%WarningBanner");
        _warningLabel = GetNode<Label>("%WarningLabel");
        _dismissWarningButton = GetNode<Button>("%DismissWarningButton");
        _toastBanner = GetNode<PanelContainer>("%ToastBanner");
        _toastLabel = GetNode<Label>("%ToastLabel");
        _deleteFloorDialog = GetNode<ConfirmationDialog>("%DeleteFloorConfirmDialog");
        _errorDialog = GetNode<AcceptDialog>("%ErrorDialog");

        _leftTabs = GetNode<TabContainer>("%LeftTabs");
        _catalogContent = GetNode<VBoxContainer>("%CatalogContent");
        _floorsContent = GetNode<VBoxContainer>("%FloorsContent");
        _envContent = GetNode<VBoxContainer>("%EnvironmentContent");
        _inspectorContent = GetNode<VBoxContainer>("%InspectorContent");
        _viewportContainer = GetNode<SubViewportContainer>("%ViewportContainer");
        _subViewport = GetNode<SubViewport>("%SceneSubViewport");
        _postOverlay = GetNode<ColorRect>("%PostOverlay");
        _gridOverlay = GetNode<SceneGridOverlay>("%GridOverlay2D");

        _psxSurfaceShader = ResourceLoader.Load<Shader>(PsxSurfaceShaderPath);

        _stage = new SceneViewportStage { Name = "SceneViewportStage" };
        _subViewport.AddChild(_stage);

        _stage.SelectionChanged += OnStageSelectionChanged;
        _stage.PlacementClicked += OnStagePlacementClicked;
        _stage.DragFinished += OnStageDragFinished;
        _stage.LightDragFinished += OnStageLightDragFinished;
        _stage.MissingAssetsDetected += OnMissingAssetsDetected;

        ApplyStaticLabels();
        BuildCatalogTab();
        BuildFloorsTab();
        BuildEnvironmentTab();
        WireTopBarEvents();
        RebuildInspector();
    }

    public void Initialize(AppServices services)
    {
        if (_services is not null)
        {
            _services.SceneEditor.StateChanged -= OnSceneEditorStateChanged;
        }

        _services = services;
        _services.SceneEditor.StateChanged += OnSceneEditorStateChanged;

        if (_creaturePreviewDialog is null)
        {
            var previewScene = ResourceLoader.Load<PackedScene>("res://scenes/CreaturePreviewDialog.tscn");
            _creaturePreviewDialog = previewScene.Instantiate<CreaturePreviewDialogController>();
            AddChild(_creaturePreviewDialog);
        }

        _creaturePreviewDialog.Initialize(services);
        _importDialogHelper.Initialize(services);

        var catalog = services.AssetCatalog;
        if (catalog is not null)
        {
            _assetLoader = new SceneAssetLoader(
                catalog,
                _psxSurfaceShader,
                services.ProjectImports,
                services.ImportRepository,
                () => _services.Workspace.CurrentState.ProjectDirectory);
            _stage.Initialize(catalog, _assetLoader, _psxSurfaceShader);
            _gridOverlay.Initialize(_stage);
            _stage.CameraController.ModeChanged += _ => UpdateCameraToggleLabel();
            UpdateCameraToggleLabel();
            RefreshCatalogGrid();
        }
    }

    public async void OpenEditor(SceneDocument scene)
    {
        var project = _services?.Workspace.CurrentState.CurrentProject;
        if (_services is null || project is null) return;

        _pendingAssetId = null;
        _pendingAssetFootprint = null;
        _selectedObjectIds.Clear();
        _selectedLightId = null;
        _missingAssetsCount = 0;
        _needsCameraReset = true;

        _stage.SetPlacementMode(false);
        _stage.SetSelection([], null);
        _services.SceneEditor.OpenScene(scene, project);
        var favRes = await _services.CatalogFavorites.GetAllAsync();
        _favoriteAssetIds = new HashSet<string>(favRes.FavoriteAssetIds, StringComparer.Ordinal);
        _favoritesWarning = favRes.Warning;
        await _services.ProjectImports.RefreshAsync();
        _assetLoader?.ClearExternalCache();
        RefreshCatalogGrid();
        UpdateWarningBanner(_services.SceneEditor.CurrentState);
    }

    public void FlushPendingTextEdits()
    {
        if (_services?.SceneEditor.CurrentState.CurrentScene is null) return;
        ApplySpinIfValid(_activeFloorHeightSpin);
        ApplySpinIfValid(_sunEnergySpin);
        ApplySpinIfValid(_sunPitchSpin);
        ApplySpinIfValid(_sunYawSpin);
        ApplySpinIfValid(_ambientEnergySpin);
        ApplySpinIfValid(_fogDensitySpin);
        ApplySpinIfValid(_inspectorPosX);
        ApplySpinIfValid(_inspectorPosY);
        ApplySpinIfValid(_inspectorPosZ);
        ApplySpinIfValid(_inspectorRotY);
        ApplySpinIfValid(_inspectorScale);
        ApplySpinIfValid(_inspectorPitch);
        ApplySpinIfValid(_inspectorYaw);
        ApplySpinIfValid(_inspectorLightIntensity);
        ApplySpinIfValid(_inspectorLightRange);
        ApplySpinIfValid(_inspectorSpotAngle);
        ApplySpinIfValid(_fixtureIntensitySpin);
        ApplySpinIfValid(_fixtureRangeSpin);

        CommitSceneName();
        CommitActiveFloorRename();
        CommitInspectorNumericAndLabelFields();
    }

    private static void ApplySpinIfValid(SpinBox? spin)
    {
        if (spin is not null && GodotObject.IsInstanceValid(spin))
        {
            spin.Apply();
        }
    }

    public async Task<bool> TrySaveAsync()
    {
        if (_services?.SceneEditor.CurrentState.CurrentScene is null) return false;
        FlushPendingTextEdits();
        var res = await _services.SceneEditor.SaveAsync();
        if (!res.IsSuccess)
        {
            ShowError(Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
            return false;
        }

        ShowToast(Tr("scene_editor.save_success_toast"));
        return true;
    }

    public override void _Process(double delta)
    {
        if (Visible && _services?.SceneEditor.CurrentState.CurrentScene is not null && _stage.CameraController is not null)
        {
            _stage.CameraController.UpdateKeyboardMovement(delta, IsTextInputFocused());
            _stage.RefreshGhostAtLastPointer();
        }

        if (_toastRemaining > 0.0)
        {
            _toastRemaining -= delta;
            if (_toastRemaining <= 0.0)
            {
                _toastBanner.Visible = false;
            }
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!Visible || _services?.SceneEditor.CurrentState.CurrentScene is null) return;
        if (@event is not InputEventKey key || !key.Pressed || key.Echo) return;

        if (key.Keycode == Key.Escape)
        {
            if (_importDialogHelper.HandleEscapeKey())
            {
                GetViewport().SetInputAsHandled();
                return;
            }

            if (_deleteFloorDialog.Visible)
            {
                _pendingDeleteFloorId = null;
                _deleteFloorDialog.Hide();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (_errorDialog.Visible)
            {
                _errorDialog.Hide();
                GetViewport().SetInputAsHandled();
                return;
            }

            if (_pendingAssetId is not null)
            {
                ClearPlacementMode();
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        // Ctrl+S always saves regardless of focus.
        if (key.CtrlPressed && !key.ShiftPressed && key.Keycode == Key.S)
        {
            if (!IsBusy()) _ = TrySaveAsync();
            GetViewport().SetInputAsHandled();
            return;
        }

        // Strictly respect text/numeric input focus for all other shortcuts.
        if (IsTextInputFocused()) return;

        if (key.CtrlPressed && key.Keycode == Key.Z)
        {
            if (!IsBusy())
            {
                if (key.ShiftPressed) _services.SceneEditor.Redo();
                else _services.SceneEditor.Undo();
            }

            GetViewport().SetInputAsHandled();
        }
        else if (key.CtrlPressed && key.Keycode == Key.Y)
        {
            if (!IsBusy()) _services.SceneEditor.Redo();
            GetViewport().SetInputAsHandled();
        }
        else if (key.CtrlPressed && key.Keycode == Key.D)
        {
            DuplicateSelection();
            GetViewport().SetInputAsHandled();
        }
        else if (key.CtrlPressed && key.ShiftPressed && key.Keycode == Key.G)
        {
            UngroupSelection();
            GetViewport().SetInputAsHandled();
        }
        else if (key.CtrlPressed && !key.ShiftPressed && key.Keycode == Key.G)
        {
            GroupSelection();
            GetViewport().SetInputAsHandled();
        }
        else if (key.AltPressed && key.Keycode == Key.H)
        {
            ShowAllHiddenOnActiveFloor();
            GetViewport().SetInputAsHandled();
        }
        else if (!key.CtrlPressed && !key.AltPressed)
        {
            switch (key.Keycode)
            {
                case Key.G:
                    _gridSnapToggle.ButtonPressed = !_gridSnapToggle.ButtonPressed;
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.C:
                    _stage.CameraController.ToggleMode();
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.R:
                    ResetCameraView();
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.Comma:
                    RotateSelectionOrGhost(-1);
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.Period:
                    RotateSelectionOrGhost(1);
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.Pageup:
                    ElevateSelection(0.25f);
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.Pagedown:
                    ElevateSelection(-0.25f);
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.H:
                    SetSelectionVisibility(false);
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.Delete:
                    DeleteSelection();
                    GetViewport().SetInputAsHandled();
                    break;
            }
        }
    }

    private void ApplyStaticLabels()
    {
        _backButton.Text = Tr("scene_editor.back_button");
        _sceneNameEdit.PlaceholderText = Tr("scene_editor.name_placeholder");
        _undoButton.Text = Tr("scene_editor.undo");
        _redoButton.Text = Tr("scene_editor.redo");
        _gridSnapToggle.Text = Tr("scene_editor.grid_snap");
        _resetCameraButton.Text = Tr("workspace.reset_camera");
        _saveButton.Text = Tr("workspace.save_button");
        _dismissWarningButton.Text = Tr("workspace.dismiss_warning");
        _deleteFloorDialog.Title = Tr("scene_editor.delete_floor_title");
        _deleteFloorDialog.OkButtonText = Tr("scenes.delete_confirm_ok");
        _deleteFloorDialog.CancelButtonText = Tr("scenes.cancel");
        _errorDialog.Title = Tr("home.error_dialog_title");
        _errorDialog.OkButtonText = Tr("home.close_button");

        _leftTabs.SetTabTitle(0, Tr("scene_editor.tab_catalog"));
        _leftTabs.SetTabTitle(1, Tr("scene_editor.tab_floors"));
        _leftTabs.SetTabTitle(2, Tr("scene_editor.tab_environment"));

        _gridStepOption.Clear();
        for (var i = 0; i < PositionSteps.Length; i++)
        {
            _gridStepOption.AddItem($"{PositionSteps[i]:0.##} m", i);
        }

        _gridStepOption.Selected = 2; // 1.0 m default

        _angleStepOption.Clear();
        for (var i = 0; i < AngleSteps.Length; i++)
        {
            _angleStepOption.AddItem($"{AngleSteps[i]:0}°", i);
        }

        _angleStepOption.Selected = 2; // 90° default
    }

    private void WireTopBarEvents()
    {
        _backButton.Pressed += () => { FlushPendingTextEdits(); RequestBackGallery?.Invoke(); };
        _sceneNameEdit.TextSubmitted += _ => CommitSceneName();
        _sceneNameEdit.FocusExited += CommitSceneName;
        _undoButton.Pressed += () => { if (!IsBusy()) _services?.SceneEditor.Undo(); };
        _redoButton.Pressed += () => { if (!IsBusy()) _services?.SceneEditor.Redo(); };
        _saveButton.Pressed += () => { if (!IsBusy()) _ = TrySaveAsync(); };
        _dismissWarningButton.Pressed += () =>
        {
            _missingAssetsCount = 0;
            _favoritesWarning = null;
            _services?.SceneEditor.ClearWarnings();
            UpdateWarningBanner(_services?.SceneEditor.CurrentState);
        };

        _gridSnapToggle.Toggled += pressed =>
        {
            _gridSnapEnabled = pressed;
            _stage.SetGridSettings(_gridSnapEnabled, _gridStepMeters, _angleStepDeg);
        };
        _gridStepOption.ItemSelected += idx =>
        {
            _gridStepMeters = PositionSteps[(int)idx];
            _stage.SetGridSettings(_gridSnapEnabled, _gridStepMeters, _angleStepDeg);
        };
        _angleStepOption.ItemSelected += idx =>
        {
            _angleStepDeg = AngleSteps[(int)idx];
            _stage.SetGridSettings(_gridSnapEnabled, _gridStepMeters, _angleStepDeg);
        };

        _cameraToggleButton.Pressed += () => _stage.CameraController.ToggleMode();
        _resetCameraButton.Pressed += ResetCameraView;
        _viewportContainer.GuiInput += @event => _stage.HandleViewportInput(@event, _viewportContainer.Size);
        _viewportContainer.MouseExited += () => _stage.HideGhost();

        _deleteFloorDialog.Confirmed += OnDeleteFloorConfirmed;
        _deleteFloorDialog.Canceled += () => _pendingDeleteFloorId = null;
    }

    private void BuildCatalogTab()
    {
        _catalogSearchEdit = new LineEdit { PlaceholderText = Tr("scene_editor.catalog_search_placeholder") };
        _catalogSearchEdit.TextChanged += _ => RefreshCatalogGrid();
        _catalogContent.AddChild(_catalogSearchEdit);

        _catalogSlotOption = new OptionButton();
        _catalogSlotOption.AddItem(Tr("scene_editor.slot_all"), 0);
        var slotIdx = 1;
        foreach (var slot in Enum.GetValues<SceneStructuralSlot>())
        {
            if (slot == SceneStructuralSlot.Creature) continue;
            _catalogSlotOption.AddItem(TranslateSlot(slot), slotIdx);
            _catalogSlotOption.SetItemMetadata(slotIdx, (int)slot);
            slotIdx++;
        }

        _catalogSlotOption.ItemSelected += _ => RefreshCatalogGrid();
        _catalogContent.AddChild(_catalogSlotOption);

        var tagRow = new HBoxContainer();
        tagRow.AddThemeConstantOverride("separation", 4);
        AddCatalogTagChip(tagRow, "urban", Tr("editor.tag_urban"));
        AddCatalogTagChip(tagRow, "medieval", Tr("editor.tag_medieval"));
        AddCatalogTagChip(tagRow, "sci_fi", Tr("editor.tag_scifi"));
        _catalogContent.AddChild(tagRow);

        var filterRow = new HBoxContainer();
        filterRow.AddThemeConstantOverride("separation", 6);
        _catalogFavoritesOnlyToggle = new CheckButton { Text = Tr("catalog.favorites_only"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _catalogFavoritesOnlyToggle.Toggled += _ => RefreshCatalogGrid();
        filterRow.AddChild(_catalogFavoritesOnlyToggle);
        _catalogImportedOnlyToggle = new CheckButton { Text = Tr("catalog.imported_only"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _catalogImportedOnlyToggle.Toggled += _ => RefreshCatalogGrid();
        filterRow.AddChild(_catalogImportedOnlyToggle);
        _catalogContent.AddChild(filterRow);

        _inspectCreaturesButton = new Button { Text = Tr("catalog.inspect_creatures") };
        _inspectCreaturesButton.Pressed += OnInspectCreaturesPressed;
        _catalogContent.AddChild(_inspectCreaturesButton);

        _importModelButton = new Button { Text = Tr("imports.import_button") };
        _importModelButton.Pressed += () => _importDialogHelper.OpenImportFilePicker(lockStaticObject: true);
        _catalogContent.AddChild(_importModelButton);

        _importDialogHelper = new ImportModelDialogHelper(this);
        _importDialogHelper.ImportSucceeded += item =>
        {
            _assetLoader?.InvalidateExternalAsset(item.Id);
            _catalogImportedOnlyToggle.ButtonPressed = true;
            RefreshCatalogGrid();
        };
        _importDialogHelper.BusyChanged += busy =>
        {
            _isImporting = busy;
            _importModelButton.Disabled = busy || (_services?.SceneEditor.CurrentState.IsSaving ?? false);
            _saveButton.Disabled = busy || (_services?.SceneEditor.CurrentState.IsSaving ?? false);
            _backButton.Disabled = busy || (_services?.SceneEditor.CurrentState.IsSaving ?? false);
        };

        _placementStatusLabel = new Label
        {
            Text = Tr("scene_editor.placement_hint"),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Modulate = new Color(0.68f, 0.78f, 0.90f)
        };
        _catalogContent.AddChild(_placementStatusLabel);

        _cancelPlacementButton = new Button
        {
            Text = Tr("scene_editor.cancel_placement"),
            Visible = false
        };
        _cancelPlacementButton.Pressed += ClearPlacementMode;
        _catalogContent.AddChild(_cancelPlacementButton);

        _catalogGrid = new GridContainer { Columns = 2 };
        _catalogGrid.AddThemeConstantOverride("h_separation", 6);
        _catalogGrid.AddThemeConstantOverride("v_separation", 6);
        _catalogContent.AddChild(_catalogGrid);
    }

    private void BuildFloorsTab()
    {
        _hideUpperFloorsToggle = new CheckButton { Text = Tr("scene_editor.hide_upper_floors") };
        _hideUpperFloorsToggle.Toggled += pressed =>
        {
            if (!_isBindingUi) _services?.SceneEditor.SetHideUpperFloors(pressed);
        };
        _floorsContent.AddChild(_hideUpperFloorsToggle);

        _floorsContent.AddChild(CreateSectionHeader(Tr("scene_editor.floors_list_title")));
        _floorsListBox = new VBoxContainer();
        _floorsListBox.AddThemeConstantOverride("separation", 4);
        _floorsContent.AddChild(_floorsListBox);

        _floorsContent.AddChild(CreateSectionHeader(Tr("scene_editor.active_floor_title")));
        _activeFloorNameEdit = new LineEdit { MaxLength = FloorDefinition.MaxNameLength };
        _activeFloorNameEdit.TextSubmitted += _ => CommitActiveFloorRename();
        _activeFloorNameEdit.FocusExited += CommitActiveFloorRename;
        _floorsContent.AddChild(_activeFloorNameEdit);

        var activeHeightRow = new HBoxContainer();
        activeHeightRow.AddChild(new Label { Text = Tr("scene_editor.floor_height_label"), SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _activeFloorHeightSpin = new SpinBox
        {
            MinValue = FloorDefinition.MinHeightMeters,
            MaxValue = FloorDefinition.MaxHeightMeters,
            Step = 0.25
        };
        _activeFloorHeightSpin.ValueChanged += val =>
        {
            if (_isBindingUi || _services?.SceneEditor.CurrentState.CurrentScene is null) return;
            var activeId = _services.SceneEditor.CurrentState.ActiveFloorId;
            ApplyCmd(new SetSceneFloorHeightCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), activeId, (float)val));
        };
        activeHeightRow.AddChild(_activeFloorHeightSpin);
        _floorsContent.AddChild(activeHeightRow);

        _deleteFloorButton = new Button { Text = Tr("scene_editor.delete_floor_button") };
        _deleteFloorButton.Pressed += RequestDeleteActiveFloor;
        _floorsContent.AddChild(_deleteFloorButton);

        _floorsContent.AddChild(CreateSectionHeader(Tr("scene_editor.add_floor_title")));
        _newFloorNameEdit = new LineEdit { PlaceholderText = Tr("scene_editor.new_floor_placeholder"), MaxLength = FloorDefinition.MaxNameLength };
        _floorsContent.AddChild(_newFloorNameEdit);

        var newFloorRow = new HBoxContainer();
        _newFloorHeightSpin = new SpinBox
        {
            MinValue = FloorDefinition.MinHeightMeters,
            MaxValue = FloorDefinition.MaxHeightMeters,
            Step = 0.25,
            Value = FloorDefinition.DefaultHeightMeters,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        newFloorRow.AddChild(_newFloorHeightSpin);

        _addFloorButton = new Button { Text = Tr("scene_editor.add_floor_button") };
        _addFloorButton.Pressed += OnAddFloorPressed;
        newFloorRow.AddChild(_addFloorButton);
        _floorsContent.AddChild(newFloorRow);

        _floorsContent.AddChild(new HSeparator());
        _floorsContent.AddChild(CreateSectionHeader(Tr("scene_editor.floor_items_title")));

        _showAllHiddenButton = new Button { Text = Tr("scene_editor.show_all_hidden") };
        _showAllHiddenButton.Pressed += ShowAllHiddenOnActiveFloor;
        _floorsContent.AddChild(_showAllHiddenButton);

        _floorItemsBox = new VBoxContainer();
        _floorItemsBox.AddThemeConstantOverride("separation", 4);
        _floorsContent.AddChild(_floorItemsBox);
    }

    private void BuildEnvironmentTab()
    {
        _envContent.AddChild(CreateSectionHeader(Tr("scene_editor.base_plane_title")));
        _basePlaneSizeOption = new OptionButton();
        _basePlaneSizeOption.AddItem(Tr("scene_editor.base_size_20"), (int)BasePlaneSize.Small20);
        _basePlaneSizeOption.AddItem(Tr("scene_editor.base_size_30"), (int)BasePlaneSize.Medium30);
        _basePlaneSizeOption.AddItem(Tr("scene_editor.base_size_50"), (int)BasePlaneSize.Large50);
        _basePlaneSizeOption.ItemSelected += _ => ApplyBasePlaneFromUi();
        _envContent.AddChild(_basePlaneSizeOption);

        _basePlaneSurfaceOption = new OptionButton();
        _basePlaneSurfaceOption.AddItem(Tr("scene_editor.surface_grass"), (int)BasePlaneSurface.Grass);
        _basePlaneSurfaceOption.AddItem(Tr("scene_editor.surface_dirt_stone"), (int)BasePlaneSurface.DirtStone);
        _basePlaneSurfaceOption.AddItem(Tr("scene_editor.surface_asphalt"), (int)BasePlaneSurface.UrbanAsphalt);
        _basePlaneSurfaceOption.AddItem(Tr("scene_editor.surface_neutral_grid"), (int)BasePlaneSurface.NeutralGrid);
        _basePlaneSurfaceOption.ItemSelected += _ => ApplyBasePlaneFromUi();
        _envContent.AddChild(_basePlaneSurfaceOption);

        _envContent.AddChild(CreateSectionHeader(Tr("workspace.section_visual_profile")));
        _visualProfileOption = new OptionButton();
        _visualProfileOption.AddItem(Tr("visual_profile.clean"), (int)VisualProfile.Clean);
        _visualProfileOption.AddItem(Tr("visual_profile.psx_soft"), (int)VisualProfile.PsxSoft);
        _visualProfileOption.AddItem(Tr("visual_profile.psx_classic"), (int)VisualProfile.PsxClassic);
        _visualProfileOption.ItemSelected += idx =>
        {
            if (_isBindingUi) return;
            var profile = (VisualProfile)_visualProfileOption.GetItemId((int)idx);
            ApplyCmd(new SetVisualProfileCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), profile));
        };
        _envContent.AddChild(_visualProfileOption);

        _envContent.AddChild(CreateSectionHeader(Tr("scene_editor.atmosphere_title")));
        _atmospherePresetOption = new OptionButton();
        _atmospherePresetOption.AddItem(Tr("scene_editor.preset_day"), (int)AtmospherePreset.Day);
        _atmospherePresetOption.AddItem(Tr("scene_editor.preset_dusk"), (int)AtmospherePreset.Dusk);
        _atmospherePresetOption.AddItem(Tr("scene_editor.preset_night"), (int)AtmospherePreset.Night);
        _atmospherePresetOption.AddItem(Tr("scene_editor.preset_dark_interior"), (int)AtmospherePreset.DarkInterior);
        _atmospherePresetOption.ItemSelected += idx =>
        {
            if (_isBindingUi) return;
            var preset = (AtmospherePreset)_atmospherePresetOption.GetItemId((int)idx);
            ApplyCmd(new ApplyAtmospherePresetCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), preset));
        };
        _envContent.AddChild(_atmospherePresetOption);

        _sunEnergySpin = AddLabeledSpin(_envContent, Tr("scene_editor.sun_energy"), AtmosphereConfig.MinSunEnergy, AtmosphereConfig.MaxSunEnergy, 0.1, _ => ApplyAtmosphereFromUi());
        _sunPitchSpin = AddLabeledSpin(_envContent, Tr("scene_editor.sun_pitch"), AtmosphereConfig.MinSunPitchDeg, AtmosphereConfig.MaxSunPitchDeg, 1.0, _ => ApplyAtmosphereFromUi());
        _sunYawSpin = AddLabeledSpin(_envContent, Tr("scene_editor.sun_yaw"), 0.0, 359.0, 5.0, _ => ApplyAtmosphereFromUi());
        _sunColorPicker = AddLabeledColor(_envContent, Tr("scene_editor.sun_color"), _ => ApplyAtmosphereFromUi());

        _ambientEnergySpin = AddLabeledSpin(_envContent, Tr("scene_editor.ambient_energy"), AtmosphereConfig.MinAmbientEnergy, AtmosphereConfig.MaxAmbientEnergy, 0.05, _ => ApplyAtmosphereFromUi());
        _ambientColorPicker = AddLabeledColor(_envContent, Tr("scene_editor.ambient_color"), _ => ApplyAtmosphereFromUi());

        _fogEnabledToggle = new CheckButton { Text = Tr("scene_editor.fog_enabled") };
        _fogEnabledToggle.Toggled += _ => ApplyAtmosphereFromUi();
        _envContent.AddChild(_fogEnabledToggle);
        _fogDensitySpin = AddLabeledSpin(_envContent, Tr("scene_editor.fog_density"), AtmosphereConfig.MinFogDensity, AtmosphereConfig.MaxFogDensity, 0.005, _ => ApplyAtmosphereFromUi());
        _fogColorPicker = AddLabeledColor(_envContent, Tr("scene_editor.fog_color"), _ => ApplyAtmosphereFromUi());

        _envContent.AddChild(new HSeparator());
        _envContent.AddChild(CreateSectionHeader(Tr("scene_editor.lighting_title")));

        _lightingBudgetLabel = new Label { Modulate = new Color(0.75f, 0.85f, 1.0f) };
        _envContent.AddChild(_lightingBudgetLabel);

        var addLightRow = new HBoxContainer();
        addLightRow.AddThemeConstantOverride("separation", 6);
        _addPointLightButton = new Button { Text = Tr("scene_editor.add_point_light"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _addPointLightButton.Pressed += () => AddFreeLight(SceneLightKind.Point);
        _addSpotLightButton = new Button { Text = Tr("scene_editor.add_spot_light"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _addSpotLightButton.Pressed += () => AddFreeLight(SceneLightKind.Spot);
        addLightRow.AddChild(_addPointLightButton);
        addLightRow.AddChild(_addSpotLightButton);
        _envContent.AddChild(addLightRow);

        _freeLightsListBox = new VBoxContainer();
        _freeLightsListBox.AddThemeConstantOverride("separation", 4);
        _envContent.AddChild(_freeLightsListBox);
    }

    private void OnSceneEditorStateChanged(object? sender, SceneEditorState state)
    {
        if (state.CurrentScene is null) return;
        BindState(state);
    }

    private void BindState(SceneEditorState state)
    {
        var doc = state.CurrentScene!;
        _isBindingUi = true;
        try
        {
            if (_sceneNameEdit.Text != doc.Name && !_sceneNameEdit.HasFocus())
            {
                _sceneNameEdit.Text = doc.Name;
            }

            _undoButton.Disabled = !state.CanUndo || state.IsSaving;
            _redoButton.Disabled = !state.CanRedo || state.IsSaving;
            _saveButton.Disabled = state.IsSaving;
            _backButton.Disabled = state.IsSaving;
            _saveButton.Text = state.IsSaving ? Tr("workspace.saving") : Tr("workspace.save_button");

            _statusBadgeLabel.Text = state.IsSaving
                ? Tr("workspace.saving")
                : state.IsDirty
                    ? Tr("workspace.dirty_status")
                    : Tr("workspace.saved_status");
            _statusBadgeLabel.Modulate = state.IsDirty
                ? new Color(1.0f, 0.80f, 0.35f)
                : new Color(0.55f, 0.90f, 0.65f);

            // Base plane & visual profile & atmosphere
            SelectOptionById(_basePlaneSizeOption, (int)doc.BasePlane.SizeMeters);
            SelectOptionById(_basePlaneSurfaceOption, (int)doc.BasePlane.Surface);
            SelectOptionById(_visualProfileOption, (int)state.CurrentVisualProfile);
            SelectOptionById(_atmospherePresetOption, (int)doc.Atmosphere.Preset);

            _sunEnergySpin.Value = doc.Atmosphere.SunEnergy;
            _sunPitchSpin.Value = doc.Atmosphere.SunPitchDeg;
            _sunYawSpin.Value = doc.Atmosphere.SunYawDeg;
            _sunColorPicker.Color = Color.FromHtml(doc.Atmosphere.SunColorHex.Value);
            _ambientEnergySpin.Value = doc.Atmosphere.AmbientEnergy;
            _ambientColorPicker.Color = Color.FromHtml(doc.Atmosphere.AmbientColorHex.Value);
            _fogEnabledToggle.ButtonPressed = doc.Atmosphere.FogEnabled;
            _fogDensitySpin.Value = doc.Atmosphere.FogDensity;
            _fogColorPicker.Color = Color.FromHtml(doc.Atmosphere.FogColorHex.Value);

            _lightingBudgetLabel.Text = string.Format(
                Tr("scene_editor.lighting_budget"),
                state.LocalizedLightCount,
                SceneLightingBudget.MaxLocalizedLights,
                state.ShadowLightCount,
                SceneLightingBudget.MaxShadowCastingLights);

            // Floors
            _hideUpperFloorsToggle.ButtonPressed = state.HideUpperFloors;
            var activeFloor = doc.Floors.FirstOrDefault(f => f.Id == state.ActiveFloorId) ?? doc.Floors[0];
            if (!_activeFloorNameEdit.HasFocus()) _activeFloorNameEdit.Text = activeFloor.Name;
            _activeFloorHeightSpin.Value = activeFloor.HeightMeters;
            _deleteFloorButton.Disabled = doc.Floors.Count <= FloorDefinition.MinFloors;
            _addFloorButton.Disabled = doc.Floors.Count >= FloorDefinition.MaxFloors;

            RebuildFloorsList(doc, state.ActiveFloorId);
            RebuildFloorItemsList(doc, state.ActiveFloorId);
            RebuildFreeLightsList(doc, state.ActiveFloorId);

            PsxVisualHelper.ApplyProfile(_viewportContainer, _postOverlay, state.CurrentVisualProfile);
            _stage.SyncState(state, _needsCameraReset);
            _needsCameraReset = false;

            _selectedObjectIds.RemoveAll(id => doc.Objects.All(o => o.Id != id));
            if (_selectedLightId is not null && doc.Lights.All(l => l.Id != _selectedLightId.Value))
            {
                _selectedLightId = null;
            }

            RebuildInspector();
            UpdateWarningBanner(state);
        }
        finally
        {
            _isBindingUi = false;
        }
    }

    private void RebuildFloorsList(SceneDocument doc, Guid activeFloorId)
    {
        foreach (var c in _floorsListBox.GetChildren()) c.QueueFree();
        foreach (var floor in doc.Floors.OrderByDescending(f => f.Index))
        {
            var isCurrent = floor.Id == activeFloorId;
            var elev = FloorDefinition.ComputeElevation(doc.Floors, floor.Index);
            var itemCount = doc.Objects.Count(o => o.FloorId == floor.Id) + doc.Lights.Count(l => l.FloorId == floor.Id);
            var btn = new Button
            {
                Text = $"{(isCurrent ? "▸ " : "")}{floor.Name} ({elev:0.0} m · {itemCount})",
                Alignment = HorizontalAlignment.Left,
                ToggleMode = true,
                ButtonPressed = isCurrent
            };
            var floorId = floor.Id;
            btn.Pressed += () => _services?.SceneEditor.SetActiveFloor(floorId);
            _floorsListBox.AddChild(btn);
        }
    }

    private void RebuildFloorItemsList(SceneDocument doc, Guid activeFloorId)
    {
        foreach (var c in _floorItemsBox.GetChildren()) c.QueueFree();
        var objs = doc.Objects.Where(o => o.FloorId == activeFloorId).ToList();
        var hiddenCount = objs.Count(o => !o.IsVisibleInEditor) + doc.Lights.Count(l => l.FloorId == activeFloorId && !l.IsVisibleInEditor);
        _showAllHiddenButton.Disabled = hiddenCount == 0;

        if (objs.Count == 0)
        {
            _floorItemsBox.AddChild(new Label { Text = Tr("scene_editor.floor_items_empty"), Modulate = new Color(0.6f, 0.65f, 0.72f) });
            return;
        }

        foreach (var obj in objs)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 4);

            var displayName = ResolveObjectDisplayName(obj);
            var selectBtn = new Button
            {
                Text = displayName,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Alignment = HorizontalAlignment.Left,
                ClipText = true,
                Modulate = obj.IsVisibleInEditor ? Colors.White : new Color(0.6f, 0.6f, 0.65f)
            };
            var id = obj.Id;
            selectBtn.Pressed += () =>
            {
                _selectedLightId = null;
                _selectedObjectIds.Clear();
                _selectedObjectIds.Add(id);
                _stage.SetSelection(_selectedObjectIds, null);
                RebuildInspector();
            };
            row.AddChild(selectBtn);

            var eyeBtn = new Button
            {
                Text = obj.IsVisibleInEditor ? Tr("scene_editor.hide_short") : Tr("scene_editor.show_short"),
                TooltipText = obj.IsVisibleInEditor ? Tr("scene_editor.hide_item") : Tr("scene_editor.show_item")
            };
            var nextVis = !obj.IsVisibleInEditor;
            eyeBtn.Pressed += () => ApplyCmd(new SetSceneObjectsVisibilityCommand(
                Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), [id], [], nextVis));
            row.AddChild(eyeBtn);

            _floorItemsBox.AddChild(row);
        }
    }

    private void RebuildFreeLightsList(SceneDocument doc, Guid activeFloorId)
    {
        foreach (var c in _freeLightsListBox.GetChildren()) c.QueueFree();
        foreach (var light in doc.Lights.Where(l => l.FloorId == activeFloorId))
        {
            var row = new HBoxContainer();
            var btn = new Button
            {
                Text = $"{light.Label} ({(light.Emission.Kind == SceneLightKind.Spot ? Tr("scene_editor.light_spot") : Tr("scene_editor.light_point"))})",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Alignment = HorizontalAlignment.Left,
                ClipText = true
            };
            var lightId = light.Id;
            btn.Pressed += () =>
            {
                _selectedObjectIds.Clear();
                _selectedLightId = lightId;
                _stage.SetSelection([], lightId);
                RebuildInspector();
            };
            row.AddChild(btn);

            var visBtn = new Button { Text = light.IsVisibleInEditor ? Tr("scene_editor.hide_short") : Tr("scene_editor.show_short") };
            var nextVis = !light.IsVisibleInEditor;
            visBtn.Pressed += () => ApplyCmd(new SetSceneLightVisibilityCommand(
                Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), lightId, nextVis));
            row.AddChild(visBtn);

            _freeLightsListBox.AddChild(row);
        }
    }

    private void AddCatalogTagChip(HBoxContainer bar, string tag, string label)
    {
        var btn = new Button
        {
            Text = label,
            ToggleMode = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true
        };
        btn.Toggled += pressed =>
        {
            if (pressed) _catalogSelectedTags.Add(tag);
            else _catalogSelectedTags.Remove(tag);
            RefreshCatalogGrid();
        };
        bar.AddChild(btn);
    }

    private void OnInspectCreaturesPressed()
    {
        var first = _services?.AssetCatalog?.GetCreatures().FirstOrDefault();
        if (first is null || _creaturePreviewDialog is null) return;
        var profile = _services?.SceneEditor.CurrentState.CurrentVisualProfile ?? VisualProfile.Clean;
        _creaturePreviewDialog.OpenInternalCreature(first, profile);
    }

    private void RefreshCatalogGrid()
    {
        foreach (var c in _catalogGrid.GetChildren()) c.QueueFree();
        if (_services?.AssetCatalog is null) return;

        SceneStructuralSlot? slotFilter = null;
        var selIdx = _catalogSlotOption.Selected;
        if (selIdx > 0)
        {
            slotFilter = (SceneStructuralSlot)_catalogSlotOption.GetItemMetadata(selIdx).AsInt32();
        }

        if (_catalogImportedOnlyToggle.ButtonPressed)
        {
            var importedItems = _services.ProjectImports.CurrentItems
                .Where(i => i.Classification == ImportedAssetClassification.SceneStaticObject)
                .Where(i => slotFilter is null || i.Slot == slotFilter.Value)
                .Where(i => _catalogSelectedTags.Count == 0 || i.SettingTags.Any(t => _catalogSelectedTags.Contains(t)))
                .Where(i => string.IsNullOrWhiteSpace(_catalogSearchEdit.Text) || i.Name.Contains(_catalogSearchEdit.Text.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToArray();

            if (importedItems.Length == 0)
            {
                _catalogGrid.AddChild(new Label
                {
                    Text = Tr("scene_editor.catalog_empty"),
                    AutowrapMode = TextServer.AutowrapMode.WordSmart,
                    Modulate = new Color(0.65f, 0.7f, 0.78f)
                });
                return;
            }

            foreach (var imp in importedItems)
            {
                var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                var vbox = new VBoxContainer();
                vbox.AddThemeConstantOverride("separation", 4);
                card.AddChild(vbox);

                vbox.AddChild(new Label
                {
                    Text = $"{string.Format(Tr("catalog.import_icon_prefix"), Tr($"scene_slot.{imp.Slot.ToWireValue()}"))} · {Tr("catalog.origin_imported")}",
                    Modulate = new Color(0.55f, 0.85f, 1.0f),
                    TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
                });
                vbox.AddChild(new Label
                {
                    Text = SettingTagLocalizer.FormatTags(imp.SettingTags, key => Tr(key)),
                    Modulate = new Color(0.65f, 0.70f, 0.80f),
                    TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
                });

                var btn = new Button
                {
                    Text = imp.Name,
                    CustomMinimumSize = new Vector2(96, 32),
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    ClipText = true,
                    ToggleMode = true,
                    ButtonPressed = _pendingAssetId == imp.Id.ToString("D") && _pendingAssetSource == SceneAssetSource.ProjectImport
                };
                var impIdStr = imp.Id.ToString("D");
                var impName = imp.Name;
                btn.Pressed += () => SelectPlacementAsset(impIdStr, SceneAssetSource.ProjectImport, null, impName);
                vbox.AddChild(btn);
                _catalogGrid.AddChild(card);
            }

            return;
        }

        var items = _services.AssetCatalog.GetSceneAssets(
            slotFilter,
            _catalogSelectedTags.Count > 0 ? _catalogSelectedTags : null,
            _catalogSearchEdit.Text,
            key => Tr(key));

        if (_catalogFavoritesOnlyToggle.ButtonPressed)
        {
            items = items.Where(i => _favoriteAssetIds.Contains(i.Id)).ToArray();
        }

        if (items.Count == 0)
        {
            var empty = new Label
            {
                Text = Tr("scene_editor.catalog_empty"),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Modulate = new Color(0.65f, 0.7f, 0.78f)
            };
            _catalogGrid.AddChild(empty);
            return;
        }

        foreach (var item in items)
        {
            var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            var vbox = new VBoxContainer();
            vbox.AddThemeConstantOverride("separation", 4);
            card.AddChild(vbox);

            var thumb = new TextureRect
            {
                Texture = _assetLoader?.LoadThumbnail(item.Id),
                CustomMinimumSize = new Vector2(96, 96),
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                ExpandMode = TextureRect.ExpandModeEnum.FitWidthProportional,
                TextureFilter = CanvasItem.TextureFilterEnum.Nearest
            };
            vbox.AddChild(thumb);

            var slotMeta = string.IsNullOrWhiteSpace(item.Slot)
                ? Tr("catalog.origin_internal")
                : $"{Tr($"scene_slot.{item.Slot}")} · {Tr("catalog.origin_internal")}";
            vbox.AddChild(new Label
            {
                Text = slotMeta,
                Modulate = new Color(0.68f, 0.78f, 0.90f),
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
            });
            vbox.AddChild(new Label
            {
                Text = SettingTagLocalizer.FormatTags(item.SettingTags, key => Tr(key)),
                Modulate = new Color(0.58f, 0.65f, 0.75f),
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
            });

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 4);
            vbox.AddChild(row);

            var btn = new Button
            {
                Text = Tr(item.DisplayNameKey),
                CustomMinimumSize = new Vector2(96, 32),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipText = true,
                TooltipText = Tr(item.DisplayNameKey),
                ToggleMode = true,
                ButtonPressed = _pendingAssetId == item.Id && _pendingAssetSource == SceneAssetSource.InternalCatalog
            };
            var assetId = item.Id;
            var fp = item.Footprint;
            btn.Pressed += () => SelectPlacementAsset(assetId, SceneAssetSource.InternalCatalog, fp, Tr(item.DisplayNameKey));
            row.AddChild(btn);

            var isFav = _favoriteAssetIds.Contains(item.Id);
            var favBtn = new Button { Text = isFav ? "★" : "☆", ToggleMode = true, ButtonPressed = isFav };
            favBtn.Pressed += async () =>
            {
                if (_services is null) return;
                var res = await _services.CatalogFavorites.ToggleAsync(assetId);
                if (res.IsSuccess)
                {
                    _favoriteAssetIds = new HashSet<string>(res.Value!, StringComparer.Ordinal);
                    RefreshCatalogGrid();
                }
            };
            row.AddChild(favBtn);

            _catalogGrid.AddChild(card);
        }
    }

    private void SelectPlacementAsset(string assetId, SceneAssetSource source, AssetFootprint? footprint, string displayName)
    {
        _pendingAssetId = assetId;
        _pendingAssetSource = source;
        _pendingAssetFootprint = footprint;
        _stage.SetPlacementMode(true, footprint);
        _placementStatusLabel.Text = string.Format(Tr("scene_editor.placing_asset"), displayName);
        _cancelPlacementButton.Visible = true;
        RefreshCatalogGrid();
    }

    private void ClearPlacementMode()
    {
        _pendingAssetId = null;
        _pendingAssetFootprint = null;
        _stage.SetPlacementMode(false);
        _placementStatusLabel.Text = Tr("scene_editor.placement_hint");
        _cancelPlacementButton.Visible = false;
        RefreshCatalogGrid();
    }

    private void RebuildInspector()
    {
        _inspectorLabelEdit = null;
        _inspectorPosX = _inspectorPosY = _inspectorPosZ = null;
        _inspectorRotY = _inspectorScale = null;
        _inspectorPitch = _inspectorYaw = null;
        _inspectorLightIntensity = _inspectorLightRange = _inspectorSpotAngle = null;
        _fixtureIntensitySpin = _fixtureRangeSpin = null;

        foreach (var c in _inspectorContent.GetChildren()) c.QueueFree();
        _inspectorContent.AddChild(CreateSectionHeader(Tr("scene_editor.inspector_title")));

        var state = _services?.SceneEditor.CurrentState;
        var doc = state?.CurrentScene;
        if (doc is null) return;

        if (_selectedLightId is not null)
        {
            var light = doc.Lights.FirstOrDefault(l => l.Id == _selectedLightId.Value);
            if (light is not null)
            {
                BuildLightInspector(light);
                return;
            }
        }

        if (_selectedObjectIds.Count == 0)
        {
            _inspectorContent.AddChild(new Label
            {
                Text = Tr("scene_editor.inspector_empty"),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Modulate = new Color(0.65f, 0.72f, 0.80f)
            });
            _inspectorContent.AddChild(new Label
            {
                Text = Tr("scene_editor.shortcuts_hint"),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Modulate = new Color(0.55f, 0.62f, 0.72f)
            });
            return;
        }

        var selectedObjs = doc.Objects.Where(o => _selectedObjectIds.Contains(o.Id)).ToList();
        if (selectedObjs.Count == 1)
        {
            var obj = selectedObjs[0];
            _inspectorContent.AddChild(new Label { Text = ResolveObjectDisplayName(obj), Modulate = new Color(0.85f, 0.92f, 1.0f) });

            var isMissing = false;
            if (obj.AssetSource == SceneAssetSource.InternalCatalog)
            {
                isMissing = _services?.AssetCatalog?.FindById(obj.AssetId) is null;
            }
            else if (_services is not null && Guid.TryParse(obj.AssetId, out var impId))
            {
                var meta = _services.ProjectImports.CurrentItems.FirstOrDefault(i => i.Id == impId);
                var projDir = _services.Workspace.CurrentState.ProjectDirectory;
                var diskPath = meta is not null && projDir is not null
                    ? _services.ImportRepository.ResolveModelDiskPath(projDir, meta)
                    : null;
                isMissing = meta is null || string.IsNullOrWhiteSpace(diskPath) || !File.Exists(diskPath);
            }
            else
            {
                isMissing = true;
            }
            if (isMissing)
            {
                _inspectorContent.AddChild(new Label
                {
                    Text = Tr("scene_editor.missing_asset_notice"),
                    AutowrapMode = TextServer.AutowrapMode.WordSmart,
                    Modulate = new Color(1.0f, 0.55f, 0.75f)
                });
            }

            _inspectorLabelEdit = new LineEdit { Text = obj.Label ?? string.Empty, PlaceholderText = Tr("scene_editor.object_label_placeholder"), MaxLength = 80 };
            _inspectorLabelEdit.TextSubmitted += _ => CommitInspectorNumericAndLabelFields();
            _inspectorLabelEdit.FocusExited += CommitInspectorNumericAndLabelFields;
            _inspectorContent.AddChild(_inspectorLabelEdit);

            _inspectorPosX = AddLabeledSpin(_inspectorContent, Tr("scene_editor.axis_x"), SceneTransform.MinHorizontalMeters, SceneTransform.MaxHorizontalMeters, 0.25, _ => CommitInspectorNumericAndLabelFields(), obj.Transform.Position.X);
            _inspectorPosY = AddLabeledSpin(_inspectorContent, Tr("scene_editor.axis_y"), SceneTransform.MinVerticalMeters, SceneTransform.MaxVerticalMeters, 0.25, _ => CommitInspectorNumericAndLabelFields(), obj.Transform.Position.Y);
            _inspectorPosZ = AddLabeledSpin(_inspectorContent, Tr("scene_editor.axis_z"), SceneTransform.MinHorizontalMeters, SceneTransform.MaxHorizontalMeters, 0.25, _ => CommitInspectorNumericAndLabelFields(), obj.Transform.Position.Z);
            _inspectorRotY = AddLabeledSpin(_inspectorContent, Tr("scene_editor.inspector_rot_y"), 0.0, 359.0, 15.0, _ => CommitInspectorNumericAndLabelFields(), obj.Transform.RotationYDeg);
            _inspectorScale = AddLabeledSpin(_inspectorContent, Tr("scene_editor.inspector_scale"), SceneTransform.MinScale, SceneTransform.MaxScale, 0.1, _ => CommitInspectorNumericAndLabelFields(), obj.Transform.Scale);

            var def = obj.AssetSource == SceneAssetSource.InternalCatalog ? _services?.AssetCatalog?.FindById(obj.AssetId) : null;
            if (def?.Interactivity == SceneInteractivityKind.Door)
            {
                var doorToggle = new CheckButton
                {
                    Text = Tr("scene_editor.door_default_open"),
                    ButtonPressed = obj.InteractiveState?.DefaultDoorOpen == true
                };
                doorToggle.Toggled += open => ApplyCmd(new SetSceneObjectInteractiveStateCommand(
                    Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), obj.Id,
                    new ObjectInteractiveState(open, obj.InteractiveState?.DefaultLightOn)));
                _inspectorContent.AddChild(doorToggle);
            }

            if (obj.LightEmission is not null)
            {
                BuildFixtureEmissionInspector(obj);
            }
        }
        else
        {
            _inspectorContent.AddChild(new Label { Text = string.Format(Tr("scene_editor.inspector_multi_count"), selectedObjs.Count) });
        }

        // Floor reassignment dropdown
        var floorOption = new OptionButton();
        foreach (var f in doc.Floors.OrderBy(f => f.Index))
        {
            floorOption.AddItem(f.Name);
            floorOption.SetItemMetadata(floorOption.ItemCount - 1, f.Id.ToString("D"));
            if (selectedObjs.All(o => o.FloorId == f.Id))
            {
                floorOption.Selected = floorOption.ItemCount - 1;
            }
        }

        floorOption.ItemSelected += idx =>
        {
            if (_isBindingUi) return;
            var targetFloorId = Guid.Parse(floorOption.GetItemMetadata((int)idx).AsString());
            ApplyCmd(new MoveSceneItemsToFloorCommand(
                Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), targetFloorId,
                selectedObjs.Select(o => o.Id).ToArray(), [], []));
        };
        _inspectorContent.AddChild(new Label { Text = Tr("scene_editor.move_to_floor") });
        _inspectorContent.AddChild(floorOption);

        _inspectorContent.AddChild(new HSeparator());
        var dupBtn = new Button { Text = Tr("scene_editor.action_duplicate") };
        dupBtn.Pressed += DuplicateSelection;
        _inspectorContent.AddChild(dupBtn);

        var grpBtn = new Button { Text = Tr("scene_editor.action_group"), Disabled = selectedObjs.Count < 2 };
        grpBtn.Pressed += GroupSelection;
        _inspectorContent.AddChild(grpBtn);

        var activeGroupId = selectedObjs.Select(o => o.GroupId).FirstOrDefault(g => g is not null);
        var ungrpBtn = new Button { Text = Tr("scene_editor.action_ungroup"), Disabled = activeGroupId is null };
        ungrpBtn.Pressed += UngroupSelection;
        _inspectorContent.AddChild(ungrpBtn);

        var hideBtn = new Button { Text = Tr("scene_editor.action_hide") };
        hideBtn.Pressed += () => SetSelectionVisibility(false);
        _inspectorContent.AddChild(hideBtn);

        var delBtn = new Button { Text = Tr("scene_editor.action_delete") };
        delBtn.Pressed += DeleteSelection;
        _inspectorContent.AddChild(delBtn);
    }

    private void BuildFixtureEmissionInspector(SceneObject obj)
    {
        var em = obj.LightEmission!;
        _inspectorContent.AddChild(new HSeparator());
        _inspectorContent.AddChild(CreateSectionHeader(Tr("scene_editor.fixture_light_title")));

        var onToggle = new CheckButton { Text = Tr("scene_editor.light_default_on"), ButtonPressed = em.IsDefaultOn };
        onToggle.Toggled += isOn => ApplyCmd(new SetSceneObjectLightEmissionCommand(
            Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), obj.Id, em.WithIsDefaultOn(isOn)));
        _inspectorContent.AddChild(onToggle);

        var shadowToggle = new CheckButton { Text = Tr("scene_editor.light_cast_shadow"), ButtonPressed = em.CastShadow };
        shadowToggle.Toggled += cast => ApplyCmd(new SetSceneObjectLightEmissionCommand(
            Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), obj.Id, em.WithCastShadow(cast)));
        _inspectorContent.AddChild(shadowToggle);

        var colorPicker = AddLabeledColor(_inspectorContent, Tr("scene_editor.light_color"), col =>
        {
            var hexRes = HexColor.Create("#" + col.ToHtml(false));
            if (!hexRes.IsSuccess) return;
            var updatedRes = LightEmissionConfig.Create(em.Kind, hexRes.Value!, em.Intensity, em.RangeMeters, em.SpotAngleDeg, em.CastShadow, em.IsDefaultOn);
            if (!updatedRes.IsSuccess) return;
            ApplyCmd(new SetSceneObjectLightEmissionCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), obj.Id, updatedRes.Value!));
        });
        colorPicker.Color = Color.FromHtml(em.ColorHex.Value);

        _fixtureIntensitySpin = AddLabeledSpin(_inspectorContent, Tr("scene_editor.light_intensity"), LightEmissionConfig.MinIntensity, LightEmissionConfig.MaxIntensity, 0.2, val =>
        {
            var updatedRes = LightEmissionConfig.Create(em.Kind, em.ColorHex, (float)val, em.RangeMeters, em.SpotAngleDeg, em.CastShadow, em.IsDefaultOn);
            if (!updatedRes.IsSuccess) return;
            ApplyCmd(new SetSceneObjectLightEmissionCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), obj.Id, updatedRes.Value!));
        }, em.Intensity);

        _fixtureRangeSpin = AddLabeledSpin(_inspectorContent, Tr("scene_editor.light_range"), LightEmissionConfig.MinRangeMeters, LightEmissionConfig.MaxRangeMeters, 0.5, val =>
        {
            var updatedRes = LightEmissionConfig.Create(em.Kind, em.ColorHex, em.Intensity, (float)val, em.SpotAngleDeg, em.CastShadow, em.IsDefaultOn);
            if (!updatedRes.IsSuccess) return;
            ApplyCmd(new SetSceneObjectLightEmissionCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), obj.Id, updatedRes.Value!));
        }, em.RangeMeters);
    }

    private void BuildLightInspector(SceneLight light)
    {
        _inspectorContent.AddChild(new Label { Text = light.Label, Modulate = new Color(1.0f, 0.90f, 0.65f) });
        _inspectorLabelEdit = new LineEdit { Text = light.Label, MaxLength = 80 };
        _inspectorLabelEdit.TextSubmitted += _ => CommitInspectorNumericAndLabelFields();
        _inspectorLabelEdit.FocusExited += CommitInspectorNumericAndLabelFields;
        _inspectorContent.AddChild(_inspectorLabelEdit);

        _inspectorPosX = AddLabeledSpin(_inspectorContent, Tr("scene_editor.axis_x"), SceneTransform.MinHorizontalMeters, SceneTransform.MaxHorizontalMeters, 0.25, _ => CommitInspectorNumericAndLabelFields(), light.Position.X);
        _inspectorPosY = AddLabeledSpin(_inspectorContent, Tr("scene_editor.axis_y"), SceneTransform.MinVerticalMeters, SceneTransform.MaxVerticalMeters, 0.25, _ => CommitInspectorNumericAndLabelFields(), light.Position.Y);
        _inspectorPosZ = AddLabeledSpin(_inspectorContent, Tr("scene_editor.axis_z"), SceneTransform.MinHorizontalMeters, SceneTransform.MaxHorizontalMeters, 0.25, _ => CommitInspectorNumericAndLabelFields(), light.Position.Z);

        if (light.Emission.Kind == SceneLightKind.Spot)
        {
            _inspectorPitch = AddLabeledSpin(_inspectorContent, Tr("scene_editor.sun_pitch"), SceneLight.MinPitchDeg, SceneLight.MaxPitchDeg, 5.0, _ => CommitInspectorNumericAndLabelFields(), light.PitchDeg);
            _inspectorYaw = AddLabeledSpin(_inspectorContent, Tr("scene_editor.sun_yaw"), 0.0, 359.0, 5.0, _ => CommitInspectorNumericAndLabelFields(), light.YawDeg);
            _inspectorSpotAngle = AddLabeledSpin(_inspectorContent, Tr("scene_editor.spot_angle"), LightEmissionConfig.MinSpotAngleDeg, LightEmissionConfig.MaxSpotAngleDeg, 5.0, _ => CommitInspectorNumericAndLabelFields(), light.Emission.SpotAngleDeg);
        }

        _inspectorLightIntensity = AddLabeledSpin(_inspectorContent, Tr("scene_editor.light_intensity"), LightEmissionConfig.MinIntensity, LightEmissionConfig.MaxIntensity, 0.2, _ => CommitInspectorNumericAndLabelFields(), light.Emission.Intensity);
        _inspectorLightRange = AddLabeledSpin(_inspectorContent, Tr("scene_editor.light_range"), LightEmissionConfig.MinRangeMeters, LightEmissionConfig.MaxRangeMeters, 0.5, _ => CommitInspectorNumericAndLabelFields(), light.Emission.RangeMeters);

        var colPicker = AddLabeledColor(_inspectorContent, Tr("scene_editor.light_color"), col =>
        {
            var hexRes = HexColor.Create("#" + col.ToHtml(false));
            if (!hexRes.IsSuccess) return;
            var emRes = LightEmissionConfig.Create(light.Emission.Kind, hexRes.Value!, light.Emission.Intensity, light.Emission.RangeMeters, light.Emission.SpotAngleDeg, light.Emission.CastShadow, light.Emission.IsDefaultOn);
            if (!emRes.IsSuccess) return;
            ApplyCmd(new UpdateSceneLightCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), light.Id, light.Label, light.PitchDeg, light.YawDeg, emRes.Value!));
        });
        colPicker.Color = Color.FromHtml(light.Emission.ColorHex.Value);

        var onToggle = new CheckButton { Text = Tr("scene_editor.light_default_on"), ButtonPressed = light.Emission.IsDefaultOn };
        onToggle.Toggled += isOn => ApplyCmd(new UpdateSceneLightCommand(
            Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), light.Id, light.Label, light.PitchDeg, light.YawDeg, light.Emission.WithIsDefaultOn(isOn)));
        _inspectorContent.AddChild(onToggle);

        var shadowToggle = new CheckButton { Text = Tr("scene_editor.light_cast_shadow"), ButtonPressed = light.Emission.CastShadow };
        shadowToggle.Toggled += cast => ApplyCmd(new UpdateSceneLightCommand(
            Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), light.Id, light.Label, light.PitchDeg, light.YawDeg, light.Emission.WithCastShadow(cast)));
        _inspectorContent.AddChild(shadowToggle);

        var doc = _services?.SceneEditor.CurrentState.CurrentScene;
        if (doc is not null)
        {
            var floorOption = new OptionButton();
            foreach (var f in doc.Floors.OrderBy(f => f.Index))
            {
                floorOption.AddItem(f.Name);
                floorOption.SetItemMetadata(floorOption.ItemCount - 1, f.Id.ToString("D"));
                if (light.FloorId == f.Id)
                {
                    floorOption.Selected = floorOption.ItemCount - 1;
                }
            }

            floorOption.ItemSelected += idx =>
            {
                if (_isBindingUi) return;
                var targetFloorId = Guid.Parse(floorOption.GetItemMetadata((int)idx).AsString());
                ApplyCmd(new MoveSceneItemsToFloorCommand(
                    Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), targetFloorId,
                    [], [], [light.Id]));
            };
            _inspectorContent.AddChild(new Label { Text = Tr("scene_editor.move_to_floor") });
            _inspectorContent.AddChild(floorOption);
        }

        var hideBtn = new Button { Text = Tr("scene_editor.action_hide") };
        hideBtn.Pressed += () => SetSelectionVisibility(false);
        _inspectorContent.AddChild(hideBtn);

        var delBtn = new Button { Text = Tr("scene_editor.action_delete") };
        delBtn.Pressed += DeleteSelection;
        _inspectorContent.AddChild(delBtn);
    }

    private void OnStageSelectionChanged(IReadOnlyList<Guid> objIds, Guid? lightId)
    {
        _selectedObjectIds.Clear();
        _selectedObjectIds.AddRange(objIds);
        _selectedLightId = lightId;
        RebuildInspector();
    }

    private void OnStagePlacementClicked(Vec3Value localFloorPos)
    {
        if (_pendingAssetId is null || _services?.SceneEditor.CurrentState.CurrentScene is null) return;
        var state = _services.SceneEditor.CurrentState;
        var def = _pendingAssetSource == SceneAssetSource.InternalCatalog ? _services.AssetCatalog?.FindById(_pendingAssetId) : null;

        ObjectInteractiveState? inter = null;
        LightEmissionConfig? lightEm = null;
        if (def?.Interactivity == SceneInteractivityKind.Door)
        {
            inter = new ObjectInteractiveState(DefaultDoorOpen: false, DefaultLightOn: null);
        }
        else if (def?.DefaultLight is not null)
        {
            inter = new ObjectInteractiveState(DefaultDoorOpen: null, DefaultLightOn: def.DefaultLight.IsDefaultOn);
            lightEm = LightEmissionConfig.FromDefaults(def.DefaultLight);
        }

        var transform = SceneTransform.Create(localFloorPos, _stage.GhostRotationDeg, 1.0f).Value!;
        var objRes = SceneObject.Create(Guid.NewGuid(), _pendingAssetSource, _pendingAssetId, null, state.ActiveFloorId, null, transform, true, inter, lightEm);
        if (!objRes.IsSuccess)
        {
            ShowError(Tr(ErrorMessageMapper.ToTranslationKey(objRes.Error!.Code)));
            return;
        }

        ApplyCmd(new PlaceSceneObjectCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), objRes.Value!));
    }

    private void OnStageDragFinished(Dictionary<Guid, Vec3Value> moved)
    {
        var doc = _services?.SceneEditor.CurrentState.CurrentScene;
        if (doc is null || moved.Count == 0) return;

        var updates = new List<SceneObjectTransformUpdate>();
        foreach (var (id, pos) in moved)
        {
            var obj = doc.Objects.FirstOrDefault(o => o.Id == id);
            if (obj is null) continue;
            updates.Add(new SceneObjectTransformUpdate(id, SceneTransform.Create(pos, obj.Transform.RotationYDeg, obj.Transform.Scale).Value!));
        }

        if (updates.Count > 0)
        {
            ApplyCmd(new TransformSceneObjectsCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), updates));
        }
    }

    private void OnStageLightDragFinished(Guid lightId, Vec3Value newPos) =>
        ApplyCmd(new MoveSceneLightCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), lightId, newPos));

    private void OnMissingAssetsDetected(int count)
    {
        _missingAssetsCount = count;
        UpdateWarningBanner(_services?.SceneEditor.CurrentState);
    }

    private void CommitSceneName()
    {
        if (_isBindingUi || _services?.SceneEditor.CurrentState.CurrentScene is null) return;
        var current = _services.SceneEditor.CurrentState.CurrentScene.Name;
        if (_sceneNameEdit.Text.Trim() != current)
        {
            ApplyCmd(new RenameSceneCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), _sceneNameEdit.Text));
        }
    }

    private void CommitActiveFloorRename()
    {
        if (_isBindingUi || _services?.SceneEditor.CurrentState.CurrentScene is null) return;
        var state = _services.SceneEditor.CurrentState;
        var floor = state.CurrentScene!.Floors.FirstOrDefault(f => f.Id == state.ActiveFloorId);
        if (floor is not null && _activeFloorNameEdit.Text.Trim() != floor.Name)
        {
            ApplyCmd(new RenameSceneFloorCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), floor.Id, _activeFloorNameEdit.Text));
        }
    }

    private void CommitInspectorNumericAndLabelFields()
    {
        if (_isBindingUi || _services?.SceneEditor.CurrentState.CurrentScene is null) return;
        var doc = _services.SceneEditor.CurrentState.CurrentScene;

        if (_selectedLightId is not null)
        {
            var light = doc.Lights.FirstOrDefault(l => l.Id == _selectedLightId.Value);
            if (light is null) return;

            var newPos = new Vec3Value(
                (float)(_inspectorPosX?.Value ?? light.Position.X),
                (float)(_inspectorPosY?.Value ?? light.Position.Y),
                (float)(_inspectorPosZ?.Value ?? light.Position.Z));
            if (newPos != light.Position)
            {
                ApplyCmd(new MoveSceneLightCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), light.Id, newPos));
            }

            var newLabel = _inspectorLabelEdit?.Text.Trim() ?? light.Label;
            var newPitch = (float)(_inspectorPitch?.Value ?? light.PitchDeg);
            var newYaw = SceneTransform.NormalizeAngle((float)(_inspectorYaw?.Value ?? light.YawDeg));
            var newInt = (float)(_inspectorLightIntensity?.Value ?? light.Emission.Intensity);
            var newRng = (float)(_inspectorLightRange?.Value ?? light.Emission.RangeMeters);
            var newAng = (float)(_inspectorSpotAngle?.Value ?? light.Emission.SpotAngleDeg);
            if (newLabel != light.Label || MathF.Abs(newPitch - light.PitchDeg) > 0.01f || MathF.Abs(newYaw - light.YawDeg) > 0.01f ||
                MathF.Abs(newInt - light.Emission.Intensity) > 0.01f || MathF.Abs(newRng - light.Emission.RangeMeters) > 0.01f ||
                MathF.Abs(newAng - light.Emission.SpotAngleDeg) > 0.01f)
            {
                var em = LightEmissionConfig.Create(light.Emission.Kind, light.Emission.ColorHex, newInt, newRng, newAng, light.Emission.CastShadow, light.Emission.IsDefaultOn).Value!;
                ApplyCmd(new UpdateSceneLightCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), light.Id, string.IsNullOrWhiteSpace(newLabel) ? light.Label : newLabel, newPitch, newYaw, em));
            }

            return;
        }

        if (_selectedObjectIds.Count == 1)
        {
            var obj = doc.Objects.FirstOrDefault(o => o.Id == _selectedObjectIds[0]);
            if (obj is null) return;

            var lbl = string.IsNullOrWhiteSpace(_inspectorLabelEdit?.Text) ? null : _inspectorLabelEdit!.Text.Trim();
            if (lbl != obj.Label)
            {
                ApplyCmd(new SetSceneObjectLabelCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), obj.Id, lbl));
            }

            if (_inspectorPosX is not null && _inspectorPosY is not null && _inspectorPosZ is not null &&
                _inspectorRotY is not null && _inspectorScale is not null)
            {
                var pos = new Vec3Value((float)_inspectorPosX.Value, (float)_inspectorPosY.Value, (float)_inspectorPosZ.Value);
                var rot = SceneTransform.NormalizeAngle((float)_inspectorRotY.Value);
                var scl = (float)_inspectorScale.Value;
                var tr = SceneTransform.Create(pos, rot, scl).Value;
                if (tr is not null && (pos != obj.Transform.Position || MathF.Abs(rot - obj.Transform.RotationYDeg) > 0.01f || MathF.Abs(scl - obj.Transform.Scale) > 0.001f))
                {
                    ApplyCmd(new TransformSceneObjectsCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), [new SceneObjectTransformUpdate(obj.Id, tr)]));
                }
            }
        }
    }

    private void RotateSelectionOrGhost(int dir)
    {
        if (_pendingAssetId is not null)
        {
            _stage.RotateGhost(dir);
            return;
        }

        var doc = _services?.SceneEditor.CurrentState.CurrentScene;
        if (doc is null || _selectedObjectIds.Count == 0) return;

        var updates = new List<SceneObjectTransformUpdate>();
        foreach (var id in _selectedObjectIds)
        {
            var obj = doc.Objects.FirstOrDefault(o => o.Id == id);
            if (obj is null) continue;
            var newRot = SceneTransform.NormalizeAngle(obj.Transform.RotationYDeg + dir * _angleStepDeg);
            updates.Add(new SceneObjectTransformUpdate(id, SceneTransform.Create(obj.Transform.Position, newRot, obj.Transform.Scale).Value!));
        }

        if (updates.Count > 0)
        {
            ApplyCmd(new TransformSceneObjectsCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), updates));
        }
    }

    private void ElevateSelection(float deltaY)
    {
        var doc = _services?.SceneEditor.CurrentState.CurrentScene;
        if (doc is null) return;

        if (_selectedLightId is not null)
        {
            var l = doc.Lights.FirstOrDefault(x => x.Id == _selectedLightId.Value);
            if (l is not null)
            {
                var p = SceneTransform.ClampPosition(new Vec3Value(l.Position.X, l.Position.Y + deltaY, l.Position.Z));
                ApplyCmd(new MoveSceneLightCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), l.Id, p));
            }

            return;
        }

        var updates = new List<SceneObjectTransformUpdate>();
        foreach (var id in _selectedObjectIds)
        {
            var obj = doc.Objects.FirstOrDefault(o => o.Id == id);
            if (obj is null) continue;
            var p = SceneTransform.ClampPosition(new Vec3Value(obj.Transform.Position.X, obj.Transform.Position.Y + deltaY, obj.Transform.Position.Z));
            updates.Add(new SceneObjectTransformUpdate(id, SceneTransform.Create(p, obj.Transform.RotationYDeg, obj.Transform.Scale).Value!));
        }

        if (updates.Count > 0)
        {
            ApplyCmd(new TransformSceneObjectsCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), updates));
        }
    }

    private void DuplicateSelection()
    {
        var doc = _services?.SceneEditor.CurrentState.CurrentScene;
        if (doc is null || _selectedObjectIds.Count == 0) return;

        var selectedSet = _selectedObjectIds.ToHashSet();
        var map = _selectedObjectIds.ToDictionary(id => id, _ => Guid.NewGuid());
        var newGroupIdMap = new Dictionary<Guid, Guid>();
        foreach (var grp in doc.Groups)
        {
            var members = doc.Objects.Where(o => o.GroupId == grp.Id).ToArray();
            if (members.Length >= 2 && members.All(m => selectedSet.Contains(m.Id)))
            {
                newGroupIdMap[grp.Id] = Guid.NewGuid();
            }
        }

        var offset = new Vec3Value(_gridSnapEnabled ? _gridStepMeters : 0.5f, 0.0f, 0.0f);
        if (ApplyCmd(new DuplicateSceneObjectsCommand(
                Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(),
                _selectedObjectIds.ToArray(), offset, map,
                newGroupIdMap.Count > 0 ? newGroupIdMap : null)))
        {
            _selectedObjectIds.Clear();
            _selectedObjectIds.AddRange(map.Values);
            _stage.SetSelection(_selectedObjectIds, null);
        }
    }

    private void GroupSelection()
    {
        if (_selectedObjectIds.Count < 2) return;
        ApplyCmd(new GroupSceneObjectsCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), Guid.NewGuid(), Tr("scene_editor.default_group_name"), _selectedObjectIds.ToArray()));
    }

    private void UngroupSelection()
    {
        var doc = _services?.SceneEditor.CurrentState.CurrentScene;
        if (doc is null || _selectedObjectIds.Count == 0) return;
        var grpId = doc.Objects.Where(o => _selectedObjectIds.Contains(o.Id)).Select(o => o.GroupId).FirstOrDefault(g => g is not null);
        if (grpId is not null)
        {
            ApplyCmd(new UngroupSceneObjectsCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), grpId.Value));
        }
    }

    private void SetSelectionVisibility(bool visible)
    {
        if (_selectedLightId is not null)
        {
            ApplyCmd(new SetSceneLightVisibilityCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), _selectedLightId.Value, visible));
        }
        else if (_selectedObjectIds.Count > 0)
        {
            var doc = _services?.SceneEditor.CurrentState.CurrentScene;
            var selectedSet = _selectedObjectIds.ToHashSet();
            var groupIds = doc is null
                ? Array.Empty<Guid>()
                : doc.Groups
                    .Where(g =>
                    {
                        var members = doc.Objects.Where(o => o.GroupId == g.Id).ToArray();
                        return members.Length > 0 && members.All(m => selectedSet.Contains(m.Id));
                    })
                    .Select(g => g.Id)
                    .ToArray();
            ApplyCmd(new SetSceneObjectsVisibilityCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), _selectedObjectIds.ToArray(), groupIds, visible));
        }
    }

    private void ShowAllHiddenOnActiveFloor()
    {
        var state = _services?.SceneEditor.CurrentState;
        if (state?.CurrentScene is null) return;
        var floorId = state.ActiveFloorId;
        var hiddenObjIds = state.CurrentScene.Objects.Where(o => o.FloorId == floorId && !o.IsVisibleInEditor).Select(o => o.Id).ToArray();
        var hiddenGrpIds = state.CurrentScene.Groups.Where(g => g.FloorId == floorId && !g.IsVisibleInEditor).Select(g => g.Id).ToArray();
        if (hiddenObjIds.Length > 0 || hiddenGrpIds.Length > 0)
        {
            ApplyCmd(new SetSceneObjectsVisibilityCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), hiddenObjIds, hiddenGrpIds, true));
        }

        foreach (var l in state.CurrentScene.Lights.Where(l => l.FloorId == floorId && !l.IsVisibleInEditor))
        {
            ApplyCmd(new SetSceneLightVisibilityCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), l.Id, true));
        }
    }

    private void DeleteSelection()
    {
        if (_selectedLightId is not null)
        {
            var id = _selectedLightId.Value;
            _selectedLightId = null;
            ApplyCmd(new RemoveSceneLightCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), id));
        }
        else if (_selectedObjectIds.Count > 0)
        {
            var ids = _selectedObjectIds.ToArray();
            _selectedObjectIds.Clear();
            ApplyCmd(new RemoveSceneObjectsCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), ids));
        }
    }

    private void OnAddFloorPressed()
    {
        var doc = _services?.SceneEditor.CurrentState.CurrentScene;
        if (doc is null) return;
        var name = _newFloorNameEdit.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            name = string.Format(Tr("scene_editor.default_floor_name"), doc.Floors.Count);
        }

        var id = Guid.NewGuid();
        if (ApplyCmd(new AddSceneFloorCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), id, name, (float)_newFloorHeightSpin.Value)))
        {
            _newFloorNameEdit.Text = string.Empty;
            _services!.SceneEditor.SetActiveFloor(id);
        }
    }

    private void RequestDeleteActiveFloor()
    {
        var state = _services?.SceneEditor.CurrentState;
        if (state?.CurrentScene is null || state.CurrentScene.Floors.Count <= FloorDefinition.MinFloors) return;
        var floor = state.CurrentScene.Floors.FirstOrDefault(f => f.Id == state.ActiveFloorId);
        if (floor is null) return;

        var objCount = state.CurrentScene.Objects.Count(o => o.FloorId == floor.Id);
        var lightCount = state.CurrentScene.Lights.Count(l => l.FloorId == floor.Id);
        _pendingDeleteFloorId = floor.Id;
        _deleteFloorDialog.DialogText = string.Format(Tr("scene_editor.delete_floor_message"), floor.Name, objCount, lightCount);
        _deleteFloorDialog.PopupCentered();
    }

    private void OnDeleteFloorConfirmed()
    {
        if (_pendingDeleteFloorId is null) return;
        var floorId = _pendingDeleteFloorId.Value;
        _pendingDeleteFloorId = null;
        ApplyCmd(new RemoveSceneFloorCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), floorId));
    }

    private void ApplyBasePlaneFromUi()
    {
        if (_isBindingUi) return;
        var size = (BasePlaneSize)_basePlaneSizeOption.GetSelectedId();
        var surface = (BasePlaneSurface)_basePlaneSurfaceOption.GetSelectedId();
        var bp = BasePlaneConfig.Create(size, surface).Value;
        if (bp is not null)
        {
            ApplyCmd(new SetBasePlaneCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), bp));
        }
    }

    private void ApplyAtmosphereFromUi()
    {
        if (_isBindingUi || _services?.SceneEditor.CurrentState.CurrentScene is null) return;
        var current = _services.SceneEditor.CurrentState.CurrentScene.Atmosphere;
        var sunHexRes = HexColor.Create("#" + _sunColorPicker.Color.ToHtml(false));
        var ambHexRes = HexColor.Create("#" + _ambientColorPicker.Color.ToHtml(false));
        var fogHexRes = HexColor.Create("#" + _fogColorPicker.Color.ToHtml(false));
        var sunHex = sunHexRes.IsSuccess ? sunHexRes.Value! : current.SunColorHex;
        var ambHex = ambHexRes.IsSuccess ? ambHexRes.Value! : current.AmbientColorHex;
        var fogHex = fogHexRes.IsSuccess ? fogHexRes.Value! : current.FogColorHex;
        var atmoRes = AtmosphereConfig.Create(
            current.Preset,
            current.SkyTopColorHex,
            current.SkyHorizonColorHex,
            ambHex,
            (float)_ambientEnergySpin.Value,
            sunHex,
            (float)_sunEnergySpin.Value,
            (float)_sunPitchSpin.Value,
            SceneTransform.NormalizeAngle((float)_sunYawSpin.Value),
            _fogEnabledToggle.ButtonPressed,
            fogHex,
            (float)_fogDensitySpin.Value);
        if (!atmoRes.IsSuccess) return;
        ApplyCmd(new UpdateAtmosphereSettingsCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), atmoRes.Value!));
    }

    private void AddFreeLight(SceneLightKind kind)
    {
        var state = _services?.SceneEditor.CurrentState;
        if (state?.CurrentScene is null) return;
        var hex = HexColor.FromKnown("#FFE4B5");
        var em = LightEmissionConfig.Create(kind, hex, 1.8f, 10.0f, 45.0f, false, true).Value!;
        var label = kind == SceneLightKind.Spot ? Tr("scene_editor.light_spot") : Tr("scene_editor.light_point");
        var light = SceneLight.Create(Guid.NewGuid(), label, state.ActiveFloorId, new Vec3Value(0.0f, 2.5f, 0.0f), -65.0f, 0.0f, em, true).Value!;
        if (ApplyCmd(new AddSceneLightCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), SceneId(), light)))
        {
            _selectedObjectIds.Clear();
            _selectedLightId = light.Id;
            _stage.SetSelection([], light.Id);
            RebuildInspector();
        }
    }

    private void ResetCameraView()
    {
        var state = _services?.SceneEditor.CurrentState;
        if (state?.CurrentScene is null) return;
        var elev = state.CurrentScene.GetFloorElevation(state.ActiveFloorId);
        _stage.CameraController.ResetView(elev, (int)state.CurrentScene.BasePlane.SizeMeters);
    }

    private void UpdateCameraToggleLabel()
    {
        if (_stage?.CameraController is null) return;
        _cameraToggleButton.Text = _stage.CameraController.Mode == SceneCameraMode.TopDownIsometric
            ? Tr("scene_editor.camera_topdown")
            : Tr("scene_editor.camera_free");
    }

    private void UpdateWarningBanner(SceneEditorState? state)
    {
        var msgs = new List<string>();
        if (state is not null)
        {
            foreach (var w in state.ActiveWarnings)
            {
                msgs.Add(Tr(ErrorMessageMapper.ToTranslationKey(w.Code)));
            }
        }

        if (_missingAssetsCount > 0)
        {
            msgs.Add(string.Format(Tr(ErrorMessageMapper.ToTranslationKey(WarningCode.MissingSceneAssetFallbackApplied)), _missingAssetsCount));
        }

        if (_favoritesWarning is not null)
        {
            msgs.Add(Tr(ErrorMessageMapper.ToTranslationKey(_favoritesWarning.Code)));
        }

        if (msgs.Count == 0)
        {
            _warningBanner.Visible = false;
            return;
        }

        _warningLabel.Text = string.Join(" ", msgs.Distinct());
        _warningBanner.Visible = true;
    }

    private bool ApplyCmd(IAppCommand cmd)
    {
        if (_services is null || IsBusy()) return false;
        var res = _services.SceneEditor.ApplyCommand(cmd);
        if (!res.IsSuccess)
        {
            ShowError(Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
            return false;
        }

        return true;
    }

    private bool IsTextInputFocused()
    {
        var owner = GetViewport().GuiGetFocusOwner();
        return owner is LineEdit or TextEdit or CodeEdit or SpinBox;
    }

    private bool IsBusy() => (_services?.SceneEditor.CurrentState.IsSaving ?? false) || _isImporting;
    private Guid ProjectId() => _services?.Workspace.CurrentState.CurrentProject?.Id ?? Guid.Empty;
    private Guid SceneId() => _services?.SceneEditor.CurrentState.CurrentScene?.Id ?? Guid.Empty;

    private string ResolveObjectDisplayName(SceneObject obj)
    {
        if (!string.IsNullOrWhiteSpace(obj.Label)) return obj.Label;
        if (obj.AssetSource == SceneAssetSource.InternalCatalog)
        {
            var def = _services?.AssetCatalog?.FindById(obj.AssetId);
            if (def is not null) return Tr(def.DisplayNameKey);
        }

        return obj.AssetId;
    }

    private string TranslateSlot(SceneStructuralSlot slot) => slot switch
    {
        SceneStructuralSlot.Floor => Tr("scene_slot.floor"),
        SceneStructuralSlot.Wall => Tr("scene_slot.wall"),
        SceneStructuralSlot.DoorWall => Tr("scene_slot.door_wall"),
        SceneStructuralSlot.WindowWall => Tr("scene_slot.window_wall"),
        SceneStructuralSlot.Pillar => Tr("scene_slot.pillar"),
        SceneStructuralSlot.Stairs => Tr("scene_slot.stairs"),
        SceneStructuralSlot.Roof => Tr("scene_slot.roof"),
        SceneStructuralSlot.Ramp => Tr("scene_slot.ramp"),
        SceneStructuralSlot.Elevation => Tr("scene_slot.elevation"),
        SceneStructuralSlot.Furniture => Tr("scene_slot.furniture"),
        SceneStructuralSlot.Outdoor => Tr("scene_slot.outdoor"),
        SceneStructuralSlot.LightFixture => Tr("scene_slot.light_fixture"),
        SceneStructuralSlot.Prop => Tr("scene_slot.prop"),
        _ => slot.ToString()
    };

    private static Label CreateSectionHeader(string text)
    {
        var lbl = new Label { Text = text, Modulate = new Color(0.75f, 0.85f, 1.0f) };
        lbl.AddThemeFontSizeOverride("font_size", 14);
        return lbl;
    }

    private static SpinBox AddLabeledSpin(
        VBoxContainer parent,
        string label,
        double min,
        double max,
        double step,
        Action<double> onChanged,
        double initial = 0.0)
    {
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = label, SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var spin = new SpinBox { MinValue = min, MaxValue = max, Step = step, Value = initial, CustomMinimumSize = new Vector2(100, 0) };
        spin.ValueChanged += val => onChanged(val);
        row.AddChild(spin);
        parent.AddChild(row);
        return spin;
    }

    private static ColorPickerButton AddLabeledColor(VBoxContainer parent, string label, Action<Color> onChanged)
    {
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = label, SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var picker = new ColorPickerButton { CustomMinimumSize = new Vector2(64, 24), EditAlpha = false };
        picker.ColorChanged += col => onChanged(col);
        row.AddChild(picker);
        parent.AddChild(row);
        return picker;
    }

    private static void SelectOptionById(OptionButton option, int id)
    {
        for (var i = 0; i < option.ItemCount; i++)
        {
            if (option.GetItemId(i) == id)
            {
                option.Selected = i;
                return;
            }
        }
    }

    private void ShowToast(string message)
    {
        _toastLabel.Text = message;
        _toastBanner.Visible = true;
        _toastRemaining = 3.0;
    }

    private void ShowError(string message)
    {
        _errorDialog.DialogText = message;
        _errorDialog.PopupCentered();
    }
}
