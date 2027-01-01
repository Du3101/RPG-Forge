---
description: "Lista de tarefas ordenada por dependência para o Marco M1 — Criador de Personagens Humanoides Modulares, Ficha Agnóstica e Documentação README"
---

# Tasks: Criador de Personagens Humanoides Modulares, Ficha Agnóstica e Documentação README (Marco M1)

**Input**: Documentos de design em `/specs/002-m1-character-creator/`

**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md), [quickstart.md](./quickstart.md), [contracts/character-document.schema.json](./contracts/character-document.schema.json), [contracts/asset-pack-v2.schema.json](./contracts/asset-pack-v2.schema.json), [contracts/modular-rig-contract-v2.md](./contracts/modular-rig-contract-v2.md), [contracts/application-commands-m1.md](./contracts/application-commands-m1.md)

**Tests**: Testes automatizados via xUnit (`dotnet test`) são **obrigatórios** pelo Princípio VIII da [Constituição v1.0.0](../../.specify/memory/constitution.md) para toda lógica nova nas camadas puras (`Domain`, `Application`, `Infrastructure`, `Architecture`).

**Organization**: Tarefas agrupadas por história de usuário (`US1`–`US5`) para permitir implementação, validação e entrega incremental independentes.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Pode executar em paralelo (arquivos distintos, sem dependência de tarefa incompleta)
- **[Story]**: História de usuário correspondente (`[US1]`..`[US5]`) apenas nas fases de história
- Toda tarefa inclui o caminho exato do(s) arquivo(s) alvo

## Path Conventions

- Núcleo puro C# (.NET 10): `src/RpgForge.Domain/`, `src/RpgForge.Application/`, `src/RpgForge.Infrastructure/`
- Camada visual Godot 4.8 `.NET`: `src/RpgForge.Presentation/`
- Testes xUnit: `tests/RpgForge.Domain.Tests/`, `tests/RpgForge.Application.Tests/`, `tests/RpgForge.Infrastructure.Tests/`, `tests/RpgForge.Architecture.Tests/`
- Ferramentas Blender: `tools/blender/`
- Documentação na raiz: `README.md`

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Verificação da linha de base do repositório e extensão do validador de caminhos seguros para texturas faciais `.png`.

