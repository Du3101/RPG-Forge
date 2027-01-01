using Godot;
using RpgForge.Presentation.Home;
using RpgForge.Presentation.Workspace;

namespace RpgForge.Presentation;

public partial class MainController : Control
{
    private enum PendingNavigation
    {
        None,
        BackHome,
        QuitApp
    }

    private AppServices _services = null!;
    private HomeScreenController _homeScreen = null!;
    private WorkspaceController _workspaceScreen = null!;
    private ConfirmationDialog _unsavedDialog = null!;
    private PendingNavigation _pendingNavigation = PendingNavigation.None;

    public override void _Ready()
    {
        GetTree().AutoAcceptQuit = false;
        _services = AppBootstrap.Initialize();

        _homeScreen = GetNode<HomeScreenController>("%HomeScreen");
        _workspaceScreen = GetNode<WorkspaceController>("%WorkspaceScreen");
        _unsavedDialog = GetNode<ConfirmationDialog>("%UnsavedChangesDialog");

        _unsavedDialog.Title = Tr("workspace.unsaved_title");
        _unsavedDialog.DialogText = Tr("workspace.unsaved_message");
        _unsavedDialog.OkButtonText = Tr("workspace.unsaved_save");
        _unsavedDialog.CancelButtonText = Tr("workspace.unsaved_cancel");
        _unsavedDialog.AddButton(Tr("workspace.unsaved_discard"), right: false, action: "discard");

        _unsavedDialog.Confirmed += OnUnsavedSaveConfirmed;
        _unsavedDialog.CustomAction += OnUnsavedCustomAction;
        _unsavedDialog.Canceled += () => _pendingNavigation = PendingNavigation.None;

        _homeScreen.ProjectOpened += ShowWorkspace;
        _workspaceScreen.RequestBackHome += () => RequestNavigation(PendingNavigation.BackHome);

        _homeScreen.Initialize(_services);
        _workspaceScreen.Initialize(_services);

        ShowHome();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
        {
            RequestNavigation(PendingNavigation.QuitApp);
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (_unsavedDialog.Visible && @event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Escape)
        {
            _pendingNavigation = PendingNavigation.None;
            _unsavedDialog.Hide();
            GetViewport().SetInputAsHandled();
        }
    }

    private void RequestNavigation(PendingNavigation target)
    {
        if (_workspaceScreen.Visible && _services.Workspace.CurrentState.IsDirty)
        {
            _pendingNavigation = target;
            _unsavedDialog.PopupCentered();
            return;
        }

        ExecuteNavigation(target);
    }

    private async void OnUnsavedSaveConfirmed()
    {
        var saved = await _workspaceScreen.TrySaveAsync();
        if (!saved)
        {
            // Keep workspace open with unsaved edits preserved on save error.
            _pendingNavigation = PendingNavigation.None;
            return;
        }

        var next = _pendingNavigation;
        _pendingNavigation = PendingNavigation.None;
        ExecuteNavigation(next);
    }

    private void OnUnsavedCustomAction(StringName action)
    {
        if (action == "discard")
        {
            _services.Workspace.DiscardUnsavedChanges();
            _unsavedDialog.Hide();
            var next = _pendingNavigation;
            _pendingNavigation = PendingNavigation.None;
            ExecuteNavigation(next);
        }
    }

    private void ExecuteNavigation(PendingNavigation target)
    {
        switch (target)
        {
            case PendingNavigation.BackHome:
                _services.Workspace.CloseProject();
                ShowHome();
                break;
            case PendingNavigation.QuitApp:
                GetTree().Quit();
                break;
        }
    }

    private void ShowHome()
    {
        _workspaceScreen.Visible = false;
        _homeScreen.Visible = true;
        _homeScreen.RefreshRecents();
    }

    private void ShowWorkspace()
    {
        _homeScreen.Visible = false;
        _workspaceScreen.Visible = true;
        _workspaceScreen.RefreshFromCurrentState();
    }
}
