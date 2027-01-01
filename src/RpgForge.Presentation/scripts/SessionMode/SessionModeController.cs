using Godot;
using RpgForge.Application.Abstractions;
using RpgForge.Application.Commands;
using RpgForge.Application.Services;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using RpgForge.Domain.Scenes;
using RpgForge.Domain.Sessions;
using RpgForge.Presentation.Localization;
using RpgForge.Presentation.SceneBuilder;
using RpgForge.Presentation.Viewport;

namespace RpgForge.Presentation.SessionMode;

public partial class SessionModeController : Control
{
    public event Action? RequestBackGallery;
    public event Action? RequestGoToScenes;

    private AppServices? _services;
    private SceneAssetLoader? _assetLoader;
    private SessionViewportStage _stage = null!;
    private SessionOverlay2D _overlay2D = null!;
    private DiceRollerPanel _dicePanel = null!;
    private QuickSheetPanel _quickSheetPanel = null!;

    private Button _backBtn = null!;
    private LineEdit _sessionNameEdit = null!;
    private Button _undoBtn = null!;
    private Button _redoBtn = null!;
    private CheckButton _gridToggleBtn = null!;
    private CheckButton _rulerToggleBtn = null!;
    private OptionButton _hudDensityOption = null!;
    private Button _cameraToggleBtn = null!;
    private Button _reframeBtn = null!;
    private Label _statusBadgeLabel = null!;
    private Button _saveBtn = null!;

    private PanelContainer _warningBanner = null!;
    private Label _warningLabel = null!;
    private Button _warningActionBtn = null!;
    private Button _dismissWarningBtn = null!;

    private TabContainer _leftTabs = null!;
    private TabContainer _rightTabs = null!;
    private SubViewportContainer _viewportContainer = null!;
    private SubViewport _subViewport = null!;
    private ColorRect _postOverlay = null!;
    private PanelContainer _rulerHintBanner = null!;
    private PanelContainer _toastBanner = null!;
    private Label _toastLabel = null!;
    private AcceptDialog _errorDialog = null!;

    private VBoxContainer _tokensListBox = null!;
    private VBoxContainer _tokenInspectorBox = null!;
    private VBoxContainer _sceneTabContent = null!;
    private VBoxContainer _initiativeListBox = null!;
    private Label _roundLabel = null!;
    private LineEdit _freeInitNameEdit = null!;
    private LineEdit _freeInitValueEdit = null!;
    private LineEdit _freeInitOrderEdit = null!;

    private AcceptDialog _insertCharDialog = null!;
    private OptionButton _insertCharOption = null!;
    private AcceptDialog _insertCreatureDialog = null!;
    private OptionButton _insertCreatureOption = null!;
    private AcceptDialog _switchSceneDialog = null!;
    private OptionButton _switchSceneOption = null!;
    private OptionButton _switchPolicyOption = null!;
    private ConfirmationDialog _resetInitDialog = null!;

    private readonly List<Guid> _pickerCharIds = [];
    private readonly List<(SessionTokenSourceKind Kind, string Id, string Label)> _pickerCreatures = [];
    private readonly List<Guid> _pickerSceneIds = [];
    private readonly Dictionary<Guid, CharacterDocument> _loadedCharacters = [];
    private readonly List<WarningCode> _stageMissingWarnings = [];

    private Guid? _selectedTokenId;
    private bool _suppressUiEvents;
    private double _toastRemaining;
    private bool _pendingCameraReset;
    private LineEdit? _activeTokenNameEdit;
    private TextEdit? _activeTokenNotesEdit;
    private SpinBox? _activeTokenXSpin;
    private SpinBox? _activeTokenYSpin;
    private SpinBox? _activeTokenZSpin;
    private SpinBox? _activeTokenRotSpin;
    private SpinBox? _activeTokenScaleSpin;
    private Action? _flushInspectorDetails;
    private readonly List<Action> _flushInitiativeEdits = [];

    public bool HasUnsavedChanges =>
        _services?.SessionMode.CurrentState.IsDirty == true ||
        (_services?.SessionMode.CurrentState.CurrentSession is { } cur &&
         !string.Equals(_sessionNameEdit.Text.Trim(), cur.Name, StringComparison.Ordinal));

    public override void _Ready()
    {
        _backBtn = GetNode<Button>("%BackGalleryButton");
        _sessionNameEdit = GetNode<LineEdit>("%SessionNameEdit");
        _undoBtn = GetNode<Button>("%UndoButton");
        _redoBtn = GetNode<Button>("%RedoButton");
        _gridToggleBtn = GetNode<CheckButton>("%GridToggleButton");
        _rulerToggleBtn = GetNode<CheckButton>("%RulerToggleButton");
        _hudDensityOption = GetNode<OptionButton>("%HudDensityOption");
        _cameraToggleBtn = GetNode<Button>("%CameraToggleButton");
        _reframeBtn = GetNode<Button>("%ReframeButton");
        _statusBadgeLabel = GetNode<Label>("%StatusBadgeLabel");
        _saveBtn = GetNode<Button>("%SaveButton");

        _warningBanner = GetNode<PanelContainer>("%WarningBanner");
        _warningLabel = GetNode<Label>("%WarningLabel");
        _warningActionBtn = GetNode<Button>("%WarningActionButton");
        _dismissWarningBtn = GetNode<Button>("%DismissWarningButton");

        _leftTabs = GetNode<TabContainer>("%LeftTabs");
        _rightTabs = GetNode<TabContainer>("%RightTabs");
        _viewportContainer = GetNode<SubViewportContainer>("%ViewportContainer");
        _subViewport = GetNode<SubViewport>("%SessionSubViewport");
        _postOverlay = GetNode<ColorRect>("%PostOverlay");
        _overlay2D = GetNode<SessionOverlay2D>("%SessionOverlay2D");
        _rulerHintBanner = GetNode<PanelContainer>("%RulerHintBanner");
        _toastBanner = GetNode<PanelContainer>("%ToastBanner");
        _toastLabel = GetNode<Label>("%ToastLabel");
        _errorDialog = GetNode<AcceptDialog>("%ErrorDialog");
        _dicePanel = GetNode<DiceRollerPanel>("%DiceTab");
        _quickSheetPanel = GetNode<QuickSheetPanel>("%QuickSheetTab");

        ApplyStaticLabels();
        BuildLeftTabsUi();
        BuildDialogs();

        _backBtn.Pressed += () => RequestBackGallery?.Invoke();
        _sessionNameEdit.TextSubmitted += _ => CommitSessionName();
        _sessionNameEdit.FocusExited += CommitSessionName;
        _undoBtn.Pressed += () => _services?.SessionMode.Undo();
        _redoBtn.Pressed += () => _services?.SessionMode.Redo();
        _gridToggleBtn.Toggled += OnGridToggled;
        _rulerToggleBtn.Toggled += OnRulerToggled;
        _hudDensityOption.ItemSelected += idx =>
        {
            if (_suppressUiEvents || _services is null) return;
            var mode = (TokenHudDensityMode)_hudDensityOption.GetItemId((int)idx);
            _services.SessionMode.SetHudDensityMode(mode);
        };
        _cameraToggleBtn.Pressed += ToggleCameraMode;
        _reframeBtn.Pressed += ReframeCamera;
        _saveBtn.Pressed += async () => await TrySaveAsync();
        _warningActionBtn.Pressed += () => RequestGoToScenes?.Invoke();
        _dismissWarningBtn.Pressed += () =>
        {
            _stageMissingWarnings.Clear();
            _services?.SessionMode.ClearWarnings();
            RefreshWarnings();
        };

        _viewportContainer.GuiInput += ev => _stage?.HandleViewportInput(ev, _viewportContainer.Size);
        _quickSheetPanel.CharacterSaved += OnQuickSheetSaved;
    }

    public void Initialize(AppServices services)
    {
        _services = services;
        var psxShader = ResourceLoader.Load<Shader>("res://shaders/psx_surface.gdshader");
        var catalog = services.AssetCatalog;
        if (catalog is not null)
        {
            _assetLoader = new SceneAssetLoader(
                catalog,
                psxShader,
                services.ProjectImports,
                services.ImportRepository,
                () => services.Workspace.CurrentState.ProjectDirectory);
            _stage = new SessionViewportStage { Name = "SessionViewportStage" };
            _subViewport.AddChild(_stage);
            _stage.Initialize(catalog, _assetLoader, psxShader);
            _stage.TokenSelected += id =>
            {
                _selectedTokenId = id;
                _overlay2D.UpdateState(_services?.SessionMode.CurrentState.CurrentSession, _selectedTokenId);
                RenderTokenInspector();
                RefreshQuickSheet();
            };
            _stage.TokenDragFinished += OnTokenDragFinished;
            _stage.InteractiveElementClicked += OnInteractiveElementClicked;
            _stage.MissingReferencesDetected += codes =>
            {
                _stageMissingWarnings.Clear();
                _stageMissingWarnings.AddRange(codes);
                RefreshWarnings();
            };
            _stage.CameraController.ModeChanged += UpdateCameraButtonLabel;
            _overlay2D.Initialize(_stage);
        }

        _dicePanel.Initialize(services);
        _quickSheetPanel.Initialize(services);
        services.SessionMode.StateChanged += (_, state) => OnStateChanged(state);
    }

