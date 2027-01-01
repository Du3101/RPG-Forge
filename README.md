# RPG Forge *(codinome provisório)*

Mesa virtual 3D (VTT) **local-first**, **offline** e **agnóstica a sistemas de regras**, entregando o **MVP completo (Marcos M0, M1, M2 e M3)**: criação modular de personagens humanoides, Editor de Cenários 3D multi-pavimento, **Modo de Sessão 3D**, parser seguro de dados em C# puro e empacotamento distribuível no Windows x64 — com estética **PSX modernizada** nas 3 ambientações (**Urbano / Horror-Paranormal**, **Fantasia Medieval** e **Sci-Fi / Cyberpunk**).

---

## Visão Geral e Pilares

- **100% Local-First e Offline:** projetos salvos em pastas locais com JSON versionado e escrita atômica (arquivo temporário + backup `.bak` + substituição). Sem conta, internet ou servidor externo.
- **Identidade PSX Modernizada:** geometria low-poly, texturas *nearest-neighbor* `64×64`, tingimento por máscara alpha em tempo real e três perfis visuais alternáveis (`Limpo`, `PSX Suave` e `PSX Clássico`), com overlays táticos e placas HUD sempre nítidos em resolução nativa.
- **Separação Estrita Cenário vs. Sessão:** cenários-base permanecem limpos e reutilizáveis; sessões persistem em `sessions/<id>.json` suas miniaturas, overrides de portas/luzes/visibilidade/atmosfera, iniciativa e histórico rotativo de dados (`300` rolagens).
- **Agnóstico a Sistemas:** fichas descritivas, barras livres, condições e fila de turnos são 100% manuais — sem motor de regras, cálculos automáticos ou fórmulas.
- **Segurança por Design:** comandos serializáveis (`$type` + `Guid` estável) em C# puro, importação `.glb`/`.gltf` validada antes de instanciar na engine e interpretador recursivo-descendente de dados **sem `eval`** nem execução dinâmica de código.

---

## Arquitetura em Camadas

O núcleo C# (`.NET 10`) possui **zero dependências de `Godot`** (validado automaticamente por `RpgForge.Architecture.Tests`).

| Camada | Projeto | Responsabilidade |
| :--- | :--- | :--- |
| **Domain** | `src/RpgForge.Domain` | Entidades imutáveis (`CharacterDocument`, `ProjectDocument`, `SceneDocument`, `SessionDocument`, `SessionToken`, `InitiativeTrackerState`, `TacticalGridConfig`), `SafeDiceExpressionEvaluator` e catálogo de erros/avisos (`AppErrors`). |
| **Application** | `src/RpgForge.Application` | Portas, comandos `$type` serializáveis (personagem, cenário e `25` comandos de sessão), `UndoRedoHistory<T>` (`100` passos, isolando `DiceHistory`), `DiceRollerService`, serviços de galeria e editores. |
| **Infrastructure** | `src/RpgForge.Infrastructure` | Persistência JSON atômica (`project.json` v2, `characters/`, `scenes/`, `sessions/`, `imports/`), `CryptoDiceRandomSource` (`RandomNumberGenerator`), `GltfSecurityValidator`, `JsonAssetCatalog` e migração M0 → M1. |
| **Presentation** | `src/RpgForge.Presentation` | Interface Godot 4.8 `.NET` 100% em `pt-BR` (`translations.csv`), Central do Projeto em `4` abas (`Personagens`, `Cenários`, `Criaturas & Importados`, `Sessões`), shaders PSX, `ModularCharacterView`, `SceneViewportStage`, `SessionViewportStage`, `SessionOverlay2D`, `DiceRollerPanel` e `QuickSheetPanel`. |

---

## Status do Roadmap

### MVP Concluído (Marcos M0–M3)

