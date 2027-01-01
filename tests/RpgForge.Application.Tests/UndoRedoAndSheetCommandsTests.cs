using System.Text.Json;
using RpgForge.Application.Commands;
using RpgForge.Domain.Characters;
using Xunit;

namespace RpgForge.Application.Tests;

public sealed class UndoRedoAndSheetCommandsTests
{
    private static CharacterDocument MakeChar(string name = "Ana")
    {
        var now = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
        return CharacterDocument.Create(
            Guid.NewGuid(),
            now,
            now,
            CharacterPose.Idle,
            CharacterAppearance.Default,
            CharacterSheet.Create(name, CharacterRole.Pc).Value!).Value!;
    }

    [Fact]
    public void History_EnforcesMax100StepsAndClearsRedoOnNewPush()
    {
        var history = new UndoRedoCommandHistory(100);
        var current = MakeChar("V0");
        var projId = Guid.NewGuid();

        for (var i = 1; i <= 105; i++)
        {
            var next = current.WithSheet(current.Sheet.WithFixedFields($"V{i}", CharacterRole.Pc, "", "", "", "", "", "", "").Value!);
            var cmd = new UpdateSheetFieldsCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projId, current.Id, Name: $"V{i}");
            history.Push(cmd, current, next);
            current = next;
        }

        Assert.Equal(100, history.UndoCount);
        Assert.False(history.CanRedo);

        var undone = history.Undo()!;
        Assert.Equal("V104", undone.Before.Sheet.Name);
        Assert.Equal(1, history.RedoCount);

        var branchNext = undone.Before.WithPose(CharacterPose.Combat);
        history.Push(new SetCharacterPoseCommand(Guid.NewGuid(), DateTimeOffset.UtcNow, null, projId, current.Id, CharacterPose.Combat), undone.Before, branchNext);
        Assert.Equal(0, history.RedoCount);
    }

    [Fact]
    public void AllSheetCommands_RoundTripPolymorphicJson()
    {
        var projId = Guid.NewGuid();
        var charId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var now = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

        IAppCommand[] cmds =
        [
            new UpdateSheetFieldsCommand(Guid.NewGuid(), now, null, projId, charId, Name: "Helena", Role: CharacterRole.Npc, Occupation: "Médica"),
            new AddFreeFieldCommand(Guid.NewGuid(), now, null, projId, charId, fieldId, "PV", "24/30"),
            new UpdateFreeFieldCommand(Guid.NewGuid(), now, null, projId, charId, fieldId, "Sanidade", "55"),
            new ReorderFreeFieldCommand(Guid.NewGuid(), now, null, projId, charId, fieldId, 0),
            new RemoveFreeFieldCommand(Guid.NewGuid(), now, null, projId, charId, fieldId)
        ];

        foreach (var cmd in cmds)
        {
            var json = JsonSerializer.Serialize(cmd);
            Assert.Contains("\"$type\":", json);
            Assert.Equal(cmd, JsonSerializer.Deserialize<IAppCommand>(json));
        }
    }
}
