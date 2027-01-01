using Godot;
using RpgForge.Domain.Common;
using RpgForge.Domain.Scenes;
using RpgForge.Presentation.Localization;

namespace RpgForge.Presentation.Gallery;

public sealed class SceneGallerySection
{
    public event Action<SceneDocument>? SceneOpenRequested;
    public event Action? WarningsChanged;
    public event Action<bool>? BusyChanged;

    private readonly Control _owner;
    private readonly VBoxContainer _root;
    private AppServices? _services;
    private bool _isBusy;
    private Guid? _pendingDeleteId;

    private LineEdit _searchEdit = null!;
    private Button _clearButton = null!;
    private Button _createButton = null!;
    private PanelContainer _emptyPanel = null!;
    private Label _emptyTitleLabel = null!;
    private Label _emptyHintLabel = null!;
    private GridContainer _cardsGrid = null!;
    private AcceptDialog _createDialog = null!;
    private LineEdit _createNameEdit = null!;
    private OptionButton _createStarterOption = null!;
    private ConfirmationDialog _deleteDialog = null!;
    private AcceptDialog _errorDialog = null!;

    public SceneGallerySection(Control owner, VBoxContainer root)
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
            var res = await _services.SceneGallery.RefreshAsync();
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

    public void ClearWarnings() => _services?.SceneGallery.ClearWarnings();

    public IReadOnlyList<AppWarning> ActiveWarnings =>
        _services?.SceneGallery.ActiveWarnings ?? Array.Empty<AppWarning>();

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

        var filtered = _services.SceneGallery.Filter(_searchEdit.Text);
        var hasAny = _services.SceneGallery.CurrentSummaries.Count > 0;

        if (!hasAny)
        {
            _emptyTitleLabel.Text = _owner.Tr("scenes.empty_title");
            _emptyHintLabel.Text = _owner.Tr("scenes.empty_hint");
            _emptyPanel.Visible = true;
            return;
        }

        if (filtered.Count == 0)
        {
            _emptyTitleLabel.Text = _owner.Tr("scenes.no_results");
            _emptyHintLabel.Text = string.Empty;
            _emptyPanel.Visible = true;
            return;
        }

        _emptyPanel.Visible = false;
        foreach (var summary in filtered)
        {
            _cardsGrid.AddChild(BuildCard(summary));
        }
    }

    public void OpenCreateDialog()
    {
        if (_isBusy) return;
        _createNameEdit.Text = string.Empty;
        _createStarterOption.Selected = 0;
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
            PlaceholderText = _owner.Tr("scenes.search_placeholder")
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

        _createButton = new Button { Text = _owner.Tr("scenes.create_button") };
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
        emptyVBox.AddThemeConstantOverride("separation", 8);
        _emptyPanel.AddChild(emptyVBox);
        _emptyTitleLabel = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _emptyTitleLabel.AddThemeFontSizeOverride("font_size", 18);
        _emptyHintLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Modulate = new Color(0.68f, 0.72f, 0.8f)
        };
        emptyVBox.AddChild(_emptyTitleLabel);
        emptyVBox.AddChild(_emptyHintLabel);
        content.AddChild(_emptyPanel);

        _cardsGrid = new GridContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Columns = 3
        };
        _cardsGrid.AddThemeConstantOverride("h_separation", 14);
        _cardsGrid.AddThemeConstantOverride("v_separation", 14);
        content.AddChild(_cardsGrid);

        // Create scene dialog
        _createDialog = new AcceptDialog
        {
            Title = _owner.Tr("scenes.create_dialog_title"),
            OkButtonText = _owner.Tr("scenes.create_confirm"),
            Size = new Vector2I(460, 210)
        };
        _createDialog.AddCancelButton(_owner.Tr("scenes.cancel"));
        var form = new VBoxContainer();
        form.AddThemeConstantOverride("separation", 8);
        form.AddChild(new Label { Text = _owner.Tr("scenes.create_name_label") });
        _createNameEdit = new LineEdit { PlaceholderText = _owner.Tr("scenes.create_name_placeholder"), MaxLength = SceneDocument.MaxNameLength };
        form.AddChild(_createNameEdit);
        form.AddChild(new Label { Text = _owner.Tr("scenes.create_starter_label") });
        _createStarterOption = new OptionButton();
        _createStarterOption.AddItem(_owner.Tr("scenes.starter_open_terrain"), (int)SceneStarterTemplate.OpenTerrain);
        _createStarterOption.AddItem(_owner.Tr("scenes.starter_clean_indoor"), (int)SceneStarterTemplate.CleanIndoorBase);
        form.AddChild(_createStarterOption);
        _createDialog.AddChild(form);
        _createDialog.Confirmed += OnCreateConfirmed;
        _owner.AddChild(_createDialog);

        _deleteDialog = new ConfirmationDialog
        {
            Title = _owner.Tr("scenes.delete_confirm_title"),
            OkButtonText = _owner.Tr("scenes.delete_confirm_ok"),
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

    private Control BuildCard(SceneSummary summary)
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

        var meta = new Label
        {
            Text = string.Format(_owner.Tr("scenes.card_meta"), summary.ObjectCount, summary.FloorCount, summary.LightCount),
            Modulate = new Color(0.68f, 0.72f, 0.80f)
        };
        vbox.AddChild(meta);

        var updatedLabel = new Label
        {
            Text = summary.UpdatedAtUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm"),
            Modulate = new Color(0.55f, 0.60f, 0.68f)
        };
        updatedLabel.AddThemeFontSizeOverride("font_size", 12);
        vbox.AddChild(updatedLabel);

        var actions = new HBoxContainer();
        actions.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(actions);

        var id = summary.Id;
        var name = summary.Name;

        var openBtn = new Button { Text = _owner.Tr("scenes.open_scene"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Disabled = _isBusy };
        openBtn.Pressed += () => OnOpenPressed(id);
        actions.AddChild(openBtn);

        var dupBtn = new Button { Text = _owner.Tr("scenes.duplicate_scene"), Disabled = _isBusy };
        dupBtn.Pressed += () => OnDuplicatePressed(id);
        actions.AddChild(dupBtn);

        var delBtn = new Button { Text = _owner.Tr("scenes.delete_scene"), Disabled = _isBusy };
        delBtn.Pressed += () => OnDeleteRequested(id, name);
        actions.AddChild(delBtn);

        return panel;
    }

    private async void OnCreateConfirmed()
    {
        if (_services is null || _isBusy) return;
        var starter = (SceneStarterTemplate)_createStarterOption.GetSelectedId();
        var rawName = _createNameEdit.Text;

        SetBusy(true);
        try
        {
            var res = await _services.SceneGallery.CreateAsync(rawName, starter);
            if (!res.IsSuccess)
            {
                ShowError(_owner.Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
                return;
            }

            RenderCards();
            SceneOpenRequested?.Invoke(res.Value!);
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
            var res = await _services.SceneGallery.OpenAsync(id);
            if (!res.IsSuccess)
            {
                ShowError(_owner.Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
                return;
            }

            SceneOpenRequested?.Invoke(res.Value!);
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
            var res = await _services.SceneGallery.DuplicateAsync(id, _owner.Tr("scenes.copy_suffix"));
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
        _deleteDialog.DialogText = string.Format(_owner.Tr("scenes.delete_confirm_message"), name);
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
            var res = await _services.SceneGallery.DeleteAsync(id);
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
