# Tasks: Fundação do Aplicativo, Projetos Locais, Visual PSX e Personagem Modular (Marco M0)

**Input**: Design documents from `/specs/001-m0-foundation-modular-rig/`

**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md), [contracts/](./contracts/), [quickstart.md](./quickstart.md)

**Tests**: Obrigatórios para as camadas C# puras (`Domain`, `Application`, `Infrastructure`, `Architecture`) conforme Princípio **VIII** da Constituição v1.0.0 (`dotnet test RpgForge.sln` / xUnit).

**Organization**: Tarefas agrupadas por história de usuário (`US1` a `US4`) para permitir implementação, teste e validação independentes.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Pode executar em paralelo (arquivos distintos, sem dependência de tarefa incompleta)
- **[Story]**: História de usuário correspondente (`[US1]`, `[US2]`, `[US3]`, `[US4]`) — obrigatório apenas nas Phases 3 a 6
- Caminhos exatos de arquivo incluídos em todas as tarefas

## Path Conventions

- **Solução multi-projeto na raiz do repositório**: `global.json`, `Directory.Build.props`, `RpgForge.sln`
- **Código de produção**: `src/RpgForge.Domain/`, `src/RpgForge.Application/`, `src/RpgForge.Infrastructure/`, `src/RpgForge.Presentation/`
- **Testes automatizados (xUnit)**: `tests/RpgForge.Domain.Tests/`, `tests/RpgForge.Application.Tests/`, `tests/RpgForge.Infrastructure.Tests/`, `tests/RpgForge.Architecture.Tests/`
- **Automação de assets 3D**: `tools/blender/`

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Inicializar a solução `.NET 10` fixada via `global.json`, o projeto `Godot 4.8 .NET`, os projetos de teste xUnit, localização `pt_BR`, tema escuro moderno e guarda arquitetural.

- [X] T001 Criar `global.json` (fixando SDK `"version": "10.0.405"` e `"rollForward": "latestMinor"`) e `Directory.Build.props` (configurando `TargetFramework=net10.0`, `Nullable=enable`, `ImplicitUsings=enable` e UTF-8 sem BOM) na raiz do repositório
- [X] T002 Criar `RpgForge.sln` e os 3 projetos C# puros (`Microsoft.NET.Sdk`, zero dependência `Godot`) em `src/RpgForge.Domain/RpgForge.Domain.csproj`, `src/RpgForge.Application/RpgForge.Application.csproj` (ref `Domain`) e `src/RpgForge.Infrastructure/RpgForge.Infrastructure.csproj` (ref `Domain`, `Application`)
- [X] T003 [P] Criar o projeto Godot 4.8 `.NET` em `src/RpgForge.Presentation/project.godot` (renderizador `Forward+`, `window/size/min_size=Vector2i(1280, 720)`, locale inicial `pt_BR`, `MainScene`) e `src/RpgForge.Presentation/RpgForge.Presentation.csproj` (`Godot.NET.Sdk/4.8.0`, `net10.0`, referenciando `Domain`, `Application`, `Infrastructure`) e registrar em `RpgForge.sln`
- [X] T004 [P] Criar os 4 projetos de teste xUnit (`xunit`, `Microsoft.NET.Test.Sdk`, `xunit.runner.visualstudio`) em `tests/RpgForge.Domain.Tests/RpgForge.Domain.Tests.csproj`, `tests/RpgForge.Application.Tests/RpgForge.Application.Tests.csproj`, `tests/RpgForge.Infrastructure.Tests/RpgForge.Infrastructure.Tests.csproj` e `tests/RpgForge.Architecture.Tests/RpgForge.Architecture.Tests.csproj` e registrar em `RpgForge.sln`
- [X] T005 Criar `src/RpgForge.Presentation/localization/translations.csv` com todas as chaves `pt_BR` (`app.display_name="RPG Forge"`, tela inicial, estado vazio de recentes, rótulos de silhuetas/peças/acessórios/perfis, atalhos, confirmações de saída, os 15 `ErrorCode` e os 3 `WarningCode`) e registrar em `src/RpgForge.Presentation/project.godot` (depende de T003)
- [X] T006 [P] Criar o tema escuro moderno legível (com estados normais/hover/pressed/disabled e indicador visual claro de foco para navegação por teclado em tema escuro) em `src/RpgForge.Presentation/themes/dark_modern_theme.tres`
- [X] T007 Implementar guarda arquitetural automatizada em `tests/RpgForge.Architecture.Tests/LayerIsolationTests.cs` verificando via reflexão que `RpgForge.Domain`, `RpgForge.Application` e `RpgForge.Infrastructure` possuem zero referências a `GodotSharp`/`Godot` e respeitam a direção de dependências (`Domain` ← `Application` ← `Infrastructure` ← `Presentation`)

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Implementar tipos comuns, entidades base, invariantes, portas de aplicação, utilitários de escrita atômica, leitor de manifesto `asset-pack` e composição de DI manual que bloqueiam todas as histórias de usuário.

