# Implementation Plan: Editor de Cenários 3D, Biblioteca Multi-Ambientação e Importação Segura de Modelos (Marco M2)

**Branch**: `003-m2-scene-builder` | **Date**: `2027-01-01` | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/003-m2-scene-builder/spec.md`

## Summary

O Marco M2 evolui **RPG Forge *(codinome provisório)*** diretamente sobre os Marcos M0 e M1, mantendo separação estrita entre o núcleo C# (`.NET 10`) puro e `Godot 4.8 .NET`. A entrega adiciona: (1) evolução de `ProjectGalleryScreen` para **Central do Projeto** em 3 abas (`Personagens` — preservando M1 intacto, `Cenários` — galeria limpa com busca/CRUD/isolamento de corrupção, e `Criaturas & Importados` — catálogo e prévia 3D orbital somente inspeção); (2) **Editor de Cenários 3D** (`SceneEditorScreen`) com plano-base configurável (`20`/`30`/`50 m` e 4 superfícies), arraste direto no plano do pavimento + encaixe em grade/modo livre + Inspetor numérico lateral, seleção múltipla, grupos por pavimento, interatividade inicial (portas/luminárias), `UndoRedoHistory<SceneDocument>` (`100` passos), `10` pavimentos discretos com filtro rápido, `4` presets atmosféricos, orçamento unificado `32` luzes localizadas / `8` com sombra simultânea, câmera dupla (`Superior/Isométrica` ↔ `Livre 3D`) e os `3` perfis PSX modernizados reutilizando `PsxVisualHelper`; (3) novo pacote irmão **`core-m2-scenes`** v1.0.0 com **`96` peças modulares de cenário + `8` criaturas prontas** nos 3 eixos temáticos e **miniaturas 2D `128×128` pré-geradas**, acompanhadas de favoritos globais persistidos; (4) **validador de segurança `glTF 2.0` em C# puro** (`GltfSecurityValidator`) com cópia isolada, rollback e marcador de fallback para arquivos ausentes; e (5) atualização do `README.md` na raiz do repositório.

## Technical Context

**Language/Version**: C# 14 / `.NET 10` (`net10.0`, fixado via `global.json` em `10.0.405` com `rollForward: latestMinor`); Python (`Blender 5.3.1` headless) para geração reproduzível de `.glb`, texturas `64×64` e miniaturas 2D `128×128`.

**Primary Dependencies**: `Godot.NET.Sdk/4.8.0` (`Godot 4.8.stable.mono`), `System.Text.Json` (BCL), `xunit` / `Microsoft.NET.Test.Sdk`, `Blender 5.3.1` (`bpy`, `bmesh`).

**Storage**: `project.json` permanece em `schemaVersion: 2` (compatibilidade total M0/M1); cenários individuais em `scenes/<id:D>.json` (`schemaVersion: 1`, escrita atômica + `.bak`); modelos externos importados em `imports/index.json` (`schemaVersion: 1`) + pasta isolada `imports/models/<importId:D>/`; favoritos globais do catálogo em `%LOCALAPPDATA%\RpgForge\catalog-favorites.json` (`schemaVersion: 1`).

**Testing**: `dotnet test RpgForge.sln` (xUnit) cobrindo `Domain.Tests`, `Application.Tests`, `Infrastructure.Tests` e `Architecture.Tests` (zero referência a `Godot` nas 3 camadas puras) + verificação headless Godot 4.8 (`--headless --import`, sem `--quit`) + benchmark automatizado (`10` cenários e cena de `500` objetos `< 3 s`) + roteiro [quickstart.md](./quickstart.md).

**Target Platform**: Desktop Windows x64 (oficialmente validado), mantendo caminhos (`Path.Combine`), armazenamento e shaders portáveis para Linux/macOS (Onda 2).

**Project Type**: Aplicação desktop VTT 3D local-first em 4 camadas (`Domain`, `Application`, `Infrastructure`, `Presentation`).

**Performance Goals**: `>= 60 FPS` contínuos em `1920×1080` (`Forward+`) numa cena típica (~`500` objetos modulares e luzes dentro do orçamento `32`/`8`); abertura de projeto com `10` cenários e carga de cena típica em `< 3 s` (`SC-002`, `SC-003`).

**Constraints**: 100% offline (zero rede); UI escura moderna `100%` `pt-BR` via `translations.csv` (zero strings hardcoded); janela mínima `1280×720` com painéis em `ScrollContainer`; efeitos PSX restritos ao `SubViewport`; precedência absoluta de campos de texto sobre atalhos (`G`, `,`, `.`, `PageUp`/`PageDown`, `Ctrl+D`, `Ctrl+G`, `Ctrl+Shift+G`, `H`, `Delete`, `R`, `C`, `Ctrl+Z`, `Ctrl+Y`, `Ctrl+S`); limites `glTF` rígidos (`25 MB`, `50.000` tris, `16` texturas, `2048×2048` px).

**Scale/Scope**: Marco M2 apenas — `96` peças de cenário + `8` criaturas prontas em `core-m2-scenes` (`104` ativos + `104` miniaturas `128×128`), `24` novos comandos `$type`, `10` pavimentos, `4` presets atmosféricos, orçamento `32`/`8` luzes, importação estática `.glb`/`.gltf`, prévia 3D de criaturas somente inspeção e atualização de `README.md`.

## Constitution Check

*GATE: Evaluated before Phase 0 research and re-checked post Phase 1 design.*

| Princípio / Restrição | Pré-Fase 0 | Pós-Fase 1 | Evidência no Design |
| :--- | :---: | :---: | :--- |
| **I. Separação Estrita C# (.NET) vs Godot** | PASS | PASS | `RpgForge.Domain.Scenes`, `SceneCommands`, `UndoRedoHistory<T>`, `SceneGalleryService`, `SceneEditorService`, `GltfSecurityValidator`, `JsonSceneRepository`, `JsonProjectImportRepository` e `JsonCatalogFavoritesStore` são 100% C# puro (`LayerIsolationTests`). |
| **II. Local-First e Persistência Confiável** | PASS | PASS | `project.json` v2 intacto; `scenes/<id>.json` v1, `imports/index.json` v1 e `catalog-favorites.json` v1 gravados atomicamente com `.bak`; isolamento de corrupção por arquivo (`SomeScenesCorrupted`); cenários limpos independentes das futuras sessões M3. |
| **III. Identidade PSX Modernizada, Multi-Ambientação e UI Limpa** | PASS | PASS | `PsxVisualHelper` unifica os 3 perfis PSX entre Character Editor, Scene Editor e Creature Preview; `core-m2-scenes` cobre os 3 eixos com tags múltiplas + miniaturas 2D; UI `pt-BR` 100% em `translations.csv` com *progressive disclosure* e `app.display_name` configurável. |
| **IV. Pipeline Modular Padronizado (`glTF 2.0`)** | PASS | PASS | `.glb` binário (`.gltf` suportado), `1 unidade = 1 metro`, pivô `min_y = 0`, `<= 800` tris/cenário, `<= 1.200` tris/criatura, texturas `64×64` *nearest-neighbor* e metadados `license`/`author` em `pack.json`. |
| **V. Agnóstico a Regras e Escopo Controlado** | PASS | PASS | Sem modelagem livre, *heightmap*, desenho procedural de paredes, criaturas em cenários limpos (`Q4`), Modo de Sessão, grade tática, régua, dados ou multiplayer. |
| **VI. Segurança por Construção** | PASS | PASS | `GltfSecurityValidator` bloqueia extensões inválidas, `> 25 MB`, `> 50.000` tris, `> 16` texturas, `> 2048×2048` px, URIs remotas/absolutas/`..`/URL-encoded e arquivos ausentes **antes** de copiar ou instanciar no `GLTFDocument`; rollback em erro de I/O. |
| **VII. Prontidão Multiplayer sem Antecipar Rede** | PASS | PASS | Todos os `24` novos comandos de cena são `IAppCommand` serializáveis (`$type` + `Guid` estável) em [scene-commands-and-services-m2.md](./contracts/scene-commands-and-services-m2.md); zero rede/sockets/lobbies. |
| **VIII. Testabilidade Pura e Vertical Slice** | PASS | PASS | Suíte xUnit expandida cobre domínio de cena, orçamento `32`/`8`, `24` comandos, Undo/Redo `50+` passos, persistência/isolamento, favoritos, `GltfSecurityValidator` (`.glb`/`.gltf` + cabeçalhos PNG/JPEG/WebP), `core-m2-scenes` (`96+8` ativos e thumbnails) e benchmark `< 3 s` (`500` objetos); validação ponta-a-ponta via [quickstart.md](./quickstart.md). |

## Project Structure

### Documentation (this feature)

```text
specs/003-m2-scene-builder/
├── spec.md                                           # Especificação aprovada após /speckit-clarify (5/5)
├── plan.md                                           # Este plano técnico
├── research.md                                       # Decisões consolidadas R-01 a R-10
├── data-model.md                                     # Entidades, invariantes e fluxos de estado M2
├── quickstart.md                                     # Guia de validação ponta-a-ponta M2 (8 cenários)
├── checklists/
│   └── requirements.md                               # Checklist de qualidade (16/16 PASS)
└── contracts/
    ├── scene-document.schema.json                    # JSON Schema: SceneDocumentV1, ProjectImportsIndexV1, CatalogFavoritesV1
    ├── asset-pack-scene-v1.schema.json               # JSON Schema: pack.json v1 retrocompatível (cenários/criaturas)
    ├── scene-commands-and-services-m2.md             # 24 comandos $type, interfaces, ErrorCode e WarningCode
    └── gltf-import-security-contract.md              # Validação pré-instanciação, limites, cópia isolada e fallback
