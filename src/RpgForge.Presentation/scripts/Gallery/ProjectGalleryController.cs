using Godot;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Scenes;
using RpgForge.Domain.Sessions;
using RpgForge.Presentation.Localization;

namespace RpgForge.Presentation.Gallery;

public partial class ProjectGalleryController : Control
{
    public event Action? RequestBackHome;
    public event Action<CharacterDocument, IReadOnlyList<AppWarning>>? CharacterOpenRequested;
    public event Action<SceneDocument>? SceneOpenRequested;
    public event Action<SessionDocument>? SessionOpenRequested;

    private AppServices? _services;
    private bool _isBusyUi;
    private double _toastRemaining;
    private Guid? _pendingDeleteId;
    private Guid? _pendingExportId;
    private TabContainer _hubTabs = null!;
    private SceneGallerySection _scenesSection = null!;
    private CreaturesAndImportsSection _creaturesSection = null!;
    private SessionGallerySection _sessionsSection = null!;
    private CreaturePreviewDialogController _creaturePreviewDialog = null!;

    private Label _projectTitleLabel = null!;
    private Label _busyLabel = null!;
    private Button _backHomeButton = null!;
    private Button _createButton = null!;
    private Button _importButton = null!;
    private LineEdit _searchEdit = null!;
    private OptionButton _roleFilterOption = null!;
    private Button _clearFiltersButton = null!;
    private PanelContainer _warningBanner = null!;
    private Label _warningLabel = null!;
    private Button _dismissWarningButton = null!;
    private PanelContainer _emptyPanel = null!;
    private Label _emptyTitleLabel = null!;
    private Label _emptyHintLabel = null!;
    private GridContainer _cardsGrid = null!;
    private PanelContainer _toastBanner = null!;
    private Label _toastLabel = null!;
    private ConfirmationDialog _deleteDialog = null!;
    private AcceptDialog _errorDialog = null!;
    private FileDialog _importFileDialog = null!;
    private FileDialog _exportFileDialog = null!;

