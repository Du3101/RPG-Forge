# Implementation Plan: Modo de Sessão 3D, Sistema Seguro de Dados e Empacotamento do MVP no Windows (Marco M3)

**Branch**: `004-m3-session-mode` | **Date**: `2027-01-01` | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/004-m3-session-mode/spec.md`

## Summary

O Marco M3 fecha o Vertical Slice ponta-a-ponta do MVP de **RPG Forge *(codinome provisório)*** diretamente sobre os Marcos M0, M1 e M2, mantendo separação estrita entre o núcleo C# (`.NET 10`) puro e `Godot 4.8 .NET`. A entrega adiciona: (1) expansão da **Central do Projeto** (`ProjectGalleryScreen`) para `4` abas (`Personagens`, `Cenários`, `Criaturas & Importados` e **`Sessões`**) com persistência isolada `sessions/<id>.json` (`schemaVersion: 1`), escrita atômica, isolamento de corrupção (`SomeSessionsCorrupted`) e compatibilidade total com projetos M0/M1/M2 (`project.json` v2 intacto); (2) **Modo de Sessão 3D** (`SessionModeScreen`) com miniaturas móveis (humanoides modulares M1 com múltiplas instâncias sincronizadas + criaturas internas `core-m2-scenes` + `.glb`/`.gltf` importados), movimentação híbrida entre pavimentos, poses/animações, fallback seguro para referências ausentes, clique direto em portas/luzes + aba lateral `Cena` (Q1), troca rápida de cenário com 3 políticas de miniaturas (Q3), sobrescritas ao vivo sem jamais alterar o cenário-base limpo, edição rápida de ficha (Q2), câmera dupla (`C`/`R`) e os `3` perfis PSX; (3) camada 2D nítida **`SessionOverlay2D`** acima de `PostOverlay` desenhando grade tática quadrada (`G`), Régua 3D (`M` — metros e quadrados) e placas compactas sobre miniaturas com seletor de densidade (Q4); (4) **rastreadores leves agnósticos** (fila manual de iniciativa/rodadas, `0..2` barras livres e `0..12` condições únicas); (5) **parser *recursive-descent* seguro de dados** em C# puro (`RpgForge.Domain.Dice`: `NdX`, `d%`, `+ - * /` com `floor`, `()`, `kh`/`kl`/`dh`/`dl`, rótulo opcional, limites rígidos e histórico rotativo de `300` rolagens protegido do `Undo/Redo`); (6) **`25` novos comandos `IAppCommand`** (`$type` + `Guid`); e (7) **resolução dual-mode de assets para build exportada** + **pipeline reproduzível de empacotamento Windows 64-bit** (`export_presets.cfg`, `tools/packaging/package-windows.ps1` com detecção clara de pré-requisitos opcionais — Q5 — e `tools/packaging/rpg-forge-setup.iss`) + atualização final do `README.md` do MVP.

## Technical Context

**Language/Version**: C# 14 / `.NET 10` (`net10.0`, fixado via `global.json` em `10.0.405` com `rollForward: latestMinor`); PowerShell 5.1 para script reproduzível de empacotamento Windows (`tools/packaging/package-windows.ps1`).

**Primary Dependencies**: `Godot.NET.Sdk/4.8.0` (`Godot 4.8.stable.mono`), `System.Text.Json` e `System.Security.Cryptography.RandomNumberGenerator` (BCL), `xunit` / `Microsoft.NET.Test.Sdk`; opcionais para geração binária final no Windows: templates de exportação Godot `4.8.stable.mono` e Inno Setup 6 (`ISCC.exe`).

**Storage**: `project.json` permanece em `schemaVersion: 2` (compatibilidade total M0/M1/M2); sessões individuais em `sessions/<id:D>.json` (`schemaVersion: 1`, escrita atômica + `.bak`, pasta já reservada por `JsonProjectRepository`); cenários em `scenes/<id:D>.json` permanecem estritamente somente leitura durante a sessão.

**Testing**: `dotnet test RpgForge.sln` (xUnit) cobrindo `Domain.Tests` (parser de dados + limites/segurança + entidades de sessão/iniciativa), `Application.Tests` (`25` comandos `$type`, round-trip JSON, Undo/Redo `50+` passos vs `DiceHistory` isolado, serviços de galeria/sessão/falha parcial), `Infrastructure.Tests` (persistência atômica, corrupção isolada, benchmark `10` sessões e `500` objetos / `20` miniaturas `< 3 s`) e `Architecture.Tests` (0 refs `Godot` nas 3 camadas puras) + verificação headless Godot `4.8` (`--headless --import` e `--headless --quit` separados) + `-CheckOnly` do pipeline de empacotamento + roteiro [quickstart.md](./quickstart.md).

**Target Platform**: Desktop Windows x64 (oficialmente validado e empacotado com runtime `.NET 10` autocontido), mantendo caminhos (`Path.Combine`), armazenamento e shaders livres de APIs exclusivas de Windows para portabilidade Linux/macOS (Onda 2).

**Project Type**: Aplicação desktop VTT 3D local-first em 4 camadas (`Domain`, `Application`, `Infrastructure`, `Presentation`).

**Performance Goals**: `>= 60 FPS` contínuos em `1920×1080` (`Forward+`) numa cena típica (~`500` objetos modulares, luzes dentro do orçamento `32`/`8` e ~`20` miniaturas ativas); abertura de projeto com `10` sessões e carga de sessão `< 3 s` (`SC-002`, `SC-003`).

**Constraints**: 100% offline (zero rede, sockets, lobbies ou autenticação); UI escura moderna `100%` `pt-BR` via `translations.csv` (zero strings hardcoded); janela mínima `1280×720` com painéis em `ScrollContainer`; overlays críticos (grade tática, Régua 3D e placas de miniatura) sempre nítidos acima do pós-processamento PSX; precedência absoluta de campos editáveis sobre atalhos (`C`, `R`, `G`, `M`, `W`/`A`/`S`/`D`, `Q`/`E`, `Delete`, `Ctrl+Z`, `Ctrl+Y`, `Ctrl+S`); limites rígidos do parser (`1..100` dados/grupo, `2..1000` faces, `<= 256` chars, `<= 16` níveis `()`, `<= 200` dados totais, `<= 80` chars de rótulo, `300` rolagens no histórico).

**Scale/Scope**: Marco M3 apenas — `4ª` aba `Sessões`, `SessionModeScreen`, `25` novos comandos `$type`, `32` novos `ErrorCode`s, `6` novos `WarningCode`s, parser/histórico textual de dados (sem dados 3D físicos), rastreadores manuais leves, resolução dual-mode de assets para build exportada, pipeline de empacotamento Windows x64 (`export_presets.cfg`, `package-windows.ps1`, `rpg-forge-setup.iss`) e atualização final de `README.md`.

## Constitution Check

*GATE: Evaluated before Phase 0 research and re-checked post Phase 1 design.*

| Princípio / Restrição | Pré-Fase 0 | Pós-Fase 1 | Evidência no Design |
| :--- | :---: | :---: | :--- |
| **I. Separação Estrita C# (.NET) vs Godot** | PASS | PASS | `RpgForge.Domain.Dice`, `RpgForge.Domain.Sessions`, `SessionCommands`, `SessionGalleryService`, `SessionModeService`, `JsonSessionRepository` e `CryptoDiceRandomSource` são 100% C# puro (`LayerIsolationTests`). Resolução dual-mode de assets (`R-09`) mantém `JsonAssetCatalog` sem dependência de `Godot`. |
| **II. Local-First e Persistência Confiável** | PASS | PASS | `project.json` v2 intacto; `sessions/<id>.json` v1 salvo via `AtomicFileWriter` + `.bak` com isolamento `SomeSessionsCorrupted`; separação estrita garante `scenes/<id>.json` 100% intacto byte a byte (`SC-004`). |
| **III. Identidade PSX Modernizada, Multi-Ambientação e UI Limpa** | PASS | PASS | Reutiliza `PsxVisualHelper` (`Limpo`/`PSX Suave`/`PSX Clássico`), `ModularCharacterView` e `SceneAssetLoader`; `SessionOverlay2D` mantém grade, régua e placas nítidas sob `PSX Clássico`; UI `pt-BR` 100% em `translations.csv` com `app.display_name` configurável. |
| **IV. Pipeline Modular Padronizado (`glTF 2.0`)** | PASS | PASS | Reutiliza integralmente `core-m0` v2.0.0 e `core-m2-scenes` v1.0.0 (`.glb`), além de `.glb`/`.gltf` importados com fallback seguro `MissingAssetMarker` (`FR-009`). |
| **V. Agnóstico a Regras e Escopo Controlado** | PASS | PASS | Sem motor de regras, fórmulas na ficha ou cálculos automáticos de dano; iniciativa, `0..2` barras e `0..12` condições são 100% manuais; dados 3D físicos, operadores avançados (`!`, `r`, `>=`, `Nx`), Tela dos Jogadores, Fog of War, grade hexagonal e multiplayer permanecem nas ondas pós-MVP. |
| **VI. Segurança por Construção** | PASS | PASS | Parser *recursive-descent* em C# puro (zero `eval`/execução dinâmica) com limites rígidos (`1..100`, `2..1000`, `256` chars, `16` níveis, `200` dados totais), `floor` explícito, `DiceDivisionByZero` e `checked long` (`R-01`). |
| **VII. Prontidão Multiplayer sem Antecipar Rede** | PASS | PASS | `25` novos comandos `IAppCommand` serializáveis (`$type` + `Guid` + `ActorId`) em [session-commands-and-services-m3.md](./contracts/session-commands-and-services-m3.md); zero código de rede/sockets/lobbies/auth. |
| **VIII. Testabilidade Pura e Vertical Slice** | PASS | PASS | Suíte xUnit expandida cobre parser/segurança/determinismo, domínio de sessão/iniciativa, `25` comandos, isolamento `Undo/Redo` vs `DiceHistory`, persistência/corrupção/fallback e benchmark `< 3 s`; fecha o Vertical Slice completo em [quickstart.md](./quickstart.md). |

## Project Structure

### Documentation (this feature)

```text
specs/004-m3-session-mode/
├── spec.md                                           # Especificação aprovada após /speckit-clarify (5/5 Opção A)
├── plan.md                                           # Este plano técnico
├── research.md                                       # Decisões consolidadas R-01 a R-10
├── data-model.md                                     # Entidades, invariantes e transições de estado M3
├── quickstart.md                                     # Guia de validação ponta-a-ponta do MVP (S1–S9)
├── checklists/
│   ├── requirements.md                               # Checklist de qualidade (16/16 PASS)
│   └── m3-readiness.md                               # Checklist de prontidão de requisitos (28/28 PASS)
└── contracts/
    ├── session-document.schema.json                  # JSON Schema: SessionDocumentV1 (sessions/<id>.json)
    ├── dice-grammar-and-security-contract.md         # Gramática EBNF, floor, kh/kl/dh/dl e limites
    ├── session-commands-and-services-m3.md           # 25 comandos $type, portas, ErrorCode (+32) e WarningCode (+6)
    └── windows-packaging-contract.md                 # export_presets.cfg, package-windows.ps1 e rpg-forge-setup.iss