- **Marco M0 — Fundação e Rig Modular *(Concluído)*:** projetos locais offline, perfis PSX modernizados e rig humanoide canônico de 18 ossos.
- **Marco M1 — Criador de Personagens Humanoides *(Concluído)*:** Galeria de Personagens, migração M0 → M1, `core-m0` v2.0.0 (`57` opções + `3` presets), rosto em camadas `64×64`, `5` pontos de acessório, `6` poses/animações, ficha agnóstica, `Undo/Redo` e exportação/importação `.rpgchar.json`.
- **Marco M2 — Editor de Cenários 3D *(Concluído)*:** Central expandida, Scene Builder multi-pavimento (`10` andares), posicionamento híbrido, agrupamento plano, `4` presets atmosféricos, orçamento `32` luzes / `8` sombras, câmera dupla (`C`/`R`), `core-m2-scenes` v1.0.0 (`96` peças + `8` criaturas = `104` `.glb`) e importação segura `.glb`/`.gltf`.
- **Marco M3 — Modo de Sessão 3D, Dados Seguros e Empacotamento Windows *(Concluído)*:**
  - **Central do Projeto (`4` abas):** nova aba `Sessões` com busca, criação sobre cenário existente (com atalho para `Cenários` quando vazio), duplicação independente, exclusão confirmada (`Esc` cancela) e sinalização de cenário ausente.
  - **Miniaturas Móveis:** personagens humanoides modulares (múltiplas instâncias independentes com o mesmo `CharacterId` e todas as `6` poses), criaturas internas (`core-m2-scenes`) e criaturas importadas (`.glb`/`.gltf`) com arraste no pavimento, snap opcional ao centro da célula, escala, tonalidade, duplicação, ocultação manual e fallbacks seguros.
  - **Ferramentas de Mesa em Resolução Nativa (`SessionOverlay2D`):** grade tática quadrada (`G`, `1,0 / 1,5 / 2,0 m`, opacidade `10%–100%`), régua 3D (`M`, metros diretos + projeção horizontal + quadrados quando a grade está ativa), alternância ao vivo não destrutiva de portas/luzes (clique direto ou aba `Cena`) e objetos/grupos, **Troca Rápida de Cenário** (`Manter todas` / `Manter apenas PJs` / `Limpar todas`), **Ficha Rápida** sincronizada com aviso de personagem compartilhado e `Undo/Redo` (`100` passos).
  - **Rastreadores Leves Manuais:** fila de iniciativa com contador de rodadas (`Turno anterior` trava na Rodada 1, ordenação ancora turno ativo), `0–2` barras livres por miniatura e `0–12` etiquetas de condição com placas HUD compactas e seletor de densidade (`Todas` / `Selecionada / Turno` / `Ocultas`).
  - **Rolador de Dados Seguro (`C#` puro):** gramática `NdX`, `d%`, múltiplos grupos, `+ - * /` (`floor`), parênteses, `kh`/`kl`/`dh`/`dl`, rótulo opcional, proteção contra divisão por zero, overflow e abusos (`<= 256` chars, profundidade `<= 16`, `<= 100` dados/grupo, `<= 200` dados/expressão), histórico rotativo de `300` rolagens isolado do `Undo/Redo`.
  - **Empacotamento Windows x64:** `export_presets.cfg`, `tools/packaging/package-windows.ps1` e `tools/packaging/rpg-forge-setup.iss`.

### Ondas Pós-MVP *(Planejadas)*

- **Onda 1:** dados 3D físicos, conjuntos cosméticos, operadores avançados de rolagem (`!`, `r`, `>=`, `Nx(...)`) e gerenciador externo de `asset-packs`.
- **Onda 2:** Tela dos Jogadores (2ª janela), Fog of War manual/dinâmico, grade hexagonal, builds Linux/macOS, idioma `en-US` e importação de peças rigadas externas.
- **Onda 3:** multiplayer online sobre os comandos serializáveis (`$type` + `Guid` estável) já preparados.

---

## Fluxo Ponta-a-Ponta do MVP (`docs/context/visao-produto-v1.0.md §5.1`)