    public override void _Ready()
    {
        _projectTitleLabel = GetNode<Label>("%ProjectTitleLabel");
        _busyLabel = GetNode<Label>("%BusyLabel");
        _backHomeButton = GetNode<Button>("%BackHomeButton");
        _createButton = GetNode<Button>("%CreateCharacterButton");
        _importButton = GetNode<Button>("%ImportButton");
        _searchEdit = GetNode<LineEdit>("%SearchEdit");
        _roleFilterOption = GetNode<OptionButton>("%RoleFilterOption");
        _clearFiltersButton = GetNode<Button>("%ClearFiltersButton");
        _warningBanner = GetNode<PanelContainer>("%WarningBanner");
        _warningLabel = GetNode<Label>("%WarningLabel");
        _dismissWarningButton = GetNode<Button>("%DismissWarningButton");
        _emptyPanel = GetNode<PanelContainer>("%EmptyStatePanel");
        _emptyTitleLabel = GetNode<Label>("%EmptyTitleLabel");
        _emptyHintLabel = GetNode<Label>("%EmptyHintLabel");
        _cardsGrid = GetNode<GridContainer>("%CardsGrid");
        _toastBanner = GetNode<PanelContainer>("%ToastBanner");
        _toastLabel = GetNode<Label>("%ToastLabel");
        _deleteDialog = GetNode<ConfirmationDialog>("%DeleteConfirmDialog");
        _errorDialog = GetNode<AcceptDialog>("%ErrorDialog");
        _hubTabs = GetNode<TabContainer>("%HubTabs");
        var scenesRoot = GetNode<VBoxContainer>("%ScenesTab");
        _scenesSection = new SceneGallerySection(this, scenesRoot);
        _scenesSection.SceneOpenRequested += scene => SceneOpenRequested?.Invoke(scene);
        _scenesSection.WarningsChanged += UpdateWarnings;
        _scenesSection.BusyChanged += busy =>
        {
            _busyLabel.Visible = busy || _isBusyUi;
            _backHomeButton.Disabled = busy || _isBusyUi;
        };

        var previewScene = ResourceLoader.Load<PackedScene>("res://scenes/CreaturePreviewDialog.tscn");
        _creaturePreviewDialog = previewScene.Instantiate<CreaturePreviewDialogController>();
        AddChild(_creaturePreviewDialog);

        var creaturesRoot = GetNode<VBoxContainer>("%CreaturesTab");
        _creaturesSection = new CreaturesAndImportsSection(this, creaturesRoot);
        _creaturesSection.WarningsChanged += UpdateWarnings;
        _creaturesSection.BusyChanged += busy =>
        {
            _busyLabel.Visible = busy || _isBusyUi;
            _backHomeButton.Disabled = busy || _isBusyUi;
        };

        var sessionsRoot = GetNode<VBoxContainer>("%SessionsTab");
        _sessionsSection = new SessionGallerySection(this, sessionsRoot);
        _sessionsSection.SessionOpenRequested += session => SessionOpenRequested?.Invoke(session);
        _sessionsSection.GoToScenesRequested += SelectScenesTab;
        _sessionsSection.WarningsChanged += UpdateWarnings;
        _sessionsSection.BusyChanged += busy =>
        {
            _busyLabel.Visible = busy || _isBusyUi;
            _backHomeButton.Disabled = busy || _isBusyUi;
        };

        _importFileDialog = new FileDialog
        {
            FileMode = FileDialog.FileModeEnum.OpenFile,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true,
            Title = Tr("gallery.import_dialog_title"),
            Filters = ["*.rpgchar.json"]
        };
        _importFileDialog.FileSelected += OnImportFileSelected;
        AddChild(_importFileDialog);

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

        ApplyStaticLabels();
        PopulateRoleFilter();

        _backHomeButton.Pressed += () => RequestBackHome?.Invoke();
        _createButton.Pressed += OnCreatePressed;
        _importButton.Pressed += () => _importFileDialog.PopupCentered();
        _searchEdit.TextChanged += _ => RenderCards();
        _roleFilterOption.ItemSelected += _ => RenderCards();
        _clearFiltersButton.Pressed += OnClearFilters;
        _dismissWarningButton.Pressed += OnDismissWarnings;
        _deleteDialog.Confirmed += OnDeleteConfirmed;
        _deleteDialog.Canceled += () => _pendingDeleteId = null;
        Resized += UpdateGridColumns;
    }

    public void Initialize(AppServices services)
    {
        _services = services;
        _scenesSection.Initialize(services);
        _creaturePreviewDialog.Initialize(services);
        _creaturesSection.Initialize(services, _creaturePreviewDialog);
        _sessionsSection.Initialize(services);
    }

    public void SelectScenesTab() => _hubTabs.CurrentTab = 1;

    public async void RefreshGallery()
    {
        if (_services?.Workspace.CurrentState.CurrentProject is null)
        {
            return;
        }

        _projectTitleLabel.Text = _services.Workspace.CurrentState.CurrentProject.Name.Value;
        SetBusy(true);
        try
        {
            var res = await _services.Gallery.RefreshAsync();
            if (!res.IsSuccess)
            {
                ShowError(Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
            }

            UpdateWarnings();
            UpdateGridColumns();
            RenderCards();
            await _scenesSection.RefreshAsync();
            _creaturesSection.RefreshAsync();
            await _sessionsSection.RefreshAsync();
        }
        finally
        {
            SetBusy(false);
        }
    }

    public override void _Process(double delta)
    {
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
        if (!Visible || @event is not InputEventKey key || !key.Pressed || key.Echo || key.Keycode != Key.Escape)
        {
            return;
        }

        if (_scenesSection.HandleEscapeKey() || _creaturesSection.HandleEscapeKey() || _sessionsSection.HandleEscapeKey())
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_deleteDialog.Visible)
        {
            _pendingDeleteId = null;
            _deleteDialog.Hide();
            GetViewport().SetInputAsHandled();
        }
        else if (_errorDialog.Visible)
        {
            _errorDialog.Hide();
            GetViewport().SetInputAsHandled();
        }
        else if (_importFileDialog.Visible)
        {
            _importFileDialog.Hide();
            GetViewport().SetInputAsHandled();
        }
        else if (_exportFileDialog.Visible)
        {
            _pendingExportId = null;
            _exportFileDialog.Hide();
            GetViewport().SetInputAsHandled();
        }
    }

