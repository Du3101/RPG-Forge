# Implementation Plan: Fundação do Aplicativo, Projetos Locais, Visual PSX e Personagem Modular (Marco M0)

**Branch**: `001-m0-foundation-modular-rig` | **Date**: `2026-12-31` | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/001-m0-foundation-modular-rig/spec.md`

## Summary

O Marco M0 inaugura a arquitetura multi-projeto de **RPG Forge (codinome provisório)** separando estritamente o núcleo C# (.NET 10) puro (`Domain`, `Application`, `Infrastructure`) da camada gráfica em `Godot 4.8 .NET` (`Presentation`). A entrega implementa o fluxo local-first e offline de criação, abertura e recentes de projetos com persistência JSON versionada e escrita atômica; a UI moderna escura em `pt-BR` 100% dirigida por `i18n` (com codinome configurável); o viewport 3D com iluminação atmosférica e alternância em tempo real entre `Limpo`, `PSX Suave` e `PSX Clássico` mantendo a UI nítida; e o **Portão M0**, validando em tempo real um esqueleto humanoide canônico de 18 ossos gerado via Blender 5.3.1 headless → `.glb` com 2 silhuetas base, 2 opções independentes de vestuário superior/inferior, 2 acessórios rígidos (`BoneAttachment3D`) e animação contínua `Idle`.

## Technical Context

**Language/Version**: C# 14 / .NET 10 (`net10.0`, fixado via `global.json` em `10.0.405` com `rollForward: latestMinor`); Python (Blender 5.3.1 headless) exclusivamente para geração reproduzível dos assets `.glb` de prova.

**Primary Dependencies**: `Godot.NET.Sdk/4.8.0` (Godot `4.8.stable.mono`), `System.Text.Json` (BCL), `xunit` / `Microsoft.NET.Test.Sdk` (testes), Blender `5.3.1` (`bpy.ops.export_scene.gltf`).

**Storage**: Sistema de arquivos local — pasta por projeto contendo `project.json` (`schemaVersion: 1`), `project.json.bak` e subdiretórios `characters/`, `scenes/`, `sessions/`; lista global de recentes em `<LocalApplicationData>/RpgForge/recent-projects.json` (`schemaVersion: 1`, máx. 10 entradas). Todas as gravações usam escrita atômica (arquivo temporário no mesmo diretório + `Flush(true)` + `File.Move(..., overwrite: true)`).

**Testing**: `dotnet test RpgForge.sln` (xUnit) cobrindo `Domain.Tests`, `Application.Tests`, `Infrastructure.Tests` e `Architecture.Tests` (zero referência a `GodotSharp` nas 3 camadas puras) + roteiro estruturado de *smoke test* manual no Godot ([quickstart.md](./quickstart.md)).

**Target Platform**: Desktop Windows x64 (validado oficialmente no MVP), mantendo caminhos (`Path.Combine`, `SpecialFolder.LocalApplicationData`) e shaders portáveis para Linux/macOS (Onda 2).

**Project Type**: Aplicação desktop VTT 3D local-first em camadas (`Domain`, `Application`, `Infrastructure`, `Presentation`).

**Performance Goals**: ≥ 60 FPS contínuos em 1920×1080 no hardware-alvo mínimo (PC/Notebook quad-core, 8 GB RAM, GPU Vulkan 1.2 / D3D12) no renderizador `Forward+`; carregamento de projeto existente < 3 segundos (`SC-002`, `SC-004`).

**Constraints**: 100% offline (sem rede, conta ou servidor); UI nítida em resolução nativa com pixelização PSX restrita ao `SubViewport` 3D; janela mínima `1280×720` (`window/size/min_size`) com painéis laterais em `ScrollContainer`; atalhos essenciais (`Ctrl+S` salvar, `R` reenquadrar, `Esc` cancelar diálogos) e foco visível em tema escuro; `i18n` obrigatória (`pt_BR`, zero strings hardcoded); zero código de rede no M0; nome de exibição configurável (`app.display_name = "RPG Forge"`).

**Scale/Scope**: Marco M0 apenas — 1 personagem modular de prova (1 rig de 18 ossos, 2 silhuetas, 4 opções de vestuário [2 superior + 2 inferior], 2 acessórios rígidos, 1 ciclo `Idle`), 3 perfis visuais, até 10 projetos recentes, sem criador completo (M1), sem Scene Builder (M2), sem Session Mode/Dice Roller (M3).

## Constitution Check

*GATE: Evaluated before Phase 0 research and re-checked after Phase 1 design.*

| Princípio / Restrição | Status | Evidência no Design |
| :--- | :---: | :--- |
| **I. Separação Estrita C# (.NET) vs Godot** | PASS | `Domain`, `Application` e `Infrastructure` usam `Microsoft.NET.Sdk` puro; `Architecture.Tests` falha o build se qualquer referência a `GodotSharp` aparecer nessas 3 camadas (`R-02`). |
| **II. Local-First e Persistência Confiável** | PASS | 100% offline; `project.json` e `recent-projects.json` com `schemaVersion: 1`, escrita atômica + `.bak` e subpastas `characters/`, `scenes/`, `sessions/` criadas na estrutura (`R-06`, [data-model.md](./data-model.md)). |
| **III. Identidade PSX Modernizada, Multi-Ambientação e UI Limpa** | PASS | Base nítida estilo `Ref3.webp` em `Clean` + presets `PsxSoft`/`PsxClassic` em `SubViewport` mantendo UI escura moderna 100% nítida (`R-05`); manifesto `asset-pack` com `settingTags` múltiplas ([asset-pack.schema.json](./contracts/asset-pack.schema.json)); `translations.csv` (`pt_BR`) + `app.display_name` configurável (`R-07`). |
| **IV. Pipeline Modular Padronizado (`glTF 2.0`)** | PASS | Rig canônico de 18 ossos compartilhado por `body_a` e `body_b` com `skins/use_named_skins=true` e `BoneAttachment3D` em `Head`/`Chest`; formato único `.glb`; escala `1u = 1m`, pivô `(0,0,0)` e metadados de licença/autoria no `pack.json` ([modular-rig-contract.md](./contracts/modular-rig-contract.md)). |
| **V. Agnóstico a Regras e Escopo Controlado** | PASS | Escopo estritamente limitado ao Marco M0; nenhum motor de regras, ficha, editor de cenas, sessão ou recurso pós-MVP incluído. |
| **VI. Segurança por Construção** | PASS | Validação rigorosa de `ProjectName` (caracteres e nomes reservados), bloqueio de *path traversal* em `asset-pack.schema.json` e no catálogo, sanitização de sobrescrita de projetos e tratamento gracioso de JSON corrompido/`schemaVersion` incompatível (`ErrorCode`). |
| **VII. Prontidão Multiplayer sem Antecipar Rede** | PASS | Todas as mutações passam por `IAppCommand` serializáveis com `Guid` estável (`SelectSilhouetteCommand`, `EquipGarmentCommand`, `ToggleAccessoryCommand`, `SetVisualProfileCommand`) em `Application`; zero código de rede/sockets/loopback (`R-08`, [application-commands.md](./contracts/application-commands.md)). |
| **VIII. Testabilidade Pura e Vertical Slice** | PASS | 4 projetos xUnit executam via `dotnet test` sem inicializar Godot; Portão M0 validado via roteiro estruturado de 32 combinações em [quickstart.md](./quickstart.md). |
| **Restrições de Plataforma & SDK** | PASS | `global.json` fixa `.NET 10.0.405` para compatibilidade com `Godot 4.8 .NET`; uso exclusivo de APIs multiplataforma (`Path.Combine`, `LocalApplicationData`). |
| **Portão M0 Obrigatório** | PASS | Script headless Blender 5.3.1 → `.glb` + matriz de 32 combinações formalizados como entrega central antes do M1. |

## Project Structure

### Documentation (this feature)

```text
specs/001-m0-foundation-modular-rig/
├── spec.md                              # Especificação funcional (aprovada na validação)
├── plan.md                              # Este plano técnico
├── research.md                          # Decisões consolidadas da Fase 0
├── data-model.md                        # Entidades, invariantes e transições de estado
├── quickstart.md                        # Guia executável de validação e smoke test (32 combinações)
├── tasks.md                             # Lista executável de tarefas (/speckit-tasks)
├── checklists/
│   ├── requirements.md                  # Checklist de qualidade da especificação
│   └── m0-readiness.md                  # Checklist transversal de prontidão do Marco M0 (26/26)
└── contracts/
    ├── project-document.schema.json     # JSON Schema v1 para project.json e recent-projects.json
    ├── asset-pack.schema.json           # JSON Schema v1 para manifesto pack.json
    ├── modular-rig-contract.md          # Contrato do rig canônico (18 ossos, costuras, anexos, Idle)
    └── application-commands.md          # Contratos de comandos, portas e códigos de erro i18n
