# Contracts: Comandos de Cenário, Serviços, Erros e Avisos (Marco M2)

**Feature**: `003-m2-scene-builder` | **Date**: `2027-01-01` | **Spec**: [spec.md](../spec.md)

Todos os comandos abaixo estendem `IAppCommand` (`[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]`) em `RpgForge.Application.Commands` e operam exclusivamente sobre entidades identificadas por `Guid` estável (Princípio VII — prontidão para multiplayer sem antecipar rede).

---

## 1. Os 24 Novos Comandos `$type` (`SceneCommands.cs`)

| # | `$type` | Classe C# | Efeito e Regras | Undoable |
| :-: | :--- | :--- | :--- | :-: |
| 1 | `rename_scene` | `RenameSceneCommand` | Altera `SceneDocument.Name` (`1..80` chars, não vazio) | Sim |
| 2 | `set_base_plane` | `SetBasePlaneCommand` | Atualiza `SizeMeters` (`20`/`30`/`50`) e `Surface` (`Grass`/`DirtStone`/`UrbanAsphalt`/`NeutralGrid`) | Sim |
| 3 | `place_scene_object` | `PlaceSceneObjectCommand` | Insere `SceneObject` no pavimento ativo; verifica orçamento `32` luzes (downgrade automático de sombra se `>= 8` com aviso) | Sim |
| 4 | `transform_scene_objects` | `TransformSceneObjectsCommand` | Aplica lote de `SceneTransform` (posição, rotação Y `0..360`, escala `0.25..4.0`) a 1 ou mais objetos/grupos (consolidado no fim do arraste) | Sim |
| 5 | `duplicate_scene_objects` | `DuplicateSceneObjectsCommand` | Clona objetos (e grupos completos selecionados) com novos `Guid`s e deslocamento opcional respeitando teto `32` luzes | Sim |
| 6 | `remove_scene_objects` | `RemoveSceneObjectsCommand` | Remove objetos/grupos selecionados (desfazendo grupos que ficarem com `< 2` membros) | Sim |
| 7 | `set_scene_objects_visibility` | `SetSceneObjectsVisibilityCommand` | Alterna `IsVisibleInEditor` para objetos ou grupos (também acionável pela lista **Itens do Pavimento** e em lote via **"Mostrar todos ocultos"** / `Alt+H`) | Sim |
| 8 | `set_scene_object_interactive_state` | `SetSceneObjectInteractiveStateCommand` | Atualiza `DefaultDoorOpen` ou `DefaultLightOn` em objetos compatíveis (sincronizando `LightEmission.IsDefaultOn`) | Sim |
| 9 | `set_scene_object_light_emission` | `SetSceneObjectLightEmissionCommand` | Atualiza cor, intensidade, alcance, ângulo, sombra (`<= 8`) e estado ligado de luminária física | Sim |
| 10 | `group_scene_objects` | `GroupSceneObjectsCommand` | Cria `SceneObjectGroup` para `>= 2` objetos no mesmo pavimento (`GroupRequiresAtLeastTwoObjects`, `GroupRequiresSameFloor`) | Sim |
| 11 | `ungroup_scene_objects` | `UngroupSceneObjectsCommand` | Remove o grupo preservando todos os objetos em suas transformações exatas | Sim |
| 12 | `move_scene_items_to_floor` | `MoveSceneItemsToFloorCommand` | Reassocia objetos (ou grupo completo atomicamente) a outro `FloorId` válido | Sim |
| 13 | `add_scene_floor` | `AddSceneFloorCommand` | Adiciona novo pavimento no topo (`<= 10`, `SceneFloorLimitExceeded`) com altura `2.0..6.0 m` | Sim |
| 14 | `rename_scene_floor` | `RenameSceneFloorCommand` | Renomeia pavimento existente (`1..40` chars, `FloorNameEmpty`) | Sim |
| 15 | `set_scene_floor_height` | `SetSceneFloorHeightCommand` | Ajusta `HeightMeters` (`2.0..6.0`, `InvalidFloorHeight`) recalculando elevações acumuladas | Sim |
| 16 | `remove_scene_floor` | `RemoveSceneFloorCommand` | Remove pavimento (proibido excluir o último: `SceneCannotDeleteLastFloor`) e objetos/grupos/luzes vinculados | Sim |
| 17 | `apply_atmosphere_preset` | `ApplyAtmospherePresetCommand` | Aplica `AtmosphereConfig.FromPreset(...)` (`Day`, `Dusk`, `Night`, `DarkInterior`) | Sim |
| 18 | `update_atmosphere_settings` | `UpdateAtmosphereSettingsCommand` | Atualiza céu, luz global direcional e neblina (faixas validadas) | Sim |
| 19 | `add_scene_light` | `AddSceneLightCommand` | Insere emissor livre (`Point`/`Spot`) respeitando teto `32` luzes e `8` sombras | Sim |
| 20 | `update_scene_light` | `UpdateSceneLightCommand` | Atualiza rótulo, direção (`pitchDeg`/`yawDeg`) e `LightEmissionConfig` (`<= 8` sombras) | Sim |
| 21 | `move_scene_light` | `MoveSceneLightCommand` | Move posição relativa ao pavimento de um emissor livre | Sim |
| 22 | `set_scene_light_visibility` | `SetSceneLightVisibilityCommand` | Alterna `IsVisibleInEditor` do emissor livre | Sim |
| 23 | `remove_scene_light` | `RemoveSceneLightCommand` | Remove emissor livre do cenário | Sim |
| 24 | `set_scene_object_label` | `SetSceneObjectLabelCommand` | Define ou limpa rótulo amigável (`<= 80` chars) de um objeto | Sim |

