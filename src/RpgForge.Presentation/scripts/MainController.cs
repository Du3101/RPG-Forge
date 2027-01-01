using Godot;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Scenes;
using RpgForge.Domain.Sessions;
using RpgForge.Presentation.Gallery;
using RpgForge.Presentation.Home;
using RpgForge.Presentation.SceneBuilder;
using RpgForge.Presentation.SessionMode;
using RpgForge.Presentation.Workspace;

namespace RpgForge.Presentation;

public partial class MainController : Control
{
    private enum PendingNavigation
    {
        None,
        BackGallery,
        BackHome,
        QuitApp
    }

    private AppServices _services = null!;
    private HomeScreenController _homeScreen = null!;
    private ProjectGalleryController _galleryScreen = null!;
    private CharacterEditorController _editorScreen = null!;
    private SceneEditorController _sceneEditorScreen = null!;
    private SessionModeController _sessionModeScreen = null!;
    private ConfirmationDialog _unsavedDialog = null!;
    private PendingNavigation _pendingNavigation = PendingNavigation.None;

    public override void _Ready()
    {
        GetTree().AutoAcceptQuit = false;
        _services = AppBootstrap.Initialize();

        _homeScreen = GetNode<HomeScreenController>("%HomeScreen");
        _galleryScreen = GetNode<ProjectGalleryController>("%ProjectGalleryScreen");
        _editorScreen = GetNode<CharacterEditorController>("%CharacterEditorScreen");
        _sceneEditorScreen = GetNode<SceneEditorController>("%SceneEditorScreen");
        _sessionModeScreen = GetNode<SessionModeController>("%SessionModeScreen");
        _unsavedDialog = GetNode<ConfirmationDialog>("%UnsavedChangesDialog");

        _unsavedDialog.Title = Tr("workspace.unsaved_title");
        _unsavedDialog.DialogText = Tr("editor.unsaved_message");
        _unsavedDialog.OkButtonText = Tr("workspace.unsaved_save");
        _unsavedDialog.CancelButtonText = Tr("workspace.unsaved_cancel");
        _unsavedDialog.AddButton(Tr("workspace.unsaved_discard"), right: false, action: "discard");

        _unsavedDialog.Confirmed += OnUnsavedSaveConfirmed;
        _unsavedDialog.CustomAction += OnUnsavedCustomAction;
        _unsavedDialog.Canceled += () => _pendingNavigation = PendingNavigation.None;

        _homeScreen.ProjectOpened += ShowGallery;
        _galleryScreen.RequestBackHome += () => RequestNavigation(PendingNavigation.BackHome);
        _galleryScreen.CharacterOpenRequested += ShowEditor;
        _galleryScreen.SceneOpenRequested += ShowSceneEditor;
        _galleryScreen.SessionOpenRequested += ShowSessionMode;
        _editorScreen.RequestBackGallery += () => RequestNavigation(PendingNavigation.BackGallery);
        _sceneEditorScreen.RequestBackGallery += () => RequestNavigation(PendingNavigation.BackGallery);
        _sessionModeScreen.RequestBackGallery += () => RequestNavigation(PendingNavigation.BackGallery);
        _sessionModeScreen.RequestGoToScenes += () =>
        {
            if (_sessionModeScreen.HasUnsavedChanges)
            {
                RequestNavigation(PendingNavigation.BackGallery);
                return;
            }

            _services.SessionMode.CloseSession();
            ShowGallery();
            _galleryScreen.SelectScenesTab();
        };

        _homeScreen.Initialize(_services);
        _galleryScreen.Initialize(_services);
        _editorScreen.Initialize(_services);
        _sceneEditorScreen.Initialize(_services);
        _sessionModeScreen.Initialize(_services);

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
        if (_editorScreen.Visible)
        {
            _editorScreen.FlushPendingTextEdits();
            if (_editorScreen.HasUnsavedChanges)
            {
                _pendingNavigation = target;
                _unsavedDialog.DialogText = Tr("editor.unsaved_message");
                _unsavedDialog.PopupCentered();
                return;
            }
        }
        else if (_sceneEditorScreen.Visible)
        {
            _sceneEditorScreen.FlushPendingTextEdits();
            if (_sceneEditorScreen.HasUnsavedChanges)
            {
                _pendingNavigation = target;
                _unsavedDialog.DialogText = Tr("scene_editor.unsaved_message");
                _unsavedDialog.PopupCentered();
                return;
            }
        }
        else if (_sessionModeScreen.Visible)
        {
            _sessionModeScreen.FlushPendingTextEdits();
            if (_sessionModeScreen.HasUnsavedChanges)
            {
                _pendingNavigation = target;
                _unsavedDialog.DialogText = Tr("session.unsaved_message");
                _unsavedDialog.PopupCentered();
                return;
            }
        }

        ExecuteNavigation(target);
    }