1. Criar um projeto local na tela inicial (100% offline).
2. Abrir a aba **Personagens** e montar/salvar personagens humanoides (PJ/NPC/Inimigo).
3. Opcionalmente importar `.glb`/`.gltf` na aba **Criaturas & Importados**.
4. Abrir a aba **Cenários**, criar um cenário limpo e mobiliá-lo com peças modulares, luzes e pavimentos.
5. Abrir a aba **Sessões** e criar uma sessão vinculada ao cenário inicial.
6. Inserir personagens e criaturas como miniaturas móveis na aba **Miniaturas**.
7. Conduzir a mesa com grade tática (`G`), régua 3D (`M`), portas/luzes ao vivo, clima e câmera dupla (`C`/`R`).
8. Acompanhar iniciativa, barras/condições livres, **Ficha Rápida** e rolagens seguras na aba **Dados**.
9. Salvar explicitamente (`Ctrl+S`), fechar e reabrir verificando restauração idêntica com o cenário-base intacto.

---

## Pré-requisitos do Ambiente Local (Windows)

| Ferramenta | Versão / Uso |
| :--- | :--- |
| **.NET 10 SDK** | `10.0.405` (fixado em `global.json`) |
| **Godot 4.8 `.NET`** | `4.8.stable.mono.official.6b1d9928d` |
| **Blender** | `5.3.1` (somente para regenerar pacotes 3D) |
| **Godot Export Templates `4.8.stable.mono`** | Opcional — necessário apenas para gerar `.zip` standalone |
| **Inno Setup 6 (`ISCC.exe`)** | Opcional — necessário apenas para gerar o instalador `.exe` por usuário |

---

## Como Executar e Empacotar no Windows (PowerShell)

### 1. Compilar e rodar a suíte automatizada

```powershell
dotnet build RpgForge.sln
dotnet test RpgForge.sln --no-build
```

### 2. Importar recursos no Godot 4.8 `.NET` (headless)

```powershell
& "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe" --path src/RpgForge.Presentation --headless --import
```

> **Atenção:** não combine `--import` com `--quit` no modo headless.

### 3. Abrir o aplicativo desktop

```powershell
& "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe" --path src/RpgForge.Presentation
```

> **Importante (atalho WinGet):** nunca execute `WinGet\Links\godot.exe`, pois ele falha com `ERROR: .NET: Assemblies not found` (signal 11). Use sempre o binário real em `WinGet\Packages\...`.

### 4. Validar ou gerar o pacote Windows x64

```powershell
# Validar definições (export_presets.cfg + .iss) e checar pré-requisitos locais
powershell -ExecutionPolicy Bypass -File tools/packaging/package-windows.ps1 -CheckOnly

# Gerar build autocontida (.zip + .sha256 e instalador .exe opcional quando Inno Setup estiver instalado)
powershell -ExecutionPolicy Bypass -File tools/packaging/package-windows.ps1 -Version "0.3.0-mvp"
```

---

## Estrutura do Repositório

```text
.
├── docs/context/              # Visão do Produto v1.0 e referências visuais
├── specs/                     # Especificações, planos, contratos e tarefas (M0–M3)
├── src/
│   ├── RpgForge.Domain/       # Núcleo puro (Characters, Scenes, Sessions, Dice, Projects)
│   ├── RpgForge.Application/  # Portas, comandos $type, Undo/Redo e serviços
│   ├── RpgForge.Infrastructure/ # Persistência atômica, CryptoDiceRandomSource, glTF e catálogos
│   └── RpgForge.Presentation/ # Godot 4.8 .NET, export_presets.cfg, shaders, i18n e asset packs
├── tests/                     # Suítes xUnit (Domain, Application, Infrastructure, Architecture)
├── tools/
│   ├── blender/               # Geradores Python reproduzíveis (core-m0 e core-m2-scenes)
│   └── packaging/             # package-windows.ps1 e rpg-forge-setup.iss
├── global.json
└── RpgForge.sln
```

---

## Documentação de Referência

- [Visão do Produto v1.0](docs/context/visao-produto-v1.0.md)
- [Constituição do Projeto v1.0.0](.specify/memory/constitution.md)
- [Decisões do Grill-Me](docs/grill-me-decisoes.md)
- [Especificação do Marco M1](specs/002-m1-character-creator/spec.md)
- [Especificação do Marco M2](specs/003-m2-scene-builder/spec.md)
- [Especificação do Marco M3](specs/004-m3-session-mode/spec.md)
- [Guia de Validação do Marco M3](specs/004-m3-session-mode/quickstart.md)
