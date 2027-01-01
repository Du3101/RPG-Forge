# Implementation Plan: Criador de Personagens Humanoides Modulares, Ficha Agnóstica e Documentação README (Marco M1)

**Branch**: `002-m1-character-creator` | **Date**: `2027-01-01` | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/002-m1-character-creator/spec.md`

## Summary

O Marco M1 evolui a fundação validada no Marco M0 de **RPG Forge (codinome provisório)** para o **Criador de Personagens Humanoides Modulares** completo, mantendo a separação estrita entre núcleo C# (.NET 10) puro e `Godot 4.8 .NET`. A entrega introduz: (1) `project.json` v2 com **migração automática M0 → M1** (backup + aviso discreto) e armazenamento individual `characters/<id>.json`; (2) navegação **Home → Galeria de Personagens (cartões leves, busca e filtro) → Criador 3D dedicado** com fronteira híbrida de salvamento; (3) expansão do pacote modular `core-m0` v2.0.0 (**57 opções modulares + 3 presets** nos 3 eixos temáticos: Urbano/Horror-Paranormal, Fantasia Medieval e Sci-Fi/Cyberpunk) com 3 cabeças, composição facial `64×64` em camadas, 4 segmentos deformáveis (`upper`, `lower`, `hands`, `feet`), 5 slots de acessórios rígidos (com regra `hidesHair`), escala uniforme (`0,85×`–`1,15×`), tingimento em tempo real via máscara alpha no `psx_surface.gdshader` e 6 poses/animações (`Idle`, `Walk`, `Neutral`, `Combat`, `Seated`, `Prone`); (4) ficha agnóstica a sistemas (9 campos fixos + até 50 campos livres chave-valor) e `UndoRedoCommandHistory` (100 passos); (5) exportação/importação portável `.rpgchar.json` com validação e *fallback*; e (6) `README.md` completo em português do Brasil na raiz do repositório.

## Technical Context

**Language/Version**: C# 14 / .NET 10 (`net10.0`, fixado via `global.json` em `10.0.405` com `rollForward: latestMinor`); Python (`Blender 5.3.1` headless) para geração reproduzível dos assets `.glb` e texturas RGBA `64×64`.

**Primary Dependencies**: `Godot.NET.Sdk/4.8.0` (`Godot 4.8.stable.mono`), `System.Text.Json` (BCL), `xunit` / `Microsoft.NET.Test.Sdk`, `Blender 5.3.1` (`bpy`, `bmesh`).

**Storage**: Pasta local por projeto contendo `project.json` (`schemaVersion: 2`), `project.json.bak`, `project.json.m0-backup.<timestamp>` (ao migrar do M0), `characters/<id>.json` (`schemaVersion: 1`, escrita atômica + `.bak`), `scenes/`, `sessions/`; exportação/importação portável em `<arquivo>.rpgchar.json` (`schemaVersion: 1`).

**Testing**: `dotnet test RpgForge.sln` (xUnit) cobrindo `Domain.Tests`, `Application.Tests`, `Infrastructure.Tests` e `Architecture.Tests` (zero referência a `Godot` nas 3 camadas puras) + verificação headless Godot 4.8 (`--headless --import`, `--quit` e script de fumaça M1) + roteiro manual [quickstart.md](./quickstart.md).

**Target Platform**: Desktop Windows x64 (oficialmente validado), mantendo caminhos e shaders portáveis para Linux/macOS (Onda 2).

**Project Type**: Aplicação desktop VTT 3D local-first em 4 camadas (`Domain`, `Application`, `Infrastructure`, `Presentation`).

**Performance Goals**: ≥ 60 FPS contínuos em `1920×1080` (`Forward+`) durante órbita, troca de peças, cores e poses; abertura de projeto com 20 personagens e alternância para edição em `< 3 s` (`SC-002`, `SC-004`).

**Constraints**: 100% offline (zero rede); UI escura moderna `100%` `pt-BR` via `translations.csv` (zero strings hardcoded); janela mínima `1280×720` com painéis em `ScrollContainer`; UI nítida com efeitos PSX restritos ao `SubViewport`; atalhos `Ctrl+S`, `Ctrl+Z`, `Ctrl+Y`, `R` (fora de campos de texto) e `Esc`; orçamento `<= 1.900` triângulos por personagem montado; nome configurável `app.display_name = "RPG Forge"`.

**Scale/Scope**: Marco M1 apenas — 2 silhuetas, 3 cabeças, 16 camadas faciais, 19 segmentos deformáveis, 17 acessórios rígidos (57 opções + 3 presets nos 3 eixos), 6 poses/animações, ficha agnóstica, exportação/importação `.rpgchar.json`, Undo/Redo (100 passos), migração M0→M1 e `README.md`.

## Constitution Check

*GATE: Evaluated before Phase 0 research and re-checked post Phase 1 design.*

| Princípio / Restrição | Status | Evidência no Design |
| :--- | :---: | :--- |
| **I. Separação Estrita C# (.NET) vs Godot** | PASS | Novas entidades (`CharacterDocument`, `CharacterAppearance`, `CharacterSheet`, `HexColor`), serviços (`CharacterGalleryService`, `CharacterEditorService`), `UndoRedoCommandHistory`, repositórios e migração vivem em `Domain`/`Application`/`Infrastructure` sem referência a `Godot` (`Architecture.Tests`). |
| **II. Local-First e Persistência Confiável** | PASS | 100% offline; `project.json` v2 e `characters/<id>.json` v1 com escrita atômica + `.bak`; backup automático `project.json.m0-backup.<timestamp>` na migração M0 (`R-01`); isolamento de corrupção por personagem (`R-07`). |
| **III. Identidade PSX Modernizada, Multi-Ambientação e UI Limpa** | PASS | `psx_surface.gdshader` mantém base nítida + presets PSX com máscara alpha de tingimento (`R-03`); 3 eixos temáticos com tags múltiplas (`R-04`); UI escura moderna `pt-BR` 100% em `translations.csv` com *progressive disclosure* e `app.display_name` configurável. |
| **IV. Pipeline Modular Padronizado (`glTF 2.0`)** | PASS | Rig único de 18 ossos com 2 silhuetas, costuras padronizadas, 4 segmentos deformáveis + `BoneAttachment3D` em 5 slots (`hidesHair`), `skins/use_named_skins=true`, `0` normais invertidas e `<= 1.900` tris (`modular-rig-contract-v2.md`). |
| **V. Agnóstico a Regras e Escopo Controlado** | PASS | Ficha possui apenas 9 campos descritivos fixos + até 50 campos livres chave-valor puramente textuais (zero fórmulas/cálculos); sem criaturas não humanoides, escultura facial, BlendShapes, M2 ou M3. |
| **VI. Segurança por Construção** | PASS | Validação estrita de `HexColor`, `HeightScale`, limites de campos de ficha/livres, `SafePathValidator` contra *path traversal* (modelos `.glb` e texturas `.png`) e validação completa do envelope `.rpgchar.json` na importação. |
| **VII. Prontidão Multiplayer sem Antecipar Rede** | PASS | Todas as 14 mutações do editor são `IAppCommand` serializáveis com `$type` e `Guid` estável ([application-commands-m1.md](./contracts/application-commands-m1.md)); zero código de rede/sockets/lobbies. |
| **VIII. Testabilidade Pura e Vertical Slice** | PASS | Suíte xUnit expandida cobre migração M0→M1, CRUD/isolamento de personagens, exportação/importação, fallback, Undo/Redo, comandos serializáveis e catálogo de 57 opções; validação ponta-a-ponta via [quickstart.md](./quickstart.md). |

## Project Structure

### Documentation (this feature)

```text
specs/002-m1-character-creator/
├── spec.md                                    # Especificação aprovada após /speckit-clarify (5/5)
├── plan.md                                    # Este plano técnico
├── research.md                                # Decisões consolidadas R-01 a R-08
├── data-model.md                              # Entidades, invariantes, migração M0→M1 e estados
├── quickstart.md                              # Guia de validação e smoke test M1
├── checklists/
│   ├── requirements.md                        # Checklist de qualidade (16/16 PASS)
│   └── m1-readiness.md                        # Checklist transversal de prontidão M1 (26/26 [x])
└── contracts/
    ├── character-document.schema.json         # JSON Schema: project v2, character v1 e .rpgchar.json v1
    ├── asset-pack-v2.schema.json              # JSON Schema: pack.json v2 (cabeças, faces, hidesHair, presets)
    ├── modular-rig-contract-v2.md             # Contrato do rig v2 (18 ossos, 4 segmentos, 5 anexos, 6 poses)
    └── application-commands-m1.md             # 14 comandos $type, Undo/Redo, serviços e erros/avisos i18n