**⚠️ CRITICAL**: Nenhuma User Story começa antes da conclusão desta fase.

- [X] T008 [P] Implementar `Result`, `Result<T>`, `AppError`, enum `ErrorCode` (15 códigos exatos de `contracts/application-commands.md` §4), `AppWarning` e enum `WarningCode` (`RecentProjectsCorrupted`, `MissingAssetFallbackApplied`, `ProjectSubfoldersReadOnly`) em `src/RpgForge.Domain/Common/Result.cs` e `src/RpgForge.Domain/Common/AppErrors.cs`
- [X] T009 [P] Implementar enums e constantes canônicas `VisualProfile` (`Clean`, `PsxSoft`, `PsxClassic`), `BodySilhouetteId` (`body_a`, `body_b`), `ModularSlot` (`Upper`, `Lower`), `AccessorySlot` (`Head`, `Back`, `RightHand`) e `AssetCategory` (`CharacterSilhouette`, `CharacterSegment`, `CharacterAccessory`, `SceneStructure`, `SceneProp`, `Creature`) em `src/RpgForge.Domain/Projects/VisualProfile.cs`, `src/RpgForge.Domain/Characters/CharacterEnums.cs` e `src/RpgForge.Domain/Assets/AssetCategory.cs`
- [X] T010 [P] Implementar `AssetPackManifest` (`SchemaVersion = 1`, `PackId` slug `^[a-z0-9][a-z0-9_-]{1,63}$`, `PackVersion` SemVer, `DisplayNameKey`, `License`, `RigContractVersion?`, `Assets`) e `AssetDefinition` (`Id`, `DisplayNameKey`, `Category`, `SettingTags` min 1, `Slot?`, `CompatibleSilhouettes`, `AttachBone?`, `ModelRelativePath?`, `ModelPathsBySilhouette?`, `License`, `Author`, `SourceNotes?`) em `src/RpgForge.Domain/Assets/AssetPackManifest.cs`
- [X] T011 [P] Implementar `ProjectName` (trim obrigatório, `1..80` chars, bloqueio de `< > : " / \ | ? *` e `0x00–0x1F`, não terminar com `.` ou espaço, bloqueio case-insensitive de `CON`/`PRN`/`AUX`/`NUL`/`COM1..9`/`LPT1..9`, e `ToFolderName()` para subpasta dedicada) em `src/RpgForge.Domain/Projects/ProjectName.cs` e `ModularCharacterConfig` (`CharacterId != Guid.Empty`, `SilhouetteId`, `UpperPartId`, `LowerPartId`, `ActiveAccessoryIds` únicos ordenados) em `src/RpgForge.Domain/Characters/ModularCharacterConfig.cs`
- [X] T012 Implementar `ProjectDocument` (`SchemaVersion = 1`, `Id != Guid.Empty`, `Name`, `CreatedAtUtc`, `UpdatedAtUtc >= CreatedAtUtc`, `VisualProfile = Clean` padrão, `ProofCharacter`) e `RecentProjectsDocument` / `RecentProjectEntry` (`SchemaVersion = 1`, `MaxRecentProjects = 10`, deduplicação por caminho normalizado e ordenação por `LastOpenedAtUtc` descendente) em `src/RpgForge.Domain/Projects/ProjectDocument.cs` e `src/RpgForge.Domain/Projects/RecentProjectsDocument.cs` (depende de T009, T011)
- [X] T013 [P] Implementar portas e contratos de `Application` (`IProjectRepository`, `IRecentProjectsStore`, `IAssetCatalog`, `IClock`, `IIdGenerator`, `OpenProjectResult`, `LoadRecentProjectsResult`, `WorkspaceMode`, `WorkspaceState`, `IProjectWorkspaceService` e interface serializável `IAppCommand` com discriminador `$type`, `CommandId`, `TimestampUtc`, `ActorId?`, `TargetProjectId`) em `src/RpgForge.Application/Abstractions/Ports.cs` e `src/RpgForge.Application/Commands/IAppCommand.cs`
- [X] T014 [P] Implementar `AtomicFileWriter` (serialização UTF-8 sem BOM validada em memória, gravação em `<destino>.tmp.<guid>` no mesmo diretório, `FileStream.Flush(flushToDisk: true)`, backup `.bak` da última versão válida, `File.Move(tmp, target, overwrite: true)`, limpeza `.tmp` no `finally` e mapeamento de exceções para `SaveFailedPermission`/`SaveFailedDiskFull`/`SaveFailedIo`), `SafePathValidator` (bloqueio de `..`, caminhos absolutos/UNC e normalização cross-platform), `SystemClock` (`IClock`) e `GuidGenerator` (`IIdGenerator`) em `src/RpgForge.Infrastructure/Persistence/AtomicFileWriter.cs`, `src/RpgForge.Infrastructure/Persistence/SafePathValidator.cs`, `src/RpgForge.Infrastructure/System/SystemClock.cs` e `src/RpgForge.Infrastructure/System/GuidGenerator.cs`
- [X] T015 [P] Implementar `JsonAssetCatalog` carregando e validando `pack.json` conforme `contracts/asset-pack.schema.json` (incluindo rejeição de *path traversal*, IDs duplicados, tags vazias e `modelRelativePath`/`modelPathsBySilhouette`, além de indexação por categoria, slot, tags e silhueta) em `src/RpgForge.Infrastructure/Assets/JsonAssetCatalog.cs`
- [X] T016 [P] Implementar `ErrorMessageMapper` (mapeando os 15 `ErrorCode` e 3 `WarningCode` para `Tr(...)` sem expor exceções cruas) em `src/RpgForge.Presentation/scripts/Localization/ErrorMessageMapper.cs` e `AppBootstrap` (composição manual de DI, configuração de locale `pt_BR` e título da janela via `DisplayServer.WindowSetTitle(Tr("app.display_name"))`) em `src/RpgForge.Presentation/scripts/AppBootstrap.cs`
- [X] T017 [P] Escrever testes unitários fundacionais cobrindo `ProjectName` (limites, inválidos, reservados, `ToFolderName`), `ModularCharacterConfig` (`CharacterId != Guid.Empty`, deduplicação/ordenação de `ActiveAccessoryIds` e invariantes de domínio), `AtomicFileWriter` (substituição atômica, backup `.bak`, falha de escrita preservando arquivo anterior) e `JsonAssetCatalog` (manifesto válido, *path traversal*, IDs duplicados) em `tests/RpgForge.Domain.Tests/ProjectNameTests.cs`, `tests/RpgForge.Domain.Tests/ModularCharacterConfigTests.cs`, `tests/RpgForge.Infrastructure.Tests/AtomicFileWriterTests.cs` e `tests/RpgForge.Infrastructure.Tests/JsonAssetCatalogTests.cs`