    private void ApplyStaticLabels()
    {
        GetNode<Label>("%GallerySubtitleLabel").Text = Tr("gallery.title");
        _backHomeButton.Text = Tr("gallery.back_home");
        _createButton.Text = Tr("gallery.create_character");
        _importButton.Text = Tr("gallery.import_character");
        _busyLabel.Text = Tr("gallery.busy_status");
        _searchEdit.PlaceholderText = Tr("gallery.search_placeholder");
        _clearFiltersButton.Text = Tr("gallery.clear_filters");
        _dismissWarningButton.Text = Tr("workspace.dismiss_warning");
        _deleteDialog.Title = Tr("gallery.delete_confirm_title");
        _deleteDialog.OkButtonText = Tr("gallery.delete_confirm_ok");
        _deleteDialog.CancelButtonText = Tr("gallery.cancel");
        _errorDialog.Title = Tr("home.error_dialog_title");
        _errorDialog.OkButtonText = Tr("home.close_button");
        _hubTabs.SetTabTitle(0, Tr("hub.tab_characters"));
        _hubTabs.SetTabTitle(1, Tr("hub.tab_scenes"));
        _hubTabs.SetTabTitle(2, Tr("hub.tab_creatures"));
        _hubTabs.SetTabTitle(3, Tr("gallery.tab_sessions"));
        _hubTabs.TabChanged += idx =>
        {
            var isChars = idx == 0;
            _createButton.Visible = isChars;
            _importButton.Visible = isChars;
        };
    }

    private void PopulateRoleFilter()
    {
        _roleFilterOption.Clear();
        _roleFilterOption.AddItem(Tr("role.all"), 0);
        _roleFilterOption.AddItem(Tr("role.pc"), 1);
        _roleFilterOption.AddItem(Tr("role.npc"), 2);
        _roleFilterOption.AddItem(Tr("role.enemy"), 3);
    }

    private void UpdateGridColumns()
    {
        var width = Size.X;
        _cardsGrid.Columns = width >= 1580 ? 4 : width >= 1120 ? 3 : 2;
        _scenesSection.UpdateGridColumns(width);
        _creaturesSection.UpdateGridColumns(width);
        _sessionsSection.UpdateGridColumns(width);
    }

    private void OnClearFilters()
    {
        _searchEdit.Text = string.Empty;
        _roleFilterOption.Selected = 0;
        RenderCards();
    }

    private void OnDismissWarnings()
    {
        _services?.Workspace.ClearWarnings();
        _services?.Gallery.ClearWarnings();
        _scenesSection.ClearWarnings();
        _creaturesSection.ClearWarnings();
        _sessionsSection.ClearWarnings();
        _services?.ProjectImports.ClearWarnings();
        UpdateWarnings();
    }

    private void UpdateWarnings()
    {
        if (_services is null)
        {
            _warningBanner.Visible = false;
            return;
        }

        var extraFavWarning = _creaturesSection.FavoritesWarning is not null
            ? new[] { _creaturesSection.FavoritesWarning }
            : Array.Empty<AppWarning>();

        var allWarnings = _services.Workspace.CurrentState.ActiveWarnings
            .Concat(_services.Gallery.ActiveWarnings)
            .Concat(_scenesSection.ActiveWarnings)
            .Concat(_sessionsSection.ActiveWarnings)
            .Concat(_services.ProjectImports.ActiveWarnings)
            .Concat(extraFavWarning)
            .GroupBy(w => w.Code)
            .Select(g => g.First())
            .ToArray();

        if (allWarnings.Length == 0)
        {
            _warningBanner.Visible = false;
            return;
        }

        var messages = allWarnings.Select(w =>
        {
            var template = Tr(ErrorMessageMapper.ToTranslationKey(w.Code));
            if (w.Code is WarningCode.SomeCharactersCorrupted or WarningCode.SomeScenesCorrupted or WarningCode.SomeSessionsCorrupted or WarningCode.MissingSceneAssetFallbackApplied &&
                w.Params is not null && w.Params.TryGetValue("count", out var count))
            {
                return string.Format(template, count);
            }

            return template;
        });

        _warningLabel.Text = string.Join(" ", messages);
        _warningBanner.Visible = true;
    }

