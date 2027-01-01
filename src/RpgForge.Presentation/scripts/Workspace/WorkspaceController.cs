using Godot;
using RpgForge.Application.Abstractions;
using RpgForge.Application.Commands;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Projects;
using RpgForge.Presentation.Characters;
using RpgForge.Presentation.Localization;
using RpgForge.Presentation.Viewport;

namespace RpgForge.Presentation.Workspace;

public partial class WorkspaceController : Control
{
    public event Action? RequestBackHome;

    private const string PsxSurfaceShaderPath = "res://shaders/psx_surface.gdshader";

    private AppServices? _services;
    private bool _isBindingUi;
    private double _toastRemainingSeconds;

    private Label _projectTitleLabel = null!;
    private Label _statusBadgeLabel = null!;
    private Button _backHomeButton = null!;
    private Button _saveButton = null!;
    private Button _resetCameraButton = null!;
    private PanelContainer _warningBanner = null!;
    private Label _warningLabel = null!;
    private Button _dismissWarningButton = null!;
    private PanelContainer _toastBanner = null!;
    private Label _toastLabel = null!;

    private OptionButton _silhouetteOption = null!;
    private OptionButton _upperOption = null!;
    private OptionButton _lowerOption = null!;
    private VBoxContainer _accessoriesContainer = null!;
    private OptionButton _visualProfileOption = null!;

    private SubViewportContainer _viewportContainer = null!;
    private ColorRect _postOverlay = null!;
    private ModularCharacterView _characterView = null!;
    private OrbitCameraController _cameraController = null!;
    private VisualProfileApplier? _visualProfileApplier;

    private AcceptDialog _errorDialog = null!;
    private readonly Dictionary<string, CheckBox> _accessoryCheckboxes = new(StringComparer.Ordinal);

    public override void _Ready()
    {
        _projectTitleLabel = GetNode<Label>("%ProjectTitleLabel");
        _statusBadgeLabel = GetNode<Label>("%StatusBadgeLabel");
        _backHomeButton = GetNode<Button>("%BackHomeButton");
        _saveButton = GetNode<Button>("%SaveButton");
        _resetCameraButton = GetNode<Button>("%ResetCameraButton");
        _warningBanner = GetNode<PanelContainer>("%WarningBanner");
        _warningLabel = GetNode<Label>("%WarningLabel");
        _dismissWarningButton = GetNode<Button>("%DismissWarningButton");
        _toastBanner = GetNode<PanelContainer>("%ToastBanner");
        _toastLabel = GetNode<Label>("%ToastLabel");

        _silhouetteOption = GetNode<OptionButton>("%SilhouetteOption");
        _upperOption = GetNode<OptionButton>("%UpperOption");
        _lowerOption = GetNode<OptionButton>("%LowerOption");
        _accessoriesContainer = GetNode<VBoxContainer>("%AccessoriesContainer");
        _visualProfileOption = GetNode<OptionButton>("%VisualProfileOption");

        _viewportContainer = GetNode<SubViewportContainer>("%ViewportContainer");
        _postOverlay = GetNode<ColorRect>("%PostOverlay");
        _characterView = GetNode<ModularCharacterView>("%Viewport3DScene/ModularCharacterView");
        _cameraController = GetNode<OrbitCameraController>("%Viewport3DScene/OrbitCameraController");
        _errorDialog = GetNode<AcceptDialog>("%ErrorDialog");

        ApplyStaticLabels();
        PopulateVisualProfileOptions();

        _backHomeButton.Pressed += () => RequestBackHome?.Invoke();
        _saveButton.Pressed += OnSavePressed;
        _resetCameraButton.Pressed += () => _cameraController.ResetView();
        _dismissWarningButton.Pressed += () => _services?.Workspace.ClearWarnings();
        _silhouetteOption.ItemSelected += OnSilhouetteSelected;
        _upperOption.ItemSelected += OnUpperSelected;
        _lowerOption.ItemSelected += OnLowerSelected;
        _visualProfileOption.ItemSelected += OnVisualProfileSelected;
        _viewportContainer.GuiInput += @event => _cameraController.HandleViewportInput(@event);

        var stageMeshes = new List<MeshInstance3D>();
        var sceneRoot = GetNode("%Viewport3DScene");
        foreach (var nodeName in new[] { "StageFloor", "StagePedestal", "BackdropPillarLeft", "BackdropPillarRight" })
        {
            var mesh = sceneRoot.GetNodeOrNull<MeshInstance3D>(nodeName);
            if (mesh is not null)
            {
                stageMeshes.Add(mesh);
            }
        }

        if (ResourceLoader.Exists(PsxSurfaceShaderPath))
        {
            var shader = GD.Load<Shader>(PsxSurfaceShaderPath);
            if (shader is not null)
            {
                _visualProfileApplier = new VisualProfileApplier(
                    _viewportContainer,
                    _postOverlay,
                    shader,
                    _characterView,
                    stageMeshes);
            }
        }
    }