**Checkpoint**: Fundação pronta — `dotnet test` verde para tipos base, isolamento arquitetural e infraestrutura compartilhada. Implementação das User Stories liberada.

---

## Phase 3: User Story 1 - Criar, Abrir e Gerenciar Projetos Locais Offline (Priority: P1) 🎯 MVP

**Goal**: Permitir abrir a tela inicial em `pt-BR` offline, criar novos projetos em subpasta dedicada (`<PastaPaiEscolhida>/<NomeSanitizadoDoProjeto>/`), abrir projetos existentes, manter lista de até 10 recentes (com estado vazio amigável e recuperação `.corrupted.<timestamp>`), restaurar subpastas reservadas ausentes e tratar erros de forma amigável sem travamentos.

**Independent Test**: Abrir o app sem internet, validar estado vazio de recentes, testar bloqueio de nome inválido/reservado e conflito de subpasta, criar um projeto válido, voltar à tela inicial, reabrir pela lista de recentes (< 3 s) e testar projeto ausente, `project.json` corrompido, `schemaVersion: 99` e `recent-projects.json` corrompido.

### Tests for User Story 1

> **NOTE: Escrever os testes PRIMEIRO e confirmar falha antes da implementação**

- [X] T018 [P] [US1] Escrever testes de persistência de projeto (criação em subpasta dedicada com `characters/`, `scenes/`, `sessions/`, bloqueio de pasta não vazia/existente, recriação automática de subpastas ausentes com aviso `ProjectSubfoldersReadOnly` em somente leitura, leitura de JSON corrompido, `schemaVersion` ausente/<=0/99 sem alterar arquivo original) em `tests/RpgForge.Infrastructure.Tests/JsonProjectRepositoryTests.cs`
- [X] T019 [P] [US1] Escrever testes de projetos recentes (cap máximo de 10 entradas, deduplicação por caminho normalizado, ordenação por `LastOpenedAtUtc` descendente, remoção sem tocar na pasta do projeto e recuperação de `recent-projects.json` corrompido preservando `.corrupted.<timestamp>` e retornando `WarningCode.RecentProjectsCorrupted`) em `tests/RpgForge.Infrastructure.Tests/JsonRecentProjectsStoreTests.cs`
- [X] T020 [P] [US1] Escrever testes de ciclo de vida de projeto em `Application` (criar, abrir, recentes, *fallback* resiliente com `MissingAssetFallbackApplied` e `IsDirty = true` sem sobrescrever arquivo em disco, estado ocupado bloqueando operações duplicadas e erros tipados) em `tests/RpgForge.Application.Tests/ProjectLifecycleTests.cs`

### Implementation for User Story 1

