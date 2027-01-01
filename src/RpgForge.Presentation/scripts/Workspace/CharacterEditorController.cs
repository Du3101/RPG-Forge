using Godot;
using RpgForge.Application.Abstractions;
using RpgForge.Application.Commands;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using RpgForge.Presentation.Characters;
using RpgForge.Presentation.Localization;
using RpgForge.Presentation.Viewport;

namespace RpgForge.Presentation.Workspace;

public partial class CharacterEditorController : Control
{
    public event Action? RequestBackGallery;

    private const string PsxSurfaceShaderPath = "res://shaders/psx_surface.gdshader";

    private AppServices? _services;
    private bool _isBindingUi;
    private bool _isExporting;
    private string? _lastCatalogSilhouetteId;
    private double _toastRemainingSeconds;
    private readonly HashSet<string> _selectedTagFilters = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<(string Tag, CheckButton Button)> _tagFilterButtons = [];
    private readonly List<(Guid FieldId, LineEdit KeyEdit, LineEdit ValueEdit)> _freeFieldEditors = [];

    private Label _characterTitleLabel = null!;
    private Label _statusBadgeLabel = null!;
    private Button _backGalleryButton = null!;
    private Button _undoButton = null!;
    private Button _redoButton = null!;
    private Button _exportButton = null!;
    private Button _saveButton = null!;
    private PanelContainer _warningBanner = null!;
    private Label _warningLabel = null!;
    private Button _dismissWarningButton = null!;
    private PanelContainer _toastBanner = null!;
    private Label _toastLabel = null!;
    private AcceptDialog _errorDialog = null!;
    private FileDialog _exportFileDialog = null!;

    private TabContainer _tabs = null!;
    private VBoxContainer _appearanceContent = null!;
    private VBoxContainer _colorsContent = null!;
    private VBoxContainer _posesContent = null!;
    private VBoxContainer _sheetContent = null!;

    private SubViewportContainer _viewportContainer = null!;
    private ColorRect _postOverlay = null!;
    private ModularCharacterView _characterView = null!;
    private OrbitCameraController _cameraController = null!;
    private VisualProfileApplier? _visualProfileApplier;

    // Appearance controls
    private OptionButton _silhouetteOption = null!;
    private HSlider _heightSlider = null!;
    private Label _heightValueLabel = null!;
    private LineEdit _catalogSearchEdit = null!;
    private OptionButton _headOption = null!;
    private OptionButton _eyesOption = null!;
    private OptionButton _browsOption = null!;
    private OptionButton _mouthOption = null!;
    private OptionButton _detailOption = null!;
    private readonly Dictionary<ModularSlot, OptionButton> _segmentOptions = [];
    private readonly Dictionary<AccessorySlot, OptionButton> _accessoryOptions = [];
    private Label _hairHiddenBadge = null!;

    // Colors controls
    private readonly Dictionary<string, ColorPickerButton> _colorPickers = new(StringComparer.Ordinal);

    // Poses controls
    private OptionButton _poseOption = null!;
    private OptionButton _visualProfileOption = null!;
    private Button _resetCameraButton = null!;

    // Sheet controls
    private LineEdit _nameEdit = null!;
    private OptionButton _roleOption = null!;
    private LineEdit _ageEdit = null!;
    private LineEdit _occupationEdit = null!;
    private TextEdit _physicalEdit = null!;
    private TextEdit _personalityEdit = null!;
    private TextEdit _backstoryEdit = null!;
    private TextEdit _equipmentEdit = null!;
    private TextEdit _notesEdit = null!;
    private VBoxContainer _freeFieldsList = null!;
    private LineEdit _newFreeKeyEdit = null!;
    private LineEdit _newFreeValueEdit = null!;
    private Button _addFreeFieldButton = null!;

    public override void _Ready()
    {
        _characterTitleLabel = GetNode<Label>("%CharacterTitleLabel");
        _statusBadgeLabel = GetNode<Label>("%StatusBadgeLabel");
        _backGalleryButton = GetNode<Button>("%BackGalleryButton");
        _undoButton = GetNode<Button>("%UndoButton");
        _redoButton = GetNode<Button>("%RedoButton");
        _exportButton = GetNode<Button>("%ExportButton");
        _saveButton = GetNode<Button>("%SaveButton");
        _warningBanner = GetNode<PanelContainer>("%WarningBanner");
        _warningLabel = GetNode<Label>("%WarningLabel");
        _dismissWarningButton = GetNode<Button>("%DismissWarningButton");
        _toastBanner = GetNode<PanelContainer>("%ToastBanner");
        _toastLabel = GetNode<Label>("%ToastLabel");
        _errorDialog = GetNode<AcceptDialog>("%ErrorDialog");

        _tabs = GetNode<TabContainer>("%EditorTabs");
        _appearanceContent = GetNode<VBoxContainer>("%AppearanceContent");
        _colorsContent = GetNode<VBoxContainer>("%ColorsContent");
        _posesContent = GetNode<VBoxContainer>("%PosesContent");
        _sheetContent = GetNode<VBoxContainer>("%SheetContent");

        _viewportContainer = GetNode<SubViewportContainer>("%ViewportContainer");
        _postOverlay = GetNode<ColorRect>("%PostOverlay");
        _characterView = GetNode<ModularCharacterView>("%Viewport3DScene/ModularCharacterView");
        _cameraController = GetNode<OrbitCameraController>("%Viewport3DScene/OrbitCameraController");

        _exportFileDialog = new FileDialog
        {
            FileMode = FileDialog.FileModeEnum.SaveFile,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true,
            Title = Tr("gallery.export_dialog_title"),
            Filters = ["*.rpgchar.json"]
        };
        _exportFileDialog.FileSelected += OnExportFileSelected;
        AddChild(_exportFileDialog);

        ApplyTopLabels();
        BuildAppearanceTab();
        BuildColorsTab();
        BuildPosesTab();
        BuildSheetTab();

        _backGalleryButton.Pressed += () => { FlushPendingTextEdits(); RequestBackGallery?.Invoke(); };
        _undoButton.Pressed += () => { if (!IsBusy()) _services?.Editor.Undo(); };
        _redoButton.Pressed += () => { if (!IsBusy()) _services?.Editor.Redo(); };
        _exportButton.Pressed += OnExportPressed;
        _saveButton.Pressed += OnSavePressed;
        _dismissWarningButton.Pressed += () => _services?.Editor.ClearWarnings();
        _viewportContainer.GuiInput += @event => _cameraController.HandleViewportInput(@event);

        SetupVisualProfileApplier();
    }

    public void Initialize(AppServices services)
    {
        if (_services is not null)
        {
            _services.Editor.StateChanged -= OnEditorStateChanged;
        }

        _services = services;
        _services.Editor.StateChanged += OnEditorStateChanged;

        if (services.AssetCatalog is not null)
        {
            _characterView.Initialize(services.AssetCatalog, services.CorePackResourceRoot);
            PopulatePresetButtons();
        }
    }