```

### Source Code (repository root — arquivos criados/atualizados no Marco M2)

```text
README.md                                                                 # [MOD] M1 concluído, M2 documentado e comandos atualizados

src/
├── RpgForge.Domain/
│   ├── Assets/
│   │   ├── AssetCategory.cs                                              # [KEEP] Já possui SceneStructure, SceneProp, Creature
│   │   ├── AssetPackManifest.cs                                          # [MOD] +ThumbnailRelativePath, +Footprint, +Interactivity, +DefaultLight
│   │   └── SceneAssetMetadata.cs                                         # [NEW] SceneStructuralSlot, SceneInteractivityKind, SceneLightKind, AssetFootprint, LightEmissionDefaults
│   ├── Common/AppErrors.cs                                               # [MOD] +23 ErrorCode +5 WarningCode
│   └── Scenes/
│       ├── Vec3Value.cs                                                  # [NEW] Value object X/Y/Z finito
│       ├── BasePlaneConfig.cs                                            # [NEW] BasePlaneSize, BasePlaneSurface, SceneStarterTemplate
│       ├── FloorDefinition.cs                                            # [NEW] Pavimento discreto 0..9, altura 2.0..6.0 m
│       ├── AtmosphereConfig.cs                                           # [NEW] 4 presets + parâmetros validados de céu/sol/neblina
│       ├── SceneTransform.cs                                             # [NEW] Posição, rotação Y [0,360), escala 0.25..4.0
│       ├── SceneLightingConfig.cs                                        # [NEW] LightEmissionConfig, ObjectInteractiveState, SceneLightingBudget (32/8)
│       ├── SceneObject.cs                                                # [NEW] SceneAssetSource, SceneObject, SceneObjectGroup, SceneLight
│       ├── SceneDocument.cs                                              # [NEW] Aggregate root v1 + SceneSummary + helpers de duplicação
│       ├── ImportedAssetDefinition.cs                                    # [NEW] Classificação, FinishMode, ImportedAssetDefinition, ProjectImportsIndexDocument
│       └── CatalogFavoritesDocument.cs                                   # [NEW] Favoritos globais v1
├── RpgForge.Application/
│   ├── Abstractions/Ports.cs                                             # [MOD] +ISceneRepository, +ISceneGalleryService, +ISceneEditorService, +IProjectImport*, +IGltfSecurityValidator, +ICatalogFavoritesStore, IAssetCatalog estendido
│   ├── Commands/
│   │   ├── IAppCommand.cs                                                # [MOD] +24 derivados $type de cena
│   │   ├── UndoRedoHistory.cs                                            # [NEW] Genérico UndoRedoHistory<TSnapshot> (cap 100)
│   │   ├── UndoRedoCommandHistory.cs                                     # [KEEP] Mantido intacto para M1
│   │   └── SceneCommands.cs                                              # [NEW] 24 comandos serializáveis de cena
│   └── Services/
│       ├── SceneGalleryService.cs                                        # [NEW] CRUD imediato, ordenação, busca, duplicação e isolamento
│       ├── SceneEditorService.cs                                         # [NEW] Execução de comandos, pavimentos, orçamento 32/8, Undo/Redo, save explícito
│       └── ProjectImportService.cs                                       # [NEW] Orquestra validação glTF, cópia isolada, metadados e exclusão
├── RpgForge.Infrastructure/
│   ├── Assets/
│   │   ├── JsonAssetCatalog.cs                                           # [MOD] Lê campos opcionais M2, GetSceneAssets, GetCreatures, ResolveThumbnailPath
│   │   └── GltfSecurityValidator.cs                                      # [NEW] Validador .glb/.gltf puro (cabeçalhos PNG/JPEG/WebP, URIs, triângulos)
│   └── Persistence/
│       ├── JsonProjectRepository.cs                                      # [MOD] Adiciona subpasta reservada "imports" mantendo schemaVersion: 2
│       ├── JsonSceneRepository.cs                                        # [NEW] scenes/<id>.json atômico + isolamento SomeScenesCorrupted
│       ├── JsonProjectImportRepository.cs                                # [NEW] imports/index.json + cópia/rollback em imports/models/<id>/
│       └── JsonCatalogFavoritesStore.cs                                  # [NEW] %LOCALAPPDATA%\RpgForge\catalog-favorites.json atômico
└── RpgForge.Presentation/
    ├── localization/translations.csv                                     # [MOD] Chaves pt-BR M2 (abas, editor, atmosfera, 104 ativos, importação, erros/avisos)
    ├── assets/packs/core-m2-scenes/                                      # [NEW] pack.json + 96 cenários .glb + 8 criaturas .glb + 104 thumbnails 128×128 PNG
    ├── scenes/
    │   ├── Main.tscn                                                     # [MOD] Roteamento Home ↔ ProjectGalleryScreen (Hub) ↔ CharacterEditorScreen / SceneEditorScreen
    │   ├── ProjectGalleryScreen.tscn                                     # [MOD] Central do Projeto (3 abas: Personagens, Cenários, Criaturas & Importados)
    │   ├── SceneEditorScreen.tscn                                        # [NEW] Viewport 3D + catálogo + pavimentos + atmosfera/luzes + Inspetor + barra superior
    │   └── CreaturePreviewDialog.tscn                                    # [NEW] Prévia 3D orbital somente inspeção (criaturas + importados)
    └── scripts/
        ├── AppBootstrap.cs                                               # [MOD] Compõe serviços M2 (cenários, importação glTF, favoritos)
        ├── MainController.cs                                             # [MOD] Roteamento + confirmação salvar/descartar/cancelar no SceneEditor
        ├── Localization/ErrorMessageMapper.cs                            # [MOD] Mapeia +23 ErrorCode e +5 WarningCode
        ├── Gallery/
        │   ├── ProjectGalleryController.cs                               # [MOD] Central com abas Personagens / Cenários / Criaturas & Importados
        │   ├── SceneGallerySection.cs                                    # [NEW] Lista/busca/criar/duplicar/excluir cenários
        │   ├── CreaturesAndImportsSection.cs                             # [NEW] Lista 8 criaturas + importados, diálogo Importar Modelo 3D e metadados
        │   └── CreaturePreviewDialogController.cs                        # [NEW] SubViewport orbital + escala 1 m + perfis PSX
        ├── Viewport/
        │   ├── PsxVisualHelper.cs                                        # [NEW] Lógica compartilhada de presets PSX e conversão psx_surface.gdshader
        │   ├── VisualProfileApplier.cs                                   # [MOD] Delega ao PsxVisualHelper preservando assinatura M1
        │   └── SceneCameraController.cs                                  # [NEW] Câmera dupla Superior/Isométrica ↔ Livre 3D + zoom + reenquadrar (R)
        └── SceneBuilder/
            ├── SceneAssetLoader.cs                                       # [NEW] Cache PackedScene interno/GLTFDocument externo, AlignPivotToGround, PSX, MissingAssetMarker
            ├── SceneViewportStage.cs                                     # [NEW] Plano-base, grade, pavimentos, raycast/arraste, portas/luzes, atmosfera e seleção
            └── SceneEditorController.cs                                  # [NEW] Catálogo (thumbnails/tags/favoritos), atalhos c/ precedência texto, Inspetor e Undo/Redo

