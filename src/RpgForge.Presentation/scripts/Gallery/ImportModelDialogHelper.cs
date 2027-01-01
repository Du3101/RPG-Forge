using Godot;
using RpgForge.Application.Abstractions;
using RpgForge.Domain.Assets;
using RpgForge.Domain.Scenes;
using RpgForge.Presentation.Localization;

namespace RpgForge.Presentation.Gallery;

public sealed class ImportModelDialogHelper
{
    public event Action<ImportedAssetDefinition>? ImportSucceeded;
    public event Action<ImportedAssetDefinition>? MetadataUpdated;
    public event Action<bool>? BusyChanged;

    private readonly Control _host;
    private AppServices? _services;
    private bool _isBusy;

    private FileDialog _fileDialog = null!;
    private ConfirmationDialog _metaDialog = null!;
    private Label _fileLabel = null!;
    private Label _validationLabel = null!;
    private LineEdit _nameEdit = null!;
    private OptionButton _classOption = null!;
    private OptionButton _slotOption = null!;
    private CheckButton _tagUrban = null!;
    private CheckButton _tagMedieval = null!;
    private CheckButton _tagScifi = null!;
    private SpinBox _scaleSpin = null!;
    private CheckButton _alignPivot = null!;
    private OptionButton _finishOption = null!;
    private AcceptDialog _errorDialog = null!;

    private string? _pendingImportPath;
    private Guid? _editingImportId;
    private bool _lockStaticObject;
    private ImportedAssetClassification _lockedClassification;

    public bool IsBusy => _isBusy;

    public ImportModelDialogHelper(Control host)
    {
        _host = host;
        BuildDialogs();
    }

    public void Initialize(AppServices services)
    {
        _services = services;
    }

    public void OpenImportFilePicker(bool lockStaticObject = false)
    {
        if (_isBusy) return;
        _lockStaticObject = lockStaticObject;
        _fileDialog.PopupCentered();
    }

    public void OpenEditMetadata(ImportedAssetDefinition item)
    {
        if (_isBusy) return;
        _pendingImportPath = null;
        _editingImportId = item.Id;
        _lockStaticObject = false;
        _lockedClassification = item.Classification;

        _metaDialog.Title = _host.Tr("imports.edit_dialog_title");
        _fileLabel.Text = item.ModelRelativePath;
        _validationLabel.Text = string.Format(
            _host.Tr("imports.validation_summary"),
            item.SourceFormat.ToUpperInvariant(),
            item.TriangleCount,
            item.TextureCount,
            item.FileSizeBytes / 1024.0);
        _nameEdit.Text = item.Name;

        // Classification is immutable after import to protect saved scenes.
        _classOption.Selected = item.Classification == ImportedAssetClassification.SceneStaticObject ? 0 : 1;
        _classOption.Disabled = true;
        PopulateSlotOptions(item.Classification, item.Slot);

        _tagUrban.ButtonPressed = item.SettingTags.Contains("urban");
        _tagMedieval.ButtonPressed = item.SettingTags.Contains("medieval");
        _tagScifi.ButtonPressed = item.SettingTags.Contains("sci_fi");
        _scaleSpin.Value = item.InitialScale;
        _alignPivot.ButtonPressed = item.AlignPivotToGround;
        _finishOption.Selected = item.FinishMode == ImportedAssetFinishMode.ApplyPsxModernized ? 0 : 1;
        _metaDialog.PopupCentered();
    }

    public bool HandleEscapeKey()
    {
        if (_metaDialog.Visible) { _metaDialog.Hide(); return true; }
        if (_fileDialog.Visible) { _fileDialog.Hide(); return true; }
        if (_errorDialog.Visible) { _errorDialog.Hide(); return true; }
        return false;
    }