```

### Source Code (repository root)

```text
global.json                                        # Fixa SDK .NET 10.0.405 (rollForward: latestMinor)
Directory.Build.props                              # net10.0, Nullable, ImplicitUsings
RpgForge.sln                                       # Solução com 4 projetos src + 4 projetos tests

src/
├── RpgForge.Domain/                               # C# puro (zero Godot)
│   ├── Common/                                    # Result<T>, AppError, ErrorCode
│   ├── Projects/                                  # ProjectDocument, ProjectName, VisualProfile, RecentProjectEntry
│   ├── Characters/                                # ModularCharacterConfig, ModularSlot, AccessorySlot
│   └── Assets/                                    # AssetPackManifest, AssetDefinition, AssetCategory
├── RpgForge.Application/                          # C# puro (zero Godot)
│   ├── Abstractions/                              # IProjectRepository, IRecentProjectsStore, IAssetCatalog, IClock, IIdGenerator
│   ├── Commands/                                  # IAppCommand + 4 comandos M0 serializáveis + CommandHistory
│   └── Services/                                  # ProjectWorkspaceService, WorkspaceState
├── RpgForge.Infrastructure/                       # C# puro (zero Godot)
│   ├── Persistence/                               # AtomicFileWriter, SafePathValidator, JsonProjectRepository, JsonRecentProjectsStore
│   ├── Assets/                                    # JsonAssetCatalog (validador anti-path traversal + pack.json)
│   └── System/                                    # SystemClock, GuidGenerator
└── RpgForge.Presentation/                         # Godot 4.8 .NET (Godot.NET.Sdk/4.8.0)
    ├── project.godot                              # Configuração Forward+, i18n pt_BR, MainScene
    ├── RpgForge.Presentation.csproj
    ├── localization/
    │   └── translations.csv                       # Todas as strings pt_BR + app.display_name
    ├── themes/
    │   └── dark_modern_theme.tres                 # Tema escuro moderno legível (UI nítida)
    ├── shaders/
    │   ├── psx_surface.gdshader                   # Material 3D unificado (nearest + vertex snap)
    │   └── psx_post.gdshader                      # Pós-processamento Bayer + quantização
    ├── assets/
    │   └── packs/
    │       └── core-m0/
    │           ├── pack.json                      # Manifesto oficial do pacote M0
    │           ├── models/                        # .glb + .glb.import (skins/use_named_skins=true)
    │           └── textures/                      # Texturas PNG 64×64 / 128×128
    ├── scenes/
    │   ├── Main.tscn                              # Roteador Home <-> Workspace + confirmação de saída
    │   ├── HomeScreen.tscn                        # Tela inicial (criar, abrir, recentes)
    │   ├── WorkspaceScreen.tscn                   # UI lateral + SubViewportContainer 3D + controles M0
    │   └── Viewport3DScene.tscn                   # Ambiente 3D atmosférico, luzes, piso e Camera3D
    └── scripts/
        ├── AppBootstrap.cs                        # Composição de DI manual (serviços Infrastructure -> Application)
        ├── MainController.cs                      # Roteamento Home <-> Workspace e interceptação de fechamento
        ├── Localization/ErrorMessageMapper.cs     # ErrorCode / WarningCode -> Tr(...)
        ├── Home/HomeScreenController.cs
        ├── Workspace/WorkspaceController.cs
        ├── Viewport/OrbitCameraController.cs
        ├── Viewport/VisualProfileApplier.cs
        └── Characters/ModularCharacterView.cs     # Skeleton3D + Skin swap + BoneAttachment3D + Idle