tests/
├── RpgForge.Domain.Tests/SceneDomainM2Tests.cs                           # [NEW] Plano-base, pavimentos, transform, atmosfera, grupos, orçamento 32/8, duplicação
├── RpgForge.Application.Tests/
│   ├── SceneCommandsAndUndoRedoTests.cs                                  # [NEW] 24 comandos $type (round-trip JSON) + 50+ passos Undo/Redo + dirty
│   ├── SceneGalleryServiceTests.cs                                       # [NEW] CRUD imediato, ordenação, busca, duplicação e isolamento
│   ├── SceneEditorServiceTests.cs                                        # [NEW] Save explícito condicional, falha parcial e Descartar sem excluir
│   └── ProjectImportServiceTests.cs                                      # [NEW] PreValidate, importação, edição de metadados, colisão e exclusão
├── RpgForge.Infrastructure.Tests/
│   ├── GltfSecurityValidatorTests.cs                                     # [NEW] .glb/.gltf válidos + 8 vetores de ataque/limite + PNG/JPEG/WebP reais
│   ├── JsonSceneRepositoryTests.cs                                       # [NEW] Persistência atômica, corrupção isolada e benchmark 10 cenários / 500 objetos < 3 s
│   ├── JsonCatalogFavoritesStoreTests.cs                                 # [NEW] Favoritos globais persistidos e recuperação CatalogFavoritesCorrupted
│   ├── JsonProjectImportRepositoryTests.cs                               # [NEW] Cópia isolada, rollback .tmp-<id> e recuperação ImportedAssetsIndexCorrupted
│   └── CoreM2SceneAssetPackTests.cs                                      # [NEW] Valida 96 peças + 8 criaturas, 104 thumbnails 128×128, licenças e compatibilidade core-m0
└── RpgForge.Architecture.Tests/LayerIsolationTests.cs                    # [KEEP] Continua garantindo 0 refs Godot nas 3 camadas puras

tools/
└── blender/generate_m2_scene_assets.py                                   # [NEW] Gera core-m2-scenes (96 cenários + 8 criaturas + texturas 64×64 + 104 thumbnails 128×128)
```

**Structure Decision**: Preserva a arquitetura de 4 camadas validada nos Marcos M0 e M1 dentro de `RpgForge.sln`, mantém `core-m0` v2.0.0 e `project.json` v2 intactos para compatibilidade total, evolui `ProjectGalleryScreen` para Central do Projeto com 3 abas e isola o novo domínio/UI de cenários (`RpgForge.Domain.Scenes`, `SceneBuilder/`, `core-m2-scenes/`).

## Complexity Tracking

> Nenhuma violação da Constituição foi introduzida no design do Marco M2; todas as decisões passam integralmente nos 8 princípios e restrições técnicas.