- [X] T021 [US1] Implementar `JsonProjectRepository` (`CreateAsync`, `LoadAsync -> Result<OpenProjectResult>`, `SaveAsync`, `schemaVersion == 1`, UTF-8 sem BOM indentado, `AtomicFileWriter`, bloqueio de sobrescrita, restauração de `characters/`, `scenes/`, `sessions/` tolerando somente leitura com `ProjectSubfoldersReadOnly`) em `src/RpgForge.Infrastructure/Persistence/JsonProjectRepository.cs`
- [X] T022 [US1] Implementar `JsonRecentProjectsStore` em `Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RpgForge", "recent-projects.json")` com cap 10, escrita atômica e recuperação `.corrupted.<timestamp>` retornando `LoadRecentProjectsResult` em `src/RpgForge.Infrastructure/Persistence/JsonRecentProjectsStore.cs`
- [X] T023 [US1] Implementar `ProjectWorkspaceService` cobrindo o ciclo de `US1` (`CreateProjectAsync` usando `<PastaPai>/<ToFolderName>`, `OpenProjectAsync` com *fallback* de ativos ausentes/incompatíveis e `MissingAssetFallbackApplied` + `IsDirty = true` sem gravar no disco, `CloseProject`, gestão de recentes e guarda de estado `[LoadingProject]` contra cliques duplicados) em `src/RpgForge.Application/Services/ProjectWorkspaceService.cs`
- [X] T024 [US1] Criar cena e controlador da tela inicial em `src/RpgForge.Presentation/scenes/HomeScreen.tscn` e `src/RpgForge.Presentation/scripts/Home/HomeScreenController.cs` (exibindo `app.display_name`, tema escuro, formulário de criação exibindo o caminho final previsto antes de confirmar, seletor nativo de pasta, botão Abrir Projeto, lista de recentes com estado vazio amigável e ação Remover explicando que não apaga do disco, indicador de carregamento, avisos/erros amigáveis via `ErrorMessageMapper` e suporte à tecla `Esc` nos diálogos)
- [X] T025 [US1] Criar cena raiz e roteador em `src/RpgForge.Presentation/scenes/Main.tscn` e `src/RpgForge.Presentation/scripts/MainController.cs` integrando `AppBootstrap`, alternância `HomeScreen` ↔ tela principal e tratamento de erro ao abrir recente ausente/inválido oferecendo remoção da lista

**Checkpoint**: `US1` está completa e testável de forma independente (`dotnet test` verde + abertura/criação/erros offline funcionando na tela inicial).

---

## Phase 4: User Story 2 - Validar Personagem Humanoide Modular Animado em Tempo Real — Portão M0 (Priority: P1)

**Goal**: Gerar de forma reproduzível via Blender 5.3.1 headless o esqueleto humanoide canônico de 18 ossos, as 2 silhuetas base (`Corpo A` e `Corpo B`), 2 opções de vestuário superior, 2 opções de vestuário inferior, 2 acessórios rígidos (`acc_cap`, `acc_backpack`) e o ciclo contínuo `Idle` (60 frames, 30 fps), integrando a montagem modular em runtime no Godot 4.8 (`Skeleton3D` + `Skin` + `BoneAttachment3D`) para validar as 32 combinações do Portão M0.

**Independent Test**: Com um projeto aberto, percorrer as 32 combinações (`2 silhuetas × 2 superiores × 2 inferiores × 4 estados de acessórios`) observando frente, lado e costas durante 3 ciclos completos de `Idle`, verificando zero *clipping*, zero frestas nas costuras, zero descolamento dos acessórios e alternância rápida sem peças duplicadas.

### Tests for User Story 2

- [X] T026 [P] [US2] Escrever testes para `SelectSilhouetteCommand`, `EquipGarmentCommand`, `ToggleAccessoryCommand` e `CommandHistory` (serialização JSON polimórfica `$type`, troca de silhueta preservando IDs compatíveis, rejeição `IncompatibleAsset`/`AssetNotFound`, substituição no mesmo `AccessorySlot`, remoção e ausência de duplicatas em alternâncias rápidas) em `tests/RpgForge.Application.Tests/ModularCharacterCommandsTests.cs`

### Implementation for User Story 2

