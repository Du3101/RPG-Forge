using Godot;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using RpgForge.Domain.Scenes;
using RpgForge.Presentation.Localization;
using RpgForge.Presentation.SceneBuilder;

namespace RpgForge.Presentation.Gallery;

public sealed class CreaturesAndImportsSection
{
    public event Action? WarningsChanged;
    public event Action<bool>? BusyChanged;

    private const string PsxSurfaceShaderPath = "res://shaders/psx_surface.gdshader";

    private readonly Control _host;
    private readonly VBoxContainer _root;
    private AppServices? _services;
    private SceneAssetLoader? _loader;
    private CreaturePreviewDialogController? _previewDialog;
    private ImportModelDialogHelper _importHelper = null!;
    private bool _isBusy;

    private LineEdit _searchEdit = null!;
    private readonly HashSet<string> _selectedTags = new(StringComparer.OrdinalIgnoreCase);
    private CheckButton _favoritesOnlyToggle = null!;
    private GridContainer _creaturesGrid = null!;
    private Label _emptyLabel = null!;
    private VBoxContainer _importsMount = null!;
    private GridContainer _importsGrid = null!;
    private Label _importsEmptyLabel = null!;
    private Button _importButton = null!;
    private HashSet<string> _favorites = new(StringComparer.Ordinal);
    private ConfirmationDialog _deleteImportDialog = null!;
    private AcceptDialog _errorDialog = null!;
    private Guid? _pendingDeleteImportId;

    public AppWarning? FavoritesWarning { get; private set; }
    public VBoxContainer ImportsContainer => _importsMount;
    public bool IsBusy => _isBusy || _importHelper.IsBusy;

    public CreaturesAndImportsSection(Control host, VBoxContainer root)
    {
        _host = host;
        _root = root;
        BuildUi();
        BuildDialogs();
    }

    public void Initialize(AppServices services, CreaturePreviewDialogController previewDialog)
    {
        _services = services;
        _previewDialog = previewDialog;
        _importHelper.Initialize(services);

        var shader = ResourceLoader.Load<Shader>(PsxSurfaceShaderPath);
        if (services.AssetCatalog is not null)
        {
            _loader = new SceneAssetLoader(
                services.AssetCatalog,
                shader,
                services.ProjectImports,
                services.ImportRepository,
                () => services.Workspace.CurrentState.ProjectDirectory);
        }
    }

    public async void RefreshAsync()
    {
        if (_services is null || _isBusy) return;
        SetBusy(true);
        try
        {
            var favRes = await _services.CatalogFavorites.GetAllAsync();
            _favorites = new HashSet<string>(favRes.FavoriteAssetIds, StringComparer.Ordinal);
            FavoritesWarning = favRes.Warning;
            await _services.ProjectImports.RefreshAsync();
            WarningsChanged?.Invoke();
            RenderCreatures();
            RenderImports();
        }
        finally
        {
            SetBusy(false);
        }
    }

    public void ClearWarnings()
    {
        FavoritesWarning = null;
    }

    public bool HandleEscapeKey()
    {
        if (_deleteImportDialog.Visible) { _pendingDeleteImportId = null; _deleteImportDialog.Hide(); return true; }
        if (_importHelper.HandleEscapeKey()) return true;
        if (_errorDialog.Visible) { _errorDialog.Hide(); return true; }
        return false;
    }

    public void UpdateGridColumns(float width)
    {
        var cols = width >= 1580 ? 4 : width >= 1120 ? 3 : 2;
        _creaturesGrid.Columns = cols;
        _importsGrid.Columns = cols;
    }

