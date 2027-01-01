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
[JsonDerivedType(typeof(RenameSceneCommand), "rename_scene")]
[JsonDerivedType(typeof(SetBasePlaneCommand), "set_base_plane")]
[JsonDerivedType(typeof(PlaceSceneObjectCommand), "place_scene_object")]
[JsonDerivedType(typeof(TransformSceneObjectsCommand), "transform_scene_objects")]
[JsonDerivedType(typeof(DuplicateSceneObjectsCommand), "duplicate_scene_objects")]
[JsonDerivedType(typeof(RemoveSceneObjectsCommand), "remove_scene_objects")]
[JsonDerivedType(typeof(SetSceneObjectsVisibilityCommand), "set_scene_objects_visibility")]
[JsonDerivedType(typeof(SetSceneObjectInteractiveStateCommand), "set_scene_object_interactive_state")]
[JsonDerivedType(typeof(SetSceneObjectLightEmissionCommand), "set_scene_object_light_emission")]
[JsonDerivedType(typeof(GroupSceneObjectsCommand), "group_scene_objects")]
[JsonDerivedType(typeof(UngroupSceneObjectsCommand), "ungroup_scene_objects")]
[JsonDerivedType(typeof(MoveSceneItemsToFloorCommand), "move_scene_items_to_floor")]
[JsonDerivedType(typeof(AddSceneFloorCommand), "add_scene_floor")]
[JsonDerivedType(typeof(RenameSceneFloorCommand), "rename_scene_floor")]
[JsonDerivedType(typeof(SetSceneFloorHeightCommand), "set_scene_floor_height")]
[JsonDerivedType(typeof(RemoveSceneFloorCommand), "remove_scene_floor")]
[JsonDerivedType(typeof(ApplyAtmospherePresetCommand), "apply_atmosphere_preset")]
[JsonDerivedType(typeof(UpdateAtmosphereSettingsCommand), "update_atmosphere_settings")]
[JsonDerivedType(typeof(AddSceneLightCommand), "add_scene_light")]
[JsonDerivedType(typeof(UpdateSceneLightCommand), "update_scene_light")]
[JsonDerivedType(typeof(MoveSceneLightCommand), "move_scene_light")]
[JsonDerivedType(typeof(SetSceneLightVisibilityCommand), "set_scene_light_visibility")]
[JsonDerivedType(typeof(RemoveSceneLightCommand), "remove_scene_light")]
[JsonDerivedType(typeof(SetSceneObjectLabelCommand), "set_scene_object_label")]
public interface IAppCommand
{
    Guid CommandId { get; }
    DateTimeOffset TimestampUtc { get; }
    Guid? ActorId { get; }
    Guid TargetProjectId { get; }
}
