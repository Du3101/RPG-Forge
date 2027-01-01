using System.Text.Json.Serialization;

namespace RpgForge.Application.Commands;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(SelectSilhouetteCommand), "select_silhouette")]
[JsonDerivedType(typeof(EquipGarmentCommand), "equip_garment")]
[JsonDerivedType(typeof(ToggleAccessoryCommand), "toggle_accessory")]
[JsonDerivedType(typeof(SetVisualProfileCommand), "set_visual_profile")]
public interface IAppCommand
{
    Guid CommandId { get; }
    DateTimeOffset TimestampUtc { get; }
    Guid? ActorId { get; }
    Guid TargetProjectId { get; }
}
