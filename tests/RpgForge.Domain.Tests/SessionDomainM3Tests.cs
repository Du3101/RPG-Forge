using RpgForge.Domain.Characters;
using RpgForge.Domain.Common;
using RpgForge.Domain.Dice;
using RpgForge.Domain.Scenes;
using RpgForge.Domain.Sessions;
using Xunit;

namespace RpgForge.Domain.Tests;

public sealed class SessionDomainM3Tests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public void SessionDocument_ValidateNameAndCopySuffix_WorkDeterministically()
    {
        Assert.Equal(ErrorCode.SessionNameEmpty, SessionDocument.ValidateName("   ").Error!.Code);
        Assert.Equal(ErrorCode.SessionNameTooLong, SessionDocument.ValidateName(new string('A', 81)).Error!.Code);

        var existing = new[] { "Taverna", "Taverna (Cópia)", "Taverna (Cópia 2)" };
        Assert.Equal("Taverna (Cópia 3)", SessionDocument.BuildUniqueCopyName("Taverna", "Cópia", existing));
        Assert.Equal("Taverna (Cópia 3)", SessionDocument.BuildUniqueCopyName("Taverna (Cópia)", "Cópia", existing));
    }

    [Fact]
    public void SessionDocument_DiceHistory_CapsFifoAt300()
    {
        var doc = SessionDocument.Create(Guid.NewGuid(), "Sessão 1", Now, Now, Guid.NewGuid(), "Cena").Value!;
        var rollIds = new List<Guid>();

        for (var i = 0; i < 305; i++)
        {
            var id = Guid.NewGuid();
            rollIds.Add(id);
            var roll = new DiceRollResult(id, Now.AddSeconds(i), null, "1d20", "1d20", $"R{i}", Array.Empty<DiceGroupRollResult>(), (i % 20) + 1, $"[{(i % 20) + 1}]");
            doc = doc.WithDiceRollAdded(roll);
        }

        Assert.Equal(DiceEvaluationLimits.MaxHistoryEntries, doc.DiceHistory.Count);
        Assert.Equal(rollIds[5], doc.DiceHistory[0].Id);
        Assert.Equal(rollIds[304], doc.DiceHistory[^1].Id);
    }

    [Fact]
    public void SessionSummary_FlagsMissingBaseScene()
    {
        var sceneId = Guid.NewGuid();
        var doc = SessionDocument.Create(Guid.NewGuid(), "Sessão", Now, Now, sceneId, "Castelo").Value!;

        var presentSummary = doc.ToSummary(new Dictionary<Guid, string> { [sceneId] = "Castelo Atual" });
        Assert.False(presentSummary.IsActiveSceneMissing);
        Assert.Equal("Castelo Atual", presentSummary.ActiveSceneName);

        var missingSummary = doc.ToSummary(new Dictionary<Guid, string>());
        Assert.True(missingSummary.IsActiveSceneMissing);
        Assert.Equal("Castelo", missingSummary.ActiveSceneName);
    }

    [Fact]
    public void SessionToken_TrackersConditionsAndDuplicate_RespectInvariants()
    {
        var floorId = Guid.NewGuid();
        var bar1 = TokenTrackerBar.Create(Guid.NewGuid(), "PV", -3, 20, true).Value!;
        var bar2 = TokenTrackerBar.Create(Guid.NewGuid(), "Sanidade", 50, 60, false).Value!;
        var bar3 = TokenTrackerBar.Create(Guid.NewGuid(), "Extra", 1, 1, true).Value!;

        Assert.Equal(ErrorCode.TokenTrackerLimitExceeded,
            SessionToken.ValidateTrackerBars([bar1, bar2, bar3]).Error!.Code);
        Assert.Equal(ErrorCode.TokenTrackerInvalid,
            TokenTrackerBar.Create(Guid.NewGuid(), "PV", 1, 0).Error!.Code);
        Assert.Equal(ErrorCode.TokenConditionDuplicate,
            SessionToken.ValidateConditions(["Caído", "caído"]).Error!.Code);
        Assert.Equal(ErrorCode.TokenConditionLimitExceeded,
            SessionToken.ValidateConditions(Enumerable.Range(0, 13).Select(i => $"C{i}").ToArray()).Error!.Code);

        var tok = SessionToken.Create(
            Guid.NewGuid(),
            SessionTokenSourceKind.ProjectCharacter,
            Guid.NewGuid().ToString("D"),
            "Goblin",
            floorId,
            new Vec3Value(99.8f, 0.0f, 0.0f),
            405.0f,
            1.2f,
            CharacterPose.Combat,
            true,
            HexColor.Create("#AA3322").Value!,
            "Chefe",
            [bar1, bar2],
            ["Ferido"]).Value!;

        Assert.Equal(45.0f, tok.RotationYDeg);

        var copy = tok.Duplicate(Guid.NewGuid(), Guid.NewGuid, "Cópia", [tok.DisplayName]);
        Assert.Equal("Goblin (Cópia)", copy.DisplayName);
        Assert.Equal(SessionToken.MaxXZ, copy.Position.X);
        Assert.Equal(2, copy.TrackerBars.Count);
        Assert.NotEqual(tok.TrackerBars[0].Id, copy.TrackerBars[0].Id);
        Assert.Equal(tok.Conditions, copy.Conditions);
    }

    [Fact]
    public void SessionToken_CreatureForcesIdlePose()
    {
        var tok = SessionToken.Create(
            Guid.NewGuid(),
            SessionTokenSourceKind.InternalCreature,
            "creature.goblin",
            "Goblin",
            Guid.NewGuid(),
            new Vec3Value(0, 0, 0),
            pose: CharacterPose.Combat).Value!;

        Assert.Equal(CharacterPose.Idle, tok.Pose);
    }

    [Fact]
    public void InitiativeTracker_TurnFloorClampSortAnchorAndRemoveTransition()
    {
        var e1 = InitiativeEntry.Create(Guid.NewGuid(), null, "Ana", 12, "Alta").Value!;
        var e2 = InitiativeEntry.Create(Guid.NewGuid(), null, "Beto", 18, null).Value!;
        var e3 = InitiativeEntry.Create(Guid.NewGuid(), null, "Caio", null, "Fim").Value!;

        var init = InitiativeTrackerState.Empty.AddEntry(e1).AddEntry(e2).AddEntry(e3);
        Assert.Equal(e1.Id, init.ActiveEntryId);

        // Previous at Round 1, index 0 clamps safely.
        var clamped = init.AdvanceTurn(TurnAdvanceDirection.Previous);
        Assert.Equal(1, clamped.RoundNumber);
        Assert.Equal(e1.Id, clamped.ActiveEntryId);

        // Sort anchors ActiveEntryId to Ana even though Beto moves first.
        var sorted = init.Reorder(InitiativeMutationKind.SortByNumericDescending).Value!;
        Assert.Equal([e2.Id, e1.Id, e3.Id], sorted.Entries.Select(e => e.Id).ToArray());
        Assert.Equal(e1.Id, sorted.ActiveEntryId);

        // Next wraps into Round 2.
        var afterCaio = sorted.AdvanceTurn(TurnAdvanceDirection.Next);
        Assert.Equal(e3.Id, afterCaio.ActiveEntryId);
        var round2 = afterCaio.AdvanceTurn(TurnAdvanceDirection.Next);
        Assert.Equal(2, round2.RoundNumber);
        Assert.Equal(e2.Id, round2.ActiveEntryId);

        // Back from Round 2 index 0 returns to Round 1 last entry.
        var backToR1 = round2.AdvanceTurn(TurnAdvanceDirection.Previous);
        Assert.Equal(1, backToR1.RoundNumber);
        Assert.Equal(e3.Id, backToR1.ActiveEntryId);

        // Removing active entry transfers highlight without changing round.
        var removedActive = sorted.RemoveEntry(e1.Id).Value!;
        Assert.Equal(1, removedActive.RoundNumber);
        Assert.Equal(e3.Id, removedActive.ActiveEntryId);
    }

    [Fact]
    public void TacticalGridConfig_ValidatesAllowedSizesAndCellCenterSnap()
    {
        Assert.False(TacticalGridConfig.Create(true, 1.25f, 0.5f, false).IsSuccess);
        Assert.False(TacticalGridConfig.Create(true, 1.0f, 0.05f, false).IsSuccess);

        var grid = TacticalGridConfig.Create(true, 1.5f, 0.5f, true).Value!;
        Assert.Equal(0.75f, grid.SnapToCellCenter(0.1f));
        Assert.Equal(-0.75f, grid.SnapToCellCenter(-0.1f));
    }
}
