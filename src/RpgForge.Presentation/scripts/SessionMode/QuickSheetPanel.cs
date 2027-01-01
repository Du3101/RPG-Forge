using Godot;
using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Sessions;
using RpgForge.Presentation.Localization;

namespace RpgForge.Presentation.SessionMode;

public partial class QuickSheetPanel : VBoxContainer
{
    public event Action<CharacterDocument, string>? CharacterSaved;

    private AppServices? _services;
    private SessionToken? _currentToken;
    private CharacterDocument? _currentCharacter;

    private Label _headerLabel = null!;
    private Label _sharedWarningLabel = null!;
    private Label _infoLabel = null!;
    private Label _statusLabel = null!;
    private ScrollContainer _formScroll = null!;
    private VBoxContainer _formContent = null!;
    private Button _saveBtn = null!;

    private LineEdit _nameEdit = null!;
    private OptionButton _roleOption = null!;
    private LineEdit _ageEdit = null!;
    private LineEdit _occupationEdit = null!;
    private TextEdit _physicalEdit = null!;
    private TextEdit _personalityEdit = null!;
    private TextEdit _backstoryEdit = null!;
    private TextEdit _equipmentEdit = null!;
    private TextEdit _notesEdit = null!;
    private VBoxContainer _freeFieldsContainer = null!;

    private readonly List<FreeFieldRow> _freeFieldRows = [];

