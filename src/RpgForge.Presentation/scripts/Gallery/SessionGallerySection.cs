using Godot;
using RpgForge.Domain.Common;
using RpgForge.Domain.Sessions;
using RpgForge.Presentation.Localization;

namespace RpgForge.Presentation.Gallery;

public sealed class SessionGallerySection
{
    public event Action<SessionDocument>? SessionOpenRequested;
    public event Action? GoToScenesRequested;
    public event Action? WarningsChanged;
    public event Action<bool>? BusyChanged;

    private readonly Control _owner;
    private readonly VBoxContainer _root;
    private AppServices? _services;
    private bool _isBusy;
    private Guid? _pendingDeleteId;
    private readonly List<Guid> _scenePickerIds = [];

    private LineEdit _searchEdit = null!;
    private Button _clearButton = null!;
    private Button _createButton = null!;
    private PanelContainer _emptyPanel = null!;
    private Label _emptyTitleLabel = null!;
    private Button _emptyGoScenesButton = null!;
    private GridContainer _cardsGrid = null!;
    private AcceptDialog _createDialog = null!;
    private LineEdit _createNameEdit = null!;
    private OptionButton _createSceneOption = null!;
    private ConfirmationDialog _noScenesDialog = null!;
    private ConfirmationDialog _deleteDialog = null!;
    private AcceptDialog _errorDialog = null!;

    public SessionGallerySection(Control owner, VBoxContainer root)
    {
        _owner = owner;
        _root = root;
        BuildUi();
    }

    public void Initialize(AppServices services)
    {
        _services = services;
    }

    public bool HandleEscapeKey()
    {
        if (_deleteDialog.Visible)
        {
            _pendingDeleteId = null;
            _deleteDialog.Hide();
            return true;
        }

        if (_createDialog.Visible)
        {
            _createDialog.Hide();
            return true;
        }

        if (_noScenesDialog.Visible)
        {
            _noScenesDialog.Hide();
            return true;
        }

        if (_errorDialog.Visible)
        {
            _errorDialog.Hide();
            return true;
        }

        return false;
    }

    public void UpdateGridColumns(float width)
    {
        _cardsGrid.Columns = width >= 1580 ? 4 : width >= 1120 ? 3 : 2;
    }

    public async Task RefreshAsync()
    {
        if (_services?.Workspace.CurrentState.CurrentProject is null)
        {
            return;
        }

        SetBusy(true);
        try
        {
            var res = await _services.SessionGallery.RefreshAsync();
            if (!res.IsSuccess)
            {
                ShowError(_owner.Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
            }

            WarningsChanged?.Invoke();
            RenderCards();
        }
        finally
        {
            SetBusy(false);
        }
    }

    public void ClearWarnings() => _services?.SessionGallery.ClearWarnings();

    public IReadOnlyList<AppWarning> ActiveWarnings =>
        _services?.SessionGallery.ActiveWarnings ?? Array.Empty<AppWarning>();

    public void RenderCards()
    {
        foreach (var child in _cardsGrid.GetChildren())
        {
            child.QueueFree();
        }

        if (_services is null)
        {
            return;
        }

        var filtered = _services.SessionGallery.Filter(_searchEdit.Text);
        var hasAny = _services.SessionGallery.CurrentSummaries.Count > 0;

        if (!hasAny)
        {
            var hasScenes = _services.SceneGallery.CurrentSummaries.Count > 0;
            _emptyTitleLabel.Text = hasScenes
                ? _owner.Tr("sessions.empty_state")
                : _owner.Tr("sessions.no_scenes_message");
            _emptyGoScenesButton.Visible = !hasScenes;
            _emptyPanel.Visible = true;
            return;
        }

        if (filtered.Count == 0)
        {
            _emptyTitleLabel.Text = _owner.Tr("sessions.empty_search");
            _emptyGoScenesButton.Visible = false;
            _emptyPanel.Visible = true;
            return;
        }

        _emptyPanel.Visible = false;
        foreach (var summary in filtered)
        {
            _cardsGrid.AddChild(BuildCard(summary));
        }
    }

    public async void OpenCreateDialog()
    {
        if (_services is null || _isBusy) return;

        SetBusy(true);
        IReadOnlyList<RpgForge.Domain.Scenes.SceneSummary> scenes;
        try
        {
            var res = await _services.SceneGallery.RefreshAsync();
            if (!res.IsSuccess)
            {
                ShowError(_owner.Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
                return;
            }

            scenes = res.Value!;
        }
        finally
        {
            SetBusy(false);
        }

        if (scenes.Count == 0)
        {
            _noScenesDialog.PopupCentered();
            return;
        }

        _scenePickerIds.Clear();
        _createSceneOption.Clear();
        for (var i = 0; i < scenes.Count; i++)
        {
            _scenePickerIds.Add(scenes[i].Id);
            _createSceneOption.AddItem(scenes[i].Name, i);
        }

        _createSceneOption.Selected = 0;
        _createNameEdit.Text = string.Empty;
        _createDialog.PopupCentered();
        _createNameEdit.GrabFocus();
    }

    private void BuildUi()
    {
        _root.AddThemeConstantOverride("separation", 12);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 10);
        _root.AddChild(header);

        _searchEdit = new LineEdit
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            PlaceholderText = _owner.Tr("sessions.search_placeholder")
        };
        _searchEdit.TextChanged += _ => RenderCards();
        header.AddChild(_searchEdit);

        _clearButton = new Button { Text = _owner.Tr("scenes.clear_search") };
        _clearButton.Pressed += () =>
        {
            _searchEdit.Text = string.Empty;
            RenderCards();
        };
        header.AddChild(_clearButton);

        _createButton = new Button { Text = _owner.Tr("sessions.create_button") };
        _createButton.Pressed += OpenCreateDialog;
        header.AddChild(_createButton);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _root.AddChild(scroll);

        var content = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        content.AddThemeConstantOverride("separation", 12);
        scroll.AddChild(content);

        _emptyPanel = new PanelContainer { Visible = false };
        var emptyVBox = new VBoxContainer();
        emptyVBox.AddThemeConstantOverride("separation", 10);
        _emptyPanel.AddChild(emptyVBox);
        _emptyTitleLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _emptyTitleLabel.AddThemeFontSizeOverride("font_size", 16);
        _emptyGoScenesButton = new Button
        {
            Text = _owner.Tr("sessions.go_to_scenes_button"),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            Visible = false
        };
        _emptyGoScenesButton.Pressed += () => GoToScenesRequested?.Invoke();
        emptyVBox.AddChild(_emptyTitleLabel);
        emptyVBox.AddChild(_emptyGoScenesButton);
        content.AddChild(_emptyPanel);

        _cardsGrid = new GridContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Columns = 3
        };
        _cardsGrid.AddThemeConstantOverride("h_separation", 14);
        _cardsGrid.AddThemeConstantOverride("v_separation", 14);
        content.AddChild(_cardsGrid);

