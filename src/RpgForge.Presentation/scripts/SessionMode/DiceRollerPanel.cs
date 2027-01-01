using Godot;
using RpgForge.Application.Commands;
using RpgForge.Domain.Dice;
using RpgForge.Presentation.Localization;

namespace RpgForge.Presentation.SessionMode;

public partial class DiceRollerPanel : VBoxContainer
{
    private AppServices? _services;
    private LineEdit _exprEdit = null!;
    private LineEdit _quickLabelEdit = null!;
    private Label _errorLabel = null!;
    private Label _countLabel = null!;
    private Button _clearBtn = null!;
    private VBoxContainer _historyList = null!;
    private ConfirmationDialog _clearDialog = null!;

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 8);

        var header = new Label { Text = Tr("session.dice_title") };
        header.AddThemeFontSizeOverride("font_size", 15);
        AddChild(header);

        var inputRow = new HBoxContainer();
        inputRow.AddThemeConstantOverride("separation", 6);
        AddChild(inputRow);

        _exprEdit = new LineEdit
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            PlaceholderText = Tr("session.dice_expr_placeholder"),
            MaxLength = DiceEvaluationLimits.MaxExpressionLength
        };
        _exprEdit.TextSubmitted += _ => RollFromInput();
        inputRow.AddChild(_exprEdit);

        var rollBtn = new Button { Text = Tr("session.dice_roll_button") };
        rollBtn.Pressed += RollFromInput;
        inputRow.AddChild(rollBtn);

        _errorLabel = new Label
        {
            Visible = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Modulate = new Color(1.0f, 0.56f, 0.52f)
        };
        AddChild(_errorLabel);

        _quickLabelEdit = new LineEdit
        {
            PlaceholderText = Tr("session.dice_label_optional"),
            MaxLength = DiceEvaluationLimits.MaxLabelLength
        };
        AddChild(_quickLabelEdit);

        var advRow = new HBoxContainer();
        advRow.AddThemeConstantOverride("separation", 6);
        AddChild(advRow);

        var advBtn = new Button { Text = Tr("session.dice_advantage"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        advBtn.Pressed += () => RollShortcut("2d20kh1");
        advRow.AddChild(advBtn);

        var disBtn = new Button { Text = Tr("session.dice_disadvantage"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        disBtn.Pressed += () => RollShortcut("2d20kl1");
        advRow.AddChild(disBtn);

        var diceGrid = new GridContainer { Columns = 4 };
        diceGrid.AddThemeConstantOverride("h_separation", 4);
        diceGrid.AddThemeConstantOverride("v_separation", 4);
        AddChild(diceGrid);

        foreach (var die in new[] { "d4", "d6", "d8", "d10", "d12", "d20", "d100" })
        {
            var expr = $"1{die}";
            var btn = new Button { Text = die, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            btn.Pressed += () => RollShortcut(expr);
            diceGrid.AddChild(btn);
        }

        var histHeader = new HBoxContainer();
        histHeader.AddThemeConstantOverride("separation", 6);
        AddChild(histHeader);

        _countLabel = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, Modulate = new Color(0.68f, 0.72f, 0.80f) };
        histHeader.AddChild(_countLabel);

        _clearBtn = new Button { Text = Tr("session.dice_clear_history") };
        _clearBtn.Pressed += () => _clearDialog.PopupCentered();
        histHeader.AddChild(_clearBtn);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        AddChild(scroll);

        _historyList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _historyList.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_historyList);

        _clearDialog = new ConfirmationDialog
        {
            Title = Tr("session.dice_clear_title"),
            DialogText = Tr("session.dice_clear_confirm"),
            OkButtonText = Tr("session.dice_clear_history"),
            CancelButtonText = Tr("scenes.cancel"),
            Size = new Vector2I(420, 145)
        };
        _clearDialog.Confirmed += OnClearConfirmed;
        AddChild(_clearDialog);
    }

    public void Initialize(AppServices services)
    {
        _services = services;
    }

    public bool HandleEscapeKey()
    {
        if (_clearDialog.Visible)
        {
            _clearDialog.Hide();
            return true;
        }

        return false;
    }

    public void RenderHistory(IReadOnlyList<DiceRollResult> history)
    {
        foreach (var child in _historyList.GetChildren())
        {
            child.QueueFree();
        }

        _countLabel.Text = string.Format(Tr("session.dice_history_count"), history.Count, DiceEvaluationLimits.MaxHistoryEntries);
        _clearBtn.Disabled = history.Count == 0;

        if (history.Count == 0)
        {
            _historyList.AddChild(new Label
            {
                Text = Tr("session.dice_history_empty"),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Modulate = new Color(0.62f, 0.68f, 0.78f)
            });
            return;
        }

        for (var i = history.Count - 1; i >= 0; i--)
        {
            _historyList.AddChild(BuildRollCard(history[i]));
        }
    }

    private Control BuildRollCard(DiceRollResult roll)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 4);
        panel.AddChild(vbox);

        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(top);

        var exprLabel = new Label
        {
            Text = string.IsNullOrWhiteSpace(roll.Label) ? roll.NormalizedExpression : $"{roll.NormalizedExpression} — {roll.Label}",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        exprLabel.AddThemeFontSizeOverride("font_size", 13);
        top.AddChild(exprLabel);

        var timeLabel = new Label
        {
            Text = roll.TimestampUtc.ToLocalTime().ToString("HH:mm"),
            Modulate = new Color(0.55f, 0.60f, 0.68f)
        };
        timeLabel.AddThemeFontSizeOverride("font_size", 11);
        top.AddChild(timeLabel);

        if (roll.Groups.Count == 0)
        {
            vbox.AddChild(new Label
            {
                Text = $"{Tr("session.dice_pure_math")}: {roll.Breakdown}",
                Modulate = new Color(0.72f, 0.76f, 0.84f)
            });
        }
        else
        {
            foreach (var grp in roll.Groups)
            {
                var chips = new HFlowContainer();
                chips.AddThemeConstantOverride("h_separation", 4);
                chips.AddThemeConstantOverride("v_separation", 2);
                vbox.AddChild(chips);

                var tag = new Label
                {
                    Text = $"{grp.ExpressionFragment}:",
                    Modulate = new Color(0.68f, 0.74f, 0.84f)
                };
                tag.AddThemeFontSizeOverride("font_size", 11);
                chips.AddChild(tag);

                foreach (var die in grp.Rolls)
                {
                    var chipColor = !die.IsKept
                        ? new Color(0.45f, 0.48f, 0.54f)
                        : die.IsNaturalMax
                            ? new Color(0.42f, 0.94f, 0.58f)
                            : die.IsNaturalMin
                                ? new Color(1.0f, 0.52f, 0.48f)
                                : Colors.White;
                    var chipText = die.IsKept ? die.Value.ToString() : $"[{die.Value}]";
                    var chip = new Label
                    {
                        Text = chipText,
                        Modulate = chipColor,
                        TooltipText = die.IsKept ? Tr("session.dice_kept") : Tr("session.dice_dropped")
                    };
                    chip.AddThemeFontSizeOverride("font_size", 12);
                    chips.AddChild(chip);
                }
            }
        }

        var bottom = new HBoxContainer();
        bottom.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(bottom);

        var bd = new Label
        {
            Text = roll.Breakdown,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Modulate = new Color(0.66f, 0.72f, 0.80f),
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis
        };
        bd.AddThemeFontSizeOverride("font_size", 11);
        bottom.AddChild(bd);

        var totalLabel = new Label
        {
            Text = string.Format(Tr("session.dice_breakdown_total"), roll.Total),
            Modulate = new Color(1.0f, 0.86f, 0.42f)
        };
        totalLabel.AddThemeFontSizeOverride("font_size", 14);
        bottom.AddChild(totalLabel);

        return panel;
    }

    private void RollFromInput()
    {
        ExecuteRoll(_exprEdit.Text);
    }

    private void RollShortcut(string baseExpr)
    {
        var label = _quickLabelEdit.Text.Trim();
        var expr = string.IsNullOrEmpty(label) ? baseExpr : $"{baseExpr} {label}";
        ExecuteRoll(expr);
    }

    private void ExecuteRoll(string rawExpr)
    {
        if (_services is null) return;
        var res = _services.SessionMode.RollDice(rawExpr);
        if (!res.IsSuccess)
        {
            _errorLabel.Text = Tr(ErrorMessageMapper.ToTranslationKey(res.Error!.Code));
            _errorLabel.Visible = true;
            return;
        }

        _errorLabel.Visible = false;
    }

    private void OnClearConfirmed()
    {
        var project = _services?.Workspace.CurrentState.CurrentProject;
        if (_services is null || project is null) return;

        _services.SessionMode.ApplyCommand(new ClearDiceHistoryCommand(
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            null,
            project.Id));
    }
}