- [X] T027 [US2] Implementar `SelectSilhouetteCommand`, `EquipGarmentCommand`, `ToggleAccessoryCommand` (records imutáveis serializáveis `IAppCommand` com `$type`) e `CommandHistory` em `src/RpgForge.Application/Commands/CharacterCommands.cs` e `src/RpgForge.Application/Commands/CommandHistory.cs` (depende de T026)
- [X] T028 [US2] Estender `ProjectWorkspaceService` para executar `ApplyCommand(IAppCommand)` validando contra `IAssetCatalog`, atualizando `ModularCharacterConfig`, marcando `IsDirty = true` e disparando `StateChanged` em `src/RpgForge.Application/Services/ProjectWorkspaceService.cs`
- [X] T029 [P] [US2] Criar script headless Blender 5.3.1 em `tools/blender/generate_m0_rig_assets.py` gerando: texturas PNG low-res `64×64`/`128×128` (`textures/`), armature canônica de 18 ossos exatos conforme `contracts/modular-rig-contract.md` (`Root`..`Foot.R`), *Slotted Action* `Idle` (60 frames a 30 fps = 2,0 s em loop perfeito com `action.slots.new(id_type="OBJECT")` e `animation_data.action_slot`), `humanoid_rig_base.glb`, `body_a_base.glb` (~1,75 m), `body_b_base.glb` (~1,68–1,72 m, mesma armature/rest pose), `upper_jacket_body_{a,b}.glb`, `upper_tactical_body_{a,b}.glb`, `lower_jeans_body_{a,b}.glb`, `lower_tactical_body_{a,b}.glb` (costuras `Z=1.49m`, `Z=0.96m`, `|X|=0.66m`), `acc_cap.glb` (pivô `Head`) e `acc_backpack.glb` (pivô `Chest`) dentro do orçamento low-poly (≤ 1.900 triângulos montado)
- [X] T030 [US2] Executar `tools/blender/generate_m0_rig_assets.py` via Blender 5.3.1 headless produzindo os `.glb` e PNGs em `src/RpgForge.Presentation/assets/packs/core-m0/` e criar o manifesto validado `src/RpgForge.Presentation/assets/packs/core-m0/pack.json` com todas as tags de ambientação, `modelPathsBySilhouette`, `attachBone`, `rigContractVersion="1.0.0"`, `license` e `author` (conforme `contracts/asset-pack.schema.json` e `data-model.md` §2.9)
- [X] T031 [US2] Executar importação headless do Godot (`godot_console --path src/RpgForge.Presentation --headless --import --quit`) e garantir `skins/use_named_skins=true` em todos os arquivos `.glb.import` deformáveis sob `src/RpgForge.Presentation/assets/packs/core-m0/models/` (depende de T030)
- [X] T032 [US2] Implementar `ModularCharacterView` (instanciando `humanoid_rig_base.glb` com `Skeleton3D` único e `AnimationPlayer` tocando `Idle` em `LoopModeEnum.Linear`, realizando troca limpa de `Mesh` + `Skin` sob o `Skeleton3D` mestre com `Skeleton = new NodePath("..")`, acoplamento/remoção de acessórios via `BoneAttachment3D` em `Head`/`Chest`/`Hand.R`, material inicial `StandardMaterial3D` com `TextureFilter = Nearest` para manter `US2` independente antes de `US3` e prevenção de nós órfãos em trocas rápidas) em `src/RpgForge.Presentation/scripts/Characters/ModularCharacterView.cs`
- [X] T033 [US2] Criar cena e controlador inicial do ambiente de prova em `src/RpgForge.Presentation/scenes/WorkspaceScreen.tscn` e `src/RpgForge.Presentation/scripts/Workspace/WorkspaceController.cs` (painel lateral esquerdo com `ScrollContainer`, seletores de `Corpo A`/`Corpo B`, vestuário superior/inferior e toggles dos acessórios acoplados via `ApplyCommand` e reagindo a `StateChanged`, integrado ao `MainController`)
- [X] T034 [US2] Escrever teste de contrato do pacote real `core-m0` validando `src/RpgForge.Presentation/assets/packs/core-m0/pack.json` contra `JsonAssetCatalog`, existência de todos os `.glb` referenciados e validade das 32 combinações possíveis (`2 × 2 × 2 × 4`) em `tests/RpgForge.Infrastructure.Tests/CoreM0AssetPackTests.cs` (depende de T030)

**Checkpoint**: `US1` + `US2` (**Portão M0**) funcionam de forma independente e validam o maior risco técnico do projeto (rig modular `Skeleton3D` + `Skin` + `BoneAttachment3D` + `Idle`).

---

## Phase 5: User Story 3 - Inspecionar Ambiente 3D com Perfis Visuais PSX Modernizado e Câmera Interativa (Priority: P2)

**Goal**: Entregar o ambiente 3D atmosférico estilizado (`Forward+`) dentro de `SubViewportContainer` (preservando a UI 100% nítida), com os 3 perfis visuais em tempo real (`Limpo`, `PSX Suave`, `PSX Clássico`) e câmera orbital responsiva (`1,2–6,0 m`, `5°–80°`, mouse + botão Reenquadrar + tecla `R`).

**Independent Test**: Com um projeto aberto em Full HD (`1920×1080`), orbitar 360°, aproximar/afastar validando limites, acionar Reenquadrar (botão e tecla `R`), alternar entre `Limpo`, `PSX Suave` e `PSX Clássico` observando progressão imediata e nitidez da UI, mantendo ≥ 60 FPS.

### Tests for User Story 3

- [X] T035 [P] [US3] Escrever testes unitários para `SetVisualProfileCommand` (serialização `$type`, transição entre `Clean`/`PsxSoft`/`PsxClassic`, marcação `IsDirty = true` e notificação `StateChanged`) em `tests/RpgForge.Application.Tests/VisualProfileCommandTests.cs`

### Implementation for User Story 3