    private async void OnUnsavedSaveConfirmed()
    {
        var saved = true;
        if (_editorScreen.Visible)
        {
            saved = await _editorScreen.TrySaveAsync();
        }
        else if (_sceneEditorScreen.Visible)
        {
            saved = await _sceneEditorScreen.TrySaveAsync();
        }
        else if (_sessionModeScreen.Visible)
        {
            saved = await _sessionModeScreen.TrySaveAsync();
        }

        if (!saved)
        {
            // Keep active editor open with unsaved edits preserved on validation/save error.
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
            if (_editorScreen.Visible)
            {
                _services.Editor.DiscardUnsavedChanges();
            }
            else if (_sceneEditorScreen.Visible)
            {
                _services.SceneEditor.DiscardUnsavedChanges();
            }
            else if (_sessionModeScreen.Visible)
            {
                _services.SessionMode.DiscardUnsavedChanges();
            }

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
            case PendingNavigation.BackGallery:
                if (_editorScreen.Visible) _services.Editor.CloseEditor();
                if (_sceneEditorScreen.Visible) _services.SceneEditor.CloseEditor();
                if (_sessionModeScreen.Visible) _services.SessionMode.CloseSession();
                ShowGallery();
                break;
            case PendingNavigation.BackHome:
                if (_editorScreen.Visible) _services.Editor.CloseEditor();
                if (_sceneEditorScreen.Visible) _services.SceneEditor.CloseEditor();
                if (_sessionModeScreen.Visible) _services.SessionMode.CloseSession();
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
        _editorScreen.Visible = false;
        _sceneEditorScreen.Visible = false;
        _sessionModeScreen.Visible = false;
        _galleryScreen.Visible = false;
        _homeScreen.Visible = true;
        _homeScreen.RefreshRecents();
    }

    private void ShowGallery()
    {
        _homeScreen.Visible = false;
        _editorScreen.Visible = false;
        _sceneEditorScreen.Visible = false;
        _sessionModeScreen.Visible = false;
        _galleryScreen.Visible = true;
        _galleryScreen.RefreshGallery();
    }

    private void ShowEditor(CharacterDocument character, IReadOnlyList<AppWarning> initialWarnings)
    {
        _homeScreen.Visible = false;
        _galleryScreen.Visible = false;
        _sceneEditorScreen.Visible = false;
        _sessionModeScreen.Visible = false;
        _editorScreen.Visible = true;
        _editorScreen.OpenEditor(character, initialWarnings);
    }

    private void ShowSceneEditor(SceneDocument scene)
    {
        _homeScreen.Visible = false;
        _galleryScreen.Visible = false;
        _editorScreen.Visible = false;
        _sessionModeScreen.Visible = false;
        _sceneEditorScreen.Visible = true;
        _sceneEditorScreen.OpenEditor(scene);
    }

    private void ShowSessionMode(SessionDocument session)
    {
        _homeScreen.Visible = false;
        _galleryScreen.Visible = false;
        _editorScreen.Visible = false;
        _sceneEditorScreen.Visible = false;
        _sessionModeScreen.Visible = true;
        _sessionModeScreen.OpenSession(session);
    }
}