    public async void OpenSession(SessionDocument session)
    {
        if (_services?.Workspace.CurrentState.CurrentProject is not { } project) return;
        var dir = _services.Workspace.CurrentState.ProjectDirectory;
        if (string.IsNullOrWhiteSpace(dir)) return;

        _selectedTokenId = null;
        _stageMissingWarnings.Clear();
        _pendingCameraReset = true;
        _rulerToggleBtn.ButtonPressed = false;
        _stage?.SetRulerMode(false);
        _rulerHintBanner.Visible = false;

        await _services.ProjectImports.RefreshAsync();
        await _services.SceneGallery.RefreshAsync();
        await _services.Gallery.RefreshAsync();

        _loadedCharacters.Clear();
        var charsRes = await _services.CharacterRepository.ListAsync(dir);
        if (charsRes.IsSuccess)
        {
            foreach (var c in charsRes.Value!.Characters)
            {
                _loadedCharacters[c.Id] = c;
            }
        }
        _stage?.SetCharacterCache(_loadedCharacters.Values);

        SceneDocument? activeScene = null;
        var sceneRes = await _services.SceneRepository.LoadAsync(dir, session.ActiveSceneId);
        if (sceneRes.IsSuccess)
        {
            activeScene = sceneRes.Value;
        }

        _services.SessionMode.OpenSession(session, activeScene, project);
        UpdateCameraButtonLabel(_stage?.CameraController.Mode ?? SceneCameraMode.TopDownIsometric);
    }

