---
description: "Lista de tarefas ordenada por dependência para o Marco M2 — Editor de Cenários 3D, Biblioteca Multi-Ambientação e Importação Segura de Modelos glTF 2.0"
---

# Tasks: Editor de Cenários 3D, Biblioteca Multi-Ambientação e Importação Segura de Modelos (Marco M2)

**Input**: Documentos de design em `/specs/003-m2-scene-builder/`

**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md), [quickstart.md](./quickstart.md), [contracts/scene-document.schema.json](./contracts/scene-document.schema.json), [contracts/asset-pack-scene-v1.schema.json](./contracts/asset-pack-scene-v1.schema.json), [contracts/scene-commands-and-services-m2.md](./contracts/scene-commands-and-services-m2.md), [contracts/gltf-import-security-contract.md](./contracts/gltf-import-security-contract.md)

**Tests**: Testes automatizados via xUnit (`dotnet test`) são **obrigatórios** pelo Princípio VIII da [Constituição v1.0.0](../../.specify/memory/constitution.md) e por `SC-009` para toda lógica nova nas camadas puras (`Domain`, `Application`, `Infrastructure`, `Architecture`).

**Organization**: Tarefas agrupadas por história de usuário (`US1`–`US6`) em ordem de prioridade (`P1` → `P2` → `P3`) para permitir implementação, validação e entrega incremental independentes.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Pode executar em paralelo (arquivos distintos, sem dependência de tarefa incompleta)
- **[Story]**: História de usuário correspondente (`[US1]`..`[US6]`) somente nas fases de história
- Toda tarefa inclui os caminhos exatos dos arquivos alvo e as restrições literais do modelo de dados

## Path Conventions

- Núcleo puro C# (`.NET 10`): `src/RpgForge.Domain/`, `src/RpgForge.Application/`, `src/RpgForge.Infrastructure/`
- Camada visual Godot 4.8 `.NET`: `src/RpgForge.Presentation/`
- Testes xUnit: `tests/RpgForge.Domain.Tests/`, `tests/RpgForge.Application.Tests/`, `tests/RpgForge.Infrastructure.Tests/`, `tests/RpgForge.Architecture.Tests/`
- Ferramentas Blender: `tools/blender/`
- Documentação na raiz: `README.md`

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Verificação da linha de base M0/M1 na branch `003-m2-scene-builder` e extensão do validador de caminhos seguros para recursos auxiliares `.gltf`.