tests/
├── RpgForge.Domain.Tests/                         # Validações ProjectName, invariantes ModularCharacterConfig
├── RpgForge.Application.Tests/                    # WorkspaceService, comandos serializáveis, IsDirty, erros
├── RpgForge.Infrastructure.Tests/                 # AtomicFileWriter, corrupção/schemaVersion, recentes, path traversal
└── RpgForge.Architecture.Tests/                   # Garantia automatizada de zero referência a Godot nas 3 camadas

tools/
└── blender/
    └── generate_m0_rig_assets.py                  # Script headless Blender 5.3.1 (Slotted Actions -> .glb)
```

**Structure Decision**: Arquitetura desktop em 4 camadas (`Domain` → `Application` → `Infrastructure` → `Presentation`) em projetos `.csproj` separados dentro de `RpgForge.sln`, espelhando exatamente a Seção 9.2 da [Visão do Produto v1.0](../../docs/context/visao-produto-v1.0.md) e imposta automaticamente por `RpgForge.Architecture.Tests`. O script de geração do rig modular fica isolado em `tools/blender/` para não misturar ferramentas Python de autoria com o runtime da aplicação.

## Complexity Tracking

> Nenhuma violação da Constituição foi introduzida no design do Marco M0; todas as decisões passam integralmente nos 8 princípios e nas restrições técnicas.