    public void FlushPendingTextEdits()
    {
        CommitSessionName();
        ApplySpinIfValid(_activeTokenXSpin);
        ApplySpinIfValid(_activeTokenYSpin);
        ApplySpinIfValid(_activeTokenZSpin);
        ApplySpinIfValid(_activeTokenRotSpin);
        ApplySpinIfValid(_activeTokenScaleSpin);
        _flushInspectorDetails?.Invoke();
        foreach (var flushInit in _flushInitiativeEdits.ToArray())
        {
            flushInit();
        }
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
        if (_services is null) return false;
        var nameCheck = SessionDocument.ValidateName(_sessionNameEdit.Text);
        if (!nameCheck.IsSuccess)
        {
            ShowError(Tr(ErrorMessageMapper.ToTranslationKey(nameCheck.Error!.Code)));
            return false;
        }

        FlushPendingTextEdits();
        var res = await _services.SessionMode.SaveAsync();
        if (!res.IsSuccess)
        {
            ShowError(Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
            return false;
        }

        ShowToast(Tr("session.saved_indicator"));
        return true;
    }

    public override void _Process(double delta)
    {
        if (Visible && _stage is not null)
        {
            _stage.CameraController.UpdateKeyboardMovement(delta, IsTextInputFocused());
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
        if (!Visible || @event is not InputEventKey key || !key.Pressed || key.Echo)
        {
            return;
        }

        if (key.Keycode == Key.Escape)
        {
            if (_dicePanel.HandleEscapeKey() || HandleLocalDialogEscape())
            {
                GetViewport().SetInputAsHandled();
                return;
            }

            if (_rulerToggleBtn.ButtonPressed)
            {
                _rulerToggleBtn.ButtonPressed = false;
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        if (key.CtrlPressed && key.Keycode == Key.S)
        {
            _ = TrySaveAsync();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (IsTextInputFocused())
        {
            return;
        }

        if (key.CtrlPressed && key.Keycode == Key.Z)
        {
            _services?.SessionMode.Undo();
            GetViewport().SetInputAsHandled();
        }
        else if (key.CtrlPressed && key.Keycode == Key.Y)
        {
            _services?.SessionMode.Redo();
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.C)
        {
            ToggleCameraMode();
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.R)
        {
            ReframeCamera();
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.G)
        {
            _gridToggleBtn.ButtonPressed = !_gridToggleBtn.ButtonPressed;
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.M)
        {
            _rulerToggleBtn.ButtonPressed = !_rulerToggleBtn.ButtonPressed;
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.Delete && _selectedTokenId is Guid tid)
        {
            DispatchCommand(new RemoveTokenCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), tid));
            _selectedTokenId = null;
            GetViewport().SetInputAsHandled();
        }
    }

    private void ApplyStaticLabels()
    {
        _backBtn.Text = Tr("session.back_to_hub");
        _undoBtn.Text = Tr("session.undo");
        _redoBtn.Text = Tr("session.redo");
        _gridToggleBtn.Text = Tr("session.grid_toggle");
        _rulerToggleBtn.Text = Tr("session.ruler_toggle");
        GetNode<Label>("%HudDensityLabel").Text = Tr("session.hud_density_label");
        _reframeBtn.Text = Tr("session.reframe");
        _saveBtn.Text = Tr("session.save");
        _dismissWarningBtn.Text = Tr("workspace.dismiss_warning");
        _warningActionBtn.Text = Tr("session.missing_scene_go_scenes");
        GetNode<Label>("%RulerHintLabel").Text = Tr("session.ruler_hint");
        _errorDialog.Title = Tr("home.error_dialog_title");
        _errorDialog.OkButtonText = Tr("home.close_button");

        _hudDensityOption.Clear();
        _hudDensityOption.AddItem(Tr("session.hud_density_all"), (int)TokenHudDensityMode.AllTokens);
        _hudDensityOption.AddItem(Tr("session.hud_density_focus"), (int)TokenHudDensityMode.SelectedOrActiveTurn);
        _hudDensityOption.AddItem(Tr("session.hud_density_hidden"), (int)TokenHudDensityMode.Hidden);

        _leftTabs.SetTabTitle(0, Tr("session.tab_tokens"));
        _leftTabs.SetTabTitle(1, Tr("session.tab_scene"));
        _leftTabs.SetTabTitle(2, Tr("session.tab_initiative"));
        _rightTabs.SetTabTitle(0, Tr("session.tab_dice"));
        _rightTabs.SetTabTitle(1, Tr("session.tab_sheet"));
    }

    private void BuildLeftTabsUi()
    {
        // Tokens Tab
        var tokensTab = GetNode<VBoxContainer>("%TokensTab");
        tokensTab.AddThemeConstantOverride("separation", 8);

        var addRow = new HBoxContainer();
        addRow.AddThemeConstantOverride("separation", 6);
        var addCharBtn = new Button { Text = Tr("session.add_character_token"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        addCharBtn.Pressed += OpenInsertCharacterDialog;
        var addCreatureBtn = new Button { Text = Tr("session.add_creature_token"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        addCreatureBtn.Pressed += OpenInsertCreatureDialog;
        addRow.AddChild(addCharBtn);
        addRow.AddChild(addCreatureBtn);
        tokensTab.AddChild(addRow);

        var tokensScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        tokensTab.AddChild(tokensScroll);
        var tokensBody = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        tokensBody.AddThemeConstantOverride("separation", 8);
        tokensScroll.AddChild(tokensBody);

        _tokensListBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _tokensListBox.AddThemeConstantOverride("separation", 4);
        tokensBody.AddChild(_tokensListBox);

        tokensBody.AddChild(new HSeparator());
        var inspHeader = new Label { Text = Tr("session.token_inspector_title") };
        inspHeader.AddThemeFontSizeOverride("font_size", 14);
        tokensBody.AddChild(inspHeader);

        _tokenInspectorBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _tokenInspectorBox.AddThemeConstantOverride("separation", 6);
        tokensBody.AddChild(_tokenInspectorBox);

        // Scene Tab
        var sceneTab = GetNode<VBoxContainer>("%SceneTab");
        var sceneScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        sceneTab.AddChild(sceneScroll);
        _sceneTabContent = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _sceneTabContent.AddThemeConstantOverride("separation", 8);
        sceneScroll.AddChild(_sceneTabContent);

        // Initiative Tab
        var initTab = GetNode<VBoxContainer>("%InitiativeTab");
        initTab.AddThemeConstantOverride("separation", 8);
        var roundRow = new HBoxContainer();
        roundRow.AddThemeConstantOverride("separation", 6);
        _roundLabel = new Label { Text = string.Format(Tr("session.initiative_round"), 1), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _roundLabel.AddThemeFontSizeOverride("font_size", 15);
        roundRow.AddChild(_roundLabel);
        var prevBtn = new Button { Text = Tr("session.initiative_prev") };
        prevBtn.Pressed += () => DispatchCommand(new AdvanceInitiativeTurnCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), TurnAdvanceDirection.Previous));
        var nextBtn = new Button { Text = Tr("session.initiative_next") };
        nextBtn.Pressed += () => DispatchCommand(new AdvanceInitiativeTurnCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), TurnAdvanceDirection.Next));
        initTab.AddChild(roundRow);
        var turnRow = new HBoxContainer();
        turnRow.AddThemeConstantOverride("separation", 6);
        prevBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        nextBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        turnRow.AddChild(prevBtn);
        turnRow.AddChild(nextBtn);
        initTab.AddChild(turnRow);

        var initActions = new HBoxContainer();
        initActions.AddThemeConstantOverride("separation", 6);
        var sortBtn = new Button { Text = Tr("session.initiative_sort"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        sortBtn.Pressed += () => DispatchCommand(new ReorderInitiativeCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), InitiativeMutationKind.SortByNumericDescending));
        var resetBtn = new Button { Text = Tr("session.initiative_reset") };
        resetBtn.Pressed += () => _resetInitDialog.PopupCentered();
        initActions.AddChild(sortBtn);
        initActions.AddChild(resetBtn);
        initTab.AddChild(initActions);

        var addSelTokBtn = new Button { Text = Tr("session.initiative_add_token") };
        addSelTokBtn.Pressed += AddSelectedTokenToInitiative;
        initTab.AddChild(addSelTokBtn);

        var freeBox = new VBoxContainer();
        freeBox.AddThemeConstantOverride("separation", 4);
        _freeInitNameEdit = new LineEdit { PlaceholderText = Tr("session.initiative_free_name_placeholder"), MaxLength = InitiativeEntry.MaxDisplayNameLength };
        var freeMeta = new HBoxContainer();
        freeMeta.AddThemeConstantOverride("separation", 4);
        _freeInitValueEdit = new LineEdit { PlaceholderText = Tr("session.initiative_value_placeholder"), CustomMinimumSize = new Vector2(72, 0) };
        _freeInitOrderEdit = new LineEdit { PlaceholderText = Tr("session.initiative_order_placeholder"), SizeFlagsHorizontal = SizeFlags.ExpandFill, MaxLength = InitiativeEntry.MaxOrderLabelLength };
        freeMeta.AddChild(_freeInitValueEdit);
        freeMeta.AddChild(_freeInitOrderEdit);
        var addFreeBtn = new Button { Text = Tr("session.initiative_add_free") };
        addFreeBtn.Pressed += AddFreeInitiativeEntry;
        freeBox.AddChild(_freeInitNameEdit);
        freeBox.AddChild(freeMeta);
        freeBox.AddChild(addFreeBtn);
        initTab.AddChild(freeBox);

        var initScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        initTab.AddChild(initScroll);
        _initiativeListBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _initiativeListBox.AddThemeConstantOverride("separation", 6);
        initScroll.AddChild(_initiativeListBox);
    }

    private void BuildDialogs()
    {
        _insertCharDialog = new AcceptDialog { Title = Tr("session.insert_character_title"), OkButtonText = Tr("imports.confirm_save"), Size = new Vector2I(420, 150) };
        _insertCharDialog.AddCancelButton(Tr("scenes.cancel"));
        _insertCharOption = new OptionButton();
        _insertCharDialog.AddChild(_insertCharOption);
        _insertCharDialog.Confirmed += OnInsertCharacterConfirmed;
        AddChild(_insertCharDialog);

        _insertCreatureDialog = new AcceptDialog { Title = Tr("session.insert_creature_title"), OkButtonText = Tr("imports.confirm_save"), Size = new Vector2I(440, 150) };
        _insertCreatureDialog.AddCancelButton(Tr("scenes.cancel"));
        _insertCreatureOption = new OptionButton();
        _insertCreatureDialog.AddChild(_insertCreatureOption);
        _insertCreatureDialog.Confirmed += OnInsertCreatureConfirmed;
        AddChild(_insertCreatureDialog);

        _switchSceneDialog = new AcceptDialog { Title = Tr("session.switch_scene_title"), OkButtonText = Tr("session.switch_scene_confirm"), Size = new Vector2I(460, 210) };
        _switchSceneDialog.AddCancelButton(Tr("scenes.cancel"));
        var swForm = new VBoxContainer();
        swForm.AddThemeConstantOverride("separation", 8);
        swForm.AddChild(new Label { Text = Tr("session.switch_scene_target") });
        _switchSceneOption = new OptionButton();
        swForm.AddChild(_switchSceneOption);
        swForm.AddChild(new Label { Text = Tr("session.switch_scene_policy_label") });
        _switchPolicyOption = new OptionButton();
        _switchPolicyOption.AddItem(Tr("session.switch_policy_keep_all"), (int)SceneSwitchTokenPolicy.KeepAll);
        _switchPolicyOption.AddItem(Tr("session.switch_policy_keep_pcs"), (int)SceneSwitchTokenPolicy.KeepPcsOnly);
        _switchPolicyOption.AddItem(Tr("session.switch_policy_clear_all"), (int)SceneSwitchTokenPolicy.ClearAll);
        swForm.AddChild(_switchPolicyOption);
        _switchSceneDialog.AddChild(swForm);
        _switchSceneDialog.Confirmed += OnSwitchSceneConfirmed;
        AddChild(_switchSceneDialog);

        _resetInitDialog = new ConfirmationDialog
        {
            Title = Tr("session.initiative_reset_title"),
            DialogText = Tr("session.initiative_reset_confirm"),
            OkButtonText = Tr("session.initiative_reset"),
            CancelButtonText = Tr("scenes.cancel"),
            Size = new Vector2I(420, 145)
        };
        _resetInitDialog.Confirmed += () => DispatchCommand(new ResetInitiativeCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId()));
        AddChild(_resetInitDialog);
    }

    private void OnStateChanged(SessionModeState state)
    {
        if (state.CurrentSession is null) return;

        _suppressUiEvents = true;
        try
        {
            var session = state.CurrentSession;
            if (!_sessionNameEdit.HasFocus() && _sessionNameEdit.Text != session.Name)
            {
                _sessionNameEdit.Text = session.Name;
            }

            _backBtn.Disabled = state.IsSaving;
            _sessionNameEdit.Editable = !state.IsSaving;
            _undoBtn.Disabled = !state.CanUndo || state.IsSaving;
            _redoBtn.Disabled = !state.CanRedo || state.IsSaving;
            _saveBtn.Disabled = state.IsSaving;
            _gridToggleBtn.ButtonPressed = session.TacticalGrid.IsVisible;
            SelectOptionById(_hudDensityOption, (int)session.HudDensityMode);

            _statusBadgeLabel.Text = state.IsSaving
                ? Tr("session.saving")
                : (state.IsDirty ? Tr("session.dirty_indicator") : Tr("session.saved_indicator"));
            _statusBadgeLabel.Modulate = state.IsDirty
                ? new Color(1.0f, 0.84f, 0.42f)
                : new Color(0.58f, 0.90f, 0.68f);

            PsxVisualHelper.ApplyProfile(_viewportContainer, _postOverlay, state.CurrentVisualProfile);
            _stage?.SyncState(state, resetCamera: _pendingCameraReset);
            _pendingCameraReset = false;

            if (_selectedTokenId is Guid selId && session.Tokens.All(t => t.Id != selId))
            {
                _selectedTokenId = null;
            }

            _stage?.SetSelectedToken(_selectedTokenId);
            _overlay2D.UpdateState(session, _selectedTokenId);
            RenderTokensList();
            RenderTokenInspector();
            RenderSceneTab();
            RenderInitiativeTab();
            _dicePanel.RenderHistory(session.DiceHistory);
            RefreshQuickSheet();
            RefreshWarnings();
        }
        finally
        {
            _suppressUiEvents = false;
        }
    }

    private void RefreshWarnings()
    {
        if (_services is null) return;
        var state = _services.SessionMode.CurrentState;
        var codes = state.ActiveWarnings.Select(w => w.Code)
            .Concat(_stageMissingWarnings)
            .Distinct()
            .ToArray();

        if (codes.Length == 0)
        {
            _warningBanner.Visible = false;
            return;
        }

        var parts = codes.Select(code =>
        {
            var text = Tr(ErrorMessageMapper.ToTranslationKey(code));
            if (code == WarningCode.MissingSessionBaseScene && state.CurrentSession is not null)
            {
                return string.Format(Tr("session.missing_base_scene_banner"), state.CurrentSession.LastKnownSceneName);
            }

            return text;
        });

        _warningLabel.Text = string.Join(" ", parts);
        _warningActionBtn.Visible = state.IsActiveSceneMissing && _services.SceneGallery.CurrentSummaries.Count == 0;
        _warningBanner.Visible = true;
    }

    private void RenderTokensList()
    {
        ClearChildren(_tokensListBox);
        var session = _services?.SessionMode.CurrentState.CurrentSession;
        if (session is null || session.Tokens.Count == 0)
        {
            _tokensListBox.AddChild(new Label
            {
                Text = Tr("session.tokens_empty"),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Modulate = new Color(0.64f, 0.70f, 0.78f)
            });
            return;
        }

        foreach (var tok in session.Tokens)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 4);

            var prefix = tok.IsVisible ? string.Empty : $"{Tr("session.token_hidden_badge")} ";
            var selectBtn = new Button
            {
                Text = $"{prefix}{tok.DisplayName}",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ToggleMode = true,
                ButtonPressed = _selectedTokenId == tok.Id,
                Alignment = HorizontalAlignment.Left
            };
            var tid = tok.Id;
            selectBtn.Pressed += () =>
            {
                _selectedTokenId = tid;
                _stage?.SetSelectedToken(tid);
                _overlay2D.UpdateState(session, tid);
                RenderTokenInspector();
                RefreshQuickSheet();
            };

            var visBtn = new Button { Text = tok.IsVisible ? Tr("scene_editor.hide_short") : Tr("scene_editor.show_short") };
            visBtn.Pressed += () => DispatchCommand(new SetTokenVisibilityCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), tid, !tok.IsVisible));

            var dupBtn = new Button { Text = "+" , TooltipText = Tr("session.token_duplicate") };
            dupBtn.Pressed += () => DispatchCommand(new DuplicateTokenCommand(
                Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), tid, Guid.NewGuid(), Tr("sessions.copy_word"),
                tok.TrackerBars.Select(_ => Guid.NewGuid()).ToArray()));