- [X] T036 [US3] Implementar `SetVisualProfileCommand` em `src/RpgForge.Application/Commands/VisualProfileCommand.cs` e habilitar execução no `ProjectWorkspaceService` em `src/RpgForge.Application/Services/ProjectWorkspaceService.cs` (depende de T035)
- [X] T037 [P] [US3] Criar shader espacial unificado `src/RpgForge.Presentation/shaders/psx_surface.gdshader` (`filter_nearest` + uniform `vertex_snap_strength`) e shader de pós-processamento `src/RpgForge.Presentation/shaders/psx_post.gdshader` (matriz Bayer 4×4 + quantização de cor configurável)
- [X] T038 [P] [US3] Criar subcena do viewport 3D atmosférico em `src/RpgForge.Presentation/scenes/Viewport3DScene.tscn` (`WorldEnvironment` crepuscular com fog suave estilo `Ref3.webp`, `DirectionalLight3D` com sombras, 2 `OmniLight3D` coloridas de destaque, piso de referência discreto, `Camera3D` e ponto de montagem para `ModularCharacterView`)
- [X] T039 [US3] Implementar `VisualProfileApplier` (vinculando os materiais de `ModularCharacterView` e do palco ao shader unificado `psx_surface.gdshader` e alternando `StretchShrink` `1`/`2`/`3`, `vertex_snap_strength` `0.0`/`0.0025`/`0.0075`, Bayer dither `0.0`/`0.35`/`0.85` e níveis de cor `0`/`40`/`20` sem recarregar cena) em `src/RpgForge.Presentation/scripts/Viewport/VisualProfileApplier.cs` e `OrbitCameraController` (`alvo=(0, 0.95, 0)`, `distanciaInicial=2.8f`, `minDist=1.2f`, `maxDist=6.0f`, `pitch=[5°, 80°]`, órbita 360° por arraste, zoom por roda do mouse e `ResetView()`) em `src/RpgForge.Presentation/scripts/Viewport/OrbitCameraController.cs`
- [X] T040 [US3] Integrar `SubViewportContainer` (`TextureFilter=Nearest`, `Stretch=true`), `Viewport3DScene.tscn`, `ColorRect` com `psx_post.gdshader`, seletor de perfis visuais (`Limpo`/`PSX Suave`/`PSX Clássico`), botão **Reenquadrar** e atalho tecla `R` (ignorado quando campo de texto em foco) em `src/RpgForge.Presentation/scenes/WorkspaceScreen.tscn` e `src/RpgForge.Presentation/scripts/Workspace/WorkspaceController.cs`

**Checkpoint**: `US1`, `US2` e `US3` estão todas funcionais e testáveis de forma independente.

---

## Phase 6: User Story 4 - Persistir e Restaurar o Estado do Projeto com Segurança (Priority: P2)

**Goal**: Garantir salvamento explícito seguro (`Ctrl+S` + botão), indicador de alterações pendentes (`IsDirty`), feedback visual de operação em andamento e confirmação breve de sucesso, restauração exata após reiniciar o aplicativo, diálogo de confirmação (Salvar/Descartar/Cancelar com `Esc`) em todos os pontos de saída e cancelamento seguro da saída se o salvamento falhar.

**Independent Test**: Alterar silhueta, vestuário, acessórios e perfil visual; tentar fechar/voltar testando Cancelar; simular `project.json` somente leitura testando Salvar no diálogo de saída (confirmando cancelamento da saída e preservação do estado em tela e do arquivo anterior); restaurar permissão, salvar com `Ctrl+S`, fechar o app e reabrir confirmando restauração idêntica.

### Tests for User Story 4

- [X] T041 [P] [US4] Escrever testes de salvamento, restauração e recuperação em `tests/RpgForge.Application.Tests/ProjectSaveAndRecoveryTests.cs` (round-trip completo de silhueta/peças/acessórios/perfil visual, `IsDirty` limpo após sucesso, `SaveError` preservando `IsDirty = true` e última versão válida, `DiscardUnsavedChanges` restaurando último estado salvo e bloqueio de duplo salvamento em `[Saving]`)

### Implementation for User Story 4

- [X] T042 [US4] Finalizar `SaveProjectAsync` (atualizando `UpdatedAtUtc`, bloqueando acionamentos duplicados em `[Saving]`, mantendo `IsDirty = true` em falha) e `DiscardUnsavedChanges` em `src/RpgForge.Application/Services/ProjectWorkspaceService.cs`
- [X] T043 [US4] Implementar botão **Salvar**, atalho `Ctrl+S`, indicador visual de alterações pendentes (`IsDirty`), estado ocupado durante salvamento, toast/confirmação breve de sucesso, diálogo modal **Salvar / Descartar / Cancelar** (com tecla `Esc` cancelando) e interceptação de `NotificationWMCloseRequest` cancelando saída/troca caso o salvamento retorne `SaveError` em `src/RpgForge.Presentation/scripts/Workspace/WorkspaceController.cs` e `src/RpgForge.Presentation/scripts/MainController.cs`
- [X] T044 [US4] Adicionar banner discreto não bloqueante em `src/RpgForge.Presentation/scenes/WorkspaceScreen.tscn` e `src/RpgForge.Presentation/scripts/Workspace/WorkspaceController.cs` exibindo avisos traduzidos de abertura (`MissingAssetFallbackApplied`, `ProjectSubfoldersReadOnly`) sem fechar o workspace