- [X] T001 Verificar pré-requisitos locais (`.NET 10.0.405` via `global.json`, binário real do `Godot 4.8 .NET` fora do atalho WinGet e `Blender 5.3.1`), compilar e confirmar linha de base `dotnet test RpgForge.sln` (`93/93` verde) antes das alterações do Marco M2 em `RpgForge.sln`
- [X] T002 [P] Estender validação anti-*path traversal* adicionando validação para recursos auxiliares de `.gltf` (extensões `.bin`, `.png`, `.jpg`, `.jpeg`, `.webp`), bloqueio explícito de esquemas externos (`http://`, `https://`, `file://`, `ftp://`), caminhos absolutos (`/`, `\`, `C:`), escapes `..` incluindo *URL-encoded* (`%2e%2e`, `%2f`, `%5c`) e contenção estrita em subpastas relativas seguras (`CombineAllowedResourceUnderRoot`) em `src/RpgForge.Infrastructure/Persistence/SafePathValidator.cs`

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Metadados retrocompatíveis de catálogo, entidades de domínio de cenário/importação/favoritos, códigos de erro/aviso, portas da camada `Application`, histórico genérico `UndoRedoHistory<T>`, suporte a `core-m2-scenes` no `JsonAssetCatalog`, `PsxVisualHelper` compartilhado e testes unitários de domínio que bloqueiam todas as histórias de usuário.

**⚠️ CRITICAL**: Nenhuma fase de história de usuário pode começar antes da conclusão integral desta fase.

- [X] T003 [P] Criar `SceneStructuralSlot` (14 wire values: `floor`, `wall`, `door_wall`, `window_wall`, `pillar`, `stairs`, `roof`, `ramp`, `elevation`, `furniture`, `outdoor`, `light_fixture`, `prop`, `creature`), `SceneInteractivityKind` (`None`, `Door`, `LightSource`), `SceneLightKind` (`Point`, `Spot`), `AssetFootprint` (`WidthX > 0`, `HeightY > 0`, `DepthZ > 0` finitos) e `LightEmissionDefaults` (`Kind`, `ColorHex`, `Intensity` `0.1f..8.0f`, `RangeMeters` `1.0f..40.0f`, `SpotAngleDeg` `15.0f..85.0f`, `CastShadow`, `IsDefaultOn`, `OffsetY` `0.0f..6.0f` padrão `0.8f`) em `src/RpgForge.Domain/Assets/SceneAssetMetadata.cs` e adicionar campos opcionais retrocompatíveis (`ThumbnailRelativePath`, `Footprint`, `Interactivity`, `DefaultLight`) em `src/RpgForge.Domain/Assets/AssetPackManifest.cs`
- [X] T004 [P] Expandir `ErrorCode` com os `23` novos códigos do M2 (`SceneNotFound`, `SceneFileCorrupted`, `SceneNameEmpty`, `SceneNameTooLong`, `InvalidSceneTransform`, `SceneFloorLimitExceeded`, `SceneCannotDeleteLastFloor`, `SceneFloorNotFound`, `InvalidFloorHeight`, `FloorNameEmpty`, `GroupRequiresAtLeastTwoObjects`, `GroupRequiresSameFloor`, `SceneLightLimitExceeded`, `SceneShadowLightLimitExceeded`, `ImportExtensionUnsupported`, `ImportFileTooLarge`, `ImportTriangleLimitExceeded`, `ImportTextureLimitExceeded`, `ImportTextureResolutionExceeded`, `ImportUnsafePathReference`, `ImportExternalResourceMissing`, `ImportModelCorrupted`, `ImportedAssetNotFound`) e `WarningCode` com os `5` novos avisos (`SomeScenesCorrupted`, `MissingSceneAssetFallbackApplied`, `ShadowBudgetAutoDisabled`, `CatalogFavoritesCorrupted`, `ImportedAssetsIndexCorrupted`) em `src/RpgForge.Domain/Common/AppErrors.cs`
- [X] T005 [P] Criar value objects e entidades base de cenário: `Vec3Value` (`X`/`Y`/`Z` finitos), `BasePlaneConfig` (`BasePlaneSize`: `Small20 = 20`, `Medium30 = 30` padrão, `Large50 = 50`; `BasePlaneSurface`: `Grass`, `DirtStone`, `UrbanAsphalt`, `NeutralGrid`; `SceneStarterTemplate`: `OpenTerrain`, `CleanIndoorBase`), `FloorDefinition` (`Id != Guid.Empty`, `Index` `0..9`, `Name` `Trim()` `1..40` chars senão `FloorNameEmpty`, `HeightMeters` `2.0f..6.0f` padrão `3.0f` senão `InvalidFloorHeight`, cálculo de elevação acumulada) e `AtmosphereConfig` (`AtmospherePreset`: `Day`, `Dusk`, `Night`, `DarkInterior`, presets curados `FromPreset`, `AmbientEnergy` `0.0f..2.0f`, `SunEnergy` `0.0f..4.0f`, `SunPitchDeg` `-85.0f..-5.0f`, `SunYawDeg` `[0,360)`, `FogDensity` `0.0f..0.1f`) em `src/RpgForge.Domain/Scenes/Vec3Value.cs`, `src/RpgForge.Domain/Scenes/BasePlaneConfig.cs`, `src/RpgForge.Domain/Scenes/FloorDefinition.cs` e `src/RpgForge.Domain/Scenes/AtmosphereConfig.cs`
- [X] T006 [P] Criar `SceneTransform` (`Position.X`/`Z` em `[-100.0f, 100.0f]` m, `Position.Y` em `[-2.0f, 20.0f]` m relativo ao pavimento, `RotationYDeg` normalizado em `[0, 360)`, `Scale` em `[0.25f, 4.0f]` senão `InvalidSceneTransform`), `LightEmissionConfig` (`Kind`, `ColorHex`, `Intensity` `0.1f..8.0f`, `RangeMeters` `1.0f..40.0f`, `SpotAngleDeg` `15.0f..85.0f`, `CastShadow`, `IsDefaultOn`), `ObjectInteractiveState` (`DefaultDoorOpen`, `DefaultLightOn`) e `SceneLightingBudget` (`MaxLocalizedLights = 32`, `MaxShadowCastingLights = 8`, contabilizando o total posicionado de luminárias físicas + emissores livres independentemente de `IsDefaultOn`) em `src/RpgForge.Domain/Scenes/SceneTransform.cs` e `src/RpgForge.Domain/Scenes/SceneLightingConfig.cs`
- [X] T007 Criar `SceneAssetSource` (`InternalCatalog`, `ProjectImport`), `SceneObject` (`Id != Guid.Empty`, `AssetId` `1..120`, `Label? <= 80`, `FloorId` válido, `GroupId?` no mesmo `FloorId`, `Transform`, `IsVisibleInEditor`, `InteractiveState?`, `LightEmission?`), `SceneObjectGroup` (`Name` `1..60`, `FloorId`, `IsVisibleInEditor`, estritamente plano 1 nível sem aninhamento, `>= 2` membros no mesmo pavimento), `SceneLight` (`Label` `1..60`, `FloorId`, `Position` em `[-100,100]`/`[-2,20]`, `PitchDeg` `-90..90`, `YawDeg` `[0,360)`, `Emission`, `IsVisibleInEditor`) e `SceneDocument` (`CurrentSchemaVersion = 1`, `Name` `Trim()` `1..80` chars senão `SceneNameEmpty`/`SceneNameTooLong`, `UpdatedAtUtc >= CreatedAtUtc`, `1..10` pavimentos, orçamento `32/8`, `SceneSummary`, helper de sufixo determinístico de cópia `<= 80` chars) em `src/RpgForge.Domain/Scenes/SceneObject.cs` e `src/RpgForge.Domain/Scenes/SceneDocument.cs`
- [X] T008 [P] Criar `ImportedAssetClassification` (`SceneStaticObject`, `ReadyCreature`), `ImportedAssetFinishMode` (`KeepOriginal`, `ApplyPsxModernized`), `ImportedAssetDefinition` (`Id != Guid.Empty`, `Name` `1..80`, `Classification`, `Slot` compatível, `SettingTags >= 1` único `^[a-z0-9_-]+$`, `ModelRelativePath` `5..240`, `InitialScale` `0.1f..10.0f` padrão `1.0f`, `AlignPivotToGround` padrão `true`, `FinishMode` padrão `ApplyPsxModernized`, `TriangleCount` `0..50000`, `TextureCount` `0..16`, `FileSizeBytes` `1..26214400`, `SourceFormat` `"glb"`|`"gltf"`), `ProjectImportsIndexDocument` (`CurrentSchemaVersion = 1`) e `CatalogFavoritesDocument` (`CurrentSchemaVersion = 1`, armazenando apenas IDs da biblioteca interna sem duplicatas) em `src/RpgForge.Domain/Scenes/ImportedAssetDefinition.cs` e `src/RpgForge.Domain/Scenes/CatalogFavoritesDocument.cs`
- [X] T009 Criar histórico genérico `UndoRedoHistory<TSnapshot>` (`DefaultMaxSteps = 100`, mantendo `UndoRedoCommandHistory.cs` do M1 intacto) em `src/RpgForge.Application/Commands/UndoRedoHistory.cs` e expandir `src/RpgForge.Application/Abstractions/Ports.cs` com `ISceneRepository`, `ISceneGalleryService`, `ISceneEditorService`, `IProjectImportRepository`, `IProjectImportService`, `IGltfSecurityValidator`, `ICatalogFavoritesStore` e extensões retrocompatíveis em `IAssetCatalog` (`GetSceneAssets`, `GetCreatures`, `ResolveThumbnailPath`)
- [X] T010 Estender `JsonAssetCatalog` para ler campos opcionais de `pack.json` v1 (`thumbnailRelativePath` validado via `SafePathValidator.IsSafeRelativeTexturePath`, `footprint`, `interactivity`, `defaultLight` com `offsetY` `0.0..6.0`), validar slots de `SceneStructure`/`SceneProp`/`Creature`, implementar `GetSceneAssets`, `GetCreatures`, `ResolveThumbnailPath` e preservar 100% de compatibilidade com `core-m0` v2.0.0 em `src/RpgForge.Infrastructure/Assets/JsonAssetCatalog.cs`
- [X] T011 [P] Extrair `PsxVisualHelper` (aplicação compartilhada de `Clean`/`PsxSoft`/`PsxClassic` em `(SubViewportContainer, ColorRect)` e conversão de materiais para `psx_surface.gdshader` com `filter_nearest`) em `src/RpgForge.Presentation/scripts/Viewport/PsxVisualHelper.cs` e delegar `src/RpgForge.Presentation/scripts/Viewport/VisualProfileApplier.cs` a ele preservando a assinatura pública M1
- [X] T012 Adicionar `"imports"` em `ReservedSubfolders` preservando `project.json` em `schemaVersion: 2` (compatibilidade total M0/M1 e aviso `ProjectSubfoldersReadOnly` em pastas somente leitura) em `src/RpgForge.Infrastructure/Persistence/JsonProjectRepository.cs`
- [X] T013 Escrever testes unitários fundacionais cobrindo `Vec3Value`, `BasePlaneConfig`, `FloorDefinition` (elevação acumulada, `1..10`), `AtmosphereConfig` (`4` presets), `SceneTransform` (`[-100,100]`/`[-2,20]`/`0.25..4.0`), `SceneLightingBudget` (`32/8` independente de `IsDefaultOn`), `SceneObjectGroup` (plano, mesmo pavimento, auto-dissolução `< 2`), `SceneDocument`/`SceneSummary`/sufixos, `ImportedAssetDefinition`, `CatalogFavoritesDocument` e novas regras de `SafePathValidator` em `tests/RpgForge.Domain.Tests/SceneDomainM2Tests.cs` e `tests/RpgForge.Infrastructure.Tests/SafePathValidatorTests.cs`

**Checkpoint**: Fundação M2 (domínio, contratos, catálogo estendido, `PsxVisualHelper` e testes de domínio) pronta — todas as histórias de usuário podem iniciar.

---

## Phase 3: User Story 1 - Expandir a Central do Projeto e Gerenciar Cenários Locais Limpos (Priority: P1) 🎯 MVP

**Goal**: Evoluir a tela de projeto aberto para a Central do Projeto com navegação direta entre `Personagens` (M1 100% intacto) e `Cenários`, permitindo listar, buscar, criar (`Terreno Aberto` ou `Base Interna Limpa`), abrir, duplicar e excluir cenários limpos com gravação imediata, compatibilidade M0/M1 e isolamento de falhas por arquivo.

**Independent Test**: Abrir um projeto vazio e projetos legados dos Marcos M0 e M1 confirmando personagens preservados e aba `Cenários` em estado vazio amigável `pt-BR`; criar cenários com `Terreno Aberto` e `Base Interna Limpa`, buscar por nome, duplicar com sufixo `(Cópia)`/`(Cópia 2)`, excluir com confirmação (`Esc` cancelando), corromper um arquivo isolado em `scenes/` confirmando `SomeScenesCorrupted` sem bloquear cenários válidos e validar confirmação Salvar/Descartar/Cancelar ao sair do editor.

### Tests for User Story 1

- [X] T014 [P] [US1] Escrever testes de `JsonSceneRepository` (`scenes/<id>.json` via `AtomicFileWriter` + `.bak`, validação estrita de `schemaVersion: 1` e `additionalProperties: false`, isolamento de arquivos corrompidos emitindo `SomeScenesCorrupted` sem alterar arquivos problemáticos, abertura limpa de projetos M0/M1 sem pasta `scenes/`, e benchmark automatizado validando carga/listagem de `10` cenários e desserialização de um cenário com `500` objetos modulares em `< 3 s`) em `tests/RpgForge.Infrastructure.Tests/JsonSceneRepositoryTests.cs`
- [X] T015 [P] [US1] Escrever testes de `SceneGalleryService` (ordenação `UpdatedAtUtc` decrescente + desempate alfabético, busca por nome *case-insensitive*, criação com `OpenTerrain` e `CleanIndoorBase` [`3×3` `core.m2.floor.stone_slab` + fallback seguro quando ausente], nome vazio/longo `SceneNameEmpty`/`SceneNameTooLong`, duplicação determinística `(Cópia)`/`(Cópia 2)` máx. `80` chars, exclusão e falha `SaveFailedPermission` em pasta somente leitura) em `tests/RpgForge.Application.Tests/SceneGalleryServiceTests.cs`

### Implementation for User Story 1

- [X] T016 [US1] Implementar `JsonSceneRepository` (`ListAsync`, `LoadAsync`, `SaveAsync`, `DeleteAsync` em `scenes/<id:D>.json` com `AtomicFileWriter` + `.bak`, validação estrita conforme `contracts/scene-document.schema.json` e isolamento `SomeScenesCorrupted`) em `src/RpgForge.Infrastructure/Persistence/JsonSceneRepository.cs`
- [X] T017 [US1] Implementar `SceneGalleryService` (listagem/ordenação `UpdatedAtUtc` desc + alfabético, busca por nome, criação imediata com `OpenTerrain` [`30×30 m`, `Grass`, `Day`] ou `CleanIndoorBase` [`30×30 m`, `NeutralGrid`, `DarkInterior`, bloco `3×3` de `core.m2.floor.stone_slab` em `(-2,0,-2)..(+2,0,+2)` com fallback limpo se ausente], duplicação independente com sufixo determinístico `<= 80` chars e exclusão imediata) em `src/RpgForge.Application/Services/SceneGalleryService.cs`
- [X] T018 [P] [US1] Adicionar chaves `i18n` (`pt-BR`) da Central do Projeto (abas `Personagens`, `Cenários`, `Criaturas & Importados`), galeria de cenários, diálogo **Novo Cenário**, confirmação de exclusão e todos os `+23` `ErrorCode` e `+5` `WarningCode` em `src/RpgForge.Presentation/localization/translations.csv` e atualizar `src/RpgForge.Presentation/scripts/Localization/ErrorMessageMapper.cs`
- [X] T019 [US1] Evoluir `ProjectGalleryScreen.tscn` e `ProjectGalleryController.cs` para Central do Projeto em 3 abas preservando integralmente a aba `Personagens` (M1) e criar `SceneGallerySection.cs` (busca, cartões leves com nome/objetos/pavimentos/atualização, estado vazio `pt-BR`, diálogo **Novo Cenário** com escolha `Terreno Aberto`/`Base Interna Limpa`, ações Abrir/Duplicar/Excluir com confirmação cancelável por `Esc`, bloqueio `IsBusy` e banner de avisos `SomeScenesCorrupted`) em `src/RpgForge.Presentation/scenes/ProjectGalleryScreen.tscn`, `src/RpgForge.Presentation/scripts/Gallery/ProjectGalleryController.cs` e `src/RpgForge.Presentation/scripts/Gallery/SceneGallerySection.cs`
- [X] T020 [US1] Atualizar composição em `AppBootstrap.cs` (`ISceneRepository`, `ISceneGalleryService`) e roteamento `HomeScreen ↔ ProjectGalleryScreen (Hub) ↔ CharacterEditorScreen` em `Main.tscn` e `MainController.cs` (mantendo o MVP da Phase 3 compilando de forma independente; o acoplamento de `SceneOpenRequested` ao `SceneEditorScreen` e seu diálogo Salvar/Descartar/Cancelar ocorrem em `T026`) em `src/RpgForge.Presentation/scripts/AppBootstrap.cs`, `src/RpgForge.Presentation/scenes/Main.tscn` e `src/RpgForge.Presentation/scripts/MainController.cs`

**Checkpoint**: User Story 1 completa — Central do Projeto expandida, compatibilidade M0/M1 e gerenciamento de cenários locais limpos operáveis e testáveis independentemente (incremento MVP).

---

## Phase 4: User Story 2 - Construir e Manipular Cenários 3D Modulares com Posicionamento Híbrido e Desfazer/Refazer (Priority: P1)

**Goal**: Entregar o núcleo interativo do Editor de Cenários 3D com plano-base configurável (`20`/`30`/`50 m` e `4` superfícies), encaixe em grade configurável + modo livre instantâneo, manipulação direta no plano + atalhos + Inspetor numérico, seleção única/múltipla, grupos planos, lista **Itens do Pavimento** + **"Mostrar todos ocultos"** (`Alt+H`), interatividade padrão de portas/luminárias e `24` comandos `$type` com `Undo/Redo` (`100` passos) e salvamento explícito condicional.

**Independent Test**: Abrir um cenário no editor, alterar plano-base (`20`/`30`/`50 m` e `4` superfícies), inserir peças com grade (`1,0 m`/`90°`), alternar modo livre (`G`), arrastar no plano (consolidado em 1 passo de Undo), rotacionar (`,`/`.`), elevar (`PageUp`/`PageDown`), ajustar valores no Inspetor (`Scale 0,25–4,0`), agrupar/desagrupar (`Ctrl+G`/`Ctrl+Shift+G`), ocultar (`H`) e reexibir via **Itens do Pavimento** ou `Alt+H`, alternar estado padrão de porta/luminária, executar `>= 50` passos de `Ctrl+Z`/`Ctrl+Y` e confirmar salvamento explícito e recuperação de falha parcial.

### Tests for User Story 2

- [X] T021 [P] [US2] Escrever testes dos `24` comandos `$type` (serialização/desserialização polimórfica `System.Text.Json`, execução de todos os comandos de objeto/transformação/grupo/interatividade/plano-base), grupos estritamente planos (unificação no mesmo pavimento, `GroupRequiresAtLeastTwoObjects`, `GroupRequiresSameFloor`, auto-dissolução `< 2`), `UndoRedoHistory<SceneDocument>` (`>= 50` passos consecutivos + sincronização exata de `IsDirty`), `VisualProfile` fora do Undo/Redo e recuperação de falha parcial em `SaveAsync` (`scenes/<id>.json` vs. `project.json` v2) em `tests/RpgForge.Application.Tests/SceneCommandsAndUndoRedoTests.cs` e `tests/RpgForge.Application.Tests/SceneEditorServiceTests.cs`

### Implementation for User Story 2

- [X] T022 [US2] Implementar os `24` comandos serializáveis `$type` (`rename_scene`, `set_base_plane`, `place_scene_object`, `transform_scene_objects`, `duplicate_scene_objects`, `remove_scene_objects`, `set_scene_objects_visibility`, `set_scene_object_interactive_state`, `set_scene_object_light_emission`, `group_scene_objects`, `ungroup_scene_objects`, `move_scene_items_to_floor`, `add_scene_floor`, `rename_scene_floor`, `set_scene_floor_height`, `remove_scene_floor`, `apply_atmosphere_preset`, `update_atmosphere_settings`, `add_scene_light`, `update_scene_light`, `move_scene_light`, `set_scene_light_visibility`, `remove_scene_light`, `set_scene_object_label`) em `src/RpgForge.Application/Commands/SceneCommands.cs` e registrá-los em `src/RpgForge.Application/Commands/IAppCommand.cs`
- [X] T023 [US2] Implementar `SceneEditorService` (execução dos `24` comandos, `UndoRedoHistory<SceneDocument>` cap `100`, `SetVisualProfileCommand` fora da pilha de Undo/Redo porém dentro de `IsDirty`/`DiscardUnsavedChanges`, gravação condicional em `SaveAsync` com checkpoints independentes `_lastSavedScene`/`_lastSavedVisualProfile` em falha parcial, validação `SceneNameEmpty`, controle de orçamento `32/8` luzes com *downgrade* `ShadowBudgetAutoDisabled` vs. bloqueio `SceneShadowLightLimitExceeded`/`SceneLightLimitExceeded` e registro no `AppBootstrap.cs`) em `src/RpgForge.Application/Services/SceneEditorService.cs` e `src/RpgForge.Presentation/scripts/AppBootstrap.cs`
- [X] T024 [US2] Implementar `SceneAssetLoader` (carregamento com cache de `PackedScene` interno via `ResourceLoader` compartilhando `Mesh`/`ShaderMaterial` para sustentar `~500` objetos, pré-visualização de rotação `85°` no sub-nó `DoorPivot` para portas abertas e marcador de fallback `MissingAssetMarker` `1×1×1 m` selecionável em alto contraste emitindo `MissingSceneAssetFallbackApplied`) em `src/RpgForge.Presentation/scripts/SceneBuilder/SceneAssetLoader.cs`
- [X] T025 [US2] Implementar núcleo do `SceneViewportStage` (plano-base configurável `20`/`30`/`50 m` com `4` superfícies `Grass`/`DirtStone`/`UrbanAsphalt`/`NeutralGrid` sob `psx_surface.gdshader`, grade visual configurável, *ghost* de posicionamento com encaixe híbrido `0,25/0,5/1,0/2,0 m` padrão `1,0 m` e `15°/45°/90°` padrão `90°` + modo livre, seleção única e múltipla [`Shift+Clique`] com destaque wireframe leve, arraste direto no plano `(X, Z)` consolidado em 1 `TransformSceneObjectsCommand` ao soltar, e prévia visual de portas/luminárias) em `src/RpgForge.Presentation/scripts/SceneBuilder/SceneViewportStage.cs`
- [X] T026 [US2] Criar cena `SceneEditorScreen.tscn` e controlador `SceneEditorController.cs` (barra superior com Voltar, `Nome` do cenário, Salvar `Ctrl+S`, `Undo` `Ctrl+Z`, `Redo` `Ctrl+Y`, encaixe em grade `G` e passos de posição/ângulo, indicador de pendências e bloqueio `IsSaving`; painel Inspetor numérico `X/Y/Z` [`-100..100`/`-2..20`], `RotY` [`0..360`], `Scale` [`0,25..4,0`], rótulo, interatividade porta/luz, ações Duplicar `Ctrl+D`, Agrupar `Ctrl+G`, Desagrupar `Ctrl+Shift+G`, Ocultar `H`, Remover `Delete`; seção **Itens do Pavimento** com toggle individual de visibilidade e botão/atalho `Alt+H` **"Mostrar todos ocultos"**; precedência estrita `IsTextInputFocused()` sobre `LineEdit`/`TextEdit`/`CodeEdit`/`SpinBox`, consolidação em perda de foco/`Enter` e *flush* imediato em `Ctrl+S`/Salvar) e conectar `SceneEditorScreen` em `Main.tscn` e `MainController.cs` (roteamento `SceneOpenRequested`, diálogo Salvar/Descartar/Cancelar com `Esc`, *flush* pré-salvamento, preservação do cenário recém-criado ao **Descartar** e cancelamento da navegação em erro/bloqueio) em `src/RpgForge.Presentation/scenes/SceneEditorScreen.tscn`, `src/RpgForge.Presentation/scripts/SceneBuilder/SceneEditorController.cs`, `src/RpgForge.Presentation/scenes/Main.tscn` e `src/RpgForge.Presentation/scripts/MainController.cs`
- [X] T027 [P] [US2] Adicionar chaves `i18n` (`pt-BR`) do Editor de Cenários 3D, plano-base, grade/livre, Inspetor numérico, grupos, **Itens do Pavimento**, **"Mostrar todos ocultos"** e interatividade em `src/RpgForge.Presentation/localization/translations.csv`

**Checkpoint**: User Story 2 completa — montagem modular 3D, posicionamento híbrido, manipulação completa, grupos planos, interatividade inicial e Undo/Redo integrados e testáveis independentemente.

---

## Phase 5: User Story 3 - Organizar Múltiplos Pavimentos, Iluminação Atmosférica, Câmera Dupla e Perfis PSX (Priority: P1)

**Goal**: Habilitar camadas discretas de pavimento (`1..10` andares, altura `2,0–6,0 m`, filtro rápido ocultando andares superiores sem clique acidental), atmosfera e iluminação dinâmica (`4` presets, luz global, neblina e emissores livres/luminárias sob orçamento unificado `32/8`), alternância em tempo real da câmera dupla (`Superior/Isométrica` ↔ `Livre 3D`) e alternância dos `3` perfis PSX modernizados.

**Independent Test**: Criar `1º Andar` e `2º Andar`, alterar altura para `4,0 m` verificando elevação acumulada, ativar filtro rápido de pavimento garantindo que objetos superiores não recebam cliques, excluir um andar populado com confirmação e desfazer via `Ctrl+Z`, testar os `4` presets atmosféricos + luz global + neblina, validar o orçamento `32/8` com luminárias físicas e luzes livres `Point`/`Spot`, alternar câmera Superior/Isométrica ↔ Livre 3D (`C`) com reenquadramento (`R`) e alternar `Limpo`/`PSX Suave`/`PSX Clássico`.

### Tests for User Story 3

- [X] T028 [P] [US3] Adicionar testes automatizados de pavimentos (criação até `10`, erro `SceneFloorLimitExceeded`, bloqueio `SceneCannotDeleteLastFloor`, renomeação, ajuste de altura `2,0..6,0 m`, exclusão de pavimento com objetos/grupos/luzes e restauração integral via `Undo`), atmosfera (`4` presets + customização) e orçamento unificado `32/8` de luzes (luminárias físicas com `ShadowBudgetAutoDisabled` + emissores livres `Point`/`Spot` + bloqueio `SceneShadowLightLimitExceeded`/`SceneLightLimitExceeded`) em `tests/RpgForge.Application.Tests/SceneCommandsAndUndoRedoTests.cs`

### Implementation for User Story 3

- [X] T029 [P] [US3] Implementar `SceneCameraController` com alternância instantânea (`C` ou botão) entre **Câmera Superior / Isométrica** (pitch `45°–85°` padrão `58°`, distância `6–65 m`, pan RMB/MMB/`WASD`, yaw `Q/E`/Shift+RMB, zoom roda, foco na elevação do pavimento ativo) e **Câmera Livre 3D** (olhar RMB yaw/pitch `-80°..+80°`, movimento `WASD`, vertical `Q/E`, aceleração `Shift`, zoom roda), preservação do ponto-alvo na troca e reenquadramento (`R` ou botão) respeitando `IsTextInputFocused()` em `src/RpgForge.Presentation/scripts/Viewport/SceneCameraController.cs`
- [X] T030 [US3] Estender `SceneViewportStage.cs` para posicionar objetos/luzes na elevação acumulada de cada pavimento, ocultar visualmente e desabilitar `CollisionShape3D` de andares acima do pavimento ativo quando `HideUpperFloors` estiver ligado, aplicar `WorldEnvironment` + `DirectionalLight3D` + neblina dos `4` presets/customizações, instanciar `OmniLight3D`/`SpotLight3D` unificados (em luminárias físicas resolvendo `OffsetY` via catálogo `AssetDefinition.DefaultLight?.OffsetY ?? 0.8f`, sem duplicar o campo em `LightEmissionConfig`, e em emissores livres `SceneLight` com marcador selecionável) e integrar `PsxVisualHelper` para `Limpo`, `PSX Suave` e `PSX Clássico` em `src/RpgForge.Presentation/scripts/SceneBuilder/SceneViewportStage.cs`
- [X] T031 [US3] Integrar em `SceneEditorScreen.tscn` e `SceneEditorController.cs` o painel de **Pavimentos** (criar, renomear, altura `2,0–6,0 m`, excluir com diálogo de confirmação informando quantidade de itens removidos, seletor de pavimento ativo, toggle rápido "Até pavimento ativo / Todos"), o painel de **Atmosfera & Iluminação** (`4` presets, controles de luz global/neblina, inserção de emissor livre `Point`/`Spot`, contador ao vivo `X/32 luzes · Y/8 sombras`), botão de câmera dupla (`C`)/reenquadrar (`R`) e seletor de perfil visual PSX em `src/RpgForge.Presentation/scenes/SceneEditorScreen.tscn` e `src/RpgForge.Presentation/scripts/SceneBuilder/SceneEditorController.cs`
- [X] T032 [P] [US3] Adicionar chaves `i18n` (`pt-BR`) de pavimentos, confirmação de exclusão de pavimento, presets atmosféricos (`Dia`, `Entardecer / Crepúsculo`, `Noite`, `Interior Sombrio`), emissores `Point`/`Spot`, indicador de orçamento `32/8` e câmera dupla em `src/RpgForge.Presentation/localization/translations.csv`

**Checkpoint**: User Story 3 completa — cenários verticais multi-andar, iluminação atmosférica com orçamento controlado, câmera dupla e perfis PSX prontos e testáveis.

---

## Phase 6: User Story 4 - Explorar a Biblioteca Multi-Ambientação de Cenários e Catálogo de Criaturas Prontas (Priority: P2)

**Goal**: Entregar o pacote curado `core-m2-scenes` (`96` peças de cenário = `32` por eixo × `3` eixos + `8` criaturas prontas = `104` ativos normalizados com `104` miniaturas 2D `128×128` pré-geradas), navegador de catálogo com revelação progressiva, filtros combináveis (`OU` tags + `E` categoria/busca/favoritos), favoritos globais persistidos e pré-visualização 3D interativa somente inspeção das criaturas prontas.

**Independent Test**: Confirmar no navegador do editor e na aba `Criaturas & Importados` a presença de `96` peças de cenário + `8` criaturas prontas nos 3 eixos com miniaturas 2D `128×128`, misturar peças dos 3 temas na mesma cena validando escala `1u = 1m` e pivôs na base, testar filtros por categoria/múltiplas tags/busca/favoritos (reabrindo o app para conferir persistência dos favoritos) e inspecionar criaturas no diálogo 3D orbital confirmando que não entram em cenários limpos.

### Tests for User Story 4

- [X] T033 [P] [US4] Escrever testes de contrato de `core-m2-scenes` (descoberta multi-pack junto com `core-m0` sem colisão de IDs, exatamente `96` peças de cenário [`32` Urbano/Horror-Paranormal + `32` Fantasia Medieval + `32` Sci-Fi/Cyberpunk nos 13 slots estruturais] + `8` criaturas prontas = `104` ativos, todos os `104` `.glb` e `104` thumbnails `.png` `128×128` existentes no disco, `offsetY` em todas as luminárias, metadados `license`/`author`, busca e filtros `OU` tags + `E` slot/texto; nota TDD: compila antes e passa no `dotnet test` após `T035`) e testes de `JsonCatalogFavoritesStore` (escrita atômica, toggle persistido apenas para IDs internos, recuperação `CatalogFavoritesCorrupted`) em `tests/RpgForge.Infrastructure.Tests/CoreM2SceneAssetPackTests.cs` e `tests/RpgForge.Infrastructure.Tests/JsonCatalogFavoritesStoreTests.cs`

### Implementation for User Story 4

- [X] T034 [US4] Criar gerador Python reproduzível `tools/blender/generate_m2_scene_assets.py` (Blender 5.3.1 headless) gerando `src/RpgForge.Presentation/assets/packs/core-m2-scenes/` (`pack.json` v1.0.0 `CC0-1.0`, `96` peças de cenário `.glb` [`32` por eixo: `3 floor` incluindo `core.m2.floor.stone_slab`, `3 wall`, `2 door_wall` com sub-nó `DoorPivot`, `2 window_wall`, `2 pillar`, `1 stairs`, `2 roof`, `1 ramp`, `2 elevation`, `5 furniture`, `3 outdoor`, `3 light_fixture` com `defaultLight` + `offsetY`, `3 prop`], `8` criaturas `.glb` [`3` Urbano/Horror + `3` Fantasia + `2` Sci-Fi], escala `1u = 1m`, pivô `min_y = 0`, `<= 800` tris/cenário, `<= 1.200` tris/criatura, texturas pixel-art `64×64` e `104` miniaturas 2D `128×128` PNG via rasterizador isométrico determinístico em software)
- [X] T035 [US4] Executar geração headless Blender 5.3.1 (`generate_m2_scene_assets.py`) e importação headless Godot 4.8 (`--headless --import` sem `--quit`), validando todos os `104` `.glb`, `104` miniaturas `128×128` PNG, normalização `min_y = 0`, limites de triângulos em `src/RpgForge.Presentation/assets/packs/core-m2-scenes/` e execução verde de `CoreM2SceneAssetPackTests` (`T033`)
- [X] T036 [P] [US4] Implementar `JsonCatalogFavoritesStore` (`%LOCALAPPDATA%\RpgForge\catalog-favorites.json`, `schemaVersion: 1`, escrita atômica + `.bak`, backup/recuperação `CatalogFavoritesCorrupted`, restrito a IDs internos do catálogo) em `src/RpgForge.Infrastructure/Persistence/JsonCatalogFavoritesStore.cs` e registrar em `src/RpgForge.Presentation/scripts/AppBootstrap.cs`
- [X] T037 [US4] Implementar navegador de catálogo com *progressive disclosure* em `SceneEditorScreen.tscn` e `SceneEditorController.cs` (filtro por categoria estrutural, tags múltiplas de ambientação em `OU`, busca textual, toggle `"Favoritos"` + botão estrela em ativos internos, filtro `"Importados do Projeto"`, grade de cartões com miniatura 2D `128×128` pré-gerada via `ResourceLoader` para ativos internos e atalho `"Inspecionar Criaturas"`) em `src/RpgForge.Presentation/scenes/SceneEditorScreen.tscn` e `src/RpgForge.Presentation/scripts/SceneBuilder/SceneEditorController.cs`
- [X] T038 [US4] Criar `CreaturePreviewDialog.tscn` e `CreaturePreviewDialogController.cs` (`SubViewport` orbital reutilizando `OrbitCameraController` + `PsxVisualHelper`, referência visual de escala `1 m`, metadados de nome/tags/dimensões/licença/autor, seletor dos `3` perfis PSX, estritamente somente inspeção sem inserção em cenários limpos, cancelável com `Esc`) em `src/RpgForge.Presentation/scenes/CreaturePreviewDialog.tscn` e `src/RpgForge.Presentation/scripts/Gallery/CreaturePreviewDialogController.cs`
- [X] T039 [US4] Implementar `CreaturesAndImportsSection.cs` na 3ª aba da Central do Projeto (`Criaturas & Importados`) listando as `8` criaturas prontas internas com miniaturas `128×128`, busca/tags/favoritos e botão `"Inspecionar 3D"` conectado ao `CreaturePreviewDialog` em `src/RpgForge.Presentation/scripts/Gallery/CreaturesAndImportsSection.cs` e `src/RpgForge.Presentation/scripts/Gallery/ProjectGalleryController.cs`
- [X] T040 [P] [US4] Adicionar chaves `i18n` (`pt-BR`) dos `104` ativos de `core-m2-scenes`, categorias estruturais, tags de ambientação, favoritos e diálogo de prévia 3D de criaturas em `src/RpgForge.Presentation/localization/translations.csv`

**Checkpoint**: User Story 4 completa — biblioteca multi-ambientação de `96` peças + `8` criaturas com miniaturas `128×128`, favoritos globais e prévia 3D somente inspeção entregues.

---

## Phase 7: User Story 5 - Importar Modelos 3D Externos (`glTF 2.0`) com Validação Segura e Fallback (Priority: P2)

**Goal**: Habilitar importação segura de `.glb` (preferencial) e `.gltf` validados integralmente em C# puro antes da instanciação, com cópia isolada e rollback no projeto, configuração inicial/edição de metadados (`Classification` imutável pós-importação), alinhamento automático de pivô à base/chão, acabamento visual original vs. PSX modernizado e marcador seguro de fallback quando um modelo importado for removido posteriormente.

**Independent Test**: Importar `.glb` válido como `Objeto Estático de Cenário` (colocar e salvar em um cenário) e `.gltf` válido com textura relativa como `Miniatura / Criatura Pronta` (inspecionar na prévia 3D); validar recusa clara sem travar nem deixar resíduos para todos os vetores inválidos (extensão, corrupção, `> 25 MB`, `> 50.000` tris, `> 16` imagens ou `> 16` texturas, `> 2048×2048` px, URIs `../`/`%2e%2e`/absoluta/`https://` e recurso auxiliar ausente); apagar manualmente um modelo importado em `imports/models/<id>/` e reabrir o cenário verificando `MissingAssetMarker` e aviso claro.

### Tests for User Story 5

- [X] T041 [P] [US5] Escrever testes de segurança de `GltfSecurityValidator` cobrindo `.glb` e `.gltf` válidos (incluindo subpasta relativa `textures/albedo.png` e `bufferView` em `.bin` externo validado) e todos os vetores de recusa (`ImportExtensionUnsupported`, `ImportModelCorrupted`, `ImportFileTooLarge` `> 25 MB` individual e agregado, `ImportTriangleLimitExceeded` `> 50.000` em `TRIANGLES`/`TRIANGLE_STRIP`/`TRIANGLE_FAN`, `ImportTextureLimitExceeded` `> 16` imagens e `> 16` texturas, `ImportTextureResolutionExceeded` `> 2048×2048` em cabeçalhos reais PNG `IHDR`, JPEG `SOF` e WebP `VP8`/`VP8L`/`VP8X`, `ImportUnsafePathReference` para `../`, `%2e%2e`, `/abs`, `C:\`, `https://`, `file://`, e `ImportExternalResourceMissing`) em `tests/RpgForge.Infrastructure.Tests/GltfSecurityValidatorTests.cs`
- [X] T042 [P] [US5] Escrever testes de `JsonProjectImportRepository` (cópia isolada em `imports/models/<id>/`, rollback de `.tmp-<id>` sem resíduos em falha de I/O, `ImportedAssetsIndexCorrupted`) e `ProjectImportService` (`PreValidate`, `ImportAsync` com colisão `(Importado)`/`(Importado 2)` `<= 80` chars, `UpdateMetadataAsync` mantendo `Classification` imutável e `Slot` compatível, `DeleteAsync` e `SaveFailedPermission` em pasta somente leitura) em `tests/RpgForge.Infrastructure.Tests/JsonProjectImportRepositoryTests.cs` e `tests/RpgForge.Application.Tests/ProjectImportServiceTests.cs`

### Implementation for User Story 5

- [X] T043 [US5] Implementar `GltfSecurityValidator` 100% em C# puro (zero refs `Godot`) cumprindo todas as etapas de `contracts/gltf-import-security-contract.md §1–2` (parsing binário GLB + JSON glTF 2.0, sanitização de URIs, contagem de triângulos em modos `4`/`5`/`6`, `images.Count <= 16` e `textures.Count <= 16`, leitura de cabeçalhos reais PNG/JPEG/WebP em `data:` URI, `bufferView` GLB/`.bin` e arquivos externos) em `src/RpgForge.Infrastructure/Assets/GltfSecurityValidator.cs`
- [X] T044 [US5] Implementar `JsonProjectImportRepository` (`imports/index.json` via `AtomicFileWriter` + `.bak`, cópia atômica staged via `.tmp-<id>` com rollback completo em erro de I/O preservando subpastas relativas seguras em `imports/models/<id>/`, remoção segura em `DeleteModelFilesAsync` e recuperação `ImportedAssetsIndexCorrupted`) em `src/RpgForge.Infrastructure/Persistence/JsonProjectImportRepository.cs`
- [X] T045 [US5] Implementar `ProjectImportService` (`PreValidate`, `ImportAsync` gerando `Guid` independente e sufixo `(Importado)` em colisão `<= 80` chars, `UpdateMetadataAsync` sem alterar `Classification` e validando `Slot` compatível, `DeleteAsync` removendo do índice e disco) em `src/RpgForge.Application/Services/ProjectImportService.cs` e registrar `GltfSecurityValidator`, `JsonProjectImportRepository` e `ProjectImportService` em `src/RpgForge.Presentation/scripts/AppBootstrap.cs`
- [X] T046 [US5] Estender `SceneAssetLoader.cs` para carregar modelos importados (`SceneAssetSource.ProjectImport`) via `GLTFDocument`/`GLTFState` com cache por `importId`, aplicar `AlignPivotToGround` via `Aabb` combinada (`(-center.X, -min.Y, -center.Z)`), `InitialScale`, `FinishMode.ApplyPsxModernized` (convertendo para `psx_surface.gdshader` com `filter_nearest`) vs. `KeepOriginal`, e instanciar `MissingAssetMarker` + aviso `MissingSceneAssetFallbackApplied` caso o arquivo importado esteja ausente ou ilegível em `src/RpgForge.Presentation/scripts/SceneBuilder/SceneAssetLoader.cs`
- [X] T047 [US5] Implementar diálogo **Importar Modelo 3D** (seletor nativo `.glb`/`.gltf`, pré-validação imediata com mensagem `pt-BR`, escolha de classificação `Objeto Estático de Cenário`/`Miniatura / Criatura Pronta`, nome/categoria/tags/escala/alinhamento-pivô/acabamento PSX), edição de metadados pós-importação (com `Classification` somente leitura), confirmação de exclusão alertando sobre marcador de fallback em cenários salvos, cartões leves com ícone de categoria e etiquetas (sem captura runtime) e integração na aba `Criaturas & Importados` + filtro `"Importados do Projeto"` / botão importar no `SceneEditorController` em `src/RpgForge.Presentation/scripts/Gallery/CreaturesAndImportsSection.cs` e `src/RpgForge.Presentation/scripts/SceneBuilder/SceneEditorController.cs`
- [X] T048 [P] [US5] Adicionar chaves `i18n` (`pt-BR`) do fluxo de importação `.glb`/`.gltf`, classificações, acabamentos, edição de metadados, confirmação de exclusão e marcador de recurso ausente em `src/RpgForge.Presentation/localization/translations.csv`

**Checkpoint**: User Story 5 completa — importação externa `.glb`/`.gltf` segura, isolada no projeto, configurável e resiliente a arquivos removidos pronta e testável.

---

## Phase 8: User Story 6 - Atualizar a Documentação do Repositório (`README.md`) (Priority: P3)

**Goal**: Atualizar o `README.md` na raiz do repositório em `pt-BR` refletindo a conclusão do Marco M1, o estado e recursos do Marco M2, a arquitetura atualizada e os comandos Windows completos.

**Independent Test**: Ler `README.md` na raiz e conferir que Marco M1 está concluído, Marco M2 está documentado com arquitetura, estrutura e todos os comandos copiáveis no Windows (`generate_m0_rig_assets.py`, `generate_m2_scene_assets.py`, `dotnet build`, `dotnet test`, Godot 4.8 fora do atalho WinGet).

- [X] T049 [US6] Atualizar `README.md` em `pt-BR` refletindo Marco M1 concluído, Marco M2 atual (Central do Projeto em 3 abas, Editor de Cenários 3D, biblioteca `core-m2-scenes` `96+8` + miniaturas 2D, pavimentos, atmosfera/orçamento `32/8`, câmera dupla e importação segura `.glb`/`.gltf`), arquitetura em 4 camadas atualizada, estrutura de pastas, links para `specs/003-m2-scene-builder/spec.md` e `quickstart.md` e passo a passo completo de execução no Windows em `README.md`

**Checkpoint**: User Story 6 completa — documentação principal atualizada e alinhada ao estado do repositório.

---

## Phase 9: Polish & Cross-Cutting Concerns

**Purpose**: Auditoria automatizada de `i18n`/isolamento/ativos, validação integral de compilação, testes xUnit, boot headless Godot 4.8 e revisão final contra `quickstart.md`.

- [X] T050 Executar auditoria automatizada transversal verificando `0` chaves duplicadas ou ausentes em `src/RpgForge.Presentation/localization/translations.csv`, `0` strings hardcoded visíveis em `.tscn`/`.cs`, `0` referências a `Godot` nas 3 camadas puras (`LayerIsolationTests`), integridade dos `104` ativos/thumbnails de `core-m2-scenes` + `57` de `core-m0`, responsividade `1280×720`–`1920×1080+` e cancelamento por `Esc` em todos os diálogos
- [X] T051 Executar `dotnet build RpgForge.sln` (`0` warnings, `0` errors) e `dotnet test RpgForge.sln` validando `100%` dos testes verdes nos 4 projetos de teste (incluindo regressão integral M0/M1, novos testes M2 e benchmark `< 3 s` em `10` cenários / `500` objetos) em `RpgForge.sln`
- [X] T052 Executar importação headless (`--headless --import`, sem `--quit`) e boot de verificação (`--headless --quit`) no executável real do Godot 4.8 `.NET` confirmando código de saída `0`, zero erros de parse em cenas/scripts e zero erros de shader em `src/RpgForge.Presentation/`
- [X] T053 Conferir aderência ponta-a-ponta aos `8` cenários de `specs/003-m2-scene-builder/quickstart.md` (`US1`–`US6` e `SC-001`–`SC-010`) e confirmar árvore limpa de arquivos temporários em `git status`

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 1 (Setup — `T001`–`T002`)**: Sem dependências; inicia imediatamente.
- **Phase 2 (Foundational — `T003`–`T013`)**: Depende da Phase 1; **BLOQUEIA** todas as histórias de usuário (`Phase 3`–`Phase 8`).
- **Phase 3 (`US1` — `T014`–`T020`, P1 🎯 MVP)**: Depende apenas da Phase 2; entrega a Central do Projeto expandida e CRUD seguro de cenários limpos.
- **Phase 4 (`US2` — `T021`–`T027`, P1)**: Depende da Phase 2 e integra-se à navegação criada em `T020` (`US1`).
- **Phase 5 (`US3` — `T028`–`T032`, P1)**: Depende da Phase 4 (`SceneEditorScreen`, `SceneViewportStage`, `SceneEditorService`).
- **Phase 6 (`US4` — `T033`–`T040`, P2)**: Gerador Blender (`T034`–`T035`), `JsonCatalogFavoritesStore` (`T036`) e `CreaturePreviewDialog` (`T038`) podem avançar logo após a Phase 2; a integração do navegador no editor (`T037`) acopla sobre `T026`, e `T039` acopla sobre `T019`.
- **Phase 7 (`US5` — `T041`–`T048`, P2)**: Núcleo puro (`T041`–`T045`) depende apenas da Phase 2 e pode rodar em paralelo com `US2`/`US3`/`US4`; a integração runtime/UI (`T046`–`T047`) acopla sobre `T024`, `T026` e `T039`.
- **Phase 8 (`US6` — `T049`, P3)**: Depende das fases de código/assets (`Phase 3`–`Phase 7`) para refletir exatamente os comandos e estrutura final.
- **Phase 9 (Polish — `T050`–`T053`)**: Depende da conclusão de todas as fases anteriores.

### Parallel Opportunities

- **Phase 2:** `T003`, `T004`, `T005`, `T006`, `T008` e `T011` atuam em arquivos totalmente distintos e podem ser executadas em paralelo.
- **Phase 3 (`US1`):** `T014`, `T015` e `T018` em paralelo.
- **Phase 4 (`US2`):** `T021` e `T027` em paralelo; `T024` pode avançar em paralelo com `T022`–`T023`.
- **Phase 5 (`US3`):** `T028`, `T029` e `T032` em paralelo.
- **Phase 6 (`US4`):** `T033`, `T036`, `T038` e `T040` em paralelo com o gerador Blender `T034`.
- **Phase 7 (`US5`):** `T041`, `T042` e `T048` em paralelo; `T043`–`T045` seguem após seus testes TDD.

### Parallel Example: User Story 5 (Importação Segura `glTF 2.0`)

```text
Paralelo após Phase 2:
- T041 [P] [US5] Testes de segurança do GltfSecurityValidator em tests/RpgForge.Infrastructure.Tests/GltfSecurityValidatorTests.cs
- T042 [P] [US5] Testes de JsonProjectImportRepository e ProjectImportService em tests/RpgForge.Infrastructure.Tests/JsonProjectImportRepositoryTests.cs e tests/RpgForge.Application.Tests/ProjectImportServiceTests.cs
- T048 [P] [US5] Chaves i18n pt-BR de importação em src/RpgForge.Presentation/localization/translations.csv
```

---

## Implementation Strategy

### MVP First (Phase 1 + Phase 2 + Phase 3 — `US1`)

1. Concluir Phase 1 (Setup) e Phase 2 (Foundational).
2. Concluir Phase 3 (`US1`): Central do Projeto em 3 abas, preservação do M1 e galeria completa de cenários limpos com persistência atômica e isolamento de falhas.
3. **Checkpoint MVP:** Validar `dotnet test` + abertura de projetos M0/M1 + CRUD de cenários antes de avançar para o viewport 3D.

### Incremental Delivery

1. `Phase 1 + Phase 2` → Fundação M2 compilando e `Domain.Tests` verdes.
2. `+ Phase 3 (US1)` → Central do Projeto + CRUD de cenários limpos.
3. `+ Phase 4 (US2)` → Editor de Cenários 3D (plano-base, grade/livre, manipulação, grupos, interatividade, 24 comandos e Undo/Redo).
4. `+ Phase 5 (US3)` → Pavimentos discretos, atmosfera, orçamento `32/8` luzes, câmera dupla e perfis PSX.
5. `+ Phase 6 (US4)` → Biblioteca `core-m2-scenes` (`96 + 8` + `104` miniaturas 2D), favoritos globais e prévia 3D de criaturas.
6. `+ Phase 7 (US5)` → Importação segura `.glb`/`.gltf` com `GltfSecurityValidator`, cópia isolada e fallback `MissingAssetMarker`.
7. `+ Phase 8 (US6) + Phase 9 (Polish)` → `README.md`, auditoria `i18n`/isolamento, `dotnet test`, Godot headless e `quickstart.md`.

---

## Notes

- Tarefas `[P]` operam em arquivos independentes sem conflito de edição.
- Preservar `core-m0` v2.0.0 e `project.json` v2 intactos para zero regressão nos Marcos M0 e M1.
- Não usar `WinGet\Links\godot.exe` e não combinar `--import` com `--quit` no executável console do Godot 4.8 `.NET`.
- Tratar `specs/003-m2-scene-builder/checklists/*.md` como somente leitura durante `/speckit-implement`.


---

## Phase 10: Convergence

- [X] T054 CRITICAL: Remove hardcoded UI strings (`"Modelos glTF 2.0"`, `"tris"`) and raw untranslated English setting tag slugs (`urban`, `horror`, `paranormal`, `medieval`, `fantasy`, `sci_fi`, `cyberpunk`) from `src/RpgForge.Presentation/scripts/SceneBuilder/SceneEditorController.cs`, `src/RpgForge.Presentation/scripts/Gallery/CreaturesAndImportsSection.cs`, and `src/RpgForge.Presentation/scripts/Gallery/CreaturePreviewDialogController.cs`, routing all labels, file-dialog filter descriptions, and localized tag names through `src/RpgForge.Presentation/localization/translations.csv` per Constitution III / FR-022 / SC-009 (contradicts)
- [X] T055 Track all active numeric `SpinBox` controls (including fixture light SpinBoxes in `BuildFixtureEmissionInspector`, floor height, atmosphere, and Inspector X/Y/Z/RotY/Scale/Light fields) and call `SpinBox.Apply()` on each inside `FlushPendingTextEdits()` before committing/saving via `Ctrl+S` or Save in `src/RpgForge.Presentation/scripts/SceneBuilder/SceneEditorController.cs` per FR-010 / FR-008 (partial)
- [X] T056 Add a creature selector (`OptionButton` listing all 8 internal creatures and any imported `ReadyCreature` items) inside `src/RpgForge.Presentation/scenes/CreaturePreviewDialog.tscn` and `src/RpgForge.Presentation/scripts/Gallery/CreaturePreviewDialogController.cs` so clicking `"Inspecionar Criaturas"` from `SceneEditorController.cs` lets the user inspect every internal and imported creature rather than only the first creature per FR-015 / FR-018 / US4/AC5 (partial)
- [X] T057 Replace the hardcoded quick-import path in `SceneEditorController.OnQuickImportFileSelected()` with a full **Importar Modelo 3D** configuration flow (showing `PreValidate` summary and configurable name, slot, setting tags, initial scale, pivot-to-ground alignment, and PSX vs. original finish, locked to `SceneStaticObject` in the editor) and add `IsBusy` / `BusyChanged` guards disabling critical buttons during async import, metadata edit, and delete in `src/RpgForge.Presentation/scripts/Gallery/CreaturesAndImportsSection.cs`, `src/RpgForge.Presentation/scripts/Gallery/ProjectGalleryController.cs`, and `src/RpgForge.Presentation/scripts/SceneBuilder/SceneEditorController.cs` per FR-018 / FR-020 / FR-005 (partial)
- [X] T058 Display category (`slot`), localized setting tags, and origin badge (`Interno` / `Importado`, with lightweight category icon indicator for imports) on catalog cards in `src/RpgForge.Presentation/scripts/SceneBuilder/SceneEditorController.cs` and surface `WarningCode.CatalogFavoritesCorrupted` from `CatalogFavorites.GetAllAsync()` in the warning banners of both `ProjectGalleryController.cs` and `SceneEditorController.cs` per FR-017 / FR-004 (partial)
- [X] T059 Preserve intact groups on duplication by passing `NewGroupIdMap` in `DuplicateSelection()`, pass matching `groupIds` in `SetSelectionVisibility()` so `SceneObjectGroup.IsVisibleInEditor` stays synchronized, and add a floor reassignment dropdown (`MoveSceneItemsToFloorCommand`) to `BuildLightInspector()` in `src/RpgForge.Presentation/scripts/SceneBuilder/SceneEditorController.cs` per FR-008 / FR-011 / US2/AC4 (partial)