```

### Source Code (repository root — arquivos criados/atualizados no Marco M3)

```text
README.md                                                                 # [MOD] MVP completo (M0–M3), fluxo §5.1 e guia de empacotamento Windows

src/
├── RpgForge.Domain/
│   ├── Common/AppErrors.cs                                               # [MOD] +32 ErrorCode +6 WarningCode
│   ├── Dice/
│   │   ├── DiceModels.cs                                                 # [NEW] DiceEvaluationLimits, DiceSelectionMode, IndividualDieRoll, DiceGroupRollResult, DiceRollResult, IDiceRandomSource
│   │   └── SafeDiceExpressionEvaluator.cs                                # [NEW] Lexer/parser recursive-descent seguro, floor, kh/kl/dh/dl, TrailingLabel
│   └── Sessions/
│       ├── SessionEnums.cs                                               # [NEW] SessionTokenSourceKind, TokenHudDensityMode, SceneSwitchTokenPolicy, InitiativeMutationKind, TurnAdvanceDirection
│       ├── TokenTrackerBar.cs                                            # [NEW] Barra/contador livre (0..2 por miniatura)
│       ├── SessionToken.cs                                               # [NEW] Miniatura móvel, limites, escala, pose, condições (0..12)
│       ├── SessionSceneOverrides.cs                                      # [NEW] Sobrescritas de portas, luzes, objetos/grupos ocultos e atmosfera
│       ├── TacticalGridConfig.cs                                         # [NEW] Grade tática quadrada (1.0/1.5/2.0 m, opacidade 0.1..1.0, snap)
│       ├── InitiativeTrackerState.cs                                     # [NEW] InitiativeEntry, InitiativeTrackerState e regras de avanço/rodada
│       └── SessionDocument.cs                                            # [NEW] Aggregate root v1 + SessionSummary + helpers de duplicação e rotação (300)
├── RpgForge.Application/
│   ├── Abstractions/Ports.cs                                             # [MOD] +IDiceRollerService, +ISessionRepository, +ISessionGalleryService, +ISessionModeService, +SessionListResult, +SessionModeState
│   ├── Commands/
│   │   ├── IAppCommand.cs                                                # [MOD] +25 derivados $type de sessão e dados
│   │   └── SessionCommands.cs                                            # [NEW] 25 comandos serializáveis de sessão, iniciativa e dados
│   └── Services/
│       ├── DiceRollerService.cs                                          # [NEW] Implementação IDiceRollerService delegando ao evaluator puro
│       ├── SessionGalleryService.cs                                      # [NEW] CRUD imediato, ordenação, busca, duplicação e isolamento
│       └── SessionModeService.cs                                         # [NEW] Comandos, Undo/Redo (100) isolado do DiceHistory, save explícito condicional
├── RpgForge.Infrastructure/
│   ├── System/CryptoDiceRandomSource.cs                                  # [NEW] RandomNumberGenerator.GetInt32 (sem dependências externas)
│   └── Persistence/
│       └── JsonSessionRepository.cs                                      # [NEW] sessions/<id>.json v1 atômico + isolamento SomeSessionsCorrupted
└── RpgForge.Presentation/
    ├── export_presets.cfg                                                # [NEW] Preset Windows Desktop (x64) .NET 10 autocontido
    ├── localization/translations.csv                                     # [MOD] Chaves pt-BR M3 (aba Sessões, ferramentas, dados, rastreadores, erros/avisos)
    ├── scenes/
    │   ├── Main.tscn                                                     # [MOD] Adiciona SessionModeScreen e roteamento
    │   ├── ProjectGalleryScreen.tscn                                     # [MOD] Central do Projeto com 4ª aba "Sessões"
    │   └── SessionModeScreen.tscn                                        # [NEW] Viewport 3D + SessionOverlay2D + barra superior + painéis (Miniaturas, Cena, Iniciativa, Dados, Ficha Rápida)
    └── scripts/
        ├── AppBootstrap.cs                                               # [MOD] Compõe serviços M3 + fallback <ExeDir>/assets/packs (R-09)
        ├── MainController.cs                                             # [MOD] Roteamento + confirmação salvar/descartar/cancelar no SessionMode
        ├── Localization/ErrorMessageMapper.cs                            # [MOD] Mapeia +32 ErrorCode e +6 WarningCode
        ├── Gallery/
        │   ├── ProjectGalleryController.cs                               # [MOD] Conecta 4ª aba Sessões (SessionOpenRequested)
        │   └── SessionGallerySection.cs                                  # [NEW] Lista/busca/criar (com atalho para Cenários)/duplicar/excluir sessões
        ├── SceneBuilder/
        │   └── SceneAssetLoader.cs                                       # [MOD] Suporte dual-mode res:// (.pck) + disco para build exportada (R-09)
        └── SessionMode/
            ├── SessionOverlay2D.cs                                       # [NEW] Grade tática, Régua 3D e placas compactas nítidas acima de PostOverlay (Q4)
            ├── SessionViewportStage.cs                                   # [NEW] Cenário com overrides, miniaturas (M1 + criaturas + fallback), picking/arraste/régua (Q1)
            ├── QuickSheetPanel.cs                                        # [NEW] Edição rápida de ficha humanoide sincronizada (Q2) ou notas de criatura
            ├── DiceRollerPanel.cs                                        # [NEW] Entrada, atalhos (d4..d100, Vantagem/Desvantagem), cards detalhados e limpeza confirmada
            └── SessionModeController.cs                                  # [NEW] Orquestra toolbar, atalhos c/ precedência de texto, abas laterais, diálogos e salvamento