    private void BuildDialogs()
    {
        _fileDialog = new FileDialog
        {
            FileMode = FileDialog.FileModeEnum.OpenFile,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true,
            Title = _host.Tr("imports.file_dialog_title"),
            Filters = [_host.Tr("imports.file_filter_gltf")]
        };
        _fileDialog.FileSelected += OnFileSelected;
        _host.AddChild(_fileDialog);

        _metaDialog = new ConfirmationDialog { Size = new Vector2I(500, 440) };
        _metaDialog.OkButtonText = _host.Tr("imports.confirm_save");
        _metaDialog.CancelButtonText = _host.Tr("scenes.cancel");
        _metaDialog.Confirmed += OnConfirmed;
        _host.AddChild(_metaDialog);

        var form = new VBoxContainer();
        form.AddThemeConstantOverride("separation", 8);
        _metaDialog.AddChild(form);

        _fileLabel = new Label { Modulate = new Color(0.70f, 0.78f, 0.90f), AutowrapMode = TextServer.AutowrapMode.WordSmart };
        form.AddChild(_fileLabel);
        _validationLabel = new Label { Modulate = new Color(0.55f, 0.92f, 0.65f), AutowrapMode = TextServer.AutowrapMode.WordSmart };
        form.AddChild(_validationLabel);

        form.AddChild(new Label { Text = _host.Tr("imports.field_name") });
        _nameEdit = new LineEdit { MaxLength = ImportedAssetDefinition.MaxNameLength };
        form.AddChild(_nameEdit);

        form.AddChild(new Label { Text = _host.Tr("imports.field_classification") });
        _classOption = new OptionButton();
        _classOption.AddItem(_host.Tr("imports.class_static"), (int)ImportedAssetClassification.SceneStaticObject);
        _classOption.AddItem(_host.Tr("imports.class_creature"), (int)ImportedAssetClassification.ReadyCreature);
        _classOption.ItemSelected += _ => PopulateSlotOptions(GetCurrentClassification());
        form.AddChild(_classOption);

        form.AddChild(new Label { Text = _host.Tr("imports.field_slot") });
        _slotOption = new OptionButton();
        form.AddChild(_slotOption);

        form.AddChild(new Label { Text = _host.Tr("imports.field_tags") });
        var tagsRow = new HBoxContainer();
        _tagUrban = new CheckButton { Text = _host.Tr("editor.tag_urban"), ButtonPressed = true };
        _tagMedieval = new CheckButton { Text = _host.Tr("editor.tag_medieval") };
        _tagScifi = new CheckButton { Text = _host.Tr("editor.tag_scifi") };
        tagsRow.AddChild(_tagUrban);
        tagsRow.AddChild(_tagMedieval);
        tagsRow.AddChild(_tagScifi);
        form.AddChild(tagsRow);

        var scaleRow = new HBoxContainer();
        scaleRow.AddChild(new Label { Text = _host.Tr("imports.field_scale"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        _scaleSpin = new SpinBox { MinValue = ImportedAssetDefinition.MinInitialScale, MaxValue = ImportedAssetDefinition.MaxInitialScale, Step = 0.1, Value = 1.0 };
        scaleRow.AddChild(_scaleSpin);
        form.AddChild(scaleRow);

        _alignPivot = new CheckButton { Text = _host.Tr("imports.field_align_pivot"), ButtonPressed = true };
        form.AddChild(_alignPivot);

        form.AddChild(new Label { Text = _host.Tr("imports.field_finish") });
        _finishOption = new OptionButton();
        _finishOption.AddItem(_host.Tr("imports.finish_psx"), (int)ImportedAssetFinishMode.ApplyPsxModernized);
        _finishOption.AddItem(_host.Tr("imports.finish_original"), (int)ImportedAssetFinishMode.KeepOriginal);
        form.AddChild(_finishOption);

        _errorDialog = new AcceptDialog { Size = new Vector2I(460, 150) };
        _errorDialog.Title = _host.Tr("home.error_dialog_title");
        _errorDialog.OkButtonText = _host.Tr("home.close_button");
        _host.AddChild(_errorDialog);
    }

    private void OnFileSelected(string path)
    {
        if (_services is null || _isBusy) return;
        var reportRes = _services.ProjectImports.PreValidate(path);
        if (!reportRes.IsSuccess)
        {
            ShowError(_host.Tr(ErrorMessageMapper.ToTranslationKey(reportRes.Error!.Code)));
            return;
        }

        var rep = reportRes.Value!;
        _editingImportId = null;
        _pendingImportPath = path;
        _metaDialog.Title = _host.Tr("imports.dialog_title");
        _fileLabel.Text = Path.GetFileName(path);
        _validationLabel.Text = string.Format(
            _host.Tr("imports.validation_summary"),
            rep.SourceFormat.ToUpperInvariant(),
            rep.TriangleCount,
            rep.TextureCount,
            rep.TotalFileSizeBytes / 1024.0);
        _nameEdit.Text = Path.GetFileNameWithoutExtension(path);

        _lockedClassification = ImportedAssetClassification.SceneStaticObject;
        _classOption.Selected = 0;
        _classOption.Disabled = _lockStaticObject;
        PopulateSlotOptions(ImportedAssetClassification.SceneStaticObject);

        _tagUrban.ButtonPressed = true;
        _tagMedieval.ButtonPressed = false;
        _tagScifi.ButtonPressed = false;
        _scaleSpin.Value = 1.0;
        _alignPivot.ButtonPressed = true;
        _finishOption.Selected = 0;
        _metaDialog.PopupCentered();
    }

    private async void OnConfirmed()
    {
        if (_services is null || _isBusy) return;

        _scaleSpin.Apply();
        var tags = new List<string>();
        if (_tagUrban.ButtonPressed) tags.Add("urban");
        if (_tagMedieval.ButtonPressed) tags.Add("medieval");
        if (_tagScifi.ButtonPressed) tags.Add("sci_fi");
        if (tags.Count == 0) tags.Add("urban");

        var slot = (SceneStructuralSlot)_slotOption.GetItemMetadata(_slotOption.Selected).AsInt32();
        var finish = (ImportedAssetFinishMode)_finishOption.GetItemId(_finishOption.Selected);
        var scale = (float)_scaleSpin.Value;
        var align = _alignPivot.ButtonPressed;
        var name = _nameEdit.Text;

        SetBusy(true);
        try
        {
            if (_editingImportId is not null)
            {
                var upd = await _services.ProjectImports.UpdateMetadataAsync(_editingImportId.Value, name, slot, tags, scale, align, finish);
                if (!upd.IsSuccess)
                {
                    ShowError(_host.Tr(ErrorMessageMapper.ToTranslationKey(upd.Error!.Code)));
                    return;
                }

                MetadataUpdated?.Invoke(upd.Value!);
            }
            else if (!string.IsNullOrWhiteSpace(_pendingImportPath))
            {
                var cls = GetCurrentClassification();
                var req = new ImportModelRequest(_pendingImportPath, name, cls, slot, tags, scale, align, finish);
                var imp = await _services.ProjectImports.ImportAsync(req);
                if (!imp.IsSuccess)
                {
                    ShowError(_host.Tr(ErrorMessageMapper.ToTranslationKey(imp.Error!.Code)));
                    return;
                }

                ImportSucceeded?.Invoke(imp.Value!);
            }
        }
        finally
        {
            SetBusy(false);
        }
    }

    private ImportedAssetClassification GetCurrentClassification()
    {
        if (_editingImportId is not null || _lockStaticObject)
        {
            return _lockedClassification;
        }

        return (ImportedAssetClassification)_classOption.GetItemId(_classOption.Selected);
    }

    private void PopulateSlotOptions(ImportedAssetClassification cls, SceneStructuralSlot? selected = null)
    {
        _slotOption.Clear();
        var idx = 0;
        foreach (var s in Enum.GetValues<SceneStructuralSlot>())
        {
            if (!ImportedAssetDefinition.IsSlotCompatibleWith(cls, s)) continue;
            var label = s == SceneStructuralSlot.Creature
                ? _host.Tr("imports.slot_creature")
                : _host.Tr($"scene_slot.{s.ToWireValue()}");
            _slotOption.AddItem(label, idx);
            _slotOption.SetItemMetadata(idx, (int)s);
            if (selected == s) _slotOption.Selected = idx;
            idx++;
        }
    }

    private void SetBusy(bool busy)
    {
        _isBusy = busy;
        _metaDialog.GetOkButton().Disabled = busy;
        _metaDialog.GetCancelButton().Disabled = busy;
        BusyChanged?.Invoke(busy);
    }

    private void ShowError(string msg)
    {
        _errorDialog.DialogText = msg;
        _errorDialog.PopupCentered();
    }
}
