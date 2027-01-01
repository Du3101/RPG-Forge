using System.Text.Json.Serialization;

namespace RpgForge.Application.Commands;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(SelectSilhouetteCommand), "select_silhouette")]
[JsonDerivedType(typeof(SetHeightScaleCommand), "set_height_scale")]
[JsonDerivedType(typeof(UpdateFaceCommand), "update_face")]
[JsonDerivedType(typeof(EquipGarmentCommand), "equip_garment")]
[JsonDerivedType(typeof(ToggleAccessoryCommand), "toggle_accessory")]
[JsonDerivedType(typeof(SetColorPaletteCommand), "set_color_palette")]
[JsonDerivedType(typeof(ApplyAppearancePresetCommand), "apply_appearance_preset")]
[JsonDerivedType(typeof(SetCharacterPoseCommand), "set_character_pose")]
[JsonDerivedType(typeof(UpdateSheetFieldsCommand), "update_sheet_fields")]
[JsonDerivedType(typeof(AddFreeFieldCommand), "add_free_field")]
[JsonDerivedType(typeof(UpdateFreeFieldCommand), "update_free_field")]
[JsonDerivedType(typeof(RemoveFreeFieldCommand), "remove_free_field")]
[JsonDerivedType(typeof(ReorderFreeFieldCommand), "reorder_free_field")]
[JsonDerivedType(typeof(SetVisualProfileCommand), "set_visual_profile")]
public interface IAppCommand
{
    Guid CommandId { get; }
    DateTimeOffset TimestampUtc { get; }
    Guid? ActorId { get; }
    Guid TargetProjectId { get; }
}