tests/
├── RpgForge.Domain.Tests/
│   ├── DiceExpressionEvaluatorTests.cs                                   # [NEW] Gramática, d%, precedência, floor, kh/kl/dh/dl, labels, limites e entradas maliciosas
│   └── SessionDomainM3Tests.cs                                           # [NEW] SessionDocument, tokens, barras (0..2), condições (0..12), overrides, grade, iniciativa e rotação 300
├── RpgForge.Application.Tests/
│   ├── SessionCommandsAndUndoRedoTests.cs                                # [NEW] 25 comandos $type (round-trip JSON), 50+ passos Undo/Redo e isolamento DiceHistory
│   ├── SessionGalleryServiceTests.cs                                     # [NEW] CRUD imediato, ordenação, busca, duplicação e isolamento
│   └── SessionModeServiceTests.cs                                        # [NEW] Save condicional, falha parcial, Descartar, troca de cena (3 políticas) e fallback
├── RpgForge.Infrastructure.Tests/
│   └── JsonSessionRepositoryTests.cs                                     # [NEW] Escrita atômica, isolamento SomeSessionsCorrupted, não-mutação de scenes/*.json e benchmark 10 sessões / 500 obj / 20 tokens < 3 s
└── RpgForge.Architecture.Tests/LayerIsolationTests.cs                    # [KEEP] Continua garantindo 0 refs Godot nas 3 camadas puras

tools/
└── packaging/
    ├── package-windows.ps1                                               # [NEW] Pipeline Windows PowerShell 5.1 com detecção de pré-requisitos, .zip e SHA-256 (Q5)
    └── rpg-forge-setup.iss                                               # [NEW] Definição Inno Setup 6 (instalação por usuário, pt-BR, desinstalador limpo)
```

**Structure Decision**: Preserva integralmente a arquitetura de 4 camadas validada em M0, M1 e M2 dentro de `RpgForge.sln`, mantém `core-m0` v2.0.0, `core-m2-scenes` v1.0.0 e `project.json` v2 intactos, isola os novos domínios em `RpgForge.Domain.Dice` e `RpgForge.Domain.Sessions`, e concentra os artefatos de distribuição em `src/RpgForge.Presentation/export_presets.cfg` e `tools/packaging/`.

## Complexity Tracking

> Nenhuma violação da Constituição foi introduzida no design do Marco M3; todas as decisões passam integralmente nos 8 princípios e restrições técnicas.
