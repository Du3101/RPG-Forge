using Godot;
using RpgForge.Application.Abstractions;
using RpgForge.Domain.Common;
using RpgForge.Domain.Projects;
using RpgForge.Presentation.Localization;

namespace RpgForge.Presentation.Home;

public partial class HomeScreenController : Control
{
    public event Action? ProjectOpened;

    private AppServices? _services;

    private LineEdit _projectNameEdit = null!;
    private LineEdit _parentFolderEdit = null!;
    private Label _finalPathPreviewLabel = null!;
    private Button _browseFolderButton = null!;
    private Button _createProjectButton = null!;
    private Button _openProjectButton = null!;
    private VBoxContainer _recentListContainer = null!;
    private Label _recentEmptyLabel = null!;
    private PanelContainer _feedbackBanner = null!;
    private Label _feedbackLabel = null!;
    private Label _busyLabel = null!;
    private FileDialog _createFolderDialog = null!;
    private FileDialog _openFolderDialog = null!;
    private ConfirmationDialog _removeRecentDialog = null!;
    private ConfirmationDialog _brokenRecentDialog = null!;
    private string? _pendingRemovePath;
    private string? _pendingBrokenPath;
    private bool _isBusy;

    public override void _Ready()
    {
        _projectNameEdit = GetNode<LineEdit>("%ProjectNameEdit");
        _parentFolderEdit = GetNode<LineEdit>("%ParentFolderEdit");
        _finalPathPreviewLabel = GetNode<Label>("%FinalPathPreviewLabel");
        _browseFolderButton = GetNode<Button>("%BrowseFolderButton");
        _createProjectButton = GetNode<Button>("%CreateProjectButton");
        _openProjectButton = GetNode<Button>("%OpenProjectButton");
        _recentListContainer = GetNode<VBoxContainer>("%RecentListContainer");
        _recentEmptyLabel = GetNode<Label>("%RecentEmptyLabel");
        _feedbackBanner = GetNode<PanelContainer>("%FeedbackBanner");
        _feedbackLabel = GetNode<Label>("%FeedbackLabel");
        _busyLabel = GetNode<Label>("%BusyLabel");
        _createFolderDialog = GetNode<FileDialog>("%CreateFolderDialog");
        _openFolderDialog = GetNode<FileDialog>("%OpenFolderDialog");
        _removeRecentDialog = GetNode<ConfirmationDialog>("%RemoveRecentDialog");
        _brokenRecentDialog = GetNode<ConfirmationDialog>("%BrokenRecentDialog");

        var defaultParent = System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrWhiteSpace(defaultParent) || !Directory.Exists(defaultParent))
        {
            defaultParent = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);
        }

        _parentFolderEdit.Text = defaultParent;

        ApplyLocalizedLabels();

        _projectNameEdit.TextChanged += _ => UpdateFinalPathPreview();
        _parentFolderEdit.TextChanged += _ => UpdateFinalPathPreview();
        _browseFolderButton.Pressed += OnBrowseCreateFolder;
        _createProjectButton.Pressed += OnCreateProjectPressed;
        _openProjectButton.Pressed += OnBrowseOpenProject;
        _createFolderDialog.DirSelected += dir =>
        {
            _parentFolderEdit.Text = dir;
            UpdateFinalPathPreview();
        };
        _openFolderDialog.DirSelected += OnOpenProjectDirectorySelected;
        _removeRecentDialog.Confirmed += OnConfirmRemoveRecent;
        _brokenRecentDialog.Confirmed += OnConfirmRemoveBrokenRecent;

        UpdateFinalPathPreview();
    }

    public void Initialize(AppServices services)
    {
        _services = services;
        if (services.StartupError is not null)
        {
            ShowFeedback(Tr(ErrorMessageMapper.ToTranslationKey(services.StartupError.Code)), isWarning: false);
        }

        RefreshRecentsAsync();
    }

    public void RefreshRecents()
    {
        RefreshRecentsAsync();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Escape)
        {
            if (_removeRecentDialog.Visible)
            {
                _removeRecentDialog.Hide();
                GetViewport().SetInputAsHandled();
            }
            else if (_brokenRecentDialog.Visible)
            {
                _brokenRecentDialog.Hide();
                GetViewport().SetInputAsHandled();
            }
        }
    }

    private void ApplyLocalizedLabels()
    {
        GetNode<Label>("%AppTitleLabel").Text = Tr("app.display_name");
        GetNode<Label>("%SubtitleLabel").Text = Tr("app.subtitle");
        GetNode<Label>("%OfflineBadgeLabel").Text = Tr("app.offline_badge");
        GetNode<Label>("%WelcomeLabel").Text = string.Format(Tr("home.title"), Tr("app.display_name"));
        GetNode<Label>("%CreateSectionLabel").Text = Tr("home.create_section");
        GetNode<Label>("%ProjectNameLabel").Text = Tr("home.project_name_label");
        _projectNameEdit.PlaceholderText = Tr("home.project_name_placeholder");
        GetNode<Label>("%ParentFolderLabel").Text = Tr("home.parent_folder_label");
        _browseFolderButton.Text = Tr("home.browse_folder");
        _createProjectButton.Text = Tr("home.create_button");
        _openProjectButton.Text = Tr("home.open_button");
        GetNode<Label>("%RecentTitleLabel").Text = Tr("home.recent_title");
        _recentEmptyLabel.Text = Tr("home.recent_empty");
        GetNode<Label>("%RecentRemoveHintLabel").Text = Tr("home.recent_remove_hint");

        _createFolderDialog.Title = Tr("home.folder_dialog_title");
        _createFolderDialog.OkButtonText = Tr("home.browse_folder");
        _createFolderDialog.CancelButtonText = Tr("workspace.unsaved_cancel");
        _openFolderDialog.Title = Tr("home.open_dialog_title");
        _openFolderDialog.OkButtonText = Tr("home.recent_open");
        _openFolderDialog.CancelButtonText = Tr("workspace.unsaved_cancel");
        _removeRecentDialog.Title = Tr("home.warning_dialog_title");
        _removeRecentDialog.DialogText = $"{Tr("home.remove_recent_prompt")}\n{Tr("home.recent_remove_hint")}";
        _removeRecentDialog.OkButtonText = Tr("home.recent_remove");
        _removeRecentDialog.CancelButtonText = Tr("workspace.unsaved_cancel");

        _brokenRecentDialog.Title = Tr("home.error_dialog_title");
        _brokenRecentDialog.OkButtonText = Tr("home.recent_remove");
        _brokenRecentDialog.CancelButtonText = Tr("home.close_button");
    }

    private void UpdateFinalPathPreview()
    {
        var nameRes = ProjectName.Create(_projectNameEdit.Text);
        var parent = _parentFolderEdit.Text.Trim();

        if (!nameRes.IsSuccess || string.IsNullOrWhiteSpace(parent))
        {
            _finalPathPreviewLabel.Text = Tr("home.final_path_empty");
            return;
        }

        var preview = Path.Combine(parent, nameRes.Value!.ToFolderName());
        _finalPathPreviewLabel.Text = string.Format(Tr("home.final_path_preview"), preview);
    }

    private void OnBrowseCreateFolder()
    {
        if (Directory.Exists(_parentFolderEdit.Text))
        {
            _createFolderDialog.CurrentDir = _parentFolderEdit.Text;
        }

        _createFolderDialog.PopupCentered();
    }

    private void OnBrowseOpenProject()
    {
        if (Directory.Exists(_parentFolderEdit.Text))
        {
            _openFolderDialog.CurrentDir = _parentFolderEdit.Text;
        }

        _openFolderDialog.PopupCentered();
    }

    private async void OnCreateProjectPressed()
    {
        if (_services is null || _isBusy)
        {
            return;
        }

        ClearFeedback();
        SetBusy(true, Tr("home.creating"));

        try
        {
            var result = await _services.Workspace.CreateProjectAsync(_projectNameEdit.Text, _parentFolderEdit.Text);
            if (!result.IsSuccess)
            {
                ShowFeedback(Tr(ErrorMessageMapper.ToTranslationKey(result.Error!.Code)), isWarning: false);
                return;
            }

            _projectNameEdit.Text = string.Empty;
            UpdateFinalPathPreview();
            ProjectOpened?.Invoke();
        }
        finally
        {
            SetBusy(false, string.Empty);
        }
    }

    private async void OnOpenProjectDirectorySelected(string dir)
    {
        await TryOpenProjectAsync(dir, offerRemoveOnFailure: false);
    }

    private async Task TryOpenProjectAsync(string dir, bool offerRemoveOnFailure)
    {
        if (_services is null || _isBusy)
        {
            return;
        }

        ClearFeedback();
        SetBusy(true, Tr("home.loading"));

        try
        {
            var result = await _services.Workspace.OpenProjectAsync(dir);
            if (!result.IsSuccess)
            {
                var msg = Tr(ErrorMessageMapper.ToTranslationKey(result.Error!.Code));
                ShowFeedback(msg, isWarning: false);

                if (offerRemoveOnFailure)
                {
                    _pendingBrokenPath = dir;
                    _brokenRecentDialog.DialogText = $"{msg}\n\n{Tr("home.remove_recent_prompt")}\n{Tr("home.recent_remove_hint")}";
                    _brokenRecentDialog.PopupCentered();
                }

                return;
            }

            ProjectOpened?.Invoke();
        }
        finally
        {
            SetBusy(false, string.Empty);
        }
    }

    private async void RefreshRecentsAsync()
    {
        if (_services is null || !IsInsideTree() || _recentListContainer is null)
        {
            return;
        }

        var loaded = await _services.RecentProjects.GetAllAsync();
        if (!IsInsideTree() || _recentListContainer is null)
        {
            return;
        }
        if (loaded.Warning is not null)
        {
            ShowFeedback(Tr(ErrorMessageMapper.ToTranslationKey(loaded.Warning.Code)), isWarning: true);
        }

        foreach (var child in _recentListContainer.GetChildren())
        {
            child.QueueFree();
        }

        _recentEmptyLabel.Visible = loaded.Entries.Count == 0;

        foreach (var entry in loaded.Entries)
        {
            var card = new PanelContainer();
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 12);

            var info = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            var nameLbl = new Label { Text = entry.Name };
            nameLbl.AddThemeFontSizeOverride("font_size", 15);
            var pathLbl = new Label
            {
                Text = entry.DirectoryPath,
                Modulate = new Color(0.68f, 0.72f, 0.80f)
            };
            pathLbl.AddThemeFontSizeOverride("font_size", 12);
            pathLbl.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            info.AddChild(nameLbl);
            info.AddChild(pathLbl);

            var openBtn = new Button { Text = Tr("home.recent_open") };
            var dirCopy = entry.DirectoryPath;
            openBtn.Pressed += async () => await TryOpenProjectAsync(dirCopy, offerRemoveOnFailure: true);

            var removeBtn = new Button { Text = Tr("home.recent_remove") };
            removeBtn.Pressed += () =>
            {
                _pendingRemovePath = dirCopy;
                _removeRecentDialog.PopupCentered();
            };

            row.AddChild(info);
            row.AddChild(openBtn);
            row.AddChild(removeBtn);
            card.AddChild(row);
            _recentListContainer.AddChild(card);
        }
    }

    private async void OnConfirmRemoveRecent()
    {
        if (_services is null || string.IsNullOrWhiteSpace(_pendingRemovePath))
        {
            return;
        }

        await _services.RecentProjects.RemoveAsync(_pendingRemovePath);
        _pendingRemovePath = null;
        RefreshRecentsAsync();
    }

    private async void OnConfirmRemoveBrokenRecent()
    {
        if (_services is null || string.IsNullOrWhiteSpace(_pendingBrokenPath))
        {
            return;
        }

        await _services.RecentProjects.RemoveAsync(_pendingBrokenPath);
        _pendingBrokenPath = null;
        RefreshRecentsAsync();
    }

    private void SetBusy(bool busy, string message)
    {
        _isBusy = busy;
        _browseFolderButton.Disabled = busy;
        _createProjectButton.Disabled = busy;
        _openProjectButton.Disabled = busy;
        _projectNameEdit.Editable = !busy;
        _parentFolderEdit.Editable = !busy;
        _busyLabel.Visible = busy;
        _busyLabel.Text = message;
    }

    private void ShowFeedback(string message, bool isWarning)
    {
        _feedbackLabel.Text = message;
        _feedbackLabel.Modulate = isWarning
            ? new Color(1.0f, 0.86f, 0.52f)
            : new Color(1.0f, 0.58f, 0.58f);
        _feedbackBanner.Visible = true;
    }

    private void ClearFeedback()
    {
        _feedbackBanner.Visible = false;
        _feedbackLabel.Text = string.Empty;
    }
}