    public void OpenEditor(CharacterDocument character, IReadOnlyList<AppWarning> initialWarnings)
    {
        if (_services?.Workspace.CurrentState.CurrentProject is null)
        {
            return;
        }

        _isExporting = false;
        var prevBinding = _isBindingUi;
        _isBindingUi = true;
        try
        {
            _selectedTagFilters.Clear();
            foreach (var (_, btn) in _tagFilterButtons)
            {
                btn.SetPressedNoSignal(false);
            }

            _catalogSearchEdit.Text = string.Empty;
            _lastCatalogSilhouetteId = null;
        }
        finally
        {
            _isBindingUi = prevBinding;
        }

        _services.Editor.OpenCharacter(character, _services.Workspace.CurrentState.CurrentProject, initialWarnings);
        RefreshCatalogDropdowns(character.Appearance.SilhouetteId);
        BindState(_services.Editor.CurrentState);
        _cameraController.ResetView();
    }

    public bool HasUnsavedChanges =>
        _services?.Editor.CurrentState.IsDirty == true || HasPendingUiTextEdits();

    public void FlushPendingTextEdits() => FlushPendingTextEdits(out _, out _);

    private void FlushPendingTextEdits(out ErrorCode? validationError, out Control? invalidControl)
    {
        validationError = null;
        invalidControl = null;

        if (_services?.Editor.CurrentState.CurrentCharacter is null ||
            _services.Workspace.CurrentState.CurrentProject is null || _isBindingUi)
        {
            return;
        }

        var c = _services.Editor.CurrentState.CurrentCharacter;
        var s = c.Sheet;
        var selectedRole = (CharacterRole)_roleOption.GetSelectedId();

        var nameChanged = !string.Equals(_nameEdit.Text, s.Name, StringComparison.Ordinal);
        var otherFixedChanged =
            selectedRole != s.Role ||
            !string.Equals(_ageEdit.Text, s.Age, StringComparison.Ordinal) ||
            !string.Equals(_occupationEdit.Text, s.Occupation, StringComparison.Ordinal) ||
            !string.Equals(_physicalEdit.Text, s.PhysicalDescription, StringComparison.Ordinal) ||
            !string.Equals(_personalityEdit.Text, s.Personality, StringComparison.Ordinal) ||
            !string.Equals(_backstoryEdit.Text, s.Backstory, StringComparison.Ordinal) ||
            !string.Equals(_equipmentEdit.Text, s.Equipment, StringComparison.Ordinal) ||
            !string.Equals(_notesEdit.Text, s.Notes, StringComparison.Ordinal);

        if (string.IsNullOrWhiteSpace(_nameEdit.Text))
        {
            validationError = ErrorCode.CharacterNameEmpty;
            invalidControl = _nameEdit;

            if (otherFixedChanged)
            {
                _services.Editor.ApplyCommand(new UpdateSheetFieldsCommand(
                    Guid.NewGuid(),
                    DateTimeOffset.UtcNow,
                    null,
                    _services.Workspace.CurrentState.CurrentProject.Id,
                    c.Id,
                    Name: s.Name,
                    Role: selectedRole,
                    Age: _ageEdit.Text,
                    Occupation: _occupationEdit.Text,
                    PhysicalDescription: _physicalEdit.Text,
                    Personality: _personalityEdit.Text,
                    Backstory: _backstoryEdit.Text,
                    Equipment: _equipmentEdit.Text,
                    Notes: _notesEdit.Text));
            }
        }
        else if (nameChanged || otherFixedChanged)
        {
            var res = _services.Editor.ApplyCommand(new UpdateSheetFieldsCommand(
                Guid.NewGuid(),
                DateTimeOffset.UtcNow,
                null,
                _services.Workspace.CurrentState.CurrentProject.Id,
                c.Id,
                Name: _nameEdit.Text,
                Role: selectedRole,
                Age: _ageEdit.Text,
                Occupation: _occupationEdit.Text,
                PhysicalDescription: _physicalEdit.Text,
                Personality: _personalityEdit.Text,
                Backstory: _backstoryEdit.Text,
                Equipment: _equipmentEdit.Text,
                Notes: _notesEdit.Text));

            if (!res.IsSuccess)
            {
                validationError = res.Error?.Code ?? ErrorCode.CharacterNameEmpty;
                invalidControl = _nameEdit;
            }
        }

        // Flush pending FreeFieldEntry LineEdit edits (skipping no-ops and validating empty keys).
        foreach (var (fieldId, keyEdit, valEdit) in _freeFieldEditors.ToArray())
        {
            if (!IsInstanceValid(keyEdit) || !IsInstanceValid(valEdit))
            {
                continue;
            }

            var currentChar = _services.Editor.CurrentState.CurrentCharacter;
            var entry = currentChar?.Sheet.FreeFields.FirstOrDefault(f => f.Id == fieldId);
            if (entry is null)
            {
                continue;
            }

            if (string.Equals(keyEdit.Text, entry.Key, StringComparison.Ordinal) &&
                string.Equals(valEdit.Text, entry.Value, StringComparison.Ordinal))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(keyEdit.Text))
            {
                validationError ??= ErrorCode.FreeFieldKeyEmpty;
                invalidControl ??= keyEdit;
                continue;
            }

            var fieldRes = _services.Editor.ApplyCommand(new UpdateFreeFieldCommand(
                Guid.NewGuid(),
                DateTimeOffset.UtcNow,
                null,
                _services.Workspace.CurrentState.CurrentProject.Id,
                currentChar!.Id,
                fieldId,
                keyEdit.Text,
                valEdit.Text));

            if (!fieldRes.IsSuccess)
            {
                validationError ??= fieldRes.Error?.Code ?? ErrorCode.FreeFieldKeyEmpty;
                invalidControl ??= keyEdit;
            }
        }
    }

    public async Task<bool> TrySaveAsync()
    {
        if (_services is null || IsBusy())
        {
            return false;
        }

        FlushPendingTextEdits(out var validationError, out var invalidControl);

        if (validationError is not null)
        {
            _tabs.CurrentTab = 3; // Sheet tab
            if (invalidControl is not null && IsInstanceValid(invalidControl))
            {
                invalidControl.GrabFocus();
            }

            ShowError(Tr(ErrorMessageMapper.ToTranslationKey(validationError.Value)), "workspace.error_dialog_title");
            return false;
        }

        var res = await _services.Editor.SaveAsync();
        if (!res.IsSuccess)
        {
            if (res.Error?.Code == ErrorCode.CharacterNameEmpty)
            {
                _tabs.CurrentTab = 3;
                _nameEdit.GrabFocus();
            }

            ShowError(Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)), "workspace.error_dialog_title");
            return false;
        }

        if (_services.Editor.CurrentState.CurrentCharacter is not null)
        {
            _services.Gallery.UpsertInMemorySummary(_services.Editor.CurrentState.CurrentCharacter);
        }

        ShowToast(Tr("workspace.save_success_toast"));
        return true;
    }

    public override void _Process(double delta)
    {
        if (_toastRemainingSeconds > 0.0)
        {
            _toastRemainingSeconds -= delta;
            if (_toastRemainingSeconds <= 0.0)
            {
                _toastBanner.Visible = false;
            }
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!Visible || @event is not InputEventKey key || !key.Pressed || key.Echo)
        {
            return;
        }

        if (_errorDialog.Visible && key.Keycode == Key.Escape)
        {
            _errorDialog.Hide();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_exportFileDialog.Visible && key.Keycode == Key.Escape)
        {
            _exportFileDialog.Hide();
            GetViewport().SetInputAsHandled();
            return;
        }

        var focusOwner = GetViewport().GuiGetFocusOwner();
        var isTyping = focusOwner is LineEdit or TextEdit;

        if (key.CtrlPressed && key.Keycode == Key.S)
        {
            OnSavePressed();
            GetViewport().SetInputAsHandled();
        }
        else if (!isTyping && key.CtrlPressed && key.Keycode == Key.Z)
        {
            if (!IsBusy()) _services?.Editor.Undo();
            GetViewport().SetInputAsHandled();
        }
        else if (!isTyping && key.CtrlPressed && key.Keycode == Key.Y)
        {
            if (!IsBusy()) _services?.Editor.Redo();
            GetViewport().SetInputAsHandled();
        }
        else if (!isTyping && !key.CtrlPressed && !key.AltPressed && key.Keycode == Key.R)
        {
            _cameraController.ResetView();
            GetViewport().SetInputAsHandled();
        }
    }

    private void ApplyTopLabels()
    {
        GetNode<Label>("%EditorSubtitleLabel").Text = Tr("editor.title");
        _backGalleryButton.Text = Tr("editor.back_gallery");
        _undoButton.Text = Tr("editor.undo");
        _redoButton.Text = Tr("editor.redo");
        _exportButton.Text = Tr("editor.export_button");
        _saveButton.Text = Tr("workspace.save_button");
        _dismissWarningButton.Text = Tr("workspace.dismiss_warning");
        _errorDialog.Title = Tr("home.error_dialog_title");
        _errorDialog.OkButtonText = Tr("home.close_button");

        _tabs.SetTabTitle(0, Tr("editor.tab_appearance"));
        _tabs.SetTabTitle(1, Tr("editor.tab_colors"));
        _tabs.SetTabTitle(2, Tr("editor.tab_poses"));
        _tabs.SetTabTitle(3, Tr("editor.tab_sheet"));
    }

    private void SetupVisualProfileApplier()
    {
        var stageMeshes = new List<MeshInstance3D>();
        var sceneRoot = GetNode("%Viewport3DScene");
        foreach (var nodeName in new[] { "StageFloor", "StagePedestal", "BackdropPillarLeft", "BackdropPillarRight" })
        {
            var mesh = sceneRoot.GetNodeOrNull<MeshInstance3D>(nodeName);
            if (mesh is not null) stageMeshes.Add(mesh);
        }

        if (ResourceLoader.Exists(PsxSurfaceShaderPath))
        {
            var shader = GD.Load<Shader>(PsxSurfaceShaderPath);
            if (shader is not null)
            {
                _visualProfileApplier = new VisualProfileApplier(_viewportContainer, _postOverlay, shader, _characterView, stageMeshes);
            }
        }
    }

    private void BuildAppearanceTab()
    {
        // Presets (always visible at top — progressive disclosure)
        _appearanceContent.AddChild(MakeSectionHeader(Tr("editor.section_presets")));
        var presetsBox = new VBoxContainer { Name = "PresetsBox" };
        presetsBox.AddThemeConstantOverride("separation", 4);
        _appearanceContent.AddChild(presetsBox);

        // Base (always visible at top)
        _appearanceContent.AddChild(MakeSectionHeader(Tr("editor.section_base")));
        _silhouetteOption = new OptionButton();
        _silhouetteOption.ItemSelected += OnSilhouetteSelected;
        _appearanceContent.AddChild(_silhouetteOption);

        _heightValueLabel = new Label();
        _appearanceContent.AddChild(_heightValueLabel);
        _heightSlider = new HSlider { MinValue = 0.85, MaxValue = 1.15, Step = 0.01, Value = 1.00 };
        _heightSlider.ValueChanged += OnHeightChanged;
        _appearanceContent.AddChild(_heightSlider);

        // Compact multi-tag OR filter + search bar
        _catalogSearchEdit = new LineEdit { PlaceholderText = Tr("editor.catalog_search_placeholder") };
        _catalogSearchEdit.TextChanged += _ => RefreshCurrentCatalog();
        _appearanceContent.AddChild(_catalogSearchEdit);

        var tagRow = new HFlowContainer();
        tagRow.AddThemeConstantOverride("h_separation", 6);
        foreach (var (tag, key) in new[] { ("urban", "editor.tag_urban"), ("medieval", "editor.tag_medieval"), ("sci_fi", "editor.tag_scifi") })
        {
            var btn = new CheckButton { Text = Tr(key) };
            var captured = tag;
            btn.Toggled += pressed =>
            {
                if (_isBindingUi) return;
                if (pressed) _selectedTagFilters.Add(captured);
                else _selectedTagFilters.Remove(captured);
                RefreshCurrentCatalog();
            };
            _tagFilterButtons.Add((captured, btn));
            tagRow.AddChild(btn);
        }
        _appearanceContent.AddChild(tagRow);

        // Collapsible Face section
        var faceBody = AddCollapsibleSection(_appearanceContent, Tr("editor.section_face"), expanded: false);
        _headOption = AddLabeledOption(faceBody, Tr("editor.head_label"), _ => OnFaceChanged());
        _eyesOption = AddLabeledOption(faceBody, Tr("editor.eyes_label"), _ => OnFaceChanged());
        _browsOption = AddLabeledOption(faceBody, Tr("editor.brows_label"), _ => OnFaceChanged());
        _mouthOption = AddLabeledOption(faceBody, Tr("editor.mouth_label"), _ => OnFaceChanged());
        _detailOption = AddLabeledOption(faceBody, Tr("editor.detail_label"), _ => OnFaceChanged());

        // Collapsible Garments section (4 slots)
        var garmentsBody = AddCollapsibleSection(_appearanceContent, Tr("editor.section_garments"), expanded: true);
        foreach (var (slot, key) in new[]
        {
            (ModularSlot.Upper, "editor.slot_upper"),
            (ModularSlot.Lower, "editor.slot_lower"),
            (ModularSlot.Hands, "editor.slot_hands"),
            (ModularSlot.Feet, "editor.slot_feet")
        })
        {
            var s = slot;
            _segmentOptions[slot] = AddLabeledOption(garmentsBody, Tr(key), idx => OnSegmentSelected(s, idx));
        }

        // Collapsible Accessories section (5 slots + hidesHair badge)
        var accBody = AddCollapsibleSection(_appearanceContent, Tr("editor.section_accessories"), expanded: false);
        foreach (var (slot, key) in new[]
        {
            (AccessorySlot.Hair, "editor.slot_hair"),
            (AccessorySlot.Headwear, "editor.slot_headwear"),
            (AccessorySlot.Facewear, "editor.slot_facewear"),
            (AccessorySlot.Back, "editor.slot_back"),
            (AccessorySlot.RightHand, "editor.slot_right_hand")
        })
        {
            var s = slot;
            _accessoryOptions[slot] = AddLabeledOption(accBody, Tr(key), idx => OnAccessorySelected(s, idx));
            if (slot == AccessorySlot.Hair)
            {
                _hairHiddenBadge = new Label
                {
                    Text = Tr("editor.hair_hidden_by_headwear"),
                    Modulate = new Color(1.0f, 0.85f, 0.50f),
                    AutowrapMode = TextServer.AutowrapMode.WordSmart,
                    Visible = false
                };
                _hairHiddenBadge.AddThemeFontSizeOverride("font_size", 11);
                accBody.AddChild(_hairHiddenBadge);
            }
        }
    }

    private void PopulatePresetButtons()
    {
        var presetsBox = _appearanceContent.GetNodeOrNull<VBoxContainer>("PresetsBox");
        if (presetsBox is null || _services?.AssetCatalog is null) return;

        foreach (var child in presetsBox.GetChildren()) child.QueueFree();
        foreach (var preset in _services.AssetCatalog.GetPresets())
        {
            var btn = new Button { Text = Tr(preset.DisplayNameKey) };
            var presetId = preset.Id;
            btn.Pressed += () => ApplyCommandAndShowError(new ApplyAppearancePresetCommand(
                Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(), presetId));
            presetsBox.AddChild(btn);
        }
    }

    private void BuildColorsTab()
    {
        _colorsContent.AddChild(MakeSectionHeader(Tr("editor.color_presets")));
        AddPaletteButton("editor.palette_urban", "#D4AD90", "#3A2E26", "#3B281E", "#7A5236", "#4A6588", "#5C4A3C", "#3C3028", "#5C5442");
        AddPaletteButton("editor.palette_medieval", "#C89B7B", "#4B6E52", "#52321E", "#7E322C", "#4E463C", "#8C949E", "#4A3426", "#6E2824");
        AddPaletteButton("editor.palette_cyber", "#E0BEA4", "#3ED6E0", "#2A2438", "#323A4E", "#2B3140", "#3B4254", "#252936", "#3D4459");

        _colorsContent.AddChild(new HSeparator());
        AddColorPicker("skin", "editor.color_skin");
        AddColorPicker("eyes", "editor.color_eyes");
        AddColorPicker("hair", "editor.color_hair");
        AddColorPicker("upper", "editor.color_upper");
        AddColorPicker("lower", "editor.color_lower");
        AddColorPicker("hands", "editor.color_hands");
        AddColorPicker("feet", "editor.color_feet");
        AddColorPicker("accessory", "editor.color_accessory");
    }

    private void AddPaletteButton(string labelKey, string skin, string eyes, string hair, string upper, string lower, string hands, string feet, string acc)
    {
        var btn = new Button { Text = Tr(labelKey) };
        btn.Pressed += () => ApplyCommandAndShowError(new SetColorPaletteCommand(
            Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(),
            SkinHex: skin, EyesHex: eyes, HairHex: hair, UpperHex: upper, LowerHex: lower, HandsHex: hands, FeetHex: feet, AccessoryHex: acc));
        _colorsContent.AddChild(btn);
    }

    private void AddColorPicker(string key, string labelKey)
    {
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = Tr(labelKey), SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var picker = new ColorPickerButton { CustomMinimumSize = new Vector2(88, 28), EditAlpha = false };
        picker.ColorChanged += col =>
        {
            if (_isBindingUi) return;
            var hex = $"#{col.ToHtml(false).ToUpperInvariant()}";
            var cmd = key switch
            {
                "skin" => new SetColorPaletteCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(), SkinHex: hex),
                "eyes" => new SetColorPaletteCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(), EyesHex: hex),
                "hair" => new SetColorPaletteCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(), HairHex: hex),
                "upper" => new SetColorPaletteCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(), UpperHex: hex),
                "lower" => new SetColorPaletteCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(), LowerHex: hex),
                "hands" => new SetColorPaletteCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(), HandsHex: hex),
                "feet" => new SetColorPaletteCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(), FeetHex: hex),
                _ => new SetColorPaletteCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(), AccessoryHex: hex)
            };
            ApplyCommandAndShowError(cmd);
        };
        row.AddChild(picker);
        _colorPickers[key] = picker;
        _colorsContent.AddChild(row);
    }

    private void BuildPosesTab()
    {
        _posesContent.AddChild(MakeSectionHeader(Tr("editor.pose_section")));
        _poseOption = new OptionButton();
        _poseOption.AddItem(Tr("editor.pose_idle"), (int)CharacterPose.Idle);
        _poseOption.AddItem(Tr("editor.pose_walk"), (int)CharacterPose.Walk);
        _poseOption.AddItem(Tr("editor.pose_neutral"), (int)CharacterPose.Neutral);
        _poseOption.AddItem(Tr("editor.pose_combat"), (int)CharacterPose.Combat);
        _poseOption.AddItem(Tr("editor.pose_seated"), (int)CharacterPose.Seated);
        _poseOption.AddItem(Tr("editor.pose_prone"), (int)CharacterPose.Prone);
        _poseOption.ItemSelected += idx =>
        {
            if (_isBindingUi) return;
            ApplyCommandAndShowError(new SetCharacterPoseCommand(
                Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(), (CharacterPose)_poseOption.GetItemId((int)idx)));
        };
        _posesContent.AddChild(_poseOption);

        _posesContent.AddChild(new HSeparator());
        _posesContent.AddChild(MakeSectionHeader(Tr("workspace.section_visual_profile")));
        _visualProfileOption = new OptionButton();
        _visualProfileOption.AddItem(Tr("visual_profile.clean"), (int)VisualProfile.Clean);
        _visualProfileOption.AddItem(Tr("visual_profile.psx_soft"), (int)VisualProfile.PsxSoft);
        _visualProfileOption.AddItem(Tr("visual_profile.psx_classic"), (int)VisualProfile.PsxClassic);
        _visualProfileOption.ItemSelected += idx =>
        {
            if (_isBindingUi) return;
            ApplyCommandAndShowError(new SetVisualProfileCommand(
                Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), (VisualProfile)_visualProfileOption.GetItemId((int)idx)));
        };
        _posesContent.AddChild(_visualProfileOption);

        _posesContent.AddChild(new HSeparator());
        _posesContent.AddChild(MakeSectionHeader(Tr("workspace.section_camera")));
        _resetCameraButton = new Button { Text = Tr("workspace.reset_camera") };
        _resetCameraButton.Pressed += () => _cameraController.ResetView();
        _posesContent.AddChild(_resetCameraButton);
        _posesContent.AddChild(new Label
        {
            Text = Tr("workspace.camera_hint"),
            Modulate = new Color(0.62f, 0.66f, 0.74f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
    }

    private void BuildSheetTab()
    {
        _nameEdit = AddLineField(_sheetContent, Tr("sheet.name"), CharacterSheet.MaxNameLength);
        _nameEdit.TextChanged += _ => RefreshStatusBadge();
        _roleOption = AddLabeledOption(_sheetContent, Tr("sheet.role"), _ => { if (!_isBindingUi) FlushPendingTextEdits(); });
        _roleOption.AddItem(Tr("role.pc"), (int)CharacterRole.Pc);
        _roleOption.AddItem(Tr("role.npc"), (int)CharacterRole.Npc);
        _roleOption.AddItem(Tr("role.enemy"), (int)CharacterRole.Enemy);

        _ageEdit = AddLineField(_sheetContent, Tr("sheet.age"), CharacterSheet.MaxAgeLength);
        _occupationEdit = AddLineField(_sheetContent, Tr("sheet.occupation"), CharacterSheet.MaxOccupationLength);
        _physicalEdit = AddTextField(_sheetContent, Tr("sheet.physical"), 64);
        _personalityEdit = AddTextField(_sheetContent, Tr("sheet.personality"), 64);
        _backstoryEdit = AddTextField(_sheetContent, Tr("sheet.backstory"), 86);
        _equipmentEdit = AddTextField(_sheetContent, Tr("sheet.equipment"), 64);
        _notesEdit = AddTextField(_sheetContent, Tr("sheet.notes"), 72);

        _sheetContent.AddChild(new HSeparator());
        _sheetContent.AddChild(MakeSectionHeader(Tr("sheet.free_fields_title")));

        _freeFieldsList = new VBoxContainer();
        _freeFieldsList.AddThemeConstantOverride("separation", 6);
        _sheetContent.AddChild(_freeFieldsList);

        var addRow = new HBoxContainer();
        addRow.AddThemeConstantOverride("separation", 6);
        _newFreeKeyEdit = new LineEdit { PlaceholderText = Tr("sheet.free_key_placeholder"), SizeFlagsHorizontal = SizeFlags.ExpandFill, MaxLength = FreeFieldEntry.MaxKeyLength };
        _newFreeValueEdit = new LineEdit { PlaceholderText = Tr("sheet.free_value_placeholder"), SizeFlagsHorizontal = SizeFlags.ExpandFill, MaxLength = FreeFieldEntry.MaxValueLength };
        addRow.AddChild(_newFreeKeyEdit);
        addRow.AddChild(_newFreeValueEdit);
        _sheetContent.AddChild(addRow);

        _addFreeFieldButton = new Button { Text = Tr("sheet.free_add") };
        _addFreeFieldButton.Pressed += OnAddFreeFieldPressed;
        _sheetContent.AddChild(_addFreeFieldButton);
    }

    private LineEdit AddLineField(VBoxContainer parent, string label, int maxLength)
    {
        parent.AddChild(new Label { Text = label, Modulate = new Color(0.75f, 0.80f, 0.90f) });
        var edit = new LineEdit { MaxLength = maxLength };
        edit.FocusExited += FlushPendingTextEdits;
        edit.TextSubmitted += _ => FlushPendingTextEdits();
        parent.AddChild(edit);
        return edit;
    }

    private TextEdit AddTextField(VBoxContainer parent, string label, int minHeight)
    {
        parent.AddChild(new Label { Text = label, Modulate = new Color(0.75f, 0.80f, 0.90f) });
        var edit = new TextEdit { CustomMinimumSize = new Vector2(0, minHeight), WrapMode = TextEdit.LineWrappingMode.Boundary };
        edit.FocusExited += FlushPendingTextEdits;
        parent.AddChild(edit);
        return edit;
    }

    private static Label MakeSectionHeader(string text)
    {
        var label = new Label { Text = text, Modulate = new Color(0.72f, 0.82f, 0.96f) };
        label.AddThemeFontSizeOverride("font_size", 14);
        return label;
    }

    private static VBoxContainer AddCollapsibleSection(VBoxContainer parent, string title, bool expanded)
    {
        var toggle = new Button { Text = (expanded ? "▾ " : "▸ ") + title, Alignment = HorizontalAlignment.Left };
        var body = new VBoxContainer { Visible = expanded };
        body.AddThemeConstantOverride("separation", 6);
        toggle.Pressed += () =>
        {
            body.Visible = !body.Visible;
            toggle.Text = (body.Visible ? "▾ " : "▸ ") + title;
        };
        parent.AddChild(toggle);
        parent.AddChild(body);
        return body;
    }

    private static OptionButton AddLabeledOption(VBoxContainer parent, string label, Action<long> onSelected)
    {
        parent.AddChild(new Label { Text = label, Modulate = new Color(0.72f, 0.76f, 0.84f) });
        var opt = new OptionButton();
        opt.ItemSelected += idx => onSelected(idx);
        parent.AddChild(opt);
        return opt;
    }

    private void RefreshCurrentCatalog()
    {
        if (_services?.Editor.CurrentState.CurrentCharacter is not null)
        {
            RefreshCatalogDropdowns(_services.Editor.CurrentState.CurrentCharacter.Appearance.SilhouetteId);
        }
    }

    private void RefreshCatalogDropdowns(string silhouetteId)
    {
        if (_services?.AssetCatalog is null) return;
        var catalog = _services.AssetCatalog;
        var tags = _selectedTagFilters.Count > 0 ? _selectedTagFilters : null;
        var query = _catalogSearchEdit.Text;

        var prevBinding = _isBindingUi;
        _isBindingUi = true;
        try
        {
            _lastCatalogSilhouetteId = silhouetteId;
            _silhouetteOption.Clear();
            foreach (var sil in catalog.GetSilhouettes())
            {
                var id = sil.CompatibleSilhouettes.FirstOrDefault() ?? BodySilhouetteId.BodyA;
                var idx = _silhouetteOption.ItemCount;
                _silhouetteOption.AddItem(Tr(sil.DisplayNameKey), idx);
                _silhouetteOption.SetItemMetadata(idx, id);
            }

            PopulateOption(_headOption, catalog.GetHeads(silhouetteId), includeNone: false);
            PopulateOption(_eyesOption, catalog.GetFaceLayers(FaceLayerCategory.Eyes), includeNone: false);
            PopulateOption(_browsOption, catalog.GetFaceLayers(FaceLayerCategory.Eyebrows), includeNone: false);
            PopulateOption(_mouthOption, catalog.GetFaceLayers(FaceLayerCategory.Mouth), includeNone: false);
            PopulateOption(_detailOption, catalog.GetFaceLayers(FaceLayerCategory.Detail), includeNone: true);

            foreach (var pair in _segmentOptions)
            {
                var filtered = catalog.SearchAssets(AssetCategory.CharacterSegment, pair.Key.ToWireValue(), silhouetteId, tags, query, k => Tr(k));
                var all = catalog.GetSegments(pair.Key, silhouetteId);
                var currentId = GetCurrentSegmentId(pair.Key);
                var list = filtered.ToList();
                if (!string.IsNullOrWhiteSpace(currentId) && list.All(a => a.Id != currentId))
                {
                    var cur = all.FirstOrDefault(a => a.Id == currentId);
                    if (cur is not null) list.Insert(0, cur);
                }

                PopulateOption(pair.Value, list, includeNone: false);
            }

            foreach (var pair in _accessoryOptions)
            {
                var filtered = catalog.SearchAssets(AssetCategory.CharacterAccessory, pair.Key.ToWireValue(), silhouetteId, tags, query, k => Tr(k));
                var all = catalog.GetAccessories(silhouetteId, pair.Key);
                var currentId = _services.Editor.CurrentState.CurrentCharacter?.Appearance.ActiveAccessoryIds
                    .FirstOrDefault(id => catalog.FindById(id)?.Slot == pair.Key.ToWireValue());
                var list = filtered.ToList();
                if (!string.IsNullOrWhiteSpace(currentId) && list.All(a => a.Id != currentId))
                {
                    var cur = all.FirstOrDefault(a => a.Id == currentId);
                    if (cur is not null) list.Insert(0, cur);
                }

                PopulateOption(pair.Value, list, includeNone: true);
            }

            if (_services.Editor.CurrentState.CurrentCharacter is not null)
            {
                SyncSelectionsFromCharacter(_services.Editor.CurrentState.CurrentCharacter);
            }
        }
        finally
        {
            _isBindingUi = prevBinding;
        }
    }

    private void PopulateOption(OptionButton button, IReadOnlyList<AssetDefinition> items, bool includeNone)
    {
        button.Clear();
        if (includeNone)
        {
            button.AddItem(Tr("editor.none_option"), 0);
            button.SetItemMetadata(0, string.Empty);
        }

        for (var i = 0; i < items.Count; i++)
        {
            var idx = button.ItemCount;
            button.AddItem(Tr(items[i].DisplayNameKey), idx);
            button.SetItemMetadata(idx, items[i].Id);
        }
    }

    private void OnEditorStateChanged(object? sender, CharacterEditorState state)
    {
        CallDeferred(nameof(BindStateDeferred));
    }

    private void BindStateDeferred()
    {
        if (_services is not null && Visible)
        {
            BindState(_services.Editor.CurrentState);
        }
    }

    private void BindState(CharacterEditorState state)
    {
        if (state.CurrentCharacter is null) return;
        _isBindingUi = true;
        try
        {
            var c = state.CurrentCharacter;
            _characterTitleLabel.Text = c.Sheet.Name;

            var busy = state.IsSaving || _isExporting;
            _saveButton.Disabled = busy;
            _backGalleryButton.Disabled = busy;
            _exportButton.Disabled = busy;
            _undoButton.Disabled = busy || !state.CanUndo;
            _redoButton.Disabled = busy || !state.CanRedo;

            if (NeedsCatalogDropdownRefresh(c))
            {
                RefreshCatalogDropdowns(c.Appearance.SilhouetteId);
            }

            SyncSelectionsFromCharacter(c);
            SelectItemById(_poseOption, (int)c.PreferredPose);
            SelectItemById(_visualProfileOption, (int)state.CurrentVisualProfile);

            var col = c.Appearance.Colors;
            _colorPickers["skin"].Color = Color.FromHtml(col.SkinHex.Value);
            _colorPickers["eyes"].Color = Color.FromHtml(col.EyesHex.Value);
            _colorPickers["hair"].Color = Color.FromHtml(col.HairHex.Value);
            _colorPickers["upper"].Color = Color.FromHtml(col.UpperHex.Value);
            _colorPickers["lower"].Color = Color.FromHtml(col.LowerHex.Value);
            _colorPickers["hands"].Color = Color.FromHtml(col.HandsHex.Value);
            _colorPickers["feet"].Color = Color.FromHtml(col.FeetHex.Value);
            _colorPickers["accessory"].Color = Color.FromHtml(col.AccessoryHex.Value);

            var focused = GetViewport().GuiGetFocusOwner();
            if (focused != _nameEdit) _nameEdit.Text = c.Sheet.Name;
            SelectItemById(_roleOption, (int)c.Sheet.Role);
            if (focused != _ageEdit) _ageEdit.Text = c.Sheet.Age;
            if (focused != _occupationEdit) _occupationEdit.Text = c.Sheet.Occupation;
            if (focused != _physicalEdit) _physicalEdit.Text = c.Sheet.PhysicalDescription;
            if (focused != _personalityEdit) _personalityEdit.Text = c.Sheet.Personality;
            if (focused != _backstoryEdit) _backstoryEdit.Text = c.Sheet.Backstory;
            if (focused != _equipmentEdit) _equipmentEdit.Text = c.Sheet.Equipment;
            if (focused != _notesEdit) _notesEdit.Text = c.Sheet.Notes;

            RebuildFreeFieldsList(c.Sheet.FreeFields);
            RefreshStatusBadge(state);

            if (state.ActiveWarnings.Count > 0)
            {
                _warningLabel.Text = string.Join(" ", state.ActiveWarnings.Select(w => Tr(ErrorMessageMapper.ToTranslationKey(w.Code))));
                _warningBanner.Visible = true;
            }
            else
            {
                _warningBanner.Visible = false;
            }

            _characterView.ApplyDocument(c);
            _visualProfileApplier?.Apply(state.CurrentVisualProfile);
            _hairHiddenBadge.Visible = _characterView.IsHairHiddenByHeadwear;
        }
        finally
        {
            _isBindingUi = false;
        }
    }

    private void SyncSelectionsFromCharacter(CharacterDocument c)
    {
        var a = c.Appearance;
        SelectMetadata(_silhouetteOption, a.SilhouetteId);
        _heightSlider.Value = a.HeightScale;
        _heightValueLabel.Text = string.Format(Tr("editor.height_scale_label"), a.HeightScale.ToString("0.00"));
        SelectMetadata(_headOption, a.Face.HeadId);
        SelectMetadata(_eyesOption, a.Face.EyesId);
        SelectMetadata(_browsOption, a.Face.EyebrowsId);
        SelectMetadata(_mouthOption, a.Face.MouthId);
        SelectMetadata(_detailOption, a.Face.DetailId ?? string.Empty);

        SelectMetadata(_segmentOptions[ModularSlot.Upper], a.UpperPartId);
        SelectMetadata(_segmentOptions[ModularSlot.Lower], a.LowerPartId);
        SelectMetadata(_segmentOptions[ModularSlot.Hands], a.HandsPartId);
        SelectMetadata(_segmentOptions[ModularSlot.Feet], a.FeetPartId);

        foreach (var pair in _accessoryOptions)
        {
            var equippedId = a.ActiveAccessoryIds.FirstOrDefault(id => _services?.AssetCatalog?.FindById(id)?.Slot == pair.Key.ToWireValue());
            SelectMetadata(pair.Value, equippedId ?? string.Empty);
        }
    }

    private void RebuildFreeFieldsList(IReadOnlyList<FreeFieldEntry> fields)
    {
        var matchesExisting = _freeFieldEditors.Count == fields.Count;
        if (matchesExisting)
        {
            for (var i = 0; i < fields.Count; i++)
            {
                var ed = _freeFieldEditors[i];
                if (ed.FieldId != fields[i].Id || !IsInstanceValid(ed.KeyEdit) || !IsInstanceValid(ed.ValueEdit))
                {
                    matchesExisting = false;
                    break;
                }
            }
        }

        if (matchesExisting)
        {
            var focused = GetViewport().GuiGetFocusOwner();
            for (var i = 0; i < fields.Count; i++)
            {
                var ed = _freeFieldEditors[i];
                if (focused != ed.KeyEdit && !string.Equals(ed.KeyEdit.Text, fields[i].Key, StringComparison.Ordinal))
                {
                    ed.KeyEdit.Text = fields[i].Key;
                }

                if (focused != ed.ValueEdit && !string.Equals(ed.ValueEdit.Text, fields[i].Value, StringComparison.Ordinal))
                {
                    ed.ValueEdit.Text = fields[i].Value;
                }
            }

            return;
        }

        _freeFieldEditors.Clear();
        foreach (var child in _freeFieldsList.GetChildren()) child.QueueFree();

        for (var i = 0; i < fields.Count; i++)
        {
            var f = fields[i];
            var idx = i;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 4);

            var keyEdit = new LineEdit { Text = f.Key, SizeFlagsHorizontal = SizeFlags.ExpandFill, MaxLength = FreeFieldEntry.MaxKeyLength };
            var valEdit = new LineEdit { Text = f.Value, SizeFlagsHorizontal = SizeFlags.ExpandFill, MaxLength = FreeFieldEntry.MaxValueLength };
            keyEdit.FocusExited += () => CommitFreeFieldRow(f.Id, keyEdit, valEdit, showErrorOnEmpty: false);
            keyEdit.TextSubmitted += _ => CommitFreeFieldRow(f.Id, keyEdit, valEdit, showErrorOnEmpty: true);
            valEdit.FocusExited += () => CommitFreeFieldRow(f.Id, keyEdit, valEdit, showErrorOnEmpty: false);
            valEdit.TextSubmitted += _ => CommitFreeFieldRow(f.Id, keyEdit, valEdit, showErrorOnEmpty: true);
            _freeFieldEditors.Add((f.Id, keyEdit, valEdit));

            var upBtn = new Button { Text = Tr("sheet.free_up"), Disabled = idx == 0 };
            upBtn.Pressed += () => ApplyCommandAndShowError(new ReorderFreeFieldCommand(
                Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(), f.Id, idx - 1));

            var downBtn = new Button { Text = Tr("sheet.free_down"), Disabled = idx == fields.Count - 1 };
            downBtn.Pressed += () => ApplyCommandAndShowError(new ReorderFreeFieldCommand(
                Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(), f.Id, idx + 1));

            var remBtn = new Button { Text = Tr("sheet.free_remove") };
            remBtn.Pressed += () => ApplyCommandAndShowError(new RemoveFreeFieldCommand(
                Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(), f.Id));

            row.AddChild(keyEdit);
            row.AddChild(valEdit);
            row.AddChild(upBtn);
            row.AddChild(downBtn);
            row.AddChild(remBtn);
            _freeFieldsList.AddChild(row);
        }
    }

    private void CommitFreeFieldRow(Guid fieldId, LineEdit keyEdit, LineEdit valEdit, bool showErrorOnEmpty)
    {
        if (_isBindingUi || IsBusy() || _services?.Editor.CurrentState.CurrentCharacter is null)
        {
            return;
        }

        if (!IsInstanceValid(keyEdit) || !IsInstanceValid(valEdit))
        {
            return;
        }

        var entry = _services.Editor.CurrentState.CurrentCharacter.Sheet.FreeFields.FirstOrDefault(f => f.Id == fieldId);
        if (entry is null)
        {
            return;
        }

        if (string.Equals(keyEdit.Text, entry.Key, StringComparison.Ordinal) &&
            string.Equals(valEdit.Text, entry.Value, StringComparison.Ordinal))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(keyEdit.Text))
        {
            if (showErrorOnEmpty)
            {
                ShowError(Tr(ErrorMessageMapper.ToTranslationKey(ErrorCode.FreeFieldKeyEmpty)));
            }

            RefreshStatusBadge();
            return;
        }

        ApplyCommandAndShowError(new UpdateFreeFieldCommand(
            Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(), fieldId, keyEdit.Text, valEdit.Text));
    }

    private void OnSilhouetteSelected(long index)
    {
        if (_isBindingUi) return;
        var silId = _silhouetteOption.GetItemMetadata((int)index).AsString();
        ApplyCommandAndShowError(new SelectSilhouetteCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(), silId));
    }

    private void OnHeightChanged(double value)
    {
        if (_isBindingUi) return;
        _heightValueLabel.Text = string.Format(Tr("editor.height_scale_label"), value.ToString("0.00"));
        ApplyCommandAndShowError(new SetHeightScaleCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(), (float)value));
    }

    private void OnFaceChanged()
    {
        if (_isBindingUi) return;
        var detail = _detailOption.GetItemMetadata(_detailOption.Selected).AsString();
        ApplyCommandAndShowError(new UpdateFaceCommand(
            Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(),
            _headOption.GetItemMetadata(_headOption.Selected).AsString(),
            _eyesOption.GetItemMetadata(_eyesOption.Selected).AsString(),
            _browsOption.GetItemMetadata(_browsOption.Selected).AsString(),
            _mouthOption.GetItemMetadata(_mouthOption.Selected).AsString(),
            string.IsNullOrWhiteSpace(detail) ? null : detail));
    }

    private void OnSegmentSelected(ModularSlot slot, long index)
    {
        if (_isBindingUi) return;
        var assetId = _segmentOptions[slot].GetItemMetadata((int)index).AsString();
        ApplyCommandAndShowError(new EquipGarmentCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(), slot, assetId));
    }

    private void OnAccessorySelected(AccessorySlot slot, long index)
    {
        if (_isBindingUi || _services?.Editor.CurrentState.CurrentCharacter is null) return;
        var assetId = _accessoryOptions[slot].GetItemMetadata((int)index).AsString();
        if (string.IsNullOrWhiteSpace(assetId))
        {
            var prev = _services.Editor.CurrentState.CurrentCharacter.Appearance.ActiveAccessoryIds
                .FirstOrDefault(id => _services.AssetCatalog?.FindById(id)?.Slot == slot.ToWireValue());
            if (!string.IsNullOrWhiteSpace(prev))
            {
                ApplyCommandAndShowError(new ToggleAccessoryCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(), prev, false));
            }
        }
        else
        {
            ApplyCommandAndShowError(new ToggleAccessoryCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(), assetId, true));
        }
    }

    private void OnAddFreeFieldPressed()
    {
        var key = _newFreeKeyEdit.Text;
        var val = _newFreeValueEdit.Text;
        var res = ApplyCommandAndShowError(new AddFreeFieldCommand(
            Guid.NewGuid(), DateTimeOffset.UtcNow, null, CurrentProjectId(), CurrentCharacterId(), Guid.NewGuid(), key, val));
        if (res)
        {
            _newFreeKeyEdit.Text = string.Empty;
            _newFreeValueEdit.Text = string.Empty;
        }
    }

    private void OnExportPressed()
    {
        if (_services?.Editor.CurrentState.CurrentCharacter is null || IsBusy()) return;
        FlushPendingTextEdits();
        var name = _services.Editor.CurrentState.CurrentCharacter.Sheet.Name;
        var slug = new string(name.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
        if (string.IsNullOrWhiteSpace(slug)) slug = "personagem";
        _exportFileDialog.CurrentFile = $"{slug}.rpgchar.json";
        _exportFileDialog.PopupCentered();
    }

    private async void OnExportFileSelected(string path)
    {
        if (_services?.Editor.CurrentState.CurrentCharacter is null || IsBusy()) return;
        _isExporting = true;
        BindState(_services.Editor.CurrentState);
        try
        {
            var res = await _services.Transfer.ExportAsync(_services.Editor.CurrentState.CurrentCharacter, path);
            if (!res.IsSuccess)
            {
                ShowError(Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
                return;
            }

            ShowToast(Tr("gallery.export_success"));
        }
        finally
        {
            _isExporting = false;
            if (_services.Editor.CurrentState.CurrentCharacter is not null)
            {
                BindState(_services.Editor.CurrentState);
            }
        }
    }

    private async void OnSavePressed() => await TrySaveAsync();

    private bool ApplyCommandAndShowError(IAppCommand cmd)
    {
        if (_services is null || IsBusy()) return false;
        var res = _services.Editor.ApplyCommand(cmd);
        if (!res.IsSuccess)
        {
            ShowError(Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
            return false;
        }

        return true;
    }

    private string? GetCurrentSegmentId(ModularSlot slot)
    {
        var a = _services?.Editor.CurrentState.CurrentCharacter?.Appearance;
        return a is null ? null : slot switch
        {
            ModularSlot.Upper => a.UpperPartId,
            ModularSlot.Lower => a.LowerPartId,
            ModularSlot.Hands => a.HandsPartId,
            ModularSlot.Feet => a.FeetPartId,
            _ => null
        };
    }

    private static void SelectMetadata(OptionButton button, string target)
    {
        for (var i = 0; i < button.ItemCount; i++)
        {
            if (string.Equals(button.GetItemMetadata(i).AsString(), target, StringComparison.Ordinal))
            {
                button.Selected = i;
                return;
            }
        }
    }

    private static void SelectItemById(OptionButton button, int targetId)
    {
        for (var i = 0; i < button.ItemCount; i++)
        {
            if (button.GetItemId(i) == targetId)
            {
                button.Selected = i;
                return;
            }
        }
    }

    private static bool OptionHasMetadata(OptionButton button, string target)
    {
        for (var i = 0; i < button.ItemCount; i++)
        {
            if (string.Equals(button.GetItemMetadata(i).AsString(), target, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private bool NeedsCatalogDropdownRefresh(CharacterDocument c)
    {
        var a = c.Appearance;
        if (!string.Equals(_lastCatalogSilhouetteId, a.SilhouetteId, StringComparison.Ordinal))
        {
            return true;
        }

        if (!OptionHasMetadata(_segmentOptions[ModularSlot.Upper], a.UpperPartId) ||
            !OptionHasMetadata(_segmentOptions[ModularSlot.Lower], a.LowerPartId) ||
            !OptionHasMetadata(_segmentOptions[ModularSlot.Hands], a.HandsPartId) ||
            !OptionHasMetadata(_segmentOptions[ModularSlot.Feet], a.FeetPartId))
        {
            return true;
        }

        if (_services?.AssetCatalog is not null)
        {
            foreach (var accId in a.ActiveAccessoryIds)
            {
                var def = _services.AssetCatalog.FindById(accId);
                if (def is not null &&
                    SlotNames.TryParseAccessorySlot(def.Slot, out var slot) &&
                    _accessoryOptions.TryGetValue(slot, out var opt) &&
                    !OptionHasMetadata(opt, accId))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool HasPendingUiTextEdits()
    {
        var c = _services?.Editor.CurrentState.CurrentCharacter;
        if (c is null)
        {
            return false;
        }

        var s = c.Sheet;
        var selectedRole = (CharacterRole)_roleOption.GetSelectedId();
        if (!string.Equals(_nameEdit.Text, s.Name, StringComparison.Ordinal) ||
            selectedRole != s.Role ||
            !string.Equals(_ageEdit.Text, s.Age, StringComparison.Ordinal) ||
            !string.Equals(_occupationEdit.Text, s.Occupation, StringComparison.Ordinal) ||
            !string.Equals(_physicalEdit.Text, s.PhysicalDescription, StringComparison.Ordinal) ||
            !string.Equals(_personalityEdit.Text, s.Personality, StringComparison.Ordinal) ||
            !string.Equals(_backstoryEdit.Text, s.Backstory, StringComparison.Ordinal) ||
            !string.Equals(_equipmentEdit.Text, s.Equipment, StringComparison.Ordinal) ||
            !string.Equals(_notesEdit.Text, s.Notes, StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var (fieldId, keyEdit, valEdit) in _freeFieldEditors)
        {
            if (!IsInstanceValid(keyEdit) || !IsInstanceValid(valEdit))
            {
                continue;
            }

            var entry = s.FreeFields.FirstOrDefault(f => f.Id == fieldId);
            if (entry is not null &&
                (!string.Equals(keyEdit.Text, entry.Key, StringComparison.Ordinal) ||
                 !string.Equals(valEdit.Text, entry.Value, StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    private void RefreshStatusBadge(CharacterEditorState? state = null)
    {
        var current = state ?? _services?.Editor.CurrentState;
        if (current is null)
        {
            return;
        }

        var isDirty = current.IsDirty || HasPendingUiTextEdits();
        _statusBadgeLabel.Text = current.IsSaving
            ? Tr("workspace.saving")
            : isDirty ? Tr("workspace.dirty_status") : Tr("workspace.saved_status");
        _statusBadgeLabel.Modulate = isDirty ? new Color(1.0f, 0.84f, 0.45f) : new Color(0.55f, 0.90f, 0.65f);
    }

    private Guid CurrentProjectId() => _services?.Workspace.CurrentState.CurrentProject?.Id ?? Guid.Empty;
    private Guid CurrentCharacterId() => _services?.Editor.CurrentState.CurrentCharacter?.Id ?? Guid.Empty;
    private bool IsBusy() => _isExporting || _services?.Editor.CurrentState.IsSaving == true;

    private void ShowToast(string message)
    {
        _toastLabel.Text = message;
        _toastBanner.Visible = true;
        _toastRemainingSeconds = 2.6;
    }

    private void ShowError(string message, string? titleKey = null)
    {
        _errorDialog.Title = Tr(titleKey ?? "home.error_dialog_title");
        _errorDialog.DialogText = message;
        _errorDialog.PopupCentered();
    }
}
