---

description: "Actionable, dependency-ordered tasks for Marco M3 — Session Mode, Safe Dice Roller & Windows Packaging"
---

# Tasks: Modo de Sessão 3D, Sistema Seguro de Dados e Empacotamento do MVP no Windows (Marco M3)

**Input**: Design documents from `/specs/004-m3-session-mode/`

**Prerequisites**: [plan.md](./plan.md) (required), [spec.md](./spec.md) (required), [research.md](./research.md), [data-model.md](./data-model.md), [quickstart.md](./quickstart.md), `contracts/`

**Tests**: Explicitly requested by `FR-025`, `SC-009` and Constitution Principle VIII (pure C# xUnit test suite without Godot dependency covering dice parser/security, session domain, all 25 serializable commands, Undo/Redo vs DiceHistory isolation, atomic persistence/fallback and `< 3 s` benchmark).

**Organization**: Tasks are grouped by user story (`US1`–`US6`) in priority order so each slice can be implemented and validated incrementally.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: User story label (`[US1]`–`[US6]`) required only on user story phases
- Exact repository file paths are included in every task description

## Path Conventions

- Pure C# (.NET 10, zero `Godot` references): `src/RpgForge.Domain/`, `src/RpgForge.Application/`, `src/RpgForge.Infrastructure/`
- Presentation (Godot 4.8 `.NET`): `src/RpgForge.Presentation/`
- Automated tests (xUnit): `tests/RpgForge.Domain.Tests/`, `tests/RpgForge.Application.Tests/`, `tests/RpgForge.Infrastructure.Tests/`, `tests/RpgForge.Architecture.Tests/`
- Packaging scripts & definitions: `tools/packaging/`

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Baseline check, directory scaffolding, error/warning catalog and centralized `pt-BR` localization keys for Marco M3

- [X] T001 Verify clean M0/M1/M2 baseline (`dotnet build RpgForge.sln` and `dotnet test RpgForge.sln --no-build` 167/167 passing) and ensure M3 directories exist under `src/RpgForge.Domain/Dice/`, `src/RpgForge.Domain/Sessions/`, `src/RpgForge.Presentation/scripts/SessionMode/` and `tools/packaging/`
- [X] T002 [P] Add the 32 new `ErrorCode` values (`SessionNotFound`, `SessionFileCorrupted`, `SessionNameEmpty`, `SessionNameTooLong`, `SessionRequiresScene`, `TokenNotFound`, `TokenNameEmpty`, `TokenNameTooLong`, `TokenTrackerLimitExceeded`, `TokenTrackerInvalid`, `TokenConditionLimitExceeded`, `TokenConditionDuplicate`, `TokenConditionEmpty`, `TokenConditionTooLong`, `TokenInvalidScale`, `TokenInvalidPosition`, `TokenNotesTooLong`, `InitiativeEntryNotFound`, `InitiativeNameEmpty`, `InitiativeOrderLabelTooLong`, `DiceExpressionEmpty`, `DiceExpressionTooLong`, `DiceParenthesisDepthExceeded`, `DiceCountOutOfRange`, `DiceFacesOutOfRange`, `DiceTotalCountExceeded`, `DiceSelectionInvalid`, `DiceLabelTooLong`, `DiceDivisionByZero`, `DiceNumericOverflow`, `DiceSyntaxInvalid`, `SessionActiveSceneMissing`) and 6 new `WarningCode` values (`SomeSessionsCorrupted`, `MissingSessionBaseScene`, `MissingSessionCharacterReference`, `MissingSessionCreatureReference`, `SessionTokenFloorFallbackApplied`, `QuickSheetSharedByMultipleTokens`) in `src/RpgForge.Domain/Common/AppErrors.cs`
- [X] T003 [P] Add all Marco M3 `pt-BR` localization keys (Sessões tab, Session Mode top bar, Miniaturas/Cena/Iniciativa/Dados/Ficha Rápida panels, Quick Scene Switch dialog, HUD density options, 32 new errors and 6 new warnings) in `src/RpgForge.Presentation/localization/translations.csv` and map all new `ErrorCode`/`WarningCode` values in `src/RpgForge.Presentation/scripts/Localization/ErrorMessageMapper.cs`

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Pure C# domain models (`Dice` and `Sessions`), safe recursive-descent dice evaluator, 25 serializable `IAppCommand` contracts, application ports and atomic session repository

**⚠️ CRITICAL**: No user story work can begin until this phase is complete

- [X] T004 [P] Implement `DiceEvaluationLimits` (`MaxExpressionLength = 256`, `MaxParenthesisDepth = 16`, `MinDicePerGroup = 1`, `MaxDicePerGroup = 100`, `MinFaces = 2`, `MaxFaces = 1000`, `MaxTotalDicePerExpression = 200`, `MaxLabelLength = 80`, `MaxHistoryEntries = 300`), `DiceSelectionMode`, `IndividualDieRoll`, `DiceGroupRollResult`, `DiceRollResult` and `IDiceRandomSource` in `src/RpgForge.Domain/Dice/DiceModels.cs`
- [X] T005 [P] Implement `SessionTokenSourceKind` (`ProjectCharacter`, `InternalCreature`, `ImportedCreature`), `TokenHudDensityMode` (`AllTokens`, `SelectedOrActiveTurn`, `Hidden`), `SceneSwitchTokenPolicy` (`KeepAll`, `KeepPcsOnly`, `ClearAll`), `InitiativeMutationKind` (`MoveUp`, `MoveDown`, `SortByNumericDescending`) and `TurnAdvanceDirection` (`Next`, `Previous`) in `src/RpgForge.Domain/Sessions/SessionEnums.cs`
- [X] T006 [P] Implement `TokenTrackerBar` (`Id != Guid.Empty`, `Label` non-empty trimmed `<= 32` chars, `CurrentValue` any `int`, `MaxValue >= 1`, `ShowOnMap`, `MaxBarsPerToken = 2`, `[JsonConstructor]` support) in `src/RpgForge.Domain/Sessions/TokenTrackerBar.cs`
- [X] T007 [P] Implement `SessionToken` (`Id != Guid.Empty`, `SourceKind`, `SourceId`, `DisplayName` `1..80` chars, `FloorId`, `Position` finite `-100..+100` X/Z and `-2..+20` Y, `RotationYDeg` normalized `[0,360)`, `Scale` `0.25..4.0`, `Pose`, `IsVisible`, `TintColorHex?`, `Notes <= 2000` chars, `0..2` `TrackerBars`, `0..12` case-insensitive unique `Conditions` each `1..32` chars, `OwnerActorId?`, and deterministic duplicate helper generating `<Nome> (Cópia)`/`(Cópia 2)`... `<= 80` chars with `+1.0 m` X offset clamped `[-100,+100]` and cloned bars/conditions) in `src/RpgForge.Domain/Sessions/SessionToken.cs`
- [X] T008 [P] Implement `SessionSceneOverrides` (`DoorStates`, `LightStates`, `HiddenObjectIds`, `HiddenGroupIds`, `AtmosphereOverride?` with immutable toggle/hide/restore helpers) in `src/RpgForge.Domain/Sessions/SessionSceneOverrides.cs`
- [X] T009 [P] Implement `TacticalGridConfig` (`IsVisible` default `false`, `CellSizeMeters` allowed `{1.0f, 1.5f, 2.0f}` default `1.0f`, `Opacity` `0.10f..1.0f` default `0.35f`, `SnapTokensToGrid`, and cell-center snap helper `MathF.Floor(v / cell) * cell + cell * 0.5f`) in `src/RpgForge.Domain/Sessions/TacticalGridConfig.cs`
- [X] T010 [P] Implement `InitiativeEntry` (`Id != Guid.Empty`, `LinkedTokenId?`, `DisplayName` `1..80` chars, `NumericValue?`, `OrderLabel? <= 32` chars) and `InitiativeTrackerState` (`RoundNumber >= 1`, `ActiveEntryId?`, `NextTurn`, `PreviousTurn` clamping at Round 1, `MoveUp`/`MoveDown`/`SortByNumericDescending` anchoring `ActiveEntryId`, `RemoveEntry`/`RemoveLinkedToken` transferring highlight to next/previous/null without incrementing round, `Reset`) in `src/RpgForge.Domain/Sessions/InitiativeTrackerState.cs`
- [X] T011 Implement `SessionDocument` (`CurrentSchemaVersion = 1`, `MaxNameLength = 80`, `ActiveSceneId`, `LastKnownSceneName`, `Tokens`, `SceneOverrides`, `TacticalGrid`, `HudDensityMode`, `Initiative`, `DiceHistory` FIFO-capped at `300`, `SessionSummary` including `IsActiveSceneMissing`, and deterministic session duplicate name helper) in `src/RpgForge.Domain/Sessions/SessionDocument.cs` (depends on T004–T010)
- [X] T012 Implement `SafeDiceExpressionEvaluator` (pure C# recursive-descent lexer/parser without `eval`, case-insensitive `d`/`kh`/`kl`/`dh`/`dl`, omitted `N`/`k` defaulting to `1`, `d%` = `d100`, pure constant math, `+ - * /` precedence, unary `+`/`-`, `floor` integer division for positive/negative operands, `DiceDivisionByZero`, `checked long` `DiceNumericOverflow`, deterministic tie-breaking by roll index, `TrailingLabel` starting with Unicode letter/`#` after whitespace, all `DiceEvaluationLimits`) in `src/RpgForge.Domain/Dice/SafeDiceExpressionEvaluator.cs` (depends on T004)
- [X] T013 [P] Implement `CryptoDiceRandomSource` (`IDiceRandomSource` backed by `System.Security.Cryptography.RandomNumberGenerator.GetInt32`) in `src/RpgForge.Infrastructure/System/CryptoDiceRandomSource.cs` (depends on T004)
- [X] T014 Extend `src/RpgForge.Application/Abstractions/Ports.cs` with `SessionListResult`, `SessionModeState`, `IDiceRollerService`, `ISessionRepository`, `ISessionGalleryService` and `ISessionModeService` per `specs/004-m3-session-mode/contracts/session-commands-and-services-m3.md` (depends on T011)
- [X] T015 Implement all 25 serializable `IAppCommand` records (`rename_session`, `add_token`, `move_token`, `rotate_token`, `update_token_details`, `set_token_pose`, `set_token_floor`, `duplicate_token`, `set_token_visibility`, `remove_token`, `update_token_trackers`, `update_token_conditions`, `toggle_interactive_object`, `set_scene_element_session_visibility`, `update_session_atmosphere`, `switch_session_scene`, `update_tactical_grid` including optional `HudDensityMode`, `add_initiative_entry`, `update_initiative_entry`, `remove_initiative_entry`, `reorder_initiative`, `advance_initiative_turn`, `reset_initiative`, `roll_dice`, `clear_dice_history`) in `src/RpgForge.Application/Commands/SessionCommands.cs` and register all 25 `[JsonDerivedType]` attributes in `src/RpgForge.Application/Commands/IAppCommand.cs` (depends on T011, T014)
- [X] T016 Implement `JsonSessionRepository` (`sessions/<id:D>.json` `schemaVersion: 1`, `AtomicFileWriter` + `.bak`, `SomeSessionsCorrupted` per-file isolation, strictly zero writes to `scenes/`) in `src/RpgForge.Infrastructure/Persistence/JsonSessionRepository.cs` and `DiceRollerService` in `src/RpgForge.Application/Services/DiceRollerService.cs` (depends on T011, T012, T013, T014)

**Checkpoint**: Pure C# foundation ready (`RpgForge.Domain.Dice`, `RpgForge.Domain.Sessions`, 25 `$type` commands, atomic repository) — user stories can now proceed

---

## Phase 3: User Story 1 - Gerenciar Sessões Jogáveis na Central do Projeto com Separação Estrita do Cenário-Base (Priority: P1) 🎯 MVP

**Goal**: Expand the Project Hub with the 4th tab `Sessões` (create, search, open, duplicate, delete with confirmation, friendly empty state with shortcut to `Cenários`), guarantee backwards compatibility with M0/M1/M2 projects, enforce strict zero-mutation of clean base scenes and provide safe explicit saving with unsaved-changes guard on Session Mode.

**Independent Test**: Open legacy M0/M1/M2 projects and a project with scenes, exercise all `Sessões` gallery operations (including 0-scenes guidance, duplicate copy suffixes, `Esc` cancel on delete, corrupted session file isolation), open/rename/save (`Ctrl+S`)/discard in Session Mode, and confirm `scenes/<id>.json` remains byte-for-byte unchanged.

### Tests for User Story 1

- [X] T017 [P] [US1] Write xUnit unit tests for `SessionDocument`, `SessionSummary`, name validation (`1..80` chars), copy suffix naming and `DiceHistory` 300-entry FIFO rotation in `tests/RpgForge.Domain.Tests/SessionDomainM3Tests.cs`
- [X] T018 [P] [US1] Write xUnit integration tests for `JsonSessionRepository` (atomic write, `.bak`, `SomeSessionsCorrupted` isolation, byte-for-byte non-mutation of `scenes/*.json`, M0/M1/M2 project compatibility and `< 3 s` benchmark for 10 sessions + 500 objects / 20 tokens) in `tests/RpgForge.Infrastructure.Tests/JsonSessionRepositoryTests.cs`
- [X] T019 [P] [US1] Write xUnit tests for `SessionGalleryService` (immediate create/duplicate/delete, descending `UpdatedAtUtc` + alphabetical tie-break, real-time name filter, `SessionRequiresScene` when 0 scenes, `IsActiveSceneMissing` flag when base scene was deleted, `SomeSessionsCorrupted` warning forwarding) in `tests/RpgForge.Application.Tests/SessionGalleryServiceTests.cs`

### Implementation for User Story 1

- [X] T020 [US1] Implement `SessionGalleryService` in `src/RpgForge.Application/Services/SessionGalleryService.cs` (depends on T014, T016)
- [X] T021 [US1] Implement `SessionModeService` core lifecycle (open session with base scene or missing-scene fallback, explicit conditional `SaveAsync` with partial-failure resilience between session and `ProjectDocument.VisualProfile`, `DiscardUnsavedChanges` without deleting newly created session, `UndoRedoHistory<SessionDocument>` cap `100` isolating `DiceHistory`, busy guard, `RenameSessionCommand`) in `src/RpgForge.Application/Services/SessionModeService.cs` (depends on T014, T015, T016)
- [X] T022 [US1] Compose `CryptoDiceRandomSource`, `DiceRollerService`, `JsonSessionRepository`, `SessionGalleryService` and `SessionModeService` in `src/RpgForge.Presentation/scripts/AppBootstrap.cs` and add dual-mode `ResolvePacksDiskDirectory()` fallback (`<ExeDir>/assets/packs` per R-09) (depends on T016, T020, T021)
- [X] T023 [US1] Add 4th tab `%SessionsTab` (`Sessões`) to `src/RpgForge.Presentation/scenes/ProjectGalleryScreen.tscn`, implement `src/RpgForge.Presentation/scripts/Gallery/SessionGallerySection.cs` (cards with name/active scene/token count/date, live search, create dialog with scene picker + direct shortcut to `Cenários` tab when 0 scenes exist, duplicate, delete confirmation cancelable via `Esc`), and wire `SessionOpenRequested` in `src/RpgForge.Presentation/scripts/Gallery/ProjectGalleryController.cs` (depends on T022)
- [X] T024 [US1] Create base `src/RpgForge.Presentation/scenes/SessionModeScreen.tscn` and `src/RpgForge.Presentation/scripts/SessionMode/SessionModeController.cs` shell (top bar with Back to Hub, session name `LineEdit`, Undo/Redo, Save `Ctrl+S`, dirty/busy indicators, responsive `1280×720`–`1920×1080+` layout with `ScrollContainer` panels) (depends on T022)
- [X] T025 [US1] Register `SessionModeScreen` in `src/RpgForge.Presentation/scenes/Main.tscn` and wire navigation + unsaved-changes confirmation dialog (`Salvar`, `Descartar`, `Cancelar`/`Esc`, blocking exit on save/validation failure) in `src/RpgForge.Presentation/scripts/MainController.cs` (depends on T023, T024)

**Checkpoint**: User Story 1 independently functional — Project Hub manages isolated sessions with full M0/M1/M2 compatibility and safe explicit persistence

---

## Phase 4: User Story 2 - Posicionar, Movimentar e Gerenciar Miniaturas Móveis (Humanoides e Criaturas Prontas) (Priority: P1)

**Goal**: Insert modular M1 humanoid characters (including multiple independent instances of the same character), internal creatures (`core-m2-scenes`) and imported `.glb`/`.gltf` creatures as movable tokens with hybrid floor movement, rotation, poses/animations, duplication, manual visibility, removal and missing-reference fallbacks.

**Independent Test**: Insert multiple instances of a humanoid character (`PJ`/`Inimigo`), an internal creature and an imported creature; drag freely and with grid snap across floors, rotate, switch all 6 humanoid poses, duplicate, hide/show and remove tokens; save/reopen and simulate deleted character, deleted imported creature and deleted base scene to verify safe markers and `pt-BR` warnings.

### Tests for User Story 2

- [X] T026 [P] [US2] Write xUnit tests for token commands (`add_token`, `move_token`, `rotate_token`, `update_token_details`, `set_token_pose`, `set_token_floor`, `duplicate_token`, `set_token_visibility`, `remove_token`, JSON round-trip and multi-instance humanoid `CharacterId` independence) in `tests/RpgForge.Application.Tests/SessionCommandsAndUndoRedoTests.cs`
- [X] T027 [P] [US2] Write xUnit tests for missing-reference fallbacks (deleted project character, deleted imported creature, deleted active base scene with and without remaining project scenes, removed scene floor falling back to Ground Floor with `SessionTokenFloorFallbackApplied`) in `tests/RpgForge.Application.Tests/SessionModeServiceTests.cs`

### Implementation for User Story 2

- [X] T028 [US2] Implement all token command handlers in `src/RpgForge.Application/Services/SessionModeService.cs` (position clamping `-100..+100` X/Z and `-2..+20` Y, cell-center snap, deterministic duplication `+1.0 m` X + `(Cópia)` suffix + cloned bars/conditions, linked initiative cleanup on `RemoveTokenCommand`, multi-instance humanoid support) (depends on T021)
- [X] T029 [US2] Update `src/RpgForge.Presentation/scripts/SceneBuilder/SceneAssetLoader.cs` with dual-mode exported asset resolution (`res://assets/packs/<packId>/<rel>` priority + disk fallback per R-09) and reusable creature/imported token instantiation with optional tint/scale and `MissingAssetMarker` (depends on T022)
- [X] T030 [US2] Implement `src/RpgForge.Presentation/scripts/SessionMode/SessionViewportStage.cs` core rendering (active clean `SceneDocument` or safe `30×30 m` fallback plane, `ModularCharacterView` humanoid tokens with all 6 M1 poses/colors/accessories/height, internal & imported creature tokens with scale/tint, `MissingAssetMarker` + missing-reference warnings, `SubViewport` pixel-exact `ToSubViewportPos` token picking and active-floor plane dragging consolidating 1 `MoveTokenCommand` on mouse release) (depends on T028, T029)
- [X] T031 [US2] Wire `Miniaturas` tab in `src/RpgForge.Presentation/scripts/SessionMode/SessionModeController.cs` (Insert Project Character dialog allowing multiple instances, Insert Internal/Imported Creature dialog, token list with visibility/duplicate/remove actions, token inspector with editable name `<= 80`, floor, position, rotation, scale `0.25..4.0`, pose, optional tint & notes `<= 2000`, and missing-reference banner with shortcut to `Cenários` when 0 scenes remain) (depends on T024, T030)
- [X] T032 [US2] Run `dotnet build RpgForge.sln` and `dotnet test RpgForge.sln --no-build` verifying US1 and US2 compile cleanly with zero warnings and all unit/integration tests pass (depends on T026–T031)

**Checkpoint**: User Stories 1 and 2 independently functional — playable 3D table with humanoid and creature tokens + resilient fallbacks

---

## Phase 5: User Story 3 - Utilizar Ferramentas de Mesa Local, Grade Tática Quadrada, Régua 3D e Interatividade ao Vivo (Priority: P1)

**Goal**: Deliver dual camera (`C`/`R`), 3 PSX visual profiles, floor visibility filter, crisp square tactical grid (`G`), crisp 3D distance ruler (`M`), live non-destructive door/light toggling (direct 3D click + `Cena` tab) and scene object/group hiding, Quick Scene Switch (3 policies Q3), quick atmosphere presets, synchronized Quick Character Sheet (Q2) and 50+ step Undo/Redo.

**Independent Test**: In a multi-floor scene with doors and lights, toggle `C`/`R`, switch `Limpo`/`PSX Suave`/`PSX Clássico`, verify crisp grid (`1.0`/`1.5`/`2.0 m`, opacity `10%..100%`) and 3D ruler (meters + horizontal projection + grid squares, cancel via right-click/`Esc`/`M`) under `PSX Clássico`, toggle doors/lights by direct click and panel without touching the base scene, switch active scene across all 3 policies, edit Quick Sheet with shared-token notice and verify 50+ step `Ctrl+Z`/`Ctrl+Y`.

### Tests for User Story 3

- [X] T033 [P] [US3] Expand `tests/RpgForge.Application.Tests/SessionCommandsAndUndoRedoTests.cs` covering `toggle_interactive_object`, `set_scene_element_session_visibility`, `update_session_atmosphere`, `switch_session_scene` (all 3 policies `KeepAll`/`KeepPcsOnly`/`ClearAll`, `1.5 m` Ground Floor formation, initiative sync, override reset, single-step Undo), `update_tactical_grid` and `50+` consecutive Undo/Redo steps with dirty-state sync
- [X] T034 [P] [US3] Expand `tests/RpgForge.Application.Tests/SessionModeServiceTests.cs` covering conditional save partial-failure resilience, `DiscardUnsavedChanges` without deleting newly created session, edited base scene with stale override IDs ignored gracefully, and `QuickSheetSharedByMultipleTokens` + custom token display-name preservation

### Implementation for User Story 3

- [X] T035 [US3] Implement scene-override, tactical-grid (including optional `HudDensityMode` update via `UpdateTacticalGridCommand`), atmosphere-override and `SwitchSessionSceneCommand` (`KeepAll`/`KeepPcsOnly`/`ClearAll` with clean `1.5 m` Ground Floor formation inside base plane bounds) handlers in `src/RpgForge.Application/Services/SessionModeService.cs` (depends on T028)
- [X] T036 [US3] Implement `src/RpgForge.Presentation/scripts/SessionMode/SessionOverlay2D.cs` above `PostOverlay` (`mouse_filter = Ignore`, `clip_contents = true`, near-plane clipping `z <= -0.2f`) rendering native-res crisp square tactical grid (`1.0`/`1.5`/`2.0 m`, opacity `10%..100%`), crisp 3D distance ruler (straight-line 3D meters + horizontal projection when elevation differs + grid squares when active) and token plaque projection scaffolding (depends on T030)
- [X] T037 [US3] Extend `src/RpgForge.Presentation/scripts/SessionMode/SessionViewportStage.cs` with dual camera (`SceneCameraController`, `C`/`R`), 3 PSX visual profiles (`PsxVisualHelper`), quick floor visibility filter, direct non-drag click (`< 6 px`) on doors/lights triggering `ToggleInteractiveObjectCommand` within `32`/`8` lighting budget, dedicated `M` Ruler mode (`Esc`/right-click/`M` exit/clear, suspending token drag and door clicks per Q1), and live non-destructive application of `SessionSceneOverrides` (depends on T030, T035, T036)
- [X] T038 [US3] Implement `src/RpgForge.Presentation/scripts/SessionMode/QuickSheetPanel.cs` (view/edit all 9 fixed descriptive fields + add/edit/reorder/remove free key-value fields without formulas for linked humanoid characters, immediate save via `ICharacterRepository` + `UpsertInMemorySummary` outside Session Undo/Redo without clearing map dirty state, preserving custom token display names and updating only tokens matching previous character name, showing `QuickSheetSharedByMultipleTokens` warning when shared; plus lightweight notes view for creature tokens) (depends on T024, T031)
- [X] T039 [US3] Wire `Cena` tab, top-bar tool controls and keyboard shortcuts with strict text-focus precedence (`C`, `R`, `G`, `M`, `W`/`A`/`S`/`D`, `Q`/`E`, `Delete`, `Ctrl+Z`, `Ctrl+Y`, `Ctrl+S` flushing focused inputs) in `src/RpgForge.Presentation/scripts/SessionMode/SessionModeController.cs` (including Quick Scene Switch 3-option dialog cancelable via `Esc`, atmosphere preset selector + restore base atmosphere, floor filter, live interactive doors/lights list, hide/show scene objects & groups list + `"Mostrar todos ocultos"`, and Quick Sheet trigger) (depends on T036, T037, T038)
- [X] T040 [US3] Finalize `src/RpgForge.Presentation/scenes/SessionModeScreen.tscn` node hierarchy ensuring `own_world_3d = true`, `SessionOverlay2D` layered above `PostOverlay` (`mouse_filter = 2`), and clean panel anchors for `SessionModeController`, `SessionViewportStage`, `SessionOverlay2D` and `QuickSheetPanel` (depends on T036–T039)

**Checkpoint**: User Stories 1, 2 and 3 independently functional — complete 3D local tabletop interaction with crisp overlays and strict base-scene isolation

---

## Phase 6: User Story 4 - Rolar Dados com Interpretador Seguro e Consultar Histórico Persistido na Sessão (Priority: P1)

**Goal**: Expose the pure C# safe dice parser inside the integrated Session Mode Dice Panel with quick shortcuts (`d4`..`d100`, Vantagem/Desvantagem), detailed per-die breakdown cards (kept/dropped and natural min/max highlights), rotating 300-roll persistence and strict isolation from Undo/Redo.

**Independent Test**: Roll valid complex expressions (`1d20 + 5 Percepção`, `3d10 + 2d4 + 5`, `1d%`, `(2d6 + 4) / 2 Metade`, `2d20kh1`, `2d20kl1`, `4d6kh3`, `4d6dl1`) and quick shortcuts; verify every invalid/abusive expression (`10 / 0`, `1d20 / (2 - 2)`, `101d6`, `1d1001`, `2d20kh3`, `2d20dh2`, `> 256` chars, `> 16` depth, `> 200` total dice, `eval(1+1)`, `1d20 + Dano`, `1d20 5`, numeric overflow) returns clear `pt-BR` error without recording; verify `Ctrl+Z` never alters roll history and save/reopen restores all 300 rotating rolls.

### Tests for User Story 4

- [X] T041 [P] [US4] Write comprehensive xUnit suite in `tests/RpgForge.Domain.Tests/DiceExpressionEvaluatorTests.cs` covering `NdX`, omitted `N` (`d20`), `d%`, case-insensitivity, multiple groups, pure constant arithmetic, `+ - * /` precedence, unary `+`/`-`, nested `()`, `floor` division for positive and negative values, `kh`/`kl`/`dh`/`dl` (omitted `k=1`, deterministic tie-breaking, natural min/max flags), trailing label disambiguation (`1d20 + 5 Percepção`, `1d20 Dano`, `1d20 #1` vs rejected `1d20 5`, `1d20 + Dano`, `1d20 d6`, `eval(1+1)`, `1d20; rm -rf`), and every abuse/error limit (`DiceExpressionEmpty`, `DiceExpressionTooLong`, `DiceParenthesisDepthExceeded`, `DiceCountOutOfRange`, `DiceFacesOutOfRange`, `DiceTotalCountExceeded`, `DiceSelectionInvalid`, `DiceLabelTooLong`, `DiceDivisionByZero` direct & dynamic, `DiceNumericOverflow`, `DiceSyntaxInvalid`)
- [X] T042 [P] [US4] Add `roll_dice` and `clear_dice_history` command serialization, 300-entry FIFO rotation and strict Undo/Redo isolation tests (confirming `Ctrl+Z`/`Ctrl+Y` never removes or mutates dice rolls while preserving dirty state) in `tests/RpgForge.Application.Tests/SessionCommandsAndUndoRedoTests.cs`

### Implementation for User Story 4

- [X] T043 [US4] Complete `RollDice(string rawExpression, Guid? actorId)` and `ClearDiceHistoryCommand` execution in `src/RpgForge.Application/Services/SessionModeService.cs` ensuring `Undo()`/`Redo()` always preserves live `CurrentSession.DiceHistory` and updates `_hasUnsavedDiceChanges` (depends on T016, T021)
- [X] T044 [US4] Implement `src/RpgForge.Presentation/scripts/SessionMode/DiceRollerPanel.cs` (expression `LineEdit` where `Enter` triggers roll with strict text-focus precedence, inline `pt-BR` error banner, quick buttons for `Vantagem (2d20kh1)`, `Desvantagem (2d20kl1)` and `d4`/`d6`/`d8`/`d10`/`d12`/`d20`/`d100`, scrollable detailed roll cards showing expression, label, per-die chips highlighting kept/dropped and natural min/max extremes, breakdown, total and local time, `N/300` counter and `Limpar histórico` confirmation dialog cancelable via `Esc`) (depends on T043)
- [X] T045 [US4] Integrate `DiceRollerPanel` into the right panel of `src/RpgForge.Presentation/scenes/SessionModeScreen.tscn` and connect events/state refresh in `src/RpgForge.Presentation/scripts/SessionMode/SessionModeController.cs` (depends on T040, T044)

**Checkpoint**: Full P1 core MVP vertical slice complete — sessions, tokens, 3D tools and safe dice engine all work together offline

---

## Phase 7: User Story 5 - Acompanhar Combates e Cenas com Rastreadores Leves Agnósticos a Regras (Priority: P2)

**Goal**: Provide 100% manual rules-agnostic session trackers — initiative/turn queue with round counter, 1–2 optional free visual bars/counters per token, and up to 12 free condition tags — rendered crisply in `SessionOverlay2D` with top-bar density control (Q4) and persisted with the session.

**Independent Test**: Add tokens and free entries to initiative, sort numerically descending and reorder manually confirming active entry highlight stays anchored, advance/rewind turns confirming Round 1 floor clamp and round cycling, configure 2 free bars (`PV`, `Sanidade`) and condition tags (`Caído`, `Ferido`), toggle HUD density (`Todas` / `Selecionada / Turno` / `Ocultas`) under `PSX Clássico`, and save/reopen verifying full restoration.

### Tests for User Story 5

- [X] T046 [P] [US5] Expand `tests/RpgForge.Domain.Tests/SessionDomainM3Tests.cs` and `tests/RpgForge.Application.Tests/SessionCommandsAndUndoRedoTests.cs` covering all 6 initiative commands (`add_initiative_entry`, `update_initiative_entry`, `remove_initiative_entry`, `reorder_initiative`, `advance_initiative_turn`, `reset_initiative`, Round 1 floor clamp, `ActiveEntryId` anchoring during sort/reorder, active entry removal transition) and token tracker/condition commands (`update_token_trackers` 0..2 bars allowing negative/zero current and `max >= 1`, `update_token_conditions` 0..12 unique case-insensitive tags)

### Implementation for User Story 5

- [X] T047 [US5] Complete initiative, tracker bar and condition command handlers in `src/RpgForge.Application/Services/SessionModeService.cs` (depends on T028)
- [X] T048 [US5] Implement crisp native-res token HUD plaques rendering (short name, 0..2 `ShowOnMap` colored progress bars, up to 2 condition chips + `+N` overflow, active-turn gold highlight border) filtered by `TokenHudDensityMode` (`AllTokens` / `SelectedOrActiveTurn` / `Hidden`) in `src/RpgForge.Presentation/scripts/SessionMode/SessionOverlay2D.cs` (depends on T036, T047)
- [X] T049 [US5] Wire `Iniciativa` tab (round counter, `Turno Anterior`/`Próximo Turno`, `Ordenar por Valor`, `Limpar` with confirmation, add selected token or free custom entry, manual up/down reorder, inline numeric value & free order label, active turn highlight), top-bar HUD density selector (dispatching `UpdateTacticalGridCommand` with optional `HudDensityMode`) and token inspector tracker bar (`0..2`) & condition tag (`0..12`) controls in `src/RpgForge.Presentation/scripts/SessionMode/SessionModeController.cs` (depends on T039, T047, T048)
- [X] T050 [US5] Run `dotnet build RpgForge.sln` and `dotnet test RpgForge.sln --no-build` verifying all M0–M3 tests (including US5 trackers & initiative) compile and pass with zero warnings (depends on T046–T049)

**Checkpoint**: All interactive Session Mode features (US1–US5) complete and verified by automated pure-C# tests

---

## Phase 8: User Story 6 - Empacotar Versão Distribuível Offline para Windows e Finalizar o `README.md` do MVP (Priority: P2)

**Goal**: Deliver reproducible Windows 64-bit self-contained packaging (`export_presets.cfg`, PowerShell 5.1 pipeline script with prerequisite detection for portable `.zip` and optional Inno Setup installer, `rpg-forge-setup.iss`) and update root `README.md` documenting the completed MVP (M0–M3).

**Independent Test**: Run `tools/packaging/package-windows.ps1 -CheckOnly` verifying preset and `.iss` validation plus accurate prerequisite detection (and run full packaging if templates/Inno Setup are installed); inspect root `README.md` confirming M0–M3 marked complete, 9-step MVP workflow, post-MVP Waves 1–3, and reproducible Windows commands.

### Implementation for User Story 6

- [X] T051 [P] [US6] Create Godot 4.8 `.NET` Windows x64 self-contained export preset (`Windows Desktop (x64)`, `x86_64`, `dotnet/embed_build_outputs=true`, `include_filter` for translations and asset packs) in `src/RpgForge.Presentation/export_presets.cfg`
- [X] T052 [P] [US6] Create Inno Setup 6 Windows installer definition (`PrivilegesRequired=lowest`, `x64compatible`, `BrazilianPortuguese`, Start Menu + optional Desktop shortcut, clean uninstaller) in `tools/packaging/rpg-forge-setup.iss`
- [X] T053 [US6] Create Windows PowerShell 5.1 packaging pipeline (`-Version`, `-CheckOnly`, `-SkipInstaller`, `-GodotExe`, `-OutputDir`, real Godot 4.8 `.NET` binary discovery avoiding `WinGet\Links\godot.exe`, prerequisite detection for `.NET 10`/export templates/`ISCC.exe`, Release build+test, self-contained export + `assets/packs` manifest/thumbnail copy, portable `.zip` + `.sha256`, optional automatic Inno Setup build or clear `pt-BR` guidance) in `tools/packaging/package-windows.ps1` (depends on T051, T052)
- [X] T054 [P] [US6] Update `README.md` at repository root in `pt-BR` reflecting MVP completion (`M0`, `M1`, `M2` e `M3` concluídos), all 4 integrated modules, the 9-step end-to-end MVP workflow (`docs/context/visao-produto-v1.0.md §5.1`), post-MVP Waves 1–3, and reproducible Windows setup, test, desktop run (outside WinGet link) and packaging instructions

**Checkpoint**: Packaging pipeline and final MVP documentation ready

---

## Phase 9: Polish & Cross-Cutting Concerns

**Purpose**: Final quality gates across localization, architecture isolation, full xUnit regression, Godot headless verification and packaging check

- [X] T055 [P] Audit `src/RpgForge.Presentation/localization/translations.csv`, `src/RpgForge.Presentation/scripts/SessionMode/*.cs` and `src/RpgForge.Presentation/scripts/Gallery/SessionGallerySection.cs` for zero hardcoded UI strings, zero duplicate/malformed CSV entries, zero `Godot` references in pure C# layers (`tests/RpgForge.Architecture.Tests/LayerIsolationTests.cs`), and zero Windows-only APIs in `src/`
- [X] T056 Run full solution build (`dotnet build RpgForge.sln` — 0 warnings, 0 errors) and full xUnit regression suite (`dotnet test RpgForge.sln --no-build`) across all M0, M1, M2 and M3 tests including the `< 3 s` performance benchmark (`10` sessions + `500` objects / `20` tokens)
- [X] T057 Run Godot 4.8 `.NET` console headless validation (`--headless --import` followed separately by `--headless --quit` verifying exit 0 and zero script/scene errors or leaks) and confirm `src/RpgForge.Presentation/assets/packs/core-m0/` and `src/RpgForge.Presentation/assets/packs/core-m2-scenes/` remain cleanly unmodified
- [X] T058 Run `powershell -ExecutionPolicy Bypass -File tools/packaging/package-windows.ps1 -CheckOnly` verifying exit `0` and structured validation of `export_presets.cfg`, `rpg-forge-setup.iss` and local environment prerequisite reporting per `specs/004-m3-session-mode/quickstart.md`

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 1 (Setup)**: No dependencies — starts immediately.
- **Phase 2 (Foundational)**: Depends on Phase 1 (`T001`–`T003`) — BLOCKS all user stories (`US1`–`US6`).
- **Phase 3 (US1 — P1 MVP)**: Depends on Phase 2 (`T004`–`T016`).
- **Phase 4 (US2 — P1)**: Depends on Phase 3 (`T021`, `T022`, `T024`) for session shell & bootstrap; domain/app tests (`T026`, `T027`) run in parallel.
- **Phase 5 (US3 — P1)**: Depends on Phase 4 (`T028`, `T030`, `T031`) for `SessionViewportStage` & `SessionModeController`.
- **Phase 6 (US4 — P1)**: Domain evaluator tests (`T041`) and command/service logic (`T042`, `T043`) depend only on Phase 2 + `T021`; UI integration (`T045`) joins `SessionModeScreen` after `T040`.
- **Phase 7 (US5 — P2)**: Depends on Phase 5 (`T036`, `T039`) for `SessionOverlay2D` & `SessionModeController`.
- **Phase 8 (US6 — P2)**: `T051`, `T052` and `T054` can run in parallel any time after Phase 1; `T053` depends on `T051` and `T052`.
- **Phase 9 (Polish)**: Depends on completion of Phases 3–8 (`T055`–`T058`).

### Parallel Opportunities

- **Phase 1**: `T002` and `T003` run in parallel once `T001` verifies baseline.
- **Phase 2**: `T004`, `T005`, `T006`, `T007`, `T008`, `T009`, `T010` and `T013` are independent files and can run in parallel before `T011`–`T016`.
- **US1**: `T017`, `T018` and `T019` test files can be authored in parallel.
- **US2**: `T026` and `T027` tests run in parallel; `T029` (`SceneAssetLoader`) can run alongside `T028` (`SessionModeService`).
- **US3**: `T033` and `T034` tests run in parallel; `T036` (`SessionOverlay2D`) and `T038` (`QuickSheetPanel`) can run in parallel after `T030`/`T031`.
- **US4**: `T041` (`DiceExpressionEvaluatorTests`) can be built immediately after `T012` in parallel with US1–US3!
- **US6**: `T051`, `T052` and `T054` run in parallel.

---

## Parallel Example: Phase 2 Foundational Models

```text
Launch independent domain files in parallel:
- T004: src/RpgForge.Domain/Dice/DiceModels.cs
- T005: src/RpgForge.Domain/Sessions/SessionEnums.cs
- T006: src/RpgForge.Domain/Sessions/TokenTrackerBar.cs
- T007: src/RpgForge.Domain/Sessions/SessionToken.cs
- T008: src/RpgForge.Domain/Sessions/SessionSceneOverrides.cs
- T009: src/RpgForge.Domain/Sessions/TacticalGridConfig.cs
- T010: src/RpgForge.Domain/Sessions/InitiativeTrackerState.cs
```

---

## Implementation Strategy

### MVP Core First (US1 → US2 → US3 → US4)

1. Complete **Phase 1 (Setup)** + **Phase 2 (Foundational)** → Pure C# dice evaluator, session aggregate, 25 `$type` commands and atomic repository ready.
2. Complete **Phase 3 (US1)** → 4th `Sessões` tab in Project Hub + safe lifecycle + zero base-scene mutation.
3. Complete **Phase 4 (US2)** + **Phase 5 (US3)** + **Phase 6 (US4)** → Complete P1 playable 3D tabletop + safe dice roller & history.

### Full M3 Closure (US5 → US6 → Polish)

4. Complete **Phase 7 (US5)** → Manual initiative, 1–2 free bars, condition tags and crisp HUD plaques (`SessionOverlay2D`).
5. Complete **Phase 8 (US6)** → Reproducible Windows 64-bit packaging (`export_presets.cfg`, `package-windows.ps1`, `rpg-forge-setup.iss`) and final MVP `README.md`.
6. Complete **Phase 9 (Polish)** → Full localization/architecture audit, `dotnet test`, Godot headless check and `-CheckOnly` packaging verification.

---

## Notes

- `[P]` marks tasks operating on separate files with no blocking dependency on incomplete tasks in the same batch.
- Never modify `specs/004-m3-session-mode/checklists/*.md` during `/speckit-implement`.
- Preserve `core-m0/` v2.0.0, `core-m2-scenes/` v1.0.0 and `project.json` `schemaVersion: 2` cleanly untouched.
- Never execute `WinGet\Links\godot.exe`; always use the real Godot 4.8 `.NET` console/GUI executable path.


---

## Phase 10: Convergence

**Purpose**: Close remaining partial gaps identified by `/speckit-converge` across Session Mode validation, Project Hub refresh ordering, roof floor-filtering, exported thumbnail loading, 3D ruler/token raycasting, and text-flush safety

- [X] T059 Validate `_sessionNameEdit.Text` in `TrySaveAsync()`, reflect uncommitted session-name edits in `HasUnsavedChanges`, and lock `_backBtn` and `_sessionNameEdit` while `IsSaving` in `src/RpgForge.Presentation/scripts/SessionMode/SessionModeController.cs` per FR-005, US1/AC7 (partial)
- [X] T060 Make `SceneGallerySection.RefreshAsync()` and `SessionGallerySection.RefreshAsync()` awaitable (`Task`) in `src/RpgForge.Presentation/scripts/Gallery/SceneGallerySection.cs`, `src/RpgForge.Presentation/scripts/Gallery/SessionGallerySection.cs`, and `src/RpgForge.Presentation/scripts/Gallery/ProjectGalleryController.cs` so `SceneGallery` refreshes before `SessionGallery` renders, and display `sessions.no_scenes_message` alongside the `"Ir para Cenários"` shortcut whenever the project has 0 scenes per FR-001, US1/AC2 (partial)
- [X] T061 Update `SessionViewportStage.ApplySceneOverridesAndFloors()` in `src/RpgForge.Presentation/scripts/SessionMode/SessionViewportStage.cs` to also hide `SceneStructuralSlot.Roof` objects (internal catalog and imported) on the active floor and disable their pick colliders when `_hideUpperFloors` is enabled per FR-010, US3/AC1 (partial)
- [X] T062 Update `SceneAssetLoader.LoadThumbnail()` in `src/RpgForge.Presentation/scripts/SceneBuilder/SceneAssetLoader.cs` to prioritize `res://assets/packs/<packFolder>/<thumbnailRelativePath>` via `ResourceLoader.Exists`/`ResourceLoader.Load<Texture2D>` with disk `Image.Load` fallback for exported `.pck` builds per plan: R-09, FR-026 (partial)
- [X] T063 Add `RaycastRulerPoint(Vector2 subPos)` in `src/RpgForge.Presentation/scripts/SessionMode/SessionViewportStage.cs` to hit visible 3D pick colliders before falling back to the active floor plane, and raycast the dragged token's own floor elevation plane (`GetFloorElevation(tok.FloorId)`) during token drags per FR-012, FR-008 (partial)
- [X] T064 Guard all `SpinBox.Apply()` calls in `FlushPendingTextEdits()` with `GodotObject.IsInstanceValid` and flush pending focused initiative entry inline `LineEdit` edits before save/exit in `src/RpgForge.Presentation/scripts/SessionMode/SessionModeController.cs` per FR-005, FR-017, FR-025 (partial)