- [X] T001 Verificar pré-requisitos locais (`.NET 10 SDK` via `global.json`, `Godot 4.8 .NET` binário real fora do atalho WinGet e `Blender 5.3.1`), compilar e confirmar suíte base `dotnet test RpgForge.sln` verde antes das alterações M1 em `RpgForge.sln`
- [X] T002 [P] Estender validação contra *path traversal* adicionando `IsSafeRelativeTexturePath` (extensão `.png`, caminho relativo sem raiz `/`/`\`, prefixo de unidade ou `..`) e `CombineTextureUnderRoot` em `src/RpgForge.Infrastructure/Persistence/SafePathValidator.cs`

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Modelo de domínio M1, catálogo de erros/avisos, portas da camada `Application`, descoberta multi-pack, resolvedor de *fallback* e testes de domínio que bloqueiam todas as histórias de usuário.

**⚠️ CRITICAL**: Nenhuma fase de história de usuário deve iniciar antes da conclusão desta fundação.

- [X] T003 Atualizar `AssetCategory` (`+CharacterHead`, `+FaceLayer`) e `CharacterEnums.cs` (`+CharacterRole` [`Pc`/`Npc`/`Enemy`], `+CharacterPose` [`Idle`/`Walk`/`Neutral`/`Combat`/`Seated`/`Prone`], `+FaceLayerCategory` [`Eyes`/`Eyebrows`/`Mouth`/`Detail`], `ModularSlot` [`Upper`/`Lower`/`Hands`/`Feet`], `AccessorySlot` substituindo `Head` por `Hair`/`Headwear`/`Facewear`/`Back`/`RightHand` sem alias `"head"` na transição `rigContractVersion 1.0.0 → 2.0.0`, e `SlotNames`) em `src/RpgForge.Domain/Assets/AssetCategory.cs` e `src/RpgForge.Domain/Characters/CharacterEnums.cs`
- [X] T004 [P] Expandir `ErrorCode` (`25` valores: +10 M1 `CharacterNotFound`, `CharacterFileCorrupted`, `CharacterNameEmpty`, `CharacterNameTooLong`, `InvalidHeightScale`, `InvalidColorFormat`, `FreeFieldKeyEmpty`, `FreeFieldLimitExceeded`, `ImportFileInvalid`, `ExportFailedIo`) e `WarningCode` (`6` valores: +3 M1 `ProjectMigratedFromM0`, `ProjectMigratedReadOnly`, `SomeCharactersCorrupted`) em `src/RpgForge.Domain/Common/AppErrors.cs`
- [X] T005 [P] Criar value objects `HexColor` (regex `^#[0-9A-Fa-f]{6}$`, normalizado `#RRGGBB` maiúsculo, erro `InvalidColorFormat`), `FaceConfig` (`HeadId`, `EyesId`, `EyebrowsId`, `MouthId` obrigatórios; `DetailId` opcional/anulável) e `CharacterColorPalette` (8 `HexColor` com padrões `#D4AD90`, `#3A2E26`, `#3B281E`, `#7A5236`, `#4A6588`, `#5C4A3C`, `#3C3028`, `#5C5442`) em `src/RpgForge.Domain/Characters/HexColor.cs`, `src/RpgForge.Domain/Characters/FaceConfig.cs` e `src/RpgForge.Domain/Characters/CharacterColorPalette.cs`
- [X] T006 Criar `CharacterAppearance` (`SilhouetteId` em `body_a`/`body_b`, `HeightScale` finito em `[0.85f, 1.15f]` padrão `1.0f` senão `InvalidHeightScale`, `Face`, `UpperPartId`, `LowerPartId`, `HandsPartId`, `FeetPartId`, `ActiveAccessoryIds` únicos em ordem ordinal máx. `5` / `1` por slot, `Colors`, igualdade estrutural por `SequenceEqual`) em `src/RpgForge.Domain/Characters/CharacterAppearance.cs`
- [X] T007 [P] Criar `FreeFieldEntry` (`Id != Guid.Empty`, `Key` com `Trim()` `1..60` chars senão `FreeFieldKeyEmpty`/`FreeFieldLimitExceeded`, `Value` `0..240` chars puramente informativo sem fórmulas) e `CharacterSheet` (`Name` `Trim()` `1..80` chars senão `CharacterNameEmpty`/`CharacterNameTooLong`, `Role`, `Age` `0..40`, `Occupation` `0..80`, `PhysicalDescription` `0..1000`, `Personality` `0..1000`, `Backstory` `0..4000`, `Equipment` `0..2000`, `Notes` `0..4000`, `FreeFields` ordenada máx. `50` itens senão `FreeFieldLimitExceeded`, igualdade estrutural por `SequenceEqual`) em `src/RpgForge.Domain/Characters/CharacterSheet.cs`
- [X] T008 Criar `CharacterDocument` (`CurrentSchemaVersion = 1`, `Id != Guid.Empty`, `CreatedAtUtc`, `UpdatedAtUtc >= CreatedAtUtc`, `PreferredPose` padrão `Idle`, `Appearance`, `Sheet`), `CharacterSummary` (`Id`, `Name`, `Role`, `Occupation`, `SkinHex`, `HairHex`, `UpperHex`, `LowerHex`, `UpdatedAtUtc`) e `CharacterExportPackage` (`SchemaVersion = 1`, `Format = "rpgforge-character-export"`, `ExportedAtUtc`, `Character`) em `src/RpgForge.Domain/Characters/CharacterDocument.cs` e `src/RpgForge.Domain/Characters/CharacterExportPackage.cs`
- [X] T009 Evoluir `AssetPackManifest` e `AssetDefinition` adicionando `bool HidesHair = false`, `string? TextureRelativePath = null`, `IReadOnlyList<AppearancePresetDefinition> Presets` e record `AppearancePresetDefinition(Id, DisplayNameKey, SettingTags, TemplateAppearance)` em `src/RpgForge.Domain/Assets/AssetPackManifest.cs`
- [X] T010 [P] Evoluir `ProjectDocument` para `CurrentSchemaVersion = 2` (removendo `ProofCharacter` no `v2`, preservando `Id`, `Name`, `CreatedAtUtc`, `UpdatedAtUtc`, `VisualProfile`, mantendo `ModularCharacterConfig` para leitura legada v1) em `src/RpgForge.Domain/Projects/ProjectDocument.cs`
- [X] T011 Evoluir portas da camada `Application` (`ICharacterRepository`, `ICharacterTransferService`, `IProjectMigrationService`, `ICharacterGalleryService`, `ICharacterEditorService`, `IAssetCatalog` estendido com `GetHeads`, `GetFaceLayers`, `GetPresets`, `SearchAssets`, `ResolveTexturePath`, e `OpenProjectResult` carregando personagem migrado em memória sob `ProjectMigratedReadOnly`) em `src/RpgForge.Application/Abstractions/Ports.cs`
- [X] T012 Evoluir `JsonAssetCatalog` para descoberta multi-pacote (`assets/packs/*/pack.json`), leitura de `CharacterHead`, `FaceLayer` (validado via `SafePathValidator.IsSafeRelativeTexturePath`), `hidesHair`, `presets`, busca textual *case-insensitive* (nome/chaves e tags) e múltiplas tags em lógica `OR` combinada em `AND` com categoria/slot e busca em `src/RpgForge.Infrastructure/Assets/JsonAssetCatalog.cs`
- [X] T013 Implementar `CharacterFallbackResolver` cobrindo todos os 11 campos de aparência (`SilhouetteId → body_a`, `HeadId → core.m1.head.classic`, `EyesId → core.m1.face.eyes.determined`, `EyebrowsId → core.m1.face.brows.neutral`, `MouthId → core.m1.face.mouth.neutral`, `DetailId inválido → null`, `UpperPartId → core.m0.upper.jacket`, `LowerPartId → core.m0.lower.jeans`, `HandsPartId → core.m1.hands.bare`, `FeetPartId → core.m1.feet.boots_urban`, `ActiveAccessoryIds` omitindo ausentes/incompatíveis e mantendo 1º ordinal por `AccessorySlot`) emitindo `WarningCode.MissingAssetFallbackApplied` em `src/RpgForge.Application/Services/CharacterFallbackResolver.cs`
- [X] T014 Escrever testes unitários de domínio para `HexColor`, `FaceConfig`, `CharacterColorPalette`, `CharacterAppearance`, `CharacterSheet`/`FreeFieldEntry` e `CharacterDocument`/`CharacterExportPackage`, atualizando testes M0 de `AccessorySlot.Head` para `Headwear`, em `tests/RpgForge.Domain.Tests/CharacterDomainM1Tests.cs` e `tests/RpgForge.Domain.Tests/ModularCharacterConfigTests.cs`, e testes unitários de `CharacterFallbackResolver` (todos os 11 campos de aparência + `MissingAssetFallbackApplied`) em `tests/RpgForge.Application.Tests/CharacterFallbackResolverTests.cs`

**Checkpoint**: Fundação de domínio, portas, catálogo multi-pack e *fallback* pronta — histórias de usuário podem avançar.

---

## Phase 3: User Story 1 - Gerenciar Múltiplos Personagens no Projeto Local com Compatibilidade M0 (Priority: P1) 🎯 MVP

**Goal**: Permitir abrir projetos novos ou legados do Marco M0 (migração automática com backup e tolerância a somente leitura), navegar pela Galeria de Personagens (busca, filtro por papel, estado vazio, cartões leves) e criar, duplicar, excluir e gerenciar múltiplos personagens com gravação imediata e isolamento de falhas.

**Independent Test**: Abrir um projeto vazio (estado vazio amigável em `pt-BR`) e um projeto legado do Marco M0 (`schemaVersion: 1`), confirmar backup `project.json.m0-backup.<timestamp>` e personagem preservado na galeria, criar/duplicar múltiplos personagens (`PJ`, `NPC`, `Inimigo`), testar busca e filtro por papel, excluir com confirmação (e `Esc` cancelando), corromper um arquivo isolado em `characters/` e reabrir verificando persistência intacta.

### Tests for User Story 1

- [X] T015 [P] [US1] Escrever testes de persistência individual (`characters/<id>.json`), isolamento de corrupção (`SomeCharactersCorrupted` preservando arquivos intactos) e migração automática M0 → M1 (backup `project.json.m0-backup.<timestamp>`, defaults canônicos `migration.m0_default_character_name`, `core.m0.acc.cap` em `headwear` sem *fallback* e modo somente leitura `ProjectMigratedReadOnly`) em `tests/RpgForge.Infrastructure.Tests/JsonCharacterRepositoryTests.cs` e `tests/RpgForge.Infrastructure.Tests/ProjectMigrationTests.cs`
- [X] T016 [P] [US1] Escrever testes de `CharacterGalleryService` (ordenação padrão `UpdatedAtUtc` desc + desempate `Name`/`Id`, busca/filtro por papel, criação `"Novo Personagem [N]"`, duplicação `"<Nome> (Cópia [N])"` máx. `80` chars, exclusão, e modo somente leitura `ProjectMigratedReadOnly` exibindo personagem em memória e retornando `SaveFailedPermission` em escritas) em `tests/RpgForge.Application.Tests/CharacterGalleryServiceTests.cs`

### Implementation for User Story 1

- [X] T017 [US1] Implementar `JsonCharacterRepository` (`characters/<id>.json` via `AtomicFileWriter` + `.bak`, `ListAsync` isolando corrompidos/incompatíveis sem alterá-los e emitindo `SomeCharactersCorrupted` com contagem em `Params`, `LoadAsync`, `SaveAsync`, `DeleteAsync`) em `src/RpgForge.Infrastructure/Persistence/JsonCharacterRepository.cs`
- [X] T018 [US1] Implementar `ProjectMigrationService` (backup `project.json.m0-backup.<yyyyMMddHHmmssfff>`, conversão M0 v1 → `CharacterDocument` v1 com defaults `R-01` e `core.m0.acc.cap` em `headwear` sem *fallback*, gravação atômica de `characters/<id>.json` e `project.json` v2 retornando `ProjectMigratedFromM0`, e fallback em memória `ProjectMigratedReadOnly`) em `src/RpgForge.Infrastructure/Persistence/ProjectMigrationService.cs`
- [X] T019 [US1] Atualizar `JsonProjectRepository` para gravar `project.json` `schemaVersion: 2`, detectar `schemaVersion: 1` acionando `IProjectMigrationService` e rejeitar versões ausentes/`<= 0`/`> 2` com `UnsupportedSchemaVersion`, atualizando os testes em `src/RpgForge.Infrastructure/Persistence/JsonProjectRepository.cs` e `tests/RpgForge.Infrastructure.Tests/JsonProjectRepositoryTests.cs`
- [X] T020 [US1] Implementar `CharacterGalleryService` (ordenação `UpdatedAtUtc` desc + desempate `Name`/`Id`, busca *case-insensitive*, filtro por `CharacterRole`, criação `"Novo Personagem [N]"` e duplicação `"<Nome> (Cópia [N])"` máx. `80` chars com gravação imediata `Q4`, exclusão imediata após confirmação, suporte a personagem em memória sob `ProjectMigratedReadOnly` falhando escritas com `SaveFailedPermission`) em `src/RpgForge.Application/Services/CharacterGalleryService.cs`
- [X] T021 [US1] Atualizar `ProjectWorkspaceService` para integrar `project.json` v2, migração M0 → M1 e coordenação Home ↔ Galeria ↔ Criador, atualizando os testes de ciclo de vida em `src/RpgForge.Application/Services/ProjectWorkspaceService.cs` e `tests/RpgForge.Application.Tests/ProjectLifecycleTests.cs`
- [X] T022 [P] [US1] Adicionar chaves `i18n` (`pt-BR`) da Galeria, migração M0, criação/duplicação, `25` erros e `6` avisos em `src/RpgForge.Presentation/localization/translations.csv` e expandir `src/RpgForge.Presentation/scripts/Localization/ErrorMessageMapper.cs`
- [X] T023 [US1] Criar cena `ProjectGalleryScreen.tscn` e controlador `ProjectGalleryController.cs` (estado vazio amigável, busca, filtro `Todos`/`PJ`/`NPC`/`Inimigo`, cartões leves com nome, selo de papel, ocupação e 4 amostras `SkinHex`/`HairHex`/`UpperHex`/`LowerHex`, ações Criar/Abrir/Duplicar/Excluir/Voltar ao início, confirmação de exclusão cancelável com `Esc`, bloqueio `isBusy` contra cliques duplicados e banner de avisos `ProjectMigratedFromM0`/`ProjectMigratedReadOnly`/`SomeCharactersCorrupted`) em `src/RpgForge.Presentation/scenes/ProjectGalleryScreen.tscn` e `src/RpgForge.Presentation/scripts/Gallery/ProjectGalleryController.cs`
- [X] T024 [US1] Atualizar composição de serviços em `AppBootstrap.cs` e roteamento `HomeScreen ↔ ProjectGalleryScreen` (com o fluxo completo do botão `Abrir` conectado ao `CharacterEditorScreen` em `T041`) em `src/RpgForge.Presentation/scripts/AppBootstrap.cs`, `src/RpgForge.Presentation/scenes/Main.tscn` e `src/RpgForge.Presentation/scripts/MainController.cs`

**Checkpoint**: User Story 1 completa — Galeria de Personagens, CRUD imediato, isolamento de corrupção e migração automática M0 → M1 operáveis e testáveis independentemente (incremento MVP).

---

## Phase 4: User Story 2 - Personalizar Personagem Humanoide Modular Multi-Ambientação (Priority: P1)

**Goal**: Expandir o pacote `core-m0` para `v2.0.0` (**57 opções modulares + 3 presets** nos 3 eixos temáticos), implementar composição facial `64×64` em camadas, tingimento em tempo real por máscara alpha no `psx_surface.gdshader`, escala global `[0.85, 1.15]`, 5 slots de acessórios rígidos (com `hidesHair`), 6 poses/animações e comandos de aparência/pose serializáveis `$type`.

**Independent Test**: Carregar o pacote `core-m0` v2 no catálogo e no `ModularCharacterView`, alternar `Corpo A`/`Corpo B` e escala `0,85×`/`1,15×`, trocar entre 3 cabeças e feições `64×64`, misturar peças dos 3 eixos nos 4 segmentos, equipar os 5 acessórios validando ocultação/restauração do cabelo com `helmet_medieval` (`hidesHair: true`), aplicar cores via máscara alpha e alternar as 6 poses/animações com `0` normais invertidas, `skins/use_named_skins=true` e `<= 1.900` tris.

### Tests for User Story 2

- [X] T025 [P] [US2] Escrever testes de contrato do catálogo v2 (`core-m0` `packVersion: "2.0.0"`, `rigContractVersion: "2.0.0"`, 8 IDs M0 preservados com `core.m0.acc.cap` em `headwear`, 57 opções modulares + 3 presets nos 3 eixos, caminhos `.glb`/`.png` seguros existentes no disco, `hidesHair: true` em `helmet_medieval`, busca textual e múltiplas tags em `OR` + `AND` com categoria/slot) e testes negativos anti-*path traversal* de `SafePathValidator` (`IsSafeRelativeTexturePath`/`CombineTextureUnderRoot` rejeitando `..`, caminhos absolutos, prefixo `C:`, `.glb` como textura e `.png` como modelo) em `tests/RpgForge.Infrastructure.Tests/CoreM0AssetPackTests.cs`, `tests/RpgForge.Infrastructure.Tests/JsonAssetCatalogTests.cs` e `tests/RpgForge.Infrastructure.Tests/SafePathValidatorTests.cs`
- [X] T026 [P] [US2] Escrever testes dos comandos de aparência (`SelectSilhouetteCommand`, `SetHeightScaleCommand`, `UpdateFaceCommand`, `EquipGarmentCommand` nos 4 slots, `ToggleAccessoryCommand` nos 5 slots preservando `hair` + `headwear`, `SetColorPaletteCommand`, `ApplyAppearancePresetCommand`, `SetCharacterPoseCommand`) e serialização `$type` em `tests/RpgForge.Application.Tests/ModularCharacterCommandsTests.cs`

### Implementation for User Story 2

- [X] T027 [US2] Estender `tools/blender/generate_m0_rig_assets.py` para gerar todas as **57 opções modulares + 6 poses/animações** em `src/RpgForge.Presentation/assets/packs/core-m0/` (2 silhuetas pescoço-only `body_a`/`body_b`, 3 cabeças `classic`/`angular`/`round` UV 360°, 16 PNGs `64×64` RGBA `core.m1.face.*`, 19 segmentos deformáveis `upper`/`lower`/`hands`/`feet` para `body_a`/`body_b` com costuras `Rig Contract v2 §2` e máscaras alpha, 17 acessórios rígidos nos 5 slots, `humanoid_rig_base.glb` com 6 trilhas NLA `Idle`/`Walk`/`Neutral`/`Combat`/`Seated`/`Prone`, `0` normais invertidas e `<= 1.900` tris montado) e atualizar `src/RpgForge.Presentation/assets/packs/core-m0/pack.json` (`v2.0.0`) com os 57 ativos e 3 presets
- [X] T028 [US2] Executar geração headless Blender 5.3.1 (`generate_m0_rig_assets.py`) e importação headless Godot 4.8 (`--headless --import` sem `--quit`), verificando `0` normais invertidas, `<= 1.900` triângulos no pior caso montado e `skins/use_named_skins=true` em `100%` dos `.glb.import` deformáveis sob `src/RpgForge.Presentation/assets/packs/core-m0/`
- [X] T029 [P] [US2] Evoluir `psx_surface.gdshader` aplicando tingimento por máscara alpha (`ALBEDO = mix(tex.rgb, tex.rgb * albedo_color.rgb, tex.a);`) mantendo compatibilidade com PNGs opacos RGB e nitidez *nearest-neighbor* em `src/RpgForge.Presentation/shaders/psx_surface.gdshader`
- [X] T030 [P] [US2] Implementar `FaceTextureCompositor` compondo camadas PNG `64×64` RGBA em memória (`base pele` `SkinHex` → `eyebrows` `HairHex` → `eyes` esclera + íris `EyesHex` → `mouth` → `detail` opcional `beard` `HairHex`/outros) via `Godot.Image` + `ImageTexture` com cache `(FaceConfig, SkinHex, EyesHex, HairHex)` em `src/RpgForge.Presentation/scripts/Characters/FaceTextureCompositor.cs`
- [X] T031 [US2] Evoluir `IAppCommand.cs` e `CharacterCommands.cs` com os comandos de aparência e pose M1 (`SelectSilhouetteCommand`, `SetHeightScaleCommand`, `UpdateFaceCommand`, `EquipGarmentCommand`, `ToggleAccessoryCommand`, `SetColorPaletteCommand`, `ApplyAppearancePresetCommand`, `SetCharacterPoseCommand`, discriminadores `$type` e `TargetCharacterId`) em `src/RpgForge.Application/Commands/IAppCommand.cs` e `src/RpgForge.Application/Commands/CharacterCommands.cs`
- [X] T032 [US2] Evoluir `ModularCharacterView.cs` para montar silhueta, cabeça com `FaceTextureCompositor`, 4 segmentos deformáveis (`hands` aplicando `SkinHex` em `core.m1.hands.bare` e `HandsHex` em luvas), 5 slots `BoneAttachment3D` ocultando `hair` quando `headwear.HidesHair == true` sem perder seleção, tingimento por `albedo_color`, escala uniforme `[0.85, 1.15]` na raiz `(0,0,0)` e reprodução das 6 poses/animações (`Idle`, `Walk`, `Neutral`, `Combat`, `Seated`, `Prone`) em `src/RpgForge.Presentation/scripts/Characters/ModularCharacterView.cs`
- [X] T033 [US2] Adicionar chaves `i18n` (`pt-BR`) dos 57 ativos modulares, 3 presets, paletas de cores, aviso `editor.hair_hidden_by_headwear` e rótulos do catálogo/poses em `src/RpgForge.Presentation/localization/translations.csv`

**Checkpoint**: User Story 2 completa — catálogo v2 de 57 opções + 3 presets, composição facial, tingimento alpha, `hidesHair`, escala e 6 poses/animações prontos.

---

## Phase 5: User Story 3 - Preencher Ficha Agnóstica a Sistemas e Controlar Poses, Animações e Desfazer/Refazer (Priority: P2)

**Goal**: Entregar a tela dedicada `CharacterEditorScreen` com abas `Aparência` (com *progressive disclosure*, filtros `OR` + busca e aviso `hidesHair`), `Cores`, `Poses` e `Ficha` (9 campos fixos + até 50 campos livres chave-valor sem fórmulas), `UndoRedoCommandHistory` (cap `100`), salvamento explícito condicional (`Ctrl+S`/botão) e diálogo Salvar/Descartar/Cancelar (`Esc`).

**Independent Test**: Abrir um personagem no Criador 3D, percorrer as 6 poses/animações e os 3 perfis visuais com câmera orbital, editar os 9 campos fixos e manipular campos livres (adicionar, editar, reordenar, remover), testar `R`/`Ctrl+Z`/`Ctrl+Y` dentro e fora de campos de texto, verificar Undo/Redo até 50+ passos limpando `IsDirty` ao voltar ao snapshot salvo, testar `CharacterNameEmpty`, simular falha parcial de salvamento e confirmar preservação após fechar e reabrir o aplicativo.

### Tests for User Story 3

- [X] T034 [P] [US3] Escrever testes de `UndoRedoCommandHistory` (capacidade `100`, descarte do mais antigo, limpeza de redo, `IsDirty` estrutural limpando ao desfazer até snapshot salvo) e `SheetCommands` (`UpdateSheetFieldsCommand`, `AddFreeFieldCommand`, `UpdateFreeFieldCommand`, `RemoveFreeFieldCommand`, `ReorderFreeFieldCommand`, limites `1..60`/`0..240`/máx. `50`, zero fórmulas) em `tests/RpgForge.Application.Tests/UndoRedoAndSheetCommandsTests.cs`
- [X] T035 [P] [US3] Escrever testes de `CharacterEditorService` (abertura com *fallback* marcando `IsDirty = true` sem sobrescrever arquivo, `VisualProfile` fora do Undo/Redo porém em `IsDirty` e revertido em `DiscardUnsavedChanges`, bloqueio `CharacterNameEmpty`, escrita condicional `characters/<id>.json` → `project.json` v2 com atualização independente em falha parcial) em `tests/RpgForge.Application.Tests/CharacterEditorServiceTests.cs` e atualizar `tests/RpgForge.Application.Tests/VisualProfileCommandTests.cs` e `tests/RpgForge.Application.Tests/ProjectSaveAndRecoveryTests.cs`

### Implementation for User Story 3

- [X] T036 [P] [US3] Implementar `SheetCommands.cs` (`UpdateSheetFieldsCommand`, `AddFreeFieldCommand`, `UpdateFreeFieldCommand`, `RemoveFreeFieldCommand`, `ReorderFreeFieldCommand`) e registrar os 5 discriminadores `$type` em `src/RpgForge.Application/Commands/SheetCommands.cs` e `src/RpgForge.Application/Commands/IAppCommand.cs`
- [X] T037 [US3] Implementar `UndoRedoCommandHistory` (pilhas snapshot `Before`/`After` de `CharacterDocument`, cap `100`, `Push`, `Undo`, `Redo`, `Clear`, `CanUndo`, `CanRedo`) em `src/RpgForge.Application/Commands/UndoRedoCommandHistory.cs` e remover o legado substituído `src/RpgForge.Application/Commands/CommandHistory.cs` (após confirmar zero referências)
- [X] T038 [US3] Implementar `CharacterEditorService` (abertura com `CharacterFallbackResolver` marcando `IsDirty = true` sem sobrescrever disco, aplicação dos 14 comandos `IAppCommand`, `Undo`/`Redo`, `VisualProfile` fora do Undo/Redo porém em `IsDirty`/`DiscardUnsavedChanges`, validação `CharacterNameEmpty`, escrita condicional `characters/<id>.json` primeiro e `project.json` v2 depois com atualização independente de `_lastSavedCharacter`/`_lastSavedVisualProfile` em falha parcial) em `src/RpgForge.Application/Services/CharacterEditorService.cs`
- [X] T039 [P] [US3] Adicionar chaves `i18n` (`pt-BR`) da aba `Ficha`, campos livres, Undo/Redo, atalhos e diálogos de saída/descarte em `src/RpgForge.Presentation/localization/translations.csv`
- [X] T040 [US3] Criar cena `CharacterEditorScreen.tscn` e controlador `CharacterEditorController.cs` (responsivo `1280×720`–`1920×1080` com `ScrollContainer` e `Viewport3DScene`, barra superior com Voltar à galeria, Desfazer/Refazer, indicador `IsDirty` e Salvar bloqueado por `isBusy`, abas `Aparência` [presets rápidos + silhueta/altura no topo, seções recolhíveis Rosto/Vestuário/Acessórios, aviso `editor.hair_hidden_by_headwear`, filtros tags `OR` + busca], `Cores` [presets + 8 cores], `Poses` [6 poses + perfil visual + reenquadrar] e `Ficha` [9 campos fixos + CRUD/reordenação de campos livres], precedência nativa de `R`/`Ctrl+Z`/`Ctrl+Y` em qualquer `LineEdit`/`TextEdit`, consolidação ao perder foco/`Enter`, *flush* imediato em `Ctrl+S`/`Salvar`, foco em `Nome` quando `CharacterNameEmpty` e modal Salvar/Descartar/Cancelar com `Esc`) em `src/RpgForge.Presentation/scenes/CharacterEditorScreen.tscn` e `src/RpgForge.Presentation/scripts/Workspace/CharacterEditorController.cs`
- [X] T041 [US3] Compor `CharacterEditorService` e `UndoRedoCommandHistory` em `src/RpgForge.Presentation/scripts/AppBootstrap.cs`, integrar `CharacterEditorScreen` (incluindo botão `Abrir` da Galeria) em `src/RpgForge.Presentation/scenes/Main.tscn` e `src/RpgForge.Presentation/scripts/MainController.cs` (navegação Galeria ↔ Criador, confirmação Salvar/Descartar/Cancelar ao voltar à galeria, voltar ao início ou `NotificationWMCloseRequest`, preservando personagem criado na Galeria ao descartar e cancelando saída em erro/`CharacterNameEmpty`) e remover os artefatos substituídos `src/RpgForge.Presentation/scenes/WorkspaceScreen.tscn` e `src/RpgForge.Presentation/scripts/Workspace/WorkspaceController.cs`

**Checkpoint**: User Story 3 completa — Criador 3D completo com ficha agnóstica, Undo/Redo (100 passos), salvamento condicional e proteções de saída integrados. Solução `RpgForge.sln` deve compilar integralmente a partir daqui.

---

## Phase 6: User Story 4 - Exportar e Importar Personagens entre Projetos Locais com Segurança (Priority: P2)

**Goal**: Permitir exportar personagens individuais em `.rpgchar.json` (`schemaVersion: 1`, `format: "rpgforge-character-export"`) e importá-los em projetos locais com validação estrita, novo `Guid`, desambiguação `(Importado [N])`, limite defensivo de `512 KB` e *fallback* seguro sem alterar o arquivo de origem.

**Independent Test**: Exportar um personagem completo para `.rpgchar.json`, importar em outro projeto (e duas vezes no mesmo projeto verificando `(Importado)`/`(Importado 2)`), tentar importar JSON malformado/`schemaVersion: 99`/arquivo `> 512 KB` (recusa amigável sem crash) e importar um arquivo com peça inexistente (gravação normalizada imediata com `MissingAssetFallbackApplied` e arquivo de origem intocado).

### Tests for User Story 4

- [X] T042 [P] [US4] Escrever testes de exportação/importação `.rpgchar.json` (round-trip fiel, novo `Guid` para personagem e campos livres, sufixo `(Importado)`/`(Importado 2)` em colisão máx. `80` chars, rejeição de JSON malformado/`format` inválido/`schemaVersion != 1`/arquivo `> 512 KB` com `ImportFileInvalid`, falha de I/O `ExportFailedIo`, *fallback* dos 11 campos gravando novo `characters/<id>.json` normalizado com `MissingAssetFallbackApplied` e preservando `.rpgchar.json` original intacto) em `tests/RpgForge.Infrastructure.Tests/JsonCharacterTransferServiceTests.cs`

### Implementation for User Story 4

- [X] T043 [US4] Implementar `JsonCharacterTransferService` (escrita atômica `.rpgchar.json` `schemaVersion: 1`/`format: "rpgforge-character-export"`, limite defensivo `512 KB` na leitura, validação estrita de schema/invariantes, geração de novos `Guid`s, desambiguação `(Importado [N])` e *fallback* via `CharacterFallbackResolver` gravando novo `characters/<id>.json` sem alterar origem) em `src/RpgForge.Infrastructure/Persistence/JsonCharacterTransferService.cs`
- [X] T044 [US4] Compor `JsonCharacterTransferService` em `src/RpgForge.Presentation/scripts/AppBootstrap.cs` e integrar diálogos nativos (`use_native_dialog = true`, filtro `*.rpgchar.json`, cancelável com `Esc`) de Exportar/Importar em `src/RpgForge.Presentation/scripts/Gallery/ProjectGalleryController.cs` (e Exportar em `src/RpgForge.Presentation/scripts/Workspace/CharacterEditorController.cs`) com bloqueio `isBusy`, toasts de confirmação/aviso (`MissingAssetFallbackApplied`) e tratamento de erros (`ImportFileInvalid`/`ExportFailedIo`)

**Checkpoint**: User Story 4 completa — exportação e importação portável entre projetos locais validadas e protegidas contra arquivos inválidos ou ativos ausentes.

---

## Phase 7: User Story 5 - Documentação Inicial do Repositório (`README.md`) (Priority: P3)

**Goal**: Publicar um `README.md` completo em português do Brasil na raiz do repositório cobrindo produto, direção artística, arquitetura, roadmap, pré-requisitos e comandos passo a passo no Windows (incluindo execução fora do atalho WinGet).

**Independent Test**: Ler o `README.md` na raiz e confirmar presença de todas as seções obrigatórias, links relativos válidos e execução exata dos comandos listados em ambiente Windows preparado.

- [X] T045 [P] [US5] Criar `README.md` completo em português do Brasil na raiz do repositório cobrindo visão geral (codinome provisório `"RPG Forge"`), direção artística PSX modernizada, arquitetura em 4 camadas, status do roadmap (`M0` concluído, `M1`, `M2`, `M3` e Ondas 1–3), pré-requisitos (`.NET 10 SDK`, `Godot 4.8 .NET`, `Blender 5.3.1`), comandos passo a passo no Windows (Blender headless, `dotnet build`/`dotnet test`, Godot `--headless --import` sem `--quit` e execução direta de `Godot_v4.8-stable_mono_win64.exe` explicando o bug do atalho `WinGet\Links\godot.exe`), árvore de pastas e links relativos para `docs/context/visao-produto-v1.0.md` e `.specify/memory/constitution.md` em `README.md`

**Checkpoint**: User Story 5 completa — repositório documentado e pronto para onboarding.

---

## Phase 8: Polish & Cross-Cutting Concerns

**Purpose**: Limpeza de resíduos do Marco M0, auditoria `i18n` e arquitetural, build/testes completos, verificação automatizada headless da matriz `SC-003` e validação ponta-a-ponta do `quickstart.md`.

- [X] T046 [P] Revisar referências residuais do M0 (`project.godot`, `Main.tscn`, `HomeScreen.tscn`, `RpgForge.Presentation.csproj`, `.uid` órfãos) confirmando limpeza total após remoção de `WorkspaceScreen` em `src/RpgForge.Presentation/project.godot` e `src/RpgForge.Presentation/RpgForge.Presentation.csproj`
- [X] T047 [P] Auditar localização `i18n` (`0` strings hardcoded em `.cs`/`.tscn`, chaves completas em `translations.csv`, `app.display_name = "RPG Forge"`) e validar isolamento arquitetural (`0` referências `Godot` em `Domain`/`Application`/`Infrastructure`) em `src/RpgForge.Presentation/localization/translations.csv` e `tests/RpgForge.Architecture.Tests/LayerIsolationTests.cs`
- [X] T048 Compilar `dotnet build RpgForge.sln` (`0` avisos, `0` erros) e executar `dotnet test RpgForge.sln` (`100%` verde nas 4 suítes `Domain`, `Application`, `Infrastructure`, `Architecture`) em `RpgForge.sln`
- [X] T049 Executar verificação automatizada headless M1 no Godot 4.8 (`--headless --import` + script temporário validando matriz representativa `SC-003` cruzando `body_a`/`body_b`, 3 cabeças, 3 combinações multi-eixo nos 4 segmentos, 5 slots com `hidesHair: true`/`false`, escalas `0,85×`/`1,15×`, 6 poses e 3 perfis visuais — confirmando `0` erros, `18` ossos, `<= 1.900` tris, `skins/use_named_skins=true` e `Aabb.Position.Y >= -0.02` — além de cronometrar abertura e filtragem de um projeto com 20 personagens para `SC-002 < 3 s`, removendo o script temporário ao final) em `src/RpgForge.Presentation/`
- [X] T050 Executar validação ponta-a-ponta de `specs/002-m1-character-creator/quickstart.md` (`US1`–`US5`, `SC-001`–`SC-010`, `>= 60 FPS` em `1920×1080`, responsividade `1280×720`, operação 100% offline, limiares visuais de costura/atravessamento/descolamento e comandos do `README.md`) em `specs/002-m1-character-creator/quickstart.md`

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 1 (Setup — `T001`–`T002`)**: Sem dependências; inicia imediatamente.
- **Phase 2 (Foundational — `T003`–`T014`)**: Depende de `T001`–`T002` e bloqueia todas as histórias de usuário.
- **Phase 3 (`US1` — `T015`–`T024`)**: Depende da Phase 2.
- **Phase 4 (`US2` — `T025`–`T033`)**: Depende da Phase 2 (independente de `US1`, mas integra-se ao editor na Phase 5).
- **Phase 5 (`US3` — `T034`–`T041`)**: Depende de `US1` (navegação Galeria ↔ Criador e `Main.tscn`/`MainController.cs`) e `US2` (`ModularCharacterView`, `CharacterCommands` e chaves `i18n` do catálogo v2).
- **Phase 6 (`US4` — `T042`–`T044`)**: Depende de `US1` (`ProjectGalleryController`) e `US3` (`CharacterEditorController` para ação Exportar).
- **Phase 7 (`US5` — `T045`)**: Independente de código; pode rodar em paralelo após `T001` (preferível revisar comandos finais antes de `T050`).
- **Phase 8 (Polish — `T046`–`T050`)**: Depende da conclusão de `US1`–`US5`.

### Compilação Incremental Durante a Transição M0 → M1

> **Nota operacional:** Como `T003` substitui `AccessorySlot.Head` por `Headwear` e `T010` evolui `ProjectDocument` para `schemaVersion: 2` (removendo `ProofCharacter`), os projetos downstream (`Presentation` e testes antigos ainda referenciando `WorkspaceScreen`/M0) podem apresentar erros temporários de compilação enquanto `T017`–`T041` estiverem em andamento. Valide incrementalmente com `dotnet build` / `dotnet test` por camada (`Domain`, `Application`, `Infrastructure`) até a integração final de `T041`, ponto em que `RpgForge.sln` inteira volta a compilar limpa e `T048` confirma `0` avisos, `0` erros e `100%` dos testes verdes.

### Parallel Opportunities

- **Phase 1**: `T002` pode rodar junto de `T001` se já não houver conflito de edição.
- **Phase 2**: Após `T003` (`CharacterEnums`/`AssetCategory`), `T004`, `T005`, `T007` e `T010` podem rodar em paralelo; em seguida `T006` (depende de `T005`), e então `T008` e `T009` (dependem de `T006`–`T007`) em paralelo.
- **US1**: `T015`, `T016` e `T022` são paralelizáveis antes da integração em `T023`/`T024`.
- **US2**: `T025`, `T026`, `T029` e `T030` são paralelizáveis com a preparação de `T027`.
- **US3**: `T034`, `T035`, `T036` e `T039` são paralelizáveis antes de `T038`/`T040`/`T041`.
- **US5**: `T045` (`README.md`) pode ser escrita em paralelo com qualquer fase de implementação.
- **Phase 8**: `T046` e `T047` rodam em paralelo antes de `T048` → `T049` → `T050`.

---

## Parallel Examples

### Phase 2 (Foundational)

```text
Paralelo após T003:
- T004: src/RpgForge.Domain/Common/AppErrors.cs
- T005: src/RpgForge.Domain/Characters/HexColor.cs, FaceConfig.cs, CharacterColorPalette.cs
- T007: src/RpgForge.Domain/Characters/CharacterSheet.cs
- T010: src/RpgForge.Domain/Projects/ProjectDocument.cs

Após T005:
- T006: src/RpgForge.Domain/Characters/CharacterAppearance.cs

Paralelo após T006 e T007:
- T008: src/RpgForge.Domain/Characters/CharacterDocument.cs, CharacterExportPackage.cs
- T009: src/RpgForge.Domain/Assets/AssetPackManifest.cs
```

### User Story 1 (`US1`)

```text
Paralelo:
- T015: tests/RpgForge.Infrastructure.Tests/JsonCharacterRepositoryTests.cs, ProjectMigrationTests.cs
- T016: tests/RpgForge.Application.Tests/CharacterGalleryServiceTests.cs
- T022: src/RpgForge.Presentation/localization/translations.csv, ErrorMessageMapper.cs
```

### User Story 2 (`US2`)

```text
Paralelo:
- T025: tests/RpgForge.Infrastructure.Tests/CoreM0AssetPackTests.cs, JsonAssetCatalogTests.cs
- T026: tests/RpgForge.Application.Tests/ModularCharacterCommandsTests.cs
- T029: src/RpgForge.Presentation/shaders/psx_surface.gdshader
- T030: src/RpgForge.Presentation/scripts/Characters/FaceTextureCompositor.cs
```

### User Story 3 (`US3`)

```text
Paralelo:
- T034: tests/RpgForge.Application.Tests/UndoRedoAndSheetCommandsTests.cs
- T035: tests/RpgForge.Application.Tests/CharacterEditorServiceTests.cs, VisualProfileCommandTests.cs, ProjectSaveAndRecoveryTests.cs
- T036: src/RpgForge.Application/Commands/SheetCommands.cs, IAppCommand.cs
- T039: src/RpgForge.Presentation/localization/translations.csv
```

---

## Implementation Strategy

### MVP First (Phase 1 + Phase 2 + User Story 1)

1. Concluir Phase 1 (`T001`–`T002`) e Phase 2 (`T003`–`T014`).
2. Concluir Phase 3 (`US1`: `T015`–`T024`).
3. **Checkpoint MVP**: Validar abertura de projetos vazios e legados M0 (migração com backup), Galeria de Personagens leve, busca/filtro, duplicação, exclusão confirmada e isolamento de corrupção.

### Incremental Delivery

1. Phase 1 + 2 → Fundação de domínio, portas e catálogo multi-pack.
2. `US1` (P1) → Central do projeto (Galeria + migração M0 → M1).
3. `US2` (P1) → Rig v2, 57 opções modulares + 3 presets, face `64×64`, tingimento alpha, `hidesHair` e 6 poses/animações.
4. `US3` (P2) → Criador 3D completo com ficha agnóstica, `Undo/Redo` (100 passos), salvamento condicional e proteções de saída.
5. `US4` (P2) → Exportação/importação `.rpgchar.json` segura com *fallback*.
6. `US5` (P3) → `README.md` em `pt-BR` na raiz.
7. Phase 8 → Limpeza, auditoria `i18n`/arquitetura, `dotnet build`/`dotnet test`, verificação headless `SC-003` e `quickstart.md`.

---

## Notes

- Marcar `[x]` conforme cada tarefa for concluída durante `/speckit-implement`.
- Manter zero referências a `Godot` em `RpgForge.Domain`, `RpgForge.Application` e `RpgForge.Infrastructure` (Princípio I).
- Manter zero strings de UI fora de `src/RpgForge.Presentation/localization/translations.csv` (Princípio III).
- Não combinar `--import` com `--quit` ao executar `Godot_v4.8-stable_mono_win64_console.exe` em modo headless.


---

## Phase 9: Convergence

- [X] T051 Flush pending FreeFieldEntry key/value LineEdit edits in FlushPendingTextEdits (skipping no-op commits on FocusExited and validating FreeFieldKeyEmpty before Save/Exit) in src/RpgForge.Presentation/scripts/Workspace/CharacterEditorController.cs per FR-016 (partial)
- [X] T052 Detect unapplied or blank Name field edits in CharacterEditorController/MainController so Back/Close still prompts Save/Discard/Cancel (blocking Save with CharacterNameEmpty + focus on Name) in src/RpgForge.Presentation/scripts/Workspace/CharacterEditorController.cs and src/RpgForge.Presentation/scripts/MainController.cs per FR-017 (partial)
- [X] T053 Track and reset tag filter CheckButtons in OpenEditor and refresh filtered catalog OptionButtons in BindState whenever silhouette changes or active selections are absent from current dropdown options in src/RpgForge.Presentation/scripts/Workspace/CharacterEditorController.cs per FR-012 (partial)
- [X] T054 Add an _isExporting busy guard to CharacterEditorController.OnExportFileSelected and wire it into IsBusy()/BindState control disabling during async export in src/RpgForge.Presentation/scripts/Workspace/CharacterEditorController.cs per FR-017 (partial)


---

## Phase 10: Convergence

- [X] T055 Move RefreshStatusBadge(state) in CharacterEditorController.BindState after syncing fixed sheet controls and RebuildFreeFieldsList so opening a clean character never falsely displays the unsaved-changes badge in src/RpgForge.Presentation/scripts/Workspace/CharacterEditorController.cs per FR-017 (partial)