    private void RenderCards()
    {
        foreach (var child in _cardsGrid.GetChildren())
        {
            child.QueueFree();
        }

        if (_services is null)
        {
            return;
        }

        CharacterRole? roleFilter = _roleFilterOption.Selected switch
        {
            1 => CharacterRole.Pc,
            2 => CharacterRole.Npc,
            3 => CharacterRole.Enemy,
            _ => null
        };

        var filtered = _services.Gallery.Filter(_searchEdit.Text, roleFilter);
        var hasAny = _services.Gallery.CurrentSummaries.Count > 0;

        if (!hasAny)
        {
            _emptyTitleLabel.Text = Tr("gallery.empty_title");
            _emptyHintLabel.Text = Tr("gallery.empty_hint");
            _emptyPanel.Visible = true;
            return;
        }

        if (filtered.Count == 0)
        {
            _emptyTitleLabel.Text = Tr("gallery.no_results");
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

    private Control BuildCard(CharacterSummary summary)
    {
        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(260, 0)
        };

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);
        panel.AddChild(vbox);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);
        vbox.AddChild(header);

        var nameLabel = new Label
        {
            Text = summary.Name,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        nameLabel.AddThemeFontSizeOverride("font_size", 16);
        header.AddChild(nameLabel);

        var roleBadge = new Label
        {
            Text = TranslateRole(summary.Role),
            Modulate = summary.Role switch
            {
                CharacterRole.Pc => new Color(0.55f, 0.90f, 0.65f),
                CharacterRole.Npc => new Color(0.62f, 0.80f, 1.0f),
                _ => new Color(1.0f, 0.58f, 0.55f)
            }
        };
        header.AddChild(roleBadge);

        if (!string.IsNullOrWhiteSpace(summary.Occupation))
        {
            var occ = new Label
            {
                Text = summary.Occupation,
                Modulate = new Color(0.68f, 0.72f, 0.80f),
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
            };
            vbox.AddChild(occ);
        }

        var swatchesRow = new HBoxContainer();
        swatchesRow.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(swatchesRow);

        AddSwatch(swatchesRow, summary.SkinHex.Value, Tr("gallery.swatch_skin"));
        AddSwatch(swatchesRow, summary.HairHex.Value, Tr("gallery.swatch_hair"));
        AddSwatch(swatchesRow, summary.UpperHex.Value, Tr("gallery.swatch_upper"));
        AddSwatch(swatchesRow, summary.LowerHex.Value, Tr("gallery.swatch_lower"));

        var actionsRow = new HBoxContainer();
        actionsRow.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(actionsRow);

        var id = summary.Id;
        var name = summary.Name;

        var openBtn = new Button { Text = Tr("gallery.open_character"), SizeFlagsHorizontal = SizeFlags.ExpandFill, Disabled = _isBusyUi };
        openBtn.Pressed += () => OnOpenPressed(id);
        actionsRow.AddChild(openBtn);

        var dupBtn = new Button { Text = Tr("gallery.duplicate_character"), Disabled = _isBusyUi };
        dupBtn.Pressed += () => OnDuplicatePressed(id);
        actionsRow.AddChild(dupBtn);

        var expBtn = new Button { Text = Tr("gallery.export_character"), Disabled = _isBusyUi };
        expBtn.Pressed += () => OnExportPressed(id, name);
        actionsRow.AddChild(expBtn);

        var delBtn = new Button { Text = Tr("gallery.delete_character"), Disabled = _isBusyUi };
        delBtn.Pressed += () => OnDeleteRequested(id, name);
        actionsRow.AddChild(delBtn);

        return panel;
    }