        _createDialog = new AcceptDialog
        {
            Title = _owner.Tr("sessions.create_dialog_title"),
            OkButtonText = _owner.Tr("sessions.confirm_create"),
            Size = new Vector2I(460, 215)
        };
        _createDialog.AddCancelButton(_owner.Tr("scenes.cancel"));
        var form = new VBoxContainer();
        form.AddThemeConstantOverride("separation", 8);
        form.AddChild(new Label { Text = _owner.Tr("sessions.field_name") });
        _createNameEdit = new LineEdit
        {
            PlaceholderText = _owner.Tr("sessions.field_name_placeholder"),
            MaxLength = SessionDocument.MaxNameLength
        };
        form.AddChild(_createNameEdit);
        form.AddChild(new Label { Text = _owner.Tr("sessions.field_initial_scene") });
        _createSceneOption = new OptionButton();
        form.AddChild(_createSceneOption);
        _createDialog.AddChild(form);
        _createDialog.Confirmed += OnCreateConfirmed;
        _owner.AddChild(_createDialog);

        _noScenesDialog = new ConfirmationDialog
        {
            Title = _owner.Tr("sessions.no_scenes_title"),
            DialogText = _owner.Tr("sessions.no_scenes_message"),
            OkButtonText = _owner.Tr("sessions.go_to_scenes_button"),
            CancelButtonText = _owner.Tr("scenes.cancel"),
            Size = new Vector2I(460, 155)
        };
        _noScenesDialog.Confirmed += () => GoToScenesRequested?.Invoke();
        _owner.AddChild(_noScenesDialog);

        _deleteDialog = new ConfirmationDialog
        {
            Title = _owner.Tr("sessions.delete_title"),
            OkButtonText = _owner.Tr("sessions.delete_button"),
            CancelButtonText = _owner.Tr("scenes.cancel"),
            Size = new Vector2I(460, 155)
        };
        _deleteDialog.Confirmed += OnDeleteConfirmed;
        _deleteDialog.Canceled += () => _pendingDeleteId = null;
        _owner.AddChild(_deleteDialog);