```

### Source Code (repository root — arquivos criados/atualizados no Marco M1)

```text
README.md                                                      # [NEW] Documentação completa em pt-BR (US5)

src/
├── RpgForge.Domain/
│   ├── Assets/
│   │   ├── AssetCategory.cs                                   # [MOD] +CharacterHead, +FaceLayer
│   │   └── AssetPackManifest.cs                               # [MOD] +HidesHair, +TextureRelativePath, +AppearancePresetDefinition
│   ├── Characters/
│   │   ├── CharacterEnums.cs                                  # [MOD] +CharacterRole, +CharacterPose, +FaceLayerCategory, Hands/Feet, 5 AccessorySlots
│   │   ├── HexColor.cs                                        # [NEW] Value object #RRGGBB
│   │   ├── FaceConfig.cs                                      # [NEW] HeadId, EyesId, EyebrowsId, MouthId, DetailId?
│   │   ├── CharacterColorPalette.cs                           # [NEW] 8 cores customizáveis
│   │   ├── CharacterAppearance.cs                             # [NEW] Silhueta, altura, rosto, 4 segmentos, 5 anexos, paleta
│   │   ├── CharacterSheet.cs                                  # [NEW] 9 campos fixos + FreeFieldEntry (máx. 50)
│   │   ├── CharacterDocument.cs                               # [NEW] Aggregate root v1 + CharacterSummary
│   │   ├── CharacterExportPackage.cs                          # [NEW] Envelope .rpgchar.json v1
│   │   └── ModularCharacterConfig.cs                          # [KEEP] Usado na leitura legada de projetos M0 v1
│   ├── Common/AppErrors.cs                                    # [MOD] 25 ErrorCode + 6 WarningCode
│   └── Projects/ProjectDocument.cs                            # [MOD] SchemaVersion = 2 (sem ProofCharacter)
├── RpgForge.Application/
│   ├── Abstractions/Ports.cs                                  # [MOD] +ICharacterRepository, +ICharacterTransferService, +IProjectMigrationService, +ICharacterGalleryService, +ICharacterEditorService, IAssetCatalog estendido
│   ├── Commands/
│   │   ├── IAppCommand.cs                                     # [MOD] 14 tipos derivados $type
│   │   ├── CharacterCommands.cs                               # [MOD] Comandos de aparência, cores, rosto, altura, preset, pose
│   │   ├── SheetCommands.cs                                   # [NEW] UpdateSheetFields + CRUD/reorder de campos livres
│   │   ├── CommandHistory.cs                                  # [DEL] Substituído por UndoRedoCommandHistory.cs
│   │   └── UndoRedoCommandHistory.cs                          # [NEW] Snapshot Undo/Redo (cap 100)
│   └── Services/
│       ├── ProjectWorkspaceService.cs                         # [MOD] Integra migração M0→M1 + transição Home↔Galeria↔Editor
│       ├── CharacterGalleryService.cs                         # [NEW] CRUD imediato, busca/filtro, duplicação, export/import
│       ├── CharacterEditorService.cs                          # [NEW] Edição, Undo/Redo, IsDirty estrutural e save explícito
│       └── CharacterFallbackResolver.cs                       # [NEW] Fallback resiliente compartilhado (abertura + importação)
├── RpgForge.Infrastructure/
│   ├── Assets/JsonAssetCatalog.cs                             # [MOD] Multi-pack, CharacterHead/FaceLayer, hidesHair, presets, busca/tags
│   └── Persistence/
│       ├── JsonProjectRepository.cs                           # [MOD] Escrita v2 + detecção/migração automática v1→v2 c/ backup
│       ├── ProjectMigrationService.cs                         # [NEW] Backup .m0-backup.<timestamp> + conversão M0→M1
│       ├── JsonCharacterRepository.cs                         # [NEW] characters/<id>.json atômico + isolamento de corrupção
│       └── JsonCharacterTransferService.cs                    # [NEW] Export/import .rpgchar.json com validação e novo Guid
└── RpgForge.Presentation/
    ├── localization/translations.csv                          # [MOD] Chaves M1 (galeria, criador, ficha, cores, poses, 57 peças, 3 presets, erros/avisos)
    ├── shaders/psx_surface.gdshader                           # [MOD] Máscara alpha de tingimento (mix tex.rgb * albedo_color)
    ├── assets/packs/core-m0/                                  # [MOD] Evoluído para v2.0.0 (57 opções + 3 presets + 6 animações)
    ├── scenes/
    │   ├── Main.tscn                                          # [MOD] Roteamento Home ↔ ProjectGalleryScreen ↔ CharacterEditorScreen
    │   ├── ProjectGalleryScreen.tscn                          # [NEW] Central do projeto (busca, filtro papel, cartões leves, ações CRUD/export/import)
    │   └── CharacterEditorScreen.tscn                         # [NEW] Criador 3D com abas (Presets/Aparência/Cores/Poses/Ficha) + Undo/Redo + salvar
    └── scripts/
        ├── AppBootstrap.cs                                    # [MOD] Compõe serviços M1 e descoberta multi-pack
        ├── MainController.cs                                  # [MOD] Navegação Q1 + confirmação Q4 ao voltar/sair
        ├── Localization/ErrorMessageMapper.cs                 # [MOD] Mapeia 25 ErrorCode + 6 WarningCode
        ├── Gallery/ProjectGalleryController.cs                # [NEW] Galeria leve, busca/filtro, confirmação exclusão, export/import nativo
        ├── Characters/
        │   ├── FaceTextureCompositor.cs                       # [NEW] Composição RGBA 64×64 em cache (pele/olhos/sobrancelhas/boca/detalhe)
        │   └── ModularCharacterView.cs                        # [MOD] Cabeça, 4 segmentos, 5 anexos c/ hidesHair, escala 0.85–1.15, 6 poses, tinting
        └── Workspace/CharacterEditorController.cs             # [NEW] Abas, filtros tags/busca, Undo/Redo (Ctrl+Z/Y), ficha e campos livres