> **Nota:** `SetVisualProfileCommand` (`set_visual_profile`) já existente do M0/M1 permanece fora da pilha `UndoRedoHistory<SceneDocument>` do cenário, pois a preferência visual pertence ao `ProjectDocument`.

---

## 2. Interfaces em `RpgForge.Application.Abstractions`

### 2.1 Extensões retrocompatíveis em `IAssetCatalog`

```csharp
IReadOnlyList<AssetDefinition> GetSceneAssets(
    SceneStructuralSlot? slot = null,
    IReadOnlyCollection<string>? settingTags = null,
    string? query = null,
    Func<string, string>? labelResolver = null);

IReadOnlyList<AssetDefinition> GetCreatures(
    IReadOnlyCollection<string>? settingTags = null,
    string? query = null,
    Func<string, string>? labelResolver = null);

string? ResolveThumbnailPath(string assetId);
```

### 2.2 Persistência e Serviços de Cenários

```csharp
public sealed record SceneListResult(
    IReadOnlyList<SceneDocument> Scenes,
    IReadOnlyList<AppWarning> Warnings);

public interface ISceneRepository
{
    Task<Result<SceneListResult>> ListAsync(string projectDirectory, CancellationToken cancellationToken = default);
    Task<Result<SceneDocument>> LoadAsync(string projectDirectory, Guid sceneId, CancellationToken cancellationToken = default);
    Task<Result> SaveAsync(string projectDirectory, SceneDocument document, CancellationToken cancellationToken = default);
    Task<Result> DeleteAsync(string projectDirectory, Guid sceneId, CancellationToken cancellationToken = default);
}

public interface ISceneGalleryService
{
    IReadOnlyList<SceneSummary> CurrentSummaries { get; }
    IReadOnlyList<AppWarning> ActiveWarnings { get; }
    bool IsBusy { get; }

    Task<Result<IReadOnlyList<SceneSummary>>> RefreshAsync(CancellationToken cancellationToken = default);
    IReadOnlyList<SceneSummary> Filter(string? query);
    Task<Result<SceneDocument>> CreateAsync(string rawName, SceneStarterTemplate starterTemplate, CancellationToken cancellationToken = default);
    Task<Result<SceneDocument>> OpenAsync(Guid sceneId, CancellationToken cancellationToken = default);
    Task<Result<SceneDocument>> DuplicateAsync(Guid sourceId, string copySuffixWord, CancellationToken cancellationToken = default);
    Task<Result> DeleteAsync(Guid sceneId, CancellationToken cancellationToken = default);
    void ClearWarnings();
}

public sealed record SceneEditorState(
    SceneDocument? CurrentScene,
    VisualProfile CurrentVisualProfile,
    Guid ActiveFloorId,
    bool HideUpperFloors,
    bool IsDirty,
    bool IsSaving,
    bool CanUndo,
    bool CanRedo,
    int LocalizedLightCount,
    int ShadowLightCount,
    IReadOnlyList<AppWarning> ActiveWarnings,
    AppError? LastError = null);

public interface ISceneEditorService
{
    SceneEditorState CurrentState { get; }
    event EventHandler<SceneEditorState>? StateChanged;

    void OpenScene(SceneDocument scene, ProjectDocument project, IReadOnlyList<AppWarning>? initialWarnings = null);
    Result ApplyCommand(IAppCommand command);
    void SetActiveFloor(Guid floorId);
    void SetHideUpperFloors(bool hide);
    bool Undo();
    bool Redo();
    Task<Result> SaveAsync(CancellationToken cancellationToken = default); // grava scenes/<id>.json e project.json v2 condicionalmente; falha parcial mantém pendente o que falhou e cancela saída
    void DiscardUnsavedChanges(); // reverte apenas edições não salvas sem excluir cenário recém-criado
    void ClearWarnings();
    void CloseEditor();
}
```

### 2.3 Importação Externa Segura e Favoritos