        _errorDialog = new AcceptDialog
        {
            Title = _owner.Tr("home.error_dialog_title"),
            OkButtonText = _owner.Tr("home.close_button"),
            Size = new Vector2I(460, 150)
        };
        _owner.AddChild(_errorDialog);
    }

    private Control BuildCard(SessionSummary summary)
    {
        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(260, 0)
        };

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);
        panel.AddChild(vbox);

        var nameLabel = new Label
        {
            Text = summary.Name,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        nameLabel.AddThemeFontSizeOverride("font_size", 16);
        vbox.AddChild(nameLabel);

        var sceneText = summary.IsActiveSceneMissing
            ? string.Format(_owner.Tr("sessions.card_scene_missing"), summary.ActiveSceneName)
            : string.Format(_owner.Tr("sessions.card_scene"), summary.ActiveSceneName);
        var sceneLabel = new Label
        {
            Text = sceneText,
            Modulate = summary.IsActiveSceneMissing
                ? new Color(1.0f, 0.80f, 0.42f)
                : new Color(0.68f, 0.72f, 0.80f),
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        vbox.AddChild(sceneLabel);

        var metaLabel = new Label
        {
            Text = string.Format(_owner.Tr("sessions.card_tokens"), summary.TokenCount),
            Modulate = new Color(0.68f, 0.72f, 0.80f)
        };
        vbox.AddChild(metaLabel);

        var updatedLabel = new Label
        {
            Text = string.Format(_owner.Tr("sessions.card_updated"), summary.UpdatedAtUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm")),
            Modulate = new Color(0.55f, 0.60f, 0.68f)
        };
        updatedLabel.AddThemeFontSizeOverride("font_size", 12);
        vbox.AddChild(updatedLabel);

        var actions = new HBoxContainer();
        actions.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(actions);

        var id = summary.Id;
        var name = summary.Name;

        var openBtn = new Button { Text = _owner.Tr("sessions.open_button"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Disabled = _isBusy };
        openBtn.Pressed += () => OnOpenPressed(id);
        actions.AddChild(openBtn);

        var dupBtn = new Button { Text = _owner.Tr("sessions.duplicate_button"), Disabled = _isBusy };
        dupBtn.Pressed += () => OnDuplicatePressed(id);
        actions.AddChild(dupBtn);

        var delBtn = new Button { Text = _owner.Tr("sessions.delete_button"), Disabled = _isBusy };
        delBtn.Pressed += () => OnDeleteRequested(id, name);
        actions.AddChild(delBtn);

        return panel;
    }

    private async void OnCreateConfirmed()
    {
        if (_services is null || _isBusy) return;
        var idx = _createSceneOption.Selected;
        if (idx < 0 || idx >= _scenePickerIds.Count) return;

        var sceneId = _scenePickerIds[idx];
        var rawName = _createNameEdit.Text;

        SetBusy(true);
        try
        {
            var res = await _services.SessionGallery.CreateAsync(rawName, sceneId);
            if (!res.IsSuccess)
            {
                ShowError(_owner.Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
                return;
            }

            RenderCards();
            SessionOpenRequested?.Invoke(res.Value!);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void OnOpenPressed(Guid id)
    {
        if (_services is null || _isBusy) return;
        SetBusy(true);
        try
        {
            var res = await _services.SessionGallery.OpenAsync(id);
            if (!res.IsSuccess)
            {
                ShowError(_owner.Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
                return;
            }

            SessionOpenRequested?.Invoke(res.Value!);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void OnDuplicatePressed(Guid id)
    {
        if (_services is null || _isBusy) return;
        SetBusy(true);
        try
        {
            var res = await _services.SessionGallery.DuplicateAsync(id, _owner.Tr("sessions.copy_word"));
            if (!res.IsSuccess)
            {
                ShowError(_owner.Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
                return;
            }

            RenderCards();
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void OnDeleteRequested(Guid id, string name)
    {
        if (_isBusy) return;
        _pendingDeleteId = id;
        _deleteDialog.DialogText = string.Format(_owner.Tr("sessions.delete_confirm_message"), name);
        _deleteDialog.PopupCentered();
    }

    private async void OnDeleteConfirmed()
    {
        if (_services is null || _pendingDeleteId is null || _isBusy) return;
        var id = _pendingDeleteId.Value;
        _pendingDeleteId = null;

        SetBusy(true);
        try
        {
            var res = await _services.SessionGallery.DeleteAsync(id);
            if (!res.IsSuccess)
            {
                ShowError(_owner.Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
                return;
            }

            RenderCards();
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void SetBusy(bool busy)
    {
        _isBusy = busy;
        _searchEdit.Editable = !busy;
        _clearButton.Disabled = busy;
        _createButton.Disabled = busy;
        RenderCards();
        BusyChanged?.Invoke(busy);
    }

    private void ShowError(string message)
    {
        _errorDialog.DialogText = message;
        _errorDialog.PopupCentered();
    }
}