            var remBtn = new Button { Text = "×", TooltipText = Tr("session.token_remove") };
            remBtn.Pressed += () => DispatchCommand(new RemoveTokenCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), tid));

            row.AddChild(selectBtn);
            row.AddChild(visBtn);
            row.AddChild(dupBtn);
            row.AddChild(remBtn);
            _tokensListBox.AddChild(row);

            if (tok.Conditions.Count > 0)
            {
                var condLabel = new Label
                {
                    Text = string.Join(" · ", tok.Conditions),
                    AutowrapMode = TextServer.AutowrapMode.WordSmart,
                    Modulate = new Color(0.95f, 0.78f, 0.80f)
                };
                condLabel.AddThemeFontSizeOverride("font_size", 11);
                _tokensListBox.AddChild(condLabel);
            }
        }
    }

    private void RenderTokenInspector()
    {
        ClearChildren(_tokenInspectorBox);
        _activeTokenNameEdit = null;
        _activeTokenNotesEdit = null;
        _activeTokenXSpin = _activeTokenYSpin = _activeTokenZSpin = _activeTokenRotSpin = _activeTokenScaleSpin = null;
        _flushInspectorDetails = null;

        var state = _services?.SessionMode.CurrentState;
        var tok = state?.CurrentSession?.Tokens.FirstOrDefault(t => t.Id == _selectedTokenId);
        if (state?.CurrentSession is null || tok is null)
        {
            _tokenInspectorBox.AddChild(new Label
            {
                Text = Tr("session.token_no_selection"),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Modulate = new Color(0.64f, 0.70f, 0.78f)
            });
            return;
        }

        var tid = tok.Id;
        var nameEdit = new LineEdit { Text = tok.DisplayName, MaxLength = SessionToken.MaxNameLength };
        _activeTokenNameEdit = nameEdit;
        _tokenInspectorBox.AddChild(new Label { Text = Tr("session.token_field_name") });
        _tokenInspectorBox.AddChild(nameEdit);

        var scaleSpin = new SpinBox { MinValue = SessionToken.MinScale, MaxValue = SessionToken.MaxScale, Step = 0.05, Value = tok.Scale };
        _activeTokenScaleSpin = scaleSpin;
        _tokenInspectorBox.AddChild(new Label { Text = Tr("session.token_field_scale") });
        _tokenInspectorBox.AddChild(scaleSpin);

        var rotSpin = new SpinBox { MinValue = 0, MaxValue = 359, Step = 15, Value = tok.RotationYDeg };
        _activeTokenRotSpin = rotSpin;
        _tokenInspectorBox.AddChild(new Label { Text = Tr("session.token_field_rotation") });
        _tokenInspectorBox.AddChild(rotSpin);

        _tokenInspectorBox.AddChild(new Label { Text = Tr("session.token_field_position") });
        var posRow = new HBoxContainer();
        posRow.AddThemeConstantOverride("separation", 4);
        var xSpin = new SpinBox { MinValue = SessionToken.MinXZ, MaxValue = SessionToken.MaxXZ, Step = 0.25, Value = tok.Position.X, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var ySpin = new SpinBox { MinValue = SessionToken.MinY, MaxValue = SessionToken.MaxY, Step = 0.25, Value = tok.Position.Y, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var zSpin = new SpinBox { MinValue = SessionToken.MinXZ, MaxValue = SessionToken.MaxXZ, Step = 0.25, Value = tok.Position.Z, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _activeTokenXSpin = xSpin;
        _activeTokenYSpin = ySpin;
        _activeTokenZSpin = zSpin;
        posRow.AddChild(xSpin);
        posRow.AddChild(ySpin);
        posRow.AddChild(zSpin);
        _tokenInspectorBox.AddChild(posRow);

        void ApplyPos() => DispatchCommand(new MoveTokenCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), tid, new Vec3Value((float)xSpin.Value, (float)ySpin.Value, (float)zSpin.Value)));
        xSpin.ValueChanged += _ => { if (!_suppressUiEvents) ApplyPos(); };
        ySpin.ValueChanged += _ => { if (!_suppressUiEvents) ApplyPos(); };
        zSpin.ValueChanged += _ => { if (!_suppressUiEvents) ApplyPos(); };
        rotSpin.ValueChanged += v => { if (!_suppressUiEvents) DispatchCommand(new RotateTokenCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), tid, (float)v)); };

        var currentTint = tok.TintColorHex;
        var notesEdit = new TextEdit { Text = tok.Notes, CustomMinimumSize = new Vector2(0, 56), WrapMode = TextEdit.LineWrappingMode.Boundary };
        _activeTokenNotesEdit = notesEdit;

        void CommitDetails()
        {
            if (_suppressUiEvents) return;
            DispatchCommand(new UpdateTokenDetailsCommand(
                Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), tid,
                nameEdit.Text, (float)scaleSpin.Value, currentTint, notesEdit.Text));
        }
        nameEdit.TextSubmitted += _ => CommitDetails();
        nameEdit.FocusExited += CommitDetails;
        scaleSpin.ValueChanged += _ => CommitDetails();
        notesEdit.FocusExited += CommitDetails;
        _flushInspectorDetails = () =>
        {
            if (GodotObject.IsInstanceValid(nameEdit) &&
                GodotObject.IsInstanceValid(notesEdit) &&
                (nameEdit.Text != tok.DisplayName || notesEdit.Text != tok.Notes))
            {
                CommitDetails();
            }
        };

        if (state.ActiveScene is not null && state.ActiveScene.Floors.Count > 1)
        {
            _tokenInspectorBox.AddChild(new Label { Text = Tr("session.token_field_floor") });
            var floorOpt = new OptionButton();
            var floorList = state.ActiveScene.Floors.OrderBy(f => f.Index).ToArray();
            for (var i = 0; i < floorList.Length; i++)
            {
                floorOpt.AddItem(floorList[i].Name, i);
                if (floorList[i].Id == tok.FloorId) floorOpt.Selected = i;
            }
            floorOpt.ItemSelected += idx =>
            {
                if (_suppressUiEvents) return;
                DispatchCommand(new SetTokenFloorCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), tid, floorList[idx].Id, new Vec3Value(tok.Position.X, 0.0f, tok.Position.Z)));
            };
            _tokenInspectorBox.AddChild(floorOpt);
        }

        if (tok.SourceKind == SessionTokenSourceKind.ProjectCharacter)
        {
            _tokenInspectorBox.AddChild(new Label { Text = Tr("session.token_field_pose") });
            var poseOpt = new OptionButton();
            poseOpt.AddItem(Tr("editor.pose_idle"), (int)CharacterPose.Idle);
            poseOpt.AddItem(Tr("editor.pose_walk"), (int)CharacterPose.Walk);
            poseOpt.AddItem(Tr("editor.pose_neutral"), (int)CharacterPose.Neutral);
            poseOpt.AddItem(Tr("editor.pose_combat"), (int)CharacterPose.Combat);
            poseOpt.AddItem(Tr("editor.pose_seated"), (int)CharacterPose.Seated);
            poseOpt.AddItem(Tr("editor.pose_prone"), (int)CharacterPose.Prone);
            SelectOptionById(poseOpt, (int)tok.Pose);
            poseOpt.ItemSelected += idx =>
            {
                if (_suppressUiEvents) return;
                DispatchCommand(new SetTokenPoseCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), tid, (CharacterPose)poseOpt.GetItemId((int)idx)));
            };
            _tokenInspectorBox.AddChild(poseOpt);

            var openSheetBtn = new Button { Text = Tr("session.token_open_sheet") };
            openSheetBtn.Pressed += () => _rightTabs.CurrentTab = 1;
            _tokenInspectorBox.AddChild(openSheetBtn);
        }
        else
        {
            _tokenInspectorBox.AddChild(new Label { Text = Tr("session.token_field_tint") });
            var tintRow = new HBoxContainer();
            tintRow.AddThemeConstantOverride("separation", 6);
            var picker = new ColorPickerButton
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Color = currentTint is null ? Colors.White : Color.FromHtml(currentTint.Value)
            };
            picker.ColorChanged += col =>
            {
                var hexRes = HexColor.Create("#" + col.ToHtml(false));
                if (hexRes.IsSuccess)
                {
                    currentTint = hexRes.Value;
                    CommitDetails();
                }
            };
            var clearTintBtn = new Button { Text = Tr("session.token_clear_tint") };
            clearTintBtn.Pressed += () =>
            {
                currentTint = null;
                CommitDetails();
            };
            tintRow.AddChild(picker);
            tintRow.AddChild(clearTintBtn);
            _tokenInspectorBox.AddChild(tintRow);
        }

        _tokenInspectorBox.AddChild(new Label { Text = Tr("session.token_field_notes") });
        _tokenInspectorBox.AddChild(notesEdit);

        // Tracker Bars (0..2)
        _tokenInspectorBox.AddChild(new HSeparator());
        var barsHdr = new HBoxContainer();
        barsHdr.AddChild(new Label { Text = Tr("session.trackers_title"), SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var addBarBtn = new Button { Text = Tr("session.tracker_add"), Disabled = tok.TrackerBars.Count >= TokenTrackerBar.MaxBarsPerToken };
        addBarBtn.Pressed += () =>
        {
            var newBar = TokenTrackerBar.Create(Guid.NewGuid(), Tr("session.tracker_default_label"), 10, 10, true).Value!;
            DispatchCommand(new UpdateTokenTrackersCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), tid, tok.TrackerBars.Append(newBar).ToArray()));
        };
        barsHdr.AddChild(addBarBtn);
        _tokenInspectorBox.AddChild(barsHdr);

        for (var i = 0; i < tok.TrackerBars.Count; i++)
        {
            var barIndex = i;
            var bar = tok.TrackerBars[i];
            var barBox = new VBoxContainer();
            barBox.AddThemeConstantOverride("separation", 3);

            var r1 = new HBoxContainer();
            r1.AddThemeConstantOverride("separation", 4);
            var lblEdit = new LineEdit { Text = bar.Label, PlaceholderText = Tr("session.tracker_label_placeholder"), MaxLength = TokenTrackerBar.MaxLabelLength, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            var showChk = new CheckButton { Text = Tr("session.tracker_show_map"), ButtonPressed = bar.ShowOnMap };
            var delBarBtn = new Button { Text = "×", TooltipText = Tr("session.tracker_remove") };
            r1.AddChild(lblEdit);
            r1.AddChild(showChk);
            r1.AddChild(delBarBtn);

            var r2 = new HBoxContainer();
            r2.AddThemeConstantOverride("separation", 4);
            var curSpin = new SpinBox { MinValue = -9999, MaxValue = 9999, Step = 1, Value = bar.CurrentValue, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            var maxSpin = new SpinBox { MinValue = 1, MaxValue = 9999, Step = 1, Value = bar.MaxValue, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            r2.AddChild(new Label { Text = Tr("session.tracker_current") });
            r2.AddChild(curSpin);
            r2.AddChild(new Label { Text = Tr("session.tracker_max") });
            r2.AddChild(maxSpin);

            void UpdateBar()
            {
                if (_suppressUiEvents) return;
                var res = TokenTrackerBar.Create(bar.Id, lblEdit.Text, (int)curSpin.Value, (int)maxSpin.Value, showChk.ButtonPressed);
                if (!res.IsSuccess) return;
                var copy = tok.TrackerBars.ToArray();
                copy[barIndex] = res.Value!;
                DispatchCommand(new UpdateTokenTrackersCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), tid, copy));
            }
            lblEdit.TextSubmitted += _ => UpdateBar();
            lblEdit.FocusExited += UpdateBar;
            showChk.Toggled += _ => UpdateBar();
            curSpin.ValueChanged += _ => UpdateBar();
            maxSpin.ValueChanged += _ => UpdateBar();
            delBarBtn.Pressed += () =>
            {
                var copy = tok.TrackerBars.Where((_, idx) => idx != barIndex).ToArray();
                DispatchCommand(new UpdateTokenTrackersCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), tid, copy));
            };

            barBox.AddChild(r1);
            barBox.AddChild(r2);
            _tokenInspectorBox.AddChild(barBox);
        }

        // Conditions (0..12)
        _tokenInspectorBox.AddChild(new HSeparator());
        _tokenInspectorBox.AddChild(new Label { Text = Tr("session.conditions_title") });
        var condAddRow = new HBoxContainer();
        condAddRow.AddThemeConstantOverride("separation", 4);
        var condEdit = new LineEdit { PlaceholderText = Tr("session.condition_placeholder"), MaxLength = SessionToken.MaxConditionLength, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var condAddBtn = new Button { Text = Tr("session.condition_add"), Disabled = tok.Conditions.Count >= SessionToken.MaxConditions };
        void AddCond()
        {
            var text = condEdit.Text.Trim();
            if (text.Length == 0) return;
            DispatchCommand(new UpdateTokenConditionsCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), tid, tok.Conditions.Append(text).ToArray()));
        }
        condEdit.TextSubmitted += _ => AddCond();
        condAddBtn.Pressed += AddCond;
        condAddRow.AddChild(condEdit);
        condAddRow.AddChild(condAddBtn);
        _tokenInspectorBox.AddChild(condAddRow);

        var chipsFlow = new HFlowContainer();
        chipsFlow.AddThemeConstantOverride("h_separation", 4);
        chipsFlow.AddThemeConstantOverride("v_separation", 4);
        foreach (var cond in tok.Conditions)
        {
            var cText = cond;
            var chipBtn = new Button { Text = $"{cText} ×" };
            chipBtn.Pressed += () =>
            {
                var rem = tok.Conditions.Where(c => !string.Equals(c, cText, StringComparison.OrdinalIgnoreCase)).ToArray();
                DispatchCommand(new UpdateTokenConditionsCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), tid, rem));
            };
            chipsFlow.AddChild(chipBtn);
        }
        _tokenInspectorBox.AddChild(chipsFlow);
    }

    private void RenderSceneTab()
    {
        ClearChildren(_sceneTabContent);
        var state = _services?.SessionMode.CurrentState;
        if (state?.CurrentSession is null) return;
        var session = state.CurrentSession;

        var switchBtn = new Button { Text = Tr("session.switch_scene_button") };
        switchBtn.Pressed += OpenSwitchSceneDialog;
        _sceneTabContent.AddChild(switchBtn);

        _sceneTabContent.AddChild(new Label { Text = Tr("workspace.section_visual_profile") });
        var profOpt = new OptionButton();
        profOpt.AddItem(Tr("visual_profile.clean"), (int)VisualProfile.Clean);
        profOpt.AddItem(Tr("visual_profile.psx_soft"), (int)VisualProfile.PsxSoft);
        profOpt.AddItem(Tr("visual_profile.psx_classic"), (int)VisualProfile.PsxClassic);
        SelectOptionById(profOpt, (int)state.CurrentVisualProfile);
        profOpt.ItemSelected += idx =>
        {
            if (_suppressUiEvents) return;
            DispatchCommand(new SetVisualProfileCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), (VisualProfile)profOpt.GetItemId((int)idx)));
        };
        _sceneTabContent.AddChild(profOpt);

        if (state.ActiveScene is not null)
        {
            _sceneTabContent.AddChild(new Label { Text = Tr("session.floor_label") });
            var floorOpt = new OptionButton();
            var floors = state.ActiveScene.Floors.OrderBy(f => f.Index).ToArray();
            for (var i = 0; i < floors.Length; i++)
            {
                floorOpt.AddItem(floors[i].Name, i);
                if (floors[i].Id == state.ActiveFloorId) floorOpt.Selected = i;
            }
            floorOpt.ItemSelected += idx =>
            {
                if (_suppressUiEvents) return;
                _services!.SessionMode.SetActiveFloor(floors[idx].Id);
            };
            _sceneTabContent.AddChild(floorOpt);

            var hideUpper = new CheckButton { Text = Tr("session.hide_upper_floors"), ButtonPressed = state.HideUpperFloors };
            hideUpper.Toggled += pressed =>
            {
                if (_suppressUiEvents) return;
                _services!.SessionMode.SetHideUpperFloors(pressed);
            };
            _sceneTabContent.AddChild(hideUpper);
        }

        // Tactical Grid
        _sceneTabContent.AddChild(new HSeparator());
        _sceneTabContent.AddChild(new Label { Text = Tr("session.grid_settings_title") });
        _sceneTabContent.AddChild(new Label { Text = Tr("session.grid_scale_label") });
        var scaleOpt = new OptionButton();
        float[] sizes = [1.0f, 1.5f, 2.0f];
        for (var i = 0; i < sizes.Length; i++)
        {
            scaleOpt.AddItem($"{sizes[i]:0.0} m", i);
            if (MathF.Abs(session.TacticalGrid.CellSizeMeters - sizes[i]) < 0.01f) scaleOpt.Selected = i;
        }
        scaleOpt.ItemSelected += idx =>
        {
            if (_suppressUiEvents) return;
            var g = TacticalGridConfig.Create(session.TacticalGrid.IsVisible, sizes[idx], session.TacticalGrid.Opacity, session.TacticalGrid.SnapTokensToGrid).Value!;
            DispatchCommand(new UpdateTacticalGridCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), g));
        };
        _sceneTabContent.AddChild(scaleOpt);

        _sceneTabContent.AddChild(new Label { Text = Tr("session.grid_opacity_label") });
        var opSlider = new HSlider { MinValue = TacticalGridConfig.MinOpacity, MaxValue = TacticalGridConfig.MaxOpacity, Step = 0.05, Value = session.TacticalGrid.Opacity };
        opSlider.ValueChanged += v =>
        {
            if (_suppressUiEvents) return;
            var g = TacticalGridConfig.Create(session.TacticalGrid.IsVisible, session.TacticalGrid.CellSizeMeters, (float)v, session.TacticalGrid.SnapTokensToGrid).Value!;
            DispatchCommand(new UpdateTacticalGridCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), g));
        };
        _sceneTabContent.AddChild(opSlider);

        var snapChk = new CheckButton { Text = Tr("session.grid_snap_tokens"), ButtonPressed = session.TacticalGrid.SnapTokensToGrid };
        snapChk.Toggled += pressed =>
        {
            if (_suppressUiEvents) return;
            var g = TacticalGridConfig.Create(session.TacticalGrid.IsVisible, session.TacticalGrid.CellSizeMeters, session.TacticalGrid.Opacity, pressed).Value!;
            DispatchCommand(new UpdateTacticalGridCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), g));
        };
        _sceneTabContent.AddChild(snapChk);

        // Atmosphere
        _sceneTabContent.AddChild(new HSeparator());
        _sceneTabContent.AddChild(new Label { Text = Tr("session.atmosphere_title") });
        var atmoGrid = new GridContainer { Columns = 2 };
        atmoGrid.AddThemeConstantOverride("h_separation", 4);
        atmoGrid.AddThemeConstantOverride("v_separation", 4);
        foreach (var (preset, key) in new[]
        {
            (AtmospherePreset.Day, "scene_editor.preset_day"),
            (AtmospherePreset.Dusk, "scene_editor.preset_dusk"),
            (AtmospherePreset.Night, "scene_editor.preset_night"),
            (AtmospherePreset.DarkInterior, "scene_editor.preset_dark_interior")
        })
        {
            var btn = new Button { Text = Tr(key), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            btn.Pressed += () => DispatchCommand(new UpdateSessionAtmosphereCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), AtmosphereConfig.FromPreset(preset)));
            atmoGrid.AddChild(btn);
        }
        _sceneTabContent.AddChild(atmoGrid);

        var restoreAtmoBtn = new Button { Text = Tr("session.atmosphere_restore_base"), Disabled = session.SceneOverrides.AtmosphereOverride is null };
        restoreAtmoBtn.Pressed += () => DispatchCommand(new UpdateSessionAtmosphereCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), null));
        _sceneTabContent.AddChild(restoreAtmoBtn);

        if (state.ActiveScene is not null)
        {
            var ov = session.SceneOverrides;
            var doors = state.ActiveScene.Objects.Where(o => o.InteractiveState?.DefaultDoorOpen is not null).ToArray();
            _sceneTabContent.AddChild(new HSeparator());
            _sceneTabContent.AddChild(new Label { Text = Tr("session.interactive_doors_title") });
            if (doors.Length == 0)
            {
                _sceneTabContent.AddChild(new Label { Text = Tr("session.interactive_none"), Modulate = new Color(0.62f, 0.68f, 0.78f) });
            }
            else
            {
                foreach (var door in doors)
                {
                    var open = ov.DoorStates.TryGetValue(door.Id, out var o) ? o : door.InteractiveState!.DefaultDoorOpen!.Value;
                    var did = door.Id;
                    var btn = new Button { Text = $"{ResolveSceneObjectDisplayName(door)}: {(open ? Tr("session.door_open") : Tr("session.door_closed"))}" };
                    btn.Pressed += () => DispatchCommand(new ToggleInteractiveObjectCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), did, false, !open));
                    _sceneTabContent.AddChild(btn);
                }
            }

            _sceneTabContent.AddChild(new HSeparator());
            _sceneTabContent.AddChild(new Label { Text = Tr("session.interactive_lights_title") });
            var lightObjs = state.ActiveScene.Objects.Where(o => o.LightEmission is not null || o.InteractiveState?.DefaultLightOn is not null).ToArray();
            if (lightObjs.Length == 0 && state.ActiveScene.Lights.Count == 0)
            {
                _sceneTabContent.AddChild(new Label { Text = Tr("session.interactive_none"), Modulate = new Color(0.62f, 0.68f, 0.78f) });
            }
            else
            {
                foreach (var lo in lightObjs)
                {
                    var defOn = lo.InteractiveState?.DefaultLightOn ?? lo.LightEmission?.IsDefaultOn ?? true;
                    var isOn = ov.LightStates.TryGetValue(lo.Id, out var o) ? o : defOn;
                    var lid = lo.Id;
                    var btn = new Button { Text = $"{ResolveSceneObjectDisplayName(lo)}: {(isOn ? Tr("session.light_on") : Tr("session.light_off"))}" };
                    btn.Pressed += () => DispatchCommand(new ToggleInteractiveObjectCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), lid, true, !isOn));
                    _sceneTabContent.AddChild(btn);
                }

                foreach (var sl in state.ActiveScene.Lights)
                {
                    var isOn = ov.LightStates.TryGetValue(sl.Id, out var o) ? o : sl.Emission.IsDefaultOn;
                    var lid = sl.Id;
                    var btn = new Button { Text = $"{sl.Label ?? Tr("scene_editor.light_point")}: {(isOn ? Tr("session.light_on") : Tr("session.light_off"))}" };
                    btn.Pressed += () => DispatchCommand(new ToggleInteractiveObjectCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), lid, true, !isOn));
                    _sceneTabContent.AddChild(btn);
                }
            }

            _sceneTabContent.AddChild(new HSeparator());
            var elemHdr = new HBoxContainer();
            elemHdr.AddChild(new Label { Text = Tr("session.scene_elements_title"), SizeFlagsHorizontal = SizeFlags.ExpandFill });
            var showAllBtn = new Button { Text = Tr("session.show_all_hidden"), Disabled = ov.HiddenObjectIds.Count == 0 && ov.HiddenGroupIds.Count == 0 };
            showAllBtn.Pressed += () => DispatchCommand(new SetSceneElementSessionVisibilityCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), null, false, true, RestoreAll: true));
            elemHdr.AddChild(showAllBtn);
            _sceneTabContent.AddChild(elemHdr);

            foreach (var grp in state.ActiveScene.Groups)
            {
                var hidden = ov.HiddenGroupIds.Contains(grp.Id);
                var gid = grp.Id;
                var btn = new Button { Text = $"{grp.Name} — {(hidden ? Tr("session.element_hidden") : Tr("session.element_visible"))}" };
                btn.Pressed += () => DispatchCommand(new SetSceneElementSessionVisibilityCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), gid, true, hidden));
                _sceneTabContent.AddChild(btn);
            }

            var hiddenObjs = state.ActiveScene.Objects.Where(o => ov.HiddenObjectIds.Contains(o.Id));
            var visibleObjs = state.ActiveScene.Objects.Where(o => !ov.HiddenObjectIds.Contains(o.Id)).Take(80);
            foreach (var obj in hiddenObjs.Concat(visibleObjs))
            {
                var hidden = ov.HiddenObjectIds.Contains(obj.Id);
                var oid = obj.Id;
                var btn = new Button { Text = $"{ResolveSceneObjectDisplayName(obj)} — {(hidden ? Tr("session.element_hidden") : Tr("session.element_visible"))}" };
                btn.Pressed += () => DispatchCommand(new SetSceneElementSessionVisibilityCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), oid, false, hidden));
                _sceneTabContent.AddChild(btn);
            }
        }
    }

    private string ResolveSceneObjectDisplayName(SceneObject obj)
    {
        if (!string.IsNullOrWhiteSpace(obj.Label))
        {
            return obj.Label;
        }

        if (obj.AssetSource == SceneAssetSource.InternalCatalog)
        {
            var def = _services?.AssetCatalog?.FindById(obj.AssetId);
            if (def is not null)
            {
                return Tr(def.DisplayNameKey);
            }
        }
        else if (Guid.TryParse(obj.AssetId, out var impId))
        {
            var imp = _services?.ProjectImports.CurrentItems.FirstOrDefault(i => i.Id == impId);
            if (imp is not null)
            {
                return imp.Name;
            }
        }

        return obj.AssetId;
    }

    private void RenderInitiativeTab()
    {
        ClearChildren(_initiativeListBox);
        _flushInitiativeEdits.Clear();
        var session = _services?.SessionMode.CurrentState.CurrentSession;
        if (session is null) return;

        var init = session.Initiative;
        _roundLabel.Text = string.Format(Tr("session.initiative_round"), init.RoundNumber);

        if (init.Entries.Count == 0)
        {
            _initiativeListBox.AddChild(new Label
            {
                Text = Tr("session.initiative_empty"),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Modulate = new Color(0.64f, 0.70f, 0.78f)
            });
            return;
        }

        foreach (var entry in init.Entries)
        {
            var isActive = init.ActiveEntryId == entry.Id;
            var eid = entry.Id;
            var panel = new PanelContainer();
            var vbox = new VBoxContainer();
            vbox.AddThemeConstantOverride("separation", 4);
            panel.AddChild(vbox);

            var top = new HBoxContainer();
            top.AddThemeConstantOverride("separation", 4);
            var title = new Label
            {
                Text = isActive ? $"[{Tr("session.initiative_active_badge")}] {entry.DisplayName}" : entry.DisplayName,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Modulate = isActive ? new Color(1.0f, 0.86f, 0.36f) : Colors.White,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
            };
            var upBtn = new Button { Text = "↑" };
            upBtn.Pressed += () => DispatchCommand(new ReorderInitiativeCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), InitiativeMutationKind.MoveUp, eid));
            var downBtn = new Button { Text = "↓" };
            downBtn.Pressed += () => DispatchCommand(new ReorderInitiativeCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), InitiativeMutationKind.MoveDown, eid));
            var remBtn = new Button { Text = "×" };
            remBtn.Pressed += () => DispatchCommand(new RemoveInitiativeEntryCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), eid));
            top.AddChild(title);
            top.AddChild(upBtn);
            top.AddChild(downBtn);
            top.AddChild(remBtn);

            var meta = new HBoxContainer();
            meta.AddThemeConstantOverride("separation", 4);
            var valEdit = new LineEdit { Text = entry.NumericValue?.ToString() ?? string.Empty, PlaceholderText = Tr("session.initiative_value_placeholder"), CustomMinimumSize = new Vector2(68, 0) };
            var ordEdit = new LineEdit { Text = entry.OrderLabel ?? string.Empty, PlaceholderText = Tr("session.initiative_order_placeholder"), SizeFlagsHorizontal = SizeFlags.ExpandFill, MaxLength = InitiativeEntry.MaxOrderLabelLength };
            void CommitEntry()
            {
                if (_suppressUiEvents) return;
                int? num = int.TryParse(valEdit.Text.Trim(), out var parsed) ? parsed : null;
                DispatchCommand(new UpdateInitiativeEntryCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), eid, entry.DisplayName, num, ordEdit.Text));
            }
            valEdit.TextSubmitted += _ => CommitEntry();
            valEdit.FocusExited += CommitEntry;
            ordEdit.TextSubmitted += _ => CommitEntry();
            ordEdit.FocusExited += CommitEntry;
            _flushInitiativeEdits.Add(() =>
            {
                if (!GodotObject.IsInstanceValid(valEdit) || !GodotObject.IsInstanceValid(ordEdit))
                {
                    return;
                }

                int? parsed = int.TryParse(valEdit.Text.Trim(), out var p) ? p : null;
                var normalizedOrder = ordEdit.Text.Trim();
                var existingOrder = entry.OrderLabel ?? string.Empty;
                if (parsed != entry.NumericValue || !string.Equals(normalizedOrder, existingOrder, StringComparison.Ordinal))
                {
                    CommitEntry();
                }
            });
            meta.AddChild(valEdit);
            meta.AddChild(ordEdit);

            vbox.AddChild(top);
            vbox.AddChild(meta);

            if (entry.LinkedTokenId is Guid linkedId)
            {
                var linkedTok = session.Tokens.FirstOrDefault(t => t.Id == linkedId);
                if (linkedTok is not null && linkedTok.Conditions.Count > 0)
                {
                    var condLabel = new Label
                    {
                        Text = string.Join(" · ", linkedTok.Conditions),
                        AutowrapMode = TextServer.AutowrapMode.WordSmart,
                        Modulate = new Color(0.95f, 0.78f, 0.80f)
                    };
                    condLabel.AddThemeFontSizeOverride("font_size", 11);
                    vbox.AddChild(condLabel);
                }
            }

            _initiativeListBox.AddChild(panel);
        }
    }

    private void RefreshQuickSheet()
    {
        var session = _services?.SessionMode.CurrentState.CurrentSession;
        var tok = session?.Tokens.FirstOrDefault(t => t.Id == _selectedTokenId);
        if (tok is null || session is null)
        {
            _quickSheetPanel.ClearSelection();
            return;
        }

        if (tok.SourceKind == SessionTokenSourceKind.ProjectCharacter && Guid.TryParse(tok.SourceId, out var cid))
        {
            var sharedCount = session.Tokens.Count(t => t.SourceKind == SessionTokenSourceKind.ProjectCharacter && string.Equals(t.SourceId, tok.SourceId, StringComparison.OrdinalIgnoreCase));
            _loadedCharacters.TryGetValue(cid, out var ch);
            _quickSheetPanel.ShowTokenSheet(tok, ch, sharedCount);
        }
        else
        {
            _quickSheetPanel.ShowTokenSheet(tok, null, 0);
        }
    }

    private void OpenInsertCharacterDialog()
    {
        if (_loadedCharacters.Count == 0)
        {
            ShowError(Tr("session.no_characters_hint"));
            return;
        }

        _pickerCharIds.Clear();
        _insertCharOption.Clear();
        var ordered = _loadedCharacters.Values.OrderBy(c => c.Sheet.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        for (var i = 0; i < ordered.Length; i++)
        {
            _pickerCharIds.Add(ordered[i].Id);
            _insertCharOption.AddItem($"{ordered[i].Sheet.Name} ({TranslateRole(ordered[i].Sheet.Role)})", i);
        }

        _insertCharDialog.PopupCentered();
    }

    private void OnInsertCharacterConfirmed()
    {
        if (_services?.SessionMode.CurrentState is not { CurrentSession: not null } state) return;
        var idx = _insertCharOption.Selected;
        if (idx < 0 || idx >= _pickerCharIds.Count) return;

        var ch = _loadedCharacters[_pickerCharIds[idx]];
        var floorId = state.ActiveFloorId != Guid.Empty ? state.ActiveFloorId : state.CurrentSession.Tokens.FirstOrDefault()?.FloorId ?? Guid.NewGuid();
        var offset = (state.CurrentSession.Tokens.Count % 6) * 1.25f;
        var tok = SessionToken.Create(
            Guid.NewGuid(), SessionTokenSourceKind.ProjectCharacter, ch.Id.ToString("D"),
            ch.Sheet.Name, floorId, new Vec3Value(offset, 0.0f, 0.0f), pose: ch.PreferredPose).Value!;
        _selectedTokenId = tok.Id;
        DispatchCommand(new AddTokenCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), tok));
    }

    private void OpenInsertCreatureDialog()
    {
        if (_services is null) return;
        _pickerCreatures.Clear();
        _insertCreatureOption.Clear();

        var internals = _services.AssetCatalog?.GetCreatures() ?? [];
        foreach (var c in internals)
        {
            _pickerCreatures.Add((SessionTokenSourceKind.InternalCreature, c.Id, $"{Tr(c.DisplayNameKey)} ({Tr("session.source_internal_creature")})"));
        }

        var imported = _services.ProjectImports.CurrentItems.Where(i => i.Classification == ImportedAssetClassification.ReadyCreature);
        foreach (var imp in imported)
        {
            _pickerCreatures.Add((SessionTokenSourceKind.ImportedCreature, imp.Id.ToString("D"), $"{imp.Name} ({Tr("session.source_imported_creature")})"));
        }

        if (_pickerCreatures.Count == 0)
        {
            ShowError(Tr("session.no_creatures_hint"));
            return;
        }

        for (var i = 0; i < _pickerCreatures.Count; i++)
        {
            _insertCreatureOption.AddItem(_pickerCreatures[i].Label, i);
        }

        _insertCreatureDialog.PopupCentered();
    }

    private void OnInsertCreatureConfirmed()
    {
        if (_services?.SessionMode.CurrentState is not { CurrentSession: not null } state) return;
        var idx = _insertCreatureOption.Selected;
        if (idx < 0 || idx >= _pickerCreatures.Count) return;

        var entry = _pickerCreatures[idx];
        var shortName = entry.Label.Split(" (")[0];
        var floorId = state.ActiveFloorId != Guid.Empty ? state.ActiveFloorId : Guid.NewGuid();
        var offset = (state.CurrentSession.Tokens.Count % 6) * 1.25f;
        var tok = SessionToken.Create(Guid.NewGuid(), entry.Kind, entry.Id, shortName, floorId, new Vec3Value(offset, 0.0f, 1.25f)).Value!;
        _selectedTokenId = tok.Id;
        DispatchCommand(new AddTokenCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), tok));
    }

    private async void OpenSwitchSceneDialog()
    {
        if (_services is null) return;
        var res = await _services.SceneGallery.RefreshAsync();
        if (!res.IsSuccess || res.Value!.Count == 0)
        {
            ShowError(Tr("error.session_requires_scene"));
            return;
        }

        _pickerSceneIds.Clear();
        _switchSceneOption.Clear();
        for (var i = 0; i < res.Value.Count; i++)
        {
            _pickerSceneIds.Add(res.Value[i].Id);
            _switchSceneOption.AddItem(res.Value[i].Name, i);
        }

        _switchPolicyOption.Selected = 0;
        _switchSceneDialog.PopupCentered();
    }

    private async void OnSwitchSceneConfirmed()
    {
        var dir = _services?.Workspace.CurrentState.ProjectDirectory;
        if (_services is null || string.IsNullOrWhiteSpace(dir)) return;
        var idx = _switchSceneOption.Selected;
        if (idx < 0 || idx >= _pickerSceneIds.Count) return;

        var sceneId = _pickerSceneIds[idx];
        var sceneRes = await _services.SceneRepository.LoadAsync(dir, sceneId);
        if (!sceneRes.IsSuccess)
        {
            ShowError(Tr(ErrorMessageMapper.ToTranslationKey(sceneRes.Error!.Code)));
            return;
        }

        if (_services.SessionMode is SessionModeService sms)
        {
            sms.CacheScene(sceneRes.Value!);
        }

        var policy = (SceneSwitchTokenPolicy)_switchPolicyOption.GetSelectedId();
        DispatchCommand(new SwitchSessionSceneCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), sceneRes.Value!.Id, sceneRes.Value.Name, policy));
    }

    private void OnTokenDragFinished(Guid tokenId, Vec3Value newLocalPos)
    {
        DispatchCommand(new MoveTokenCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), tokenId, newLocalPos));
    }

    private void OnInteractiveElementClicked(Guid targetId, bool isLight)
    {
        var state = _services?.SessionMode.CurrentState;
        if (state?.CurrentSession is null || state.ActiveScene is null) return;

        var ov = state.CurrentSession.SceneOverrides;
        bool current;
        if (isLight)
        {
            var sl = state.ActiveScene.Lights.FirstOrDefault(l => l.Id == targetId);
            var obj = state.ActiveScene.Objects.FirstOrDefault(o => o.Id == targetId);
            var defOn = sl?.Emission.IsDefaultOn ?? obj?.InteractiveState?.DefaultLightOn ?? obj?.LightEmission?.IsDefaultOn ?? true;
            current = ov.LightStates.TryGetValue(targetId, out var o) ? o : defOn;
        }
        else
        {
            var obj = state.ActiveScene.Objects.FirstOrDefault(o => o.Id == targetId);
            var defOpen = obj?.InteractiveState?.DefaultDoorOpen ?? false;
            current = ov.DoorStates.TryGetValue(targetId, out var o) ? o : defOpen;
        }

        DispatchCommand(new ToggleInteractiveObjectCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), targetId, isLight, !current));
    }

    private void OnQuickSheetSaved(CharacterDocument updated, string previousName)
    {
        _loadedCharacters[updated.Id] = updated;
        _stage?.UpsertCachedCharacter(updated);
        _services?.SessionMode.SyncCharacterRename(updated.Id, previousName, updated.Sheet.Name);
        ShowToast(Tr("session.sheet_saved_toast"));
    }

    private void AddSelectedTokenToInitiative()
    {
        var tok = _services?.SessionMode.CurrentState.CurrentSession?.Tokens.FirstOrDefault(t => t.Id == _selectedTokenId);
        if (tok is null) return;
        var entry = InitiativeEntry.Create(Guid.NewGuid(), tok.Id, tok.DisplayName).Value!;
        DispatchCommand(new AddInitiativeEntryCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), entry));
    }

    private void AddFreeInitiativeEntry()
    {
        int? num = int.TryParse(_freeInitValueEdit.Text.Trim(), out var parsed) ? parsed : null;
        var entryRes = InitiativeEntry.Create(Guid.NewGuid(), null, _freeInitNameEdit.Text, num, _freeInitOrderEdit.Text);
        if (!entryRes.IsSuccess)
        {
            ShowError(Tr(ErrorMessageMapper.ToTranslationKey(entryRes.Error!.Code)));
            return;
        }

        DispatchCommand(new AddInitiativeEntryCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), entryRes.Value!));
        _freeInitNameEdit.Text = string.Empty;
        _freeInitValueEdit.Text = string.Empty;
        _freeInitOrderEdit.Text = string.Empty;
    }

    private void CommitSessionName()
    {
        if (_suppressUiEvents || _services?.SessionMode.CurrentState.CurrentSession is not { } s) return;
        if (string.Equals(_sessionNameEdit.Text.Trim(), s.Name, StringComparison.Ordinal)) return;
        DispatchCommand(new RenameSessionCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), _sessionNameEdit.Text));
    }

    private void OnGridToggled(bool pressed)
    {
        if (_suppressUiEvents || _services?.SessionMode.CurrentState.CurrentSession is not { } s) return;
        var g = TacticalGridConfig.Create(pressed, s.TacticalGrid.CellSizeMeters, s.TacticalGrid.Opacity, s.TacticalGrid.SnapTokensToGrid).Value!;
        DispatchCommand(new UpdateTacticalGridCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, ProjectId(), g));
    }

    private void OnRulerToggled(bool pressed)
    {
        _stage?.SetRulerMode(pressed);
        _rulerHintBanner.Visible = pressed;
    }

    private void ToggleCameraMode() => _stage?.CameraController.ToggleMode();

    private void ReframeCamera()
    {
        if (_stage is null) return;
        _stage.CameraController.ResetView(_stage.ActiveFloorElevation, _stage.BasePlaneSizeMeters);
    }

    private void UpdateCameraButtonLabel(SceneCameraMode mode)
    {
        _cameraToggleBtn.Text = mode == SceneCameraMode.TopDownIsometric
            ? Tr("session.camera_ortho")
            : Tr("session.camera_free");
    }

    private void DispatchCommand(IAppCommand cmd)
    {
        if (_services is null) return;
        var res = _services.SessionMode.ApplyCommand(cmd);
        if (!res.IsSuccess)
        {
            ShowError(Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
        }
    }

    private Guid ProjectId() => _services?.Workspace.CurrentState.CurrentProject?.Id ?? Guid.Empty;

    private bool HandleLocalDialogEscape()
    {
        if (_insertCharDialog.Visible) { _insertCharDialog.Hide(); return true; }
        if (_insertCreatureDialog.Visible) { _insertCreatureDialog.Hide(); return true; }
        if (_switchSceneDialog.Visible) { _switchSceneDialog.Hide(); return true; }
        if (_resetInitDialog.Visible) { _resetInitDialog.Hide(); return true; }
        if (_errorDialog.Visible) { _errorDialog.Hide(); return true; }
        return false;
    }

    private bool IsTextInputFocused()
    {
        var focused = GetViewport().GuiGetFocusOwner();
        return focused is LineEdit or TextEdit or CodeEdit;
    }

    private string TranslateRole(CharacterRole role) => role switch
    {
        CharacterRole.Pc => Tr("role.pc"),
        CharacterRole.Npc => Tr("role.npc"),
        _ => Tr("role.enemy")
    };

    private static void SelectOptionById(OptionButton opt, int id)
    {
        for (var i = 0; i < opt.ItemCount; i++)
        {
            if (opt.GetItemId(i) == id)
            {
                opt.Selected = i;
                return;
            }
        }
    }

    private static void ClearChildren(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            child.QueueFree();
        }
    }

    private void ShowToast(string message)
    {
        _toastLabel.Text = message;
        _toastBanner.Visible = true;
        _toastRemaining = 2.6;
    }

    private void ShowError(string message)
    {
        _errorDialog.DialogText = message;
        _errorDialog.PopupCentered();
    }
}