    private void BuildUi()
    {
        _root.AddThemeConstantOverride("separation", 12);

        var header = new Label { Text = _host.Tr("creatures.section_title") };
        header.AddThemeFontSizeOverride("font_size", 18);
        _root.AddChild(header);

        var filterBar = new HBoxContainer();
        filterBar.AddThemeConstantOverride("separation", 8);
        _root.AddChild(filterBar);

        _searchEdit = new LineEdit
        {
            PlaceholderText = _host.Tr("creatures.search_placeholder"),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _searchEdit.TextChanged += _ => RenderCreatures();
        filterBar.AddChild(_searchEdit);

        AddTagChip(filterBar, "urban", _host.Tr("editor.tag_urban"));
        AddTagChip(filterBar, "medieval", _host.Tr("editor.tag_medieval"));
        AddTagChip(filterBar, "sci_fi", _host.Tr("editor.tag_scifi"));

        _favoritesOnlyToggle = new CheckButton { Text = _host.Tr("catalog.favorites_only") };
        _favoritesOnlyToggle.Toggled += _ => RenderCreatures();
        filterBar.AddChild(_favoritesOnlyToggle);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _root.AddChild(scroll);

        var content = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        content.AddThemeConstantOverride("separation", 14);
        scroll.AddChild(content);

        _emptyLabel = new Label
        {
            Text = _host.Tr("creatures.empty_filter"),
            Visible = false,
            Modulate = new Color(0.68f, 0.72f, 0.80f)
        };
        content.AddChild(_emptyLabel);

        _creaturesGrid = new GridContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Columns = 3 };
        _creaturesGrid.AddThemeConstantOverride("h_separation", 12);
        _creaturesGrid.AddThemeConstantOverride("v_separation", 12);
        content.AddChild(_creaturesGrid);

        content.AddChild(new HSeparator());

        // Project glTF Imports section (User Story 5)
        _importsMount = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _importsMount.AddThemeConstantOverride("separation", 10);
        content.AddChild(_importsMount);

        var impHeaderRow = new HBoxContainer();
        impHeaderRow.AddThemeConstantOverride("separation", 10);
        _importsMount.AddChild(impHeaderRow);

        var impTitle = new Label { Text = _host.Tr("imports.section_title"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        impTitle.AddThemeFontSizeOverride("font_size", 18);
        impHeaderRow.AddChild(impTitle);

        _importButton = new Button { Text = _host.Tr("imports.import_button") };
        _importButton.Pressed += () => _importHelper.OpenImportFilePicker(lockStaticObject: false);
        impHeaderRow.AddChild(_importButton);

        _importsEmptyLabel = new Label
        {
            Text = _host.Tr("imports.empty_hint"),
            Modulate = new Color(0.68f, 0.72f, 0.80f),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _importsMount.AddChild(_importsEmptyLabel);

        _importsGrid = new GridContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Columns = 3 };
        _importsGrid.AddThemeConstantOverride("h_separation", 12);
        _importsGrid.AddThemeConstantOverride("v_separation", 12);
        _importsMount.AddChild(_importsGrid);
    }

    private void BuildDialogs()
    {
        _importHelper = new ImportModelDialogHelper(_host);
        _importHelper.ImportSucceeded += _ => RenderImports();
        _importHelper.MetadataUpdated += item =>
        {
            _loader?.InvalidateExternalAsset(item.Id);
            RenderImports();
        };
        _importHelper.BusyChanged += busy =>
        {
            _importButton.Disabled = busy || _isBusy;
            RenderImports();
            BusyChanged?.Invoke(busy || _isBusy);
        };

        _deleteImportDialog = new ConfirmationDialog { Size = new Vector2I(480, 170) };
        _deleteImportDialog.Title = _host.Tr("imports.delete_title");
        _deleteImportDialog.OkButtonText = _host.Tr("scenes.delete_confirm_ok");
        _deleteImportDialog.CancelButtonText = _host.Tr("scenes.cancel");
        _deleteImportDialog.Confirmed += OnDeleteImportConfirmed;
        _host.AddChild(_deleteImportDialog);

        _errorDialog = new AcceptDialog { Size = new Vector2I(460, 150) };
        _errorDialog.Title = _host.Tr("home.error_dialog_title");
        _errorDialog.OkButtonText = _host.Tr("home.close_button");
        _host.AddChild(_errorDialog);
    }

    private async void OnDeleteImportConfirmed()
    {
        if (_services is null || _pendingDeleteImportId is null || _isBusy) return;
        var id = _pendingDeleteImportId.Value;
        _pendingDeleteImportId = null;

        SetBusy(true);
        try
        {
            var res = await _services.ProjectImports.DeleteAsync(id);
            if (!res.IsSuccess)
            {
                ShowError(_host.Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code)));
                return;
            }

            _loader?.InvalidateExternalAsset(id);
            RenderImports();
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void SetBusy(bool busy)
    {
        _isBusy = busy;
        var effectiveBusy = busy || _importHelper.IsBusy;
        _importButton.Disabled = effectiveBusy;
        RenderImports();
        BusyChanged?.Invoke(effectiveBusy);
    }

    private void AddTagChip(HBoxContainer bar, string tag, string label)
    {
        var btn = new Button { Text = label, ToggleMode = true };
        btn.Toggled += pressed =>
        {
            if (pressed) _selectedTags.Add(tag);
            else _selectedTags.Remove(tag);
            RenderCreatures();
        };
        bar.AddChild(btn);
    }

    private void RenderCreatures()
    {
        foreach (var child in _creaturesGrid.GetChildren()) child.QueueFree();
        if (_services?.AssetCatalog is null) return;

        var items = _services.AssetCatalog.GetCreatures(
            _selectedTags.Count > 0 ? _selectedTags : null,
            _searchEdit.Text,
            key => _host.Tr(key));

        if (_favoritesOnlyToggle.ButtonPressed)
        {
            items = items.Where(c => _favorites.Contains(c.Id)).ToArray();
        }

        _emptyLabel.Visible = items.Count == 0;
        foreach (var creature in items)
        {
            _creaturesGrid.AddChild(BuildCreatureCard(creature));
        }
    }

    private void RenderImports()
    {
        foreach (var child in _importsGrid.GetChildren()) child.QueueFree();
        if (_services is null) return;

        var items = _services.ProjectImports.CurrentItems;
        _importsEmptyLabel.Visible = items.Count == 0;
        foreach (var item in items)
        {
            _importsGrid.AddChild(BuildImportCard(item));
        }
    }

    private Control BuildCreatureCard(AssetDefinition creature)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 6);
        panel.AddChild(vbox);

        var thumbRect = new TextureRect
        {
            Texture = _loader?.LoadThumbnail(creature.Id),
            CustomMinimumSize = new Vector2(128, 128),
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            ExpandMode = TextureRect.ExpandModeEnum.FitWidthProportional,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest
        };
        vbox.AddChild(thumbRect);

        var title = new Label
        {
            Text = _host.Tr(creature.DisplayNameKey),
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        title.AddThemeFontSizeOverride("font_size", 15);
        vbox.AddChild(title);

        var tags = new Label
        {
            Text = SettingTagLocalizer.FormatTags(creature.SettingTags, key => _host.Tr(key)),
            Modulate = new Color(0.65f, 0.72f, 0.82f),
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        vbox.AddChild(tags);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(row);

        var inspectBtn = new Button { Text = _host.Tr("creatures.inspect_3d"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var captured = creature;
        inspectBtn.Pressed += () =>
        {
            var profile = _services?.Workspace.CurrentState.CurrentProject?.VisualProfile ?? VisualProfile.Clean;
            _previewDialog?.OpenInternalCreature(captured, profile);
        };
        row.AddChild(inspectBtn);

        var isFav = _favorites.Contains(creature.Id);
        var favBtn = new Button { Text = isFav ? "★" : "☆", ToggleMode = true, ButtonPressed = isFav };
        var id = creature.Id;
        favBtn.Pressed += async () =>
        {
            if (_services is null) return;
            var res = await _services.CatalogFavorites.ToggleAsync(id);
            if (res.IsSuccess)
            {
                _favorites = new HashSet<string>(res.Value!, StringComparer.Ordinal);
                RenderCreatures();
            }
        };
        row.AddChild(favBtn);
        return panel;
    }

    private Control BuildImportCard(ImportedAssetDefinition item)
    {
        // Lightweight icon/tag card (no runtime 3D thumbnail capture per Q5).
        var effectiveBusy = IsBusy;
        var panel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 6);
        panel.AddChild(vbox);

        var badge = new Label
        {
            Text = string.Format(
                _host.Tr("catalog.import_icon_prefix"),
                item.Classification == ImportedAssetClassification.ReadyCreature
                    ? _host.Tr("imports.class_creature")
                    : _host.Tr("imports.class_static")),
            Modulate = item.Classification == ImportedAssetClassification.ReadyCreature
                ? new Color(0.95f, 0.76f, 0.45f)
                : new Color(0.55f, 0.85f, 1.0f)
        };
        vbox.AddChild(badge);

        var title = new Label
        {
            Text = item.Name,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        title.AddThemeFontSizeOverride("font_size", 15);
        vbox.AddChild(title);

        var meta = new Label
        {
            Text = string.Format(
                _host.Tr("imports.card_meta"),
                item.SourceFormat.ToUpperInvariant(),
                item.TriangleCount,
                SettingTagLocalizer.FormatTags(item.SettingTags, key => _host.Tr(key), ", ")),
            Modulate = new Color(0.65f, 0.72f, 0.82f),
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        vbox.AddChild(meta);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 4);
        vbox.AddChild(row);

        var captured = item;
        if (item.Classification == ImportedAssetClassification.ReadyCreature)
        {
            var inspectBtn = new Button { Text = _host.Tr("creatures.inspect_3d"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Disabled = effectiveBusy };
            inspectBtn.Pressed += () =>
            {
                if (_loader is null) return;
                var profile = _services?.Workspace.CurrentState.CurrentProject?.VisualProfile ?? VisualProfile.Clean;
                _previewDialog?.OpenImportedCreature(captured, _loader, profile);
            };
            row.AddChild(inspectBtn);
        }

        var editBtn = new Button { Text = _host.Tr("imports.edit_button"), Disabled = effectiveBusy };
        editBtn.Pressed += () => _importHelper.OpenEditMetadata(captured);
        row.AddChild(editBtn);

        var delBtn = new Button { Text = _host.Tr("scenes.delete_scene"), Disabled = effectiveBusy };
        delBtn.Pressed += () =>
        {
            _pendingDeleteImportId = captured.Id;
            _deleteImportDialog.DialogText = string.Format(_host.Tr("imports.delete_confirm_message"), captured.Name);
            _deleteImportDialog.PopupCentered();
        };
        row.AddChild(delBtn);
        return panel;
    }

    private void ShowError(string msg)
    {
        _errorDialog.DialogText = msg;
        _errorDialog.PopupCentered();
    }
}