    public void Initialize(AppServices services)
    {
        if (_services is not null)
        {
            _services.Workspace.StateChanged -= OnWorkspaceStateChanged;
        }

        _services = services;
        _services.Workspace.StateChanged += OnWorkspaceStateChanged;

        if (services.AssetCatalog is not null)
        {
            _characterView.Initialize(services.AssetCatalog, services.CorePackResourceRoot);
            PopulateAssetOptions(BodySilhouetteId.BodyA);
        }

        BindState(services.Workspace.CurrentState);
    }

    public void RefreshFromCurrentState()
    {
        if (_services is not null)
        {
            BindState(_services.Workspace.CurrentState);
        }
    }

    public async Task<bool> TrySaveAsync()
    {
        if (_services is null || _services.Workspace.CurrentState.IsBusy)
        {
            return false;
        }

        var result = await _services.Workspace.SaveProjectAsync();
        if (!result.IsSuccess)
        {
            ShowError(Tr(ErrorMessageMapper.ToTranslationKey(result.Error!.Code)), "workspace.error_dialog_title");
            return false;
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

        var focusOwner = GetViewport().GuiGetFocusOwner();
        var isTyping = focusOwner is LineEdit or TextEdit;

        if (key.CtrlPressed && key.Keycode == Key.S)
        {
            OnSavePressed();
            GetViewport().SetInputAsHandled();
        }
        else if (!isTyping && !key.CtrlPressed && !key.AltPressed && key.Keycode == Key.R)
        {
            _cameraController.ResetView();
            GetViewport().SetInputAsHandled();
        }
    }

    private void ApplyStaticLabels()
    {
        GetNode<Label>("%WorkspaceHeaderTitle").Text = Tr("workspace.title");
        _backHomeButton.Text = Tr("workspace.back_home");
        _saveButton.Text = Tr("workspace.save_button");
        _resetCameraButton.Text = Tr("workspace.reset_camera");
        _dismissWarningButton.Text = Tr("workspace.dismiss_warning");
        GetNode<Label>("%SectionSilhouetteLabel").Text = Tr("workspace.section_silhouette");
        GetNode<Label>("%SectionUpperLabel").Text = Tr("workspace.section_upper");
        GetNode<Label>("%SectionLowerLabel").Text = Tr("workspace.section_lower");
        GetNode<Label>("%SectionAccessoriesLabel").Text = Tr("workspace.section_accessories");
        GetNode<Label>("%SectionVisualProfileLabel").Text = Tr("workspace.section_visual_profile");
        GetNode<Label>("%SectionCameraLabel").Text = Tr("workspace.section_camera");
        GetNode<Label>("%CameraHintLabel").Text = Tr("workspace.camera_hint");
        GetNode<Label>("%AnimationLabel").Text = Tr("workspace.animation_label");
        _errorDialog.Title = Tr("home.error_dialog_title");
        _errorDialog.OkButtonText = Tr("home.close_button");
    }

    private void PopulateVisualProfileOptions()
    {
        _visualProfileOption.Clear();
        _visualProfileOption.AddItem(Tr("visual_profile.clean"), (int)VisualProfile.Clean);
        _visualProfileOption.AddItem(Tr("visual_profile.psx_soft"), (int)VisualProfile.PsxSoft);
        _visualProfileOption.AddItem(Tr("visual_profile.psx_classic"), (int)VisualProfile.PsxClassic);
    }

    private void PopulateAssetOptions(string silhouetteId)
    {
        if (_services?.AssetCatalog is null)
        {
            return;
        }

        _isBindingUi = true;
        try
        {
            _silhouetteOption.Clear();
            foreach (var sil in _services.AssetCatalog.GetSilhouettes())
            {
                var silId = sil.CompatibleSilhouettes.FirstOrDefault() ?? BodySilhouetteId.BodyA;
                var idx = _silhouetteOption.ItemCount;
                _silhouetteOption.AddItem(Tr(sil.DisplayNameKey), idx);
                _silhouetteOption.SetItemMetadata(idx, silId);
            }

            PopulateSegmentOption(_upperOption, _services.AssetCatalog.GetSegments(ModularSlot.Upper, silhouetteId));
            PopulateSegmentOption(_lowerOption, _services.AssetCatalog.GetSegments(ModularSlot.Lower, silhouetteId));

            foreach (var child in _accessoriesContainer.GetChildren())
            {
                child.QueueFree();
            }

            _accessoryCheckboxes.Clear();
            foreach (var acc in _services.AssetCatalog.GetAccessories(silhouetteId))
            {
                var cb = new CheckBox { Text = Tr(acc.DisplayNameKey) };
                var accId = acc.Id;
                cb.Toggled += pressed => OnAccessoryToggled(accId, pressed);
                _accessoriesContainer.AddChild(cb);
                _accessoryCheckboxes[accId] = cb;
            }
        }
        finally
        {
            _isBindingUi = false;
        }
    }

    private void PopulateSegmentOption(OptionButton option, IReadOnlyList<AssetDefinition> defs)
    {
        option.Clear();
        for (var i = 0; i < defs.Count; i++)
        {
            option.AddItem(Tr(defs[i].DisplayNameKey), i);
            option.SetItemMetadata(i, defs[i].Id);
        }
    }

    private void OnWorkspaceStateChanged(object? sender, WorkspaceState state)
    {
        CallDeferred(nameof(BindStateDeferred), state.Mode == WorkspaceMode.Home);
    }

    private void BindStateDeferred(bool isHome)
    {
        if (_services is not null && !isHome)
        {
            BindState(_services.Workspace.CurrentState);
        }
    }

    private void BindState(WorkspaceState state)
    {
        if (state.CurrentProject is null)
        {
            return;
        }

        _isBindingUi = true;
        try
        {
            var project = state.CurrentProject;
            _projectTitleLabel.Text = project.Name.Value;

            _statusBadgeLabel.Text = state.Mode switch
            {
                WorkspaceMode.Saving => Tr("workspace.saving"),
                _ => state.IsDirty ? Tr("workspace.dirty_status") : Tr("workspace.saved_status")
            };
            _statusBadgeLabel.Modulate = state.IsDirty
                ? new Color(1.0f, 0.84f, 0.45f)
                : new Color(0.55f, 0.90f, 0.65f);

            var busy = state.IsBusy;
            _saveButton.Disabled = busy;
            _backHomeButton.Disabled = busy;
            _silhouetteOption.Disabled = busy;
            _upperOption.Disabled = busy;
            _lowerOption.Disabled = busy;
            _visualProfileOption.Disabled = busy;
            foreach (var cb in _accessoryCheckboxes.Values)
            {
                cb.Disabled = busy;
            }

            SelectMetadata(_silhouetteOption, project.ProofCharacter.SilhouetteId);
            SelectMetadata(_upperOption, project.ProofCharacter.UpperPartId);
            SelectMetadata(_lowerOption, project.ProofCharacter.LowerPartId);

            foreach (var pair in _accessoryCheckboxes)
            {
                pair.Value.SetPressedNoSignal(project.ProofCharacter.HasAccessory(pair.Key));
            }

            for (var i = 0; i < _visualProfileOption.ItemCount; i++)
            {
                if (_visualProfileOption.GetItemId(i) == (int)project.VisualProfile)
                {
                    _visualProfileOption.Selected = i;
                    break;
                }
            }

            if (state.ActiveWarnings.Count > 0)
            {
                var text = string.Join(" ", state.ActiveWarnings.Select(w => Tr(ErrorMessageMapper.ToTranslationKey(w.Code))));
                _warningLabel.Text = text;
                _warningBanner.Visible = true;
            }
            else
            {
                _warningBanner.Visible = false;
            }

            _characterView.ApplyConfig(project.ProofCharacter);
            _visualProfileApplier?.Apply(project.VisualProfile);
        }
        finally
        {
            _isBindingUi = false;
        }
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

    private void OnSilhouetteSelected(long index)
    {
        if (_isBindingUi || _services?.Workspace.CurrentState.CurrentProject is null)
        {
            return;
        }

        var silId = _silhouetteOption.GetItemMetadata((int)index).AsString();
        var projectId = _services.Workspace.CurrentState.CurrentProject.Id;
        var res = _services.Workspace.ApplyCommand(
            new SelectSilhouetteCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, silId));
        if (!res.IsSuccess)
        {
            ShowError(Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
        }
    }

    private void OnUpperSelected(long index)
    {
        if (_isBindingUi || _services?.Workspace.CurrentState.CurrentProject is null)
        {
            return;
        }

        var assetId = _upperOption.GetItemMetadata((int)index).AsString();
        var projectId = _services.Workspace.CurrentState.CurrentProject.Id;
        var res = _services.Workspace.ApplyCommand(
            new EquipGarmentCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, ModularSlot.Upper, assetId));
        if (!res.IsSuccess)
        {
            ShowError(Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
        }
    }

    private void OnLowerSelected(long index)
    {
        if (_isBindingUi || _services?.Workspace.CurrentState.CurrentProject is null)
        {
            return;
        }

        var assetId = _lowerOption.GetItemMetadata((int)index).AsString();
        var projectId = _services.Workspace.CurrentState.CurrentProject.Id;
        var res = _services.Workspace.ApplyCommand(
            new EquipGarmentCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, ModularSlot.Lower, assetId));
        if (!res.IsSuccess)
        {
            ShowError(Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
        }
    }

    private void OnAccessoryToggled(string assetId, bool isEquipped)
    {
        if (_isBindingUi || _services?.Workspace.CurrentState.CurrentProject is null)
        {
            return;
        }

        var projectId = _services.Workspace.CurrentState.CurrentProject.Id;
        var res = _services.Workspace.ApplyCommand(
            new ToggleAccessoryCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, assetId, isEquipped));
        if (!res.IsSuccess)
        {
            ShowError(Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
        }
    }

    private void OnVisualProfileSelected(long index)
    {
        if (_isBindingUi || _services?.Workspace.CurrentState.CurrentProject is null)
        {
            return;
        }

        var profile = (VisualProfile)_visualProfileOption.GetItemId((int)index);
        var projectId = _services.Workspace.CurrentState.CurrentProject.Id;
        var res = _services.Workspace.ApplyCommand(
            new SetVisualProfileCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projectId, profile));
        if (!res.IsSuccess)
        {
            ShowError(Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
        }
    }

    private async void OnSavePressed()
    {
        await TrySaveAsync();
    }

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