**Checkpoint**: Todas as 4 histórias de usuário (`US1`–`US4`) estão completas e integradas.

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Verificações finais transversais, conformidade com os 5 portões de qualidade da Constituição v1.0.0 e validação ponta-a-ponta do `quickstart.md`.

- [X] T045 [P] Auditar zero strings de UI hardcoded fora de `src/RpgForge.Presentation/localization/translations.csv`, foco visível em tema escuro e ausência de corte/sobreposição em `1280×720` e `1920×1080` nos arquivos `.tscn` e `.cs` de `src/RpgForge.Presentation/`
- [X] T046 [P] Executar `dotnet build RpgForge.sln` e `dotnet test RpgForge.sln` garantindo 0 erros de compilação e 100% dos testes verdes em `Domain.Tests`, `Application.Tests`, `Infrastructure.Tests` e `Architecture.Tests`
- [X] T047 Executar `godot_console --path src/RpgForge.Presentation --headless --import --quit` confirmando importação limpa sem erros de script, shader ou `.glb`
- [X] T048 Executar o roteiro completo de *smoke test* manual de `specs/001-m0-foundation-modular-rig/quickstart.md` §3 (modo offline, criação < 1 min, abertura < 3 s, matriz de 32 combinações × 3 ângulos × 3 ciclos `Idle`, ≥ 60 FPS em 1080p, falhas simuladas de arquivo ausente/corrompido/`schemaVersion: 99`/somente leitura) e registrar eventuais ajustes necessários
- [X] T049 Atualizar notas finais de validação em `specs/001-m0-foundation-modular-rig/quickstart.md` (se algum comando/ajuste mudou durante execução) e confirmar `git status` livre de arquivos temporários (`.tmp`, `.bak` de teste)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: Sem dependências — inicia imediatamente.
- **Foundational (Phase 2)**: Depende de Phase 1 — **bloqueia todas as User Stories**.
- **User Story 1 (Phase 3 — P1)**: Depende de Phase 2.
- **User Story 2 (Phase 4 — P1)**: Depende de Phase 2 (para comandos, assets Blender, `ModularCharacterView` e testes); integra visualmente em `MainController` após `T025`.
- **User Story 3 (Phase 5 — P2)**: Depende de Phase 2 (`SetVisualProfileCommand`, shaders e `Viewport3DScene.tscn` são independentes); integração final no `WorkspaceScreen` ocorre em `T040` após `T033`.
- **User Story 4 (Phase 6 — P2)**: Depende de `US1` (`T023`, `T025`), `US2` (`T033`) e `US3` (`T040`) para persistir e restaurar todos os campos do `ProjectDocument`.
- **Polish (Phase 7)**: Depende de `US1`–`US4` concluídas.

### Within Each User Story

- Testes xUnit escritos primeiro (devem falhar antes da implementação).
- Entidades / Comandos / Serviços C# puros antes de controladores Godot.
- Assets Blender (`T029` → `T030` → `T031`) antes de testar visualmente `ModularCharacterView` (`T032`).
- Integração na tela (`WorkspaceScreen.tscn` / `Main.tscn`) por último dentro de cada fase.

### Parallel Opportunities

- **Phase 1:** `T003`, `T004` e `T006` podem rodar em paralelo após `T001`–`T002`; `T005` roda após `T003` (pois registra `translations.csv` em `project.godot`).
- **Phase 2:** `T008`, `T009`, `T010`, `T011`, `T013`, `T014`, `T015`, `T016` e `T017` em paralelo (apenas `T012` aguarda `T009` e `T011`).
- **Phase 3 (`US1`):** `T018`, `T019` e `T020` em paralelo antes da implementação.
- **Phase 4 (`US2`):** `T026` e `T029` (script Python Blender!) podem rodar em paralelo; `T027` inicia após `T026` (ciclo TDD).
- **Phase 5 (`US3`):** `T035`, `T037` e `T038` podem rodar em paralelo; `T036` inicia após `T035` (ciclo TDD).
- **Phase 7 (`Polish`):** `T045` e `T046` podem rodar em paralelo.

---

## Parallel Examples

### Parallel Example: User Story 1 (`Phase 3`)
```text
# Testes em paralelo antes da implementação:
T018 [P] [US1] tests/RpgForge.Infrastructure.Tests/JsonProjectRepositoryTests.cs
T019 [P] [US1] tests/RpgForge.Infrastructure.Tests/JsonRecentProjectsStoreTests.cs
T020 [P] [US1] tests/RpgForge.Application.Tests/ProjectLifecycleTests.cs
```

### Parallel Example: User Story 2 (`Phase 4`)
```text
# Testes de comandos + script Blender em paralelo (T027 roda após T026):
T026 [P] [US2] tests/RpgForge.Application.Tests/ModularCharacterCommandsTests.cs
T029 [P] [US2] tools/blender/generate_m0_rig_assets.py
```

