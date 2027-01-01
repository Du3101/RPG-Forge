using System.Text.Json;
using RpgForge.Application.Commands;
using RpgForge.Domain.Characters;
using Xunit;

namespace RpgForge.Application.Tests;

public sealed class ModularCharacterCommandsTests
{
    [Fact]
    public void AllAppearanceAndPoseCommands_RoundTripPolymorphicJson()
    {
        var projId = Guid.NewGuid();
        var charId = Guid.NewGuid();
        var now = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

        IAppCommand[] commands =
        [
            new SelectSilhouetteCommand(Guid.NewGuid(), now, null, projId, charId, BodySilhouetteId.BodyB),
            new SetHeightScaleCommand(Guid.NewGuid(), now, null, projId, charId, 1.12f),
            new UpdateFaceCommand(Guid.NewGuid(), now, null, projId, charId, "core.m1.head.angular", "core.m1.face.eyes.determined", "core.m1.face.brows.neutral", "core.m1.face.mouth.neutral", "core.m1.face.detail.beard"),
            new EquipGarmentCommand(Guid.NewGuid(), now, null, projId, charId, ModularSlot.Hands, "core.m1.hands.leather_gloves"),
            new ToggleAccessoryCommand(Guid.NewGuid(), now, null, projId, charId, "core.m1.headwear.helmet_medieval", true),
            new SetColorPaletteCommand(Guid.NewGuid(), now, null, projId, charId, SkinHex: "#C89B7B", HairHex: "#112233"),
            new ApplyAppearancePresetCommand(Guid.NewGuid(), now, null, projId, charId, "preset.urban_investigator"),
            new SetCharacterPoseCommand(Guid.NewGuid(), now, null, projId, charId, CharacterPose.Combat)
        ];

        foreach (var cmd in commands)
        {
            var json = JsonSerializer.Serialize(cmd);
            Assert.Contains("\"$type\":", json);
            var restored = JsonSerializer.Deserialize<IAppCommand>(json);
            Assert.Equal(cmd, restored);
        }
    }
}