```csharp
public sealed record GltfValidationReport(
    string SourceFilePath,
    string SourceFormat,
    long TotalFileSizeBytes,
    int TriangleCount,
    int TextureCount,
    IReadOnlyList<string> ExternalRelativeResources);

public sealed record ImportModelRequest(
    string SourceFilePath,
    string Name,
    ImportedAssetClassification Classification,
    SceneStructuralSlot Slot,
    IReadOnlyList<string> SettingTags,
    float InitialScale,
    bool AlignPivotToGround,
    ImportedAssetFinishMode FinishMode);

public sealed record ImportListResult(
    IReadOnlyList<ImportedAssetDefinition> Items,
    IReadOnlyList<AppWarning> Warnings);

public interface IGltfSecurityValidator
{
    Result<GltfValidationReport> Validate(string sourceFilePath);
}

public interface IProjectImportRepository
{
    Task<Result<ImportListResult>> ListAsync(string projectDirectory, CancellationToken cancellationToken = default);
    Task<Result> SaveIndexAsync(string projectDirectory, ProjectImportsIndexDocument index, CancellationToken cancellationToken = default);
    Task<Result<ImportedAssetDefinition>> CopyValidatedModelAsync(
        string projectDirectory,
        GltfValidationReport report,
        ImportedAssetDefinition metadata,
        CancellationToken cancellationToken = default);
    Task<Result> DeleteModelFilesAsync(string projectDirectory, ImportedAssetDefinition item, CancellationToken cancellationToken = default);
    string? ResolveModelDiskPath(string projectDirectory, ImportedAssetDefinition item);
}

public interface IProjectImportService
{
    IReadOnlyList<ImportedAssetDefinition> CurrentItems { get; }
    IReadOnlyList<AppWarning> ActiveWarnings { get; }
    bool IsBusy { get; }

    Task<Result<IReadOnlyList<ImportedAssetDefinition>>> RefreshAsync(CancellationToken cancellationToken = default);
    Result<GltfValidationReport> PreValidate(string sourceFilePath);
    Task<Result<ImportedAssetDefinition>> ImportAsync(ImportModelRequest request, CancellationToken cancellationToken = default);
    Task<Result<ImportedAssetDefinition>> UpdateMetadataAsync(
        Guid importId,
        string name,
        SceneStructuralSlot slot, // compatível com Classification imutável do item importado
        IReadOnlyList<string> settingTags,
        float initialScale,
        bool alignPivotToGround,
        ImportedAssetFinishMode finishMode,
        CancellationToken cancellationToken = default);
    Task<Result> DeleteAsync(Guid importId, CancellationToken cancellationToken = default); // UI exige confirmação alertando fallback em cenários que referenciem o ativo
    void ClearWarnings();
}

public sealed record LoadFavoritesResult(
    IReadOnlySet<string> FavoriteAssetIds,
    AppWarning? Warning = null);

public interface ICatalogFavoritesStore
{
    Task<LoadFavoritesResult> GetAllAsync(CancellationToken cancellationToken = default);
    Task<Result<IReadOnlySet<string>>> ToggleAsync(string assetId, CancellationToken cancellationToken = default);
}
```

---

## 3. Novos Códigos de Erro e Aviso (`AppErrors.cs` + chaves `i18n` `pt-BR`)

### 3.1 `ErrorCode` (23 novos)

| `ErrorCode` | Chave `translations.csv` |
| :--- | :--- |
| `SceneNotFound` | `error.scene_not_found` |
| `SceneFileCorrupted` | `error.scene_file_corrupted` |
| `SceneNameEmpty` | `error.scene_name_empty` |
| `SceneNameTooLong` | `error.scene_name_too_long` |
| `InvalidSceneTransform` | `error.invalid_scene_transform` |
| `SceneFloorLimitExceeded` | `error.scene_floor_limit_exceeded` |
| `SceneCannotDeleteLastFloor` | `error.scene_cannot_delete_last_floor` |
| `SceneFloorNotFound` | `error.scene_floor_not_found` |
| `InvalidFloorHeight` | `error.invalid_floor_height` |
| `FloorNameEmpty` | `error.floor_name_empty` |
| `GroupRequiresAtLeastTwoObjects` | `error.group_requires_at_least_two` |
| `GroupRequiresSameFloor` | `error.group_requires_same_floor` |
| `SceneLightLimitExceeded` | `error.scene_light_limit_exceeded` |
| `SceneShadowLightLimitExceeded` | `error.scene_shadow_light_limit_exceeded` |
| `ImportExtensionUnsupported` | `error.import_extension_unsupported` |
| `ImportFileTooLarge` | `error.import_file_too_large` |
| `ImportTriangleLimitExceeded` | `error.import_triangle_limit_exceeded` |
| `ImportTextureLimitExceeded` | `error.import_texture_limit_exceeded` |
| `ImportTextureResolutionExceeded` | `error.import_texture_resolution_exceeded` |
| `ImportUnsafePathReference` | `error.import_unsafe_path_reference` |
| `ImportExternalResourceMissing` | `error.import_external_resource_missing` |
| `ImportModelCorrupted` | `error.import_model_corrupted` |
| `ImportedAssetNotFound` | `error.imported_asset_not_found` |

### 3.2 `WarningCode` (5 novos)

| `WarningCode` | Chave `translations.csv` |
| :--- | :--- |
| `SomeScenesCorrupted` | `warning.some_scenes_corrupted` |
| `MissingSceneAssetFallbackApplied` | `warning.missing_scene_asset_fallback` |
| `ShadowBudgetAutoDisabled` | `warning.shadow_budget_auto_disabled` |
| `CatalogFavoritesCorrupted` | `warning.catalog_favorites_corrupted` |
| `ImportedAssetsIndexCorrupted` | `warning.imported_assets_index_corrupted` |