    private static void AddSwatch(HBoxContainer parent, string hex, string tooltip)
    {
        var rect = new ColorRect
        {
            CustomMinimumSize = new Vector2(26, 18),
            Color = Color.FromHtml(hex),
            TooltipText = tooltip
        };
        parent.AddChild(rect);
    }

    private async void OnCreatePressed()
    {
        if (_services is null || _isBusyUi) return;
        SetBusy(true);
        try
        {
            var res = await _services.Gallery.CreateAsync(Tr("character.default_name"));
            if (!res.IsSuccess)
            {
                ShowError(Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
                return;
            }

            RenderCards();
            CharacterOpenRequested?.Invoke(res.Value!, Array.Empty<AppWarning>());
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void OnOpenPressed(Guid id)
    {
        if (_services is null || _isBusyUi) return;
        SetBusy(true);
        try
        {
            var res = await _services.Gallery.OpenAsync(id);
            if (!res.IsSuccess)
            {
                ShowError(Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
                return;
            }

            CharacterOpenRequested?.Invoke(res.Value!, Array.Empty<AppWarning>());
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void OnDuplicatePressed(Guid id)
    {
        if (_services is null || _isBusyUi) return;
        SetBusy(true);
        try
        {
            var res = await _services.Gallery.DuplicateAsync(id, Tr("character.copy_suffix"));
            if (!res.IsSuccess)
            {
                ShowError(Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
                return;
            }

            RenderCards();
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void OnExportPressed(Guid id, string characterName)
    {
        if (_isBusyUi) return;
        _pendingExportId = id;
        var slug = new string(characterName.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
        if (string.IsNullOrWhiteSpace(slug)) slug = "personagem";
        _exportFileDialog.CurrentFile = $"{slug}.rpgchar.json";
        _exportFileDialog.PopupCentered();
    }

    private async void OnExportFileSelected(string path)
    {
        if (_services is null || _pendingExportId is null || _isBusyUi) return;
        var id = _pendingExportId.Value;
        _pendingExportId = null;
        SetBusy(true);
        try
        {
            var res = await _services.Gallery.ExportAsync(id, path);
            if (!res.IsSuccess)
            {
                ShowError(Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
                return;
            }

            ShowToast(Tr("gallery.export_success"));
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void OnImportFileSelected(string path)
    {
        if (_services is null || _isBusyUi) return;
        SetBusy(true);
        try
        {
            var res = await _services.Gallery.ImportAsync(path, Tr("character.imported_suffix"));
            if (!res.IsSuccess)
            {
                ShowError(Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
                return;
            }

            RenderCards();
            ShowToast(Tr("gallery.import_success"));
            CharacterOpenRequested?.Invoke(res.Value!.Character, res.Value.Warnings);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void OnDeleteRequested(Guid id, string name)
    {
        if (_isBusyUi) return;
        _pendingDeleteId = id;
        _deleteDialog.DialogText = string.Format(Tr("gallery.delete_confirm_message"), name);
        _deleteDialog.PopupCentered();
    }

    private async void OnDeleteConfirmed()
    {
        if (_services is null || _pendingDeleteId is null || _isBusyUi) return;
        var id = _pendingDeleteId.Value;
        _pendingDeleteId = null;
        SetBusy(true);
        try
        {
            var res = await _services.Gallery.DeleteAsync(id);
            if (!res.IsSuccess)
            {
                ShowError(Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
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
        _isBusyUi = busy;
        _busyLabel.Visible = busy;
        _backHomeButton.Disabled = busy;
        _createButton.Disabled = busy;
        _importButton.Disabled = busy;
        _searchEdit.Editable = !busy;
        _roleFilterOption.Disabled = busy;
        _clearFiltersButton.Disabled = busy;
        _dismissWarningButton.Disabled = busy;
        RenderCards();
    }

    private string TranslateRole(CharacterRole role) => role switch
    {
        CharacterRole.Pc => Tr("role.pc"),
        CharacterRole.Npc => Tr("role.npc"),
        CharacterRole.Enemy => Tr("role.enemy"),
        _ => Tr("role.pc")
    };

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