tests/
├── RpgForge.Domain.Tests/                                     # [MOD] +HexColor, FaceConfig, Palette, Appearance, Sheet, FreeFields, ExportPackage tests
├── RpgForge.Application.Tests/                                # [MOD] +Gallery, Editor, UndoRedo (50+ passos), SheetCommands, Presets, Migration tests
├── RpgForge.Infrastructure.Tests/                             # [MOD] +JsonCharacterRepository, Isolation, Transfer (.rpgchar.json), Migration M0→M1, CorePack v2 (57 opções)
└── RpgForge.Architecture.Tests/LayerIsolationTests.cs         # [KEEP] Continua garantindo 0 refs Godot nas 3 camadas puras

tools/
└── blender/generate_m0_rig_assets.py                          # [MOD] Estendido para gerar catálogo M1 completo (57 opções, máscaras alpha, 6 poses/animações)
```

**Structure Decision**: Mantém a arquitetura de 4 camadas validada no M0 dentro de `RpgForge.sln`, substituindo a tela única de prova (`WorkspaceScreen`) pelo par `ProjectGalleryScreen` (central do projeto, pronta para futuras abas de Cenários/Sessões em M2/M3) + `CharacterEditorScreen` (edição dedicada), preservando o contrato `core-m0` com compatibilidade total de IDs.

## Complexity Tracking

> Nenhuma violação da Constituição foi introduzida no design do Marco M1; todas as decisões passam integralmente nos 8 princípios e restrições técnicas.