    private sealed class FreeFieldRow
    {
        public Guid Id { get; init; }
        public required LineEdit KeyEdit { get; init; }
        public required LineEdit ValueEdit { get; init; }
    }

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 8);

        _headerLabel = new Label { Text = Tr("session.sheet_title") };
        _headerLabel.AddThemeFontSizeOverride("font_size", 15);
        AddChild(_headerLabel);

        _sharedWarningLabel = new Label
        {
            Visible = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Modulate = new Color(1.0f, 0.84f, 0.45f)
        };
        AddChild(_sharedWarningLabel);

        _infoLabel = new Label
        {
            Text = Tr("session.sheet_no_selection"),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Modulate = new Color(0.68f, 0.72f, 0.80f)
        };
        AddChild(_infoLabel);

        _formScroll = new ScrollContainer
        {
            Visible = false,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        AddChild(_formScroll);

        _formContent = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _formContent.AddThemeConstantOverride("separation", 6);
        _formScroll.AddChild(_formContent);

        _formContent.AddChild(MakeSectionHeader(Tr("session.sheet_fixed_section")));
        _nameEdit = AddLineField(Tr("sheet.name"), CharacterSheet.MaxNameLength);
        _formContent.AddChild(new Label { Text = Tr("sheet.role") });
        _roleOption = new OptionButton();
        _roleOption.AddItem(Tr("role.pc"), (int)CharacterRole.Pc);
        _roleOption.AddItem(Tr("role.npc"), (int)CharacterRole.Npc);
        _roleOption.AddItem(Tr("role.enemy"), (int)CharacterRole.Enemy);
        _formContent.AddChild(_roleOption);
        _ageEdit = AddLineField(Tr("sheet.age"), CharacterSheet.MaxAgeLength);
        _occupationEdit = AddLineField(Tr("sheet.occupation"), CharacterSheet.MaxOccupationLength);
        _physicalEdit = AddTextField(Tr("sheet.physical"), 54);
        _personalityEdit = AddTextField(Tr("sheet.personality"), 54);
        _backstoryEdit = AddTextField(Tr("sheet.backstory"), 64);
        _equipmentEdit = AddTextField(Tr("sheet.equipment"), 54);
        _notesEdit = AddTextField(Tr("sheet.notes"), 64);

        var freeHeader = new HBoxContainer();
        freeHeader.AddThemeConstantOverride("separation", 6);
        freeHeader.AddChild(new Label { Text = Tr("session.sheet_free_section"), SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var addFieldBtn = new Button { Text = Tr("session.sheet_add_field") };
        addFieldBtn.Pressed += () => AddFreeFieldRow(Guid.NewGuid(), string.Empty, string.Empty);
        freeHeader.AddChild(addFieldBtn);
        _formContent.AddChild(freeHeader);

        _freeFieldsContainer = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _freeFieldsContainer.AddThemeConstantOverride("separation", 4);
        _formContent.AddChild(_freeFieldsContainer);

        _statusLabel = new Label
        {
            Visible = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        AddChild(_statusLabel);

        _saveBtn = new Button { Text = Tr("session.sheet_save_button"), Visible = false };
        _saveBtn.Pressed += OnSavePressed;
        AddChild(_saveBtn);
    }

    public void Initialize(AppServices services)
    {
        _services = services;
    }

    public void ClearSelection()
    {
        _currentToken = null;
        _currentCharacter = null;
        _sharedWarningLabel.Visible = false;
        _statusLabel.Visible = false;
        _formScroll.Visible = false;
        _saveBtn.Visible = false;
        _infoLabel.Text = Tr("session.sheet_no_selection");
        _infoLabel.Visible = true;
    }

    public void ShowTokenSheet(SessionToken? token, CharacterDocument? linkedCharacter, int sharedTokenCount)
    {
        _statusLabel.Visible = false;
        _currentToken = token;
        _currentCharacter = linkedCharacter;

        if (token is null)
        {
            ClearSelection();
            return;
        }

        if (token.SourceKind != SessionTokenSourceKind.ProjectCharacter)
        {
            _sharedWarningLabel.Visible = false;
            _formScroll.Visible = false;
            _saveBtn.Visible = false;
            _infoLabel.Text = Tr("session.sheet_creature_info");
            _infoLabel.Visible = true;
            return;
        }

        if (linkedCharacter is null)
        {
            _sharedWarningLabel.Visible = false;
            _formScroll.Visible = false;
            _saveBtn.Visible = false;
            _infoLabel.Text = string.Format(Tr("session.missing_token_marker"), token.DisplayName);
            _infoLabel.Visible = true;
            return;
        }

        _infoLabel.Visible = false;
        _formScroll.Visible = true;
        _saveBtn.Visible = true;

        if (sharedTokenCount > 1)
        {
            _sharedWarningLabel.Text = string.Format(Tr("session.sheet_shared_warning"), sharedTokenCount);
            _sharedWarningLabel.Visible = true;
        }
        else
        {
            _sharedWarningLabel.Visible = false;
        }

        var sheet = linkedCharacter.Sheet;
        _nameEdit.Text = sheet.Name;
        SelectRole(sheet.Role);
        _ageEdit.Text = sheet.Age;
        _occupationEdit.Text = sheet.Occupation;
        _physicalEdit.Text = sheet.PhysicalDescription;
        _personalityEdit.Text = sheet.Personality;
        _backstoryEdit.Text = sheet.Backstory;
        _equipmentEdit.Text = sheet.Equipment;
        _notesEdit.Text = sheet.Notes;

        RebuildFreeFields(sheet.FreeFields);
    }

    private void RebuildFreeFields(IReadOnlyList<FreeFieldEntry> fields)
    {
        foreach (var child in _freeFieldsContainer.GetChildren())
        {
            child.QueueFree();
        }

        _freeFieldRows.Clear();
        foreach (var field in fields)
        {
            AddFreeFieldRow(field.Id, field.Key, field.Value);
        }
    }

    private void AddFreeFieldRow(Guid id, string key, string value)
    {
        if (_freeFieldRows.Count >= CharacterSheet.MaxFreeFieldsCount)
        {
            return;
        }

        var rowBox = new HBoxContainer();
        rowBox.AddThemeConstantOverride("separation", 4);

        var keyEdit = new LineEdit
        {
            Text = key,
            PlaceholderText = Tr("sheet.free_key_placeholder"),
            MaxLength = FreeFieldEntry.MaxKeyLength,
            CustomMinimumSize = new Vector2(88, 0)
        };
        var valEdit = new LineEdit
        {
            Text = value,
            PlaceholderText = Tr("sheet.free_value_placeholder"),
            MaxLength = FreeFieldEntry.MaxValueLength,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        var entry = new FreeFieldRow { Id = id, KeyEdit = keyEdit, ValueEdit = valEdit };

        var upBtn = new Button { Text = "↑", TooltipText = Tr("sheet.free_up") };
        upBtn.Pressed += () => MoveFreeField(entry, -1);
        var downBtn = new Button { Text = "↓", TooltipText = Tr("sheet.free_down") };
        downBtn.Pressed += () => MoveFreeField(entry, 1);
        var remBtn = new Button { Text = "×", TooltipText = Tr("sheet.free_remove") };
        remBtn.Pressed += () =>
        {
            var snapshot = CaptureFreeFieldsRaw().Where(x => x.Id != entry.Id).ToArray();
            RebuildFreeFieldsFromRaw(snapshot);
        };

        rowBox.AddChild(keyEdit);
        rowBox.AddChild(valEdit);
        rowBox.AddChild(upBtn);
        rowBox.AddChild(downBtn);
        rowBox.AddChild(remBtn);

        _freeFieldsContainer.AddChild(rowBox);
        _freeFieldRows.Add(entry);
    }

    private void MoveFreeField(FreeFieldRow target, int delta)
    {
        var idx = _freeFieldRows.IndexOf(target);
        if (idx < 0) return;
        var next = idx + delta;
        if (next < 0 || next >= _freeFieldRows.Count) return;

        var snapshot = CaptureFreeFieldsRaw().ToList();
        (snapshot[idx], snapshot[next]) = (snapshot[next], snapshot[idx]);
        RebuildFreeFieldsFromRaw(snapshot);
    }

    private List<(Guid Id, string Key, string Value)> CaptureFreeFieldsRaw() =>
        _freeFieldRows.Select(r => (r.Id, r.KeyEdit.Text, r.ValueEdit.Text)).ToList();

    private void RebuildFreeFieldsFromRaw(IReadOnlyList<(Guid Id, string Key, string Value)> items)
    {
        foreach (var child in _freeFieldsContainer.GetChildren())
        {
            child.QueueFree();
        }

        _freeFieldRows.Clear();
        foreach (var item in items)
        {
            AddFreeFieldRow(item.Id, item.Key, item.Value);
        }
    }

    private async void OnSavePressed()
    {
        var dir = _services?.Workspace.CurrentState.ProjectDirectory;
        if (_services is null || _currentCharacter is null || string.IsNullOrWhiteSpace(dir))
        {
            return;
        }

        if (_services.Workspace.CurrentState.IsReadOnlyProject)
        {
            ShowStatus(Tr(ErrorMessageMapper.ToTranslationKey(ErrorCode.SaveFailedPermission)), isError: true);
            return;
        }

        var freeEntries = new List<FreeFieldEntry>(_freeFieldRows.Count);
        foreach (var row in _freeFieldRows)
        {
            if (string.IsNullOrWhiteSpace(row.KeyEdit.Text) && string.IsNullOrWhiteSpace(row.ValueEdit.Text))
            {
                continue;
            }

            var fRes = FreeFieldEntry.Create(row.Id, row.KeyEdit.Text, row.ValueEdit.Text);
            if (!fRes.IsSuccess)
            {
                ShowStatus(Tr(ErrorMessageMapper.ToTranslationKey(fRes.Error!.Code)), isError: true);
                return;
            }

            freeEntries.Add(fRes.Value!);
        }

        var role = (CharacterRole)_roleOption.GetSelectedId();
        var sheetRes = CharacterSheet.Create(
            _nameEdit.Text,
            role,
            _ageEdit.Text,
            _occupationEdit.Text,
            _physicalEdit.Text,
            _personalityEdit.Text,
            _backstoryEdit.Text,
            _equipmentEdit.Text,
            _notesEdit.Text,
            freeEntries);
        if (!sheetRes.IsSuccess)
        {
            ShowStatus(Tr(ErrorMessageMapper.ToTranslationKey(sheetRes.Error!.Code)), isError: true);
            return;
        }

        var prevName = _currentCharacter.Sheet.Name;
        var updatedDoc = _currentCharacter
            .WithSheet(sheetRes.Value!)
            .WithUpdatedTimestamp(DateTimeOffset.UtcNow);

        _saveBtn.Disabled = true;
        try
        {
            var saveRes = await _services.CharacterRepository.SaveAsync(dir, updatedDoc);
            if (!saveRes.IsSuccess)
            {
                ShowStatus(Tr(ErrorMessageMapper.ToTranslationKey(saveRes.Error!.Code)), isError: true);
                return;
            }

            _currentCharacter = updatedDoc;
            _services.Gallery.UpsertInMemorySummary(updatedDoc);
            CharacterSaved?.Invoke(updatedDoc, prevName);
            ShowStatus(Tr("session.sheet_saved_toast"), isError: false);
        }
        finally
        {
            _saveBtn.Disabled = false;
        }
    }

    private void SelectRole(CharacterRole role)
    {
        for (var i = 0; i < _roleOption.ItemCount; i++)
        {
            if (_roleOption.GetItemId(i) == (int)role)
            {
                _roleOption.Selected = i;
                return;
            }
        }
    }

    private LineEdit AddLineField(string label, int maxLen)
    {
        _formContent.AddChild(new Label { Text = label });
        var edit = new LineEdit { MaxLength = maxLen };
        _formContent.AddChild(edit);
        return edit;
    }

    private TextEdit AddTextField(string label, float minHeight)
    {
        _formContent.AddChild(new Label { Text = label });
        var edit = new TextEdit
        {
            CustomMinimumSize = new Vector2(0, minHeight),
            WrapMode = TextEdit.LineWrappingMode.Boundary
        };
        _formContent.AddChild(edit);
        return edit;
    }

    private static Label MakeSectionHeader(string text)
    {
        var lbl = new Label { Text = text };
        lbl.AddThemeFontSizeOverride("font_size", 13);
        return lbl;
    }

    private void ShowStatus(string text, bool isError)
    {
        _statusLabel.Text = text;
        _statusLabel.Modulate = isError ? new Color(1.0f, 0.56f, 0.52f) : new Color(0.58f, 0.92f, 0.68f);
        _statusLabel.Visible = true;
    }
}