### Parallel Example: User Story 3 (`Phase 5`)
```text
# Testes de comando + shaders + subcena 3D em paralelo (T036 roda após T035):
T035 [P] [US3] tests/RpgForge.Application.Tests/VisualProfileCommandTests.cs
T037 [P] [US3] src/RpgForge.Presentation/shaders/psx_surface.gdshader + psx_post.gdshader
T038 [P] [US3] src/RpgForge.Presentation/scenes/Viewport3DScene.tscn
```

---

## Implementation Strategy

### MVP Increment (Primeiro Corte Validável — `US1` + `US2` Portão M0)

1. Concluir **Phase 1 (Setup)** + **Phase 2 (Foundational)** → solução `.NET 10` + `Godot 4.8 .NET` + guarda arquitetural verde.
2. Concluir **Phase 3 (`US1`)** → projetos locais offline com criação, recentes e recuperação de erros.
3. Concluir **Phase 4 (`US2`)** → **Portão M0 validado** (esqueleto de 18 ossos, 2 silhuetas, 4 peças de vestuário, 2 acessórios rígidos e `Idle`).
4. **Parar e inspecionar visualmente** as 32 combinações do personagem antes de polir a experiência final.

### Fechamento Completo do Marco M0

5. Concluir **Phase 5 (`US3`)** → iluminação atmosférica, 3 perfis PSX e câmera orbital.
6. Concluir **Phase 6 (`US4`)** → salvamento seguro (`Ctrl+S`), confirmação de saída com recuperação em `SaveError` e restauração exata.
7. Concluir **Phase 7 (Polish)** → auditoria `i18n`, `dotnet test`, import headless Godot e *smoke test* completo de `quickstart.md`.

---

## Notes

- Tarefas `[P]` operam em arquivos diferentes sem dependências pendentes.
- Nenhuma tarefa introduz código de rede, multiplayer ou recursos de M1/M2/M3/Ondas pós-MVP (Princípios **V** e **VII** da Constituição).
- Todos os textos visíveis devem residir em `translations.csv` (`pt_BR`), nunca hardcoded em `.cs` ou `.tscn` (Princípio **III**).
- Executar commits lógicos ao concluir cada fase ou checkpoint validado.

## Phase 8: Convergence

- [X] T050 CRITICAL: Substituir `ErrorDialog` de `ConfirmationDialog` para `AcceptDialog` em `src/RpgForge.Presentation/scenes/WorkspaceScreen.tscn` e `src/RpgForge.Presentation/scripts/Workspace/WorkspaceController.cs` removendo o botão não traduzido `"Cancel"` em inglês e exibindo título adequado em `pt-BR` para erros gerais e de salvamento per Constitution III / FR-001 / SC-007 (contradicts)
- [X] T051 CRITICAL: Habilitar `use_native_dialog = true` em `CreateFolderDialog` e `OpenFolderDialog` em `src/RpgForge.Presentation/scenes/HomeScreen.tscn` (com rótulos `pt-BR` de fallback em `src/RpgForge.Presentation/scripts/Home/HomeScreenController.cs`) para usar o seletor nativo de pastas sem expor UI embutida em inglês do Godot per Constitution III / FR-001 / SC-007 / T024 (partial)
- [X] T052 Pré-preencher `_parentFolderEdit` em `src/RpgForge.Presentation/scripts/Home/HomeScreenController.cs` com um diretório existente (`MyDocuments`, com fallback para `UserProfile`) em vez de `MyDocuments/RPGForgeProjects` inexistente, garantindo criação bem-sucedida de projetos no primeiro uso em `<PastaPai>/<ToFolderName>` per US1/AC2 / FR-002 / SC-001 (partial)
- [X] T053 Corrigir `src/RpgForge.Infrastructure/Persistence/AtomicFileWriter.cs` para rejeitar destino `ReadOnly` antes de copiar `.bak` e normalizar atributos de `.bak` (removendo `FileAttributes.ReadOnly`), impedindo que uma tentativa falha com `project.json` somente leitura bloqueie salvamentos futuros após restaurar permissão, e adicionar teste cobrindo recuperação com `createBackup: true` em `tests/RpgForge.Infrastructure.Tests/AtomicFileWriterTests.cs` per FR-013 / US4/AC4 / SC-008 (partial)
- [X] T054 Adicionar testes unitários de borda faltantes em `tests/RpgForge.Infrastructure.Tests/JsonProjectRepositoryTests.cs` (pasta não vazia sem `project.json`, `schemaVersion` ausente/`<= 0`, aviso `WarningCode.ProjectSubfoldersReadOnly`) e em `tests/RpgForge.Application.Tests/ModularCharacterCommandsTests.cs` (substituição de acessório no mesmo `AccessorySlot`) per FR-002 / FR-004 / T018 / T026 (partial)
