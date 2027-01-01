# RPG Forge *(codinome provisório)*

Mesa virtual 3D (VTT) **local-first**, **offline** e **agnóstica a sistemas de regras**, combinando criação modular de personagens humanoides, **Editor de Cenários 3D multi-pavimento** e estética **PSX modernizada** em múltiplas ambientações (**Urbano / Horror-Paranormal**, **Fantasia Medieval** e **Sci-Fi / Cyberpunk**).

---

## Visão Geral e Pilares

- **100% Local-First e Offline:** projetos salvos como pastas locais com JSON versionado e escrita atômica (arquivo temporário + backup `.bak` + substituição). Sem conta, internet ou servidor.
- **Identidade PSX Modernizada:** geometria low-poly, texturas *nearest-neighbor* `64×64`, tingimento por máscara alpha em tempo real e três perfis visuais alternáveis (`Limpo`, `PSX Suave` e `PSX Clássico`).
- **Multi-Ambientação:** catálogos organizados por categorias/slots e múltiplas tags combináveis com liberdade total para misturar temas no mesmo personagem ou cenário.
- **Agnóstico a Sistemas:** fichas descritivas com campos fixos e pares livres chave-valor puramente informativos — sem motor de regras, cálculos automáticos ou fórmulas.
- **Segurança e Prontidão Arquitetural:** toda mutação passa por comandos serializáveis (`$type` + `Guid` estável) em C# puro, e toda importação externa `.glb`/`.gltf` é validada estritamente antes da instanciação na engine.

---

## Arquitetura em Camadas

O núcleo C# (`.NET 10`) não possui qualquer dependência do namespace `Godot` (validado automaticamente em `RpgForge.Architecture.Tests`).

| Camada | Projeto | Responsabilidade |
| :--- | :--- | :--- |
| **Domain** | `src/RpgForge.Domain` | Entidades imutáveis, value objects (`HexColor`, `CharacterAppearance`, `CharacterSheet`, `ProjectDocument`, `SceneDocument`, `FloorDefinition`, `AtmosphereConfig`, `SceneLightingConfig`, `ImportedAssetDefinition`, `CatalogFavoritesDocument`), invariantes e códigos de erro/aviso. |
| **Application** | `src/RpgForge.Application` | Portas (`IAssetCatalog`, repositórios, validadores), `14` comandos de personagem + `24` comandos `$type` de cenário, `UndoRedoHistory<T>`, `CharacterFallbackResolver`, `CharacterGalleryService`, `CharacterEditorService`, `SceneGalleryService`, `SceneEditorService` e `ProjectImportService`. |
| **Infrastructure** | `src/RpgForge.Infrastructure` | Persistência JSON atômica (`project.json` v2, `characters/<id>.json`, `scenes/<id>.json`, `imports/index.json`, `%LOCALAPPDATA%\RpgForge\catalog-favorites.json`), migração M0 → M1, exportação/importação `.rpgchar.json`, catálogo multi-pack (`core-m0` + `core-m2-scenes`), `GltfSecurityValidator` puro e `SafePathValidator`. |
| **Presentation** | `src/RpgForge.Presentation` | Interface Godot 4.8 `.NET` em `pt-BR` (`translations.csv`), Central do Projeto em 3 abas (`Personagens`, `Cenários`, `Criaturas & Importados`), renderização 3D (`Forward+`), shaders PSX, `ModularCharacterView`, `SceneViewportStage`, `SceneCameraController`, `CreaturePreviewDialog` e fluxos de importação `.glb`/`.gltf`. |

---

## Status do Roadmap

- **Marco M0 — Fundação e Rig Modular *(Concluído)*:** projetos locais offline, perfis PSX modernizados e protótipo vertical do rig humanoide canônico de 18 ossos.
- **Marco M1 — Criador de Personagens Humanoides *(Concluído)*:** Galeria de Personagens, migração automática M0 → M1, catálogo `core-m0` v2.0.0 (`57` opções + `3` presets nos `3` eixos), rosto em camadas `64×64`, tingimento por máscara alpha, `5` pontos de acessório (`hidesHair`), `6` poses/animações, ficha agnóstica, `Undo/Redo` (`100` passos) e exportação/importação `.rpgchar.json`.
- **Marco M2 — Editor de Cenários 3D *(Atual)*:**
  - **Central do Projeto em 3 abas:** `Personagens` (M1), `Cenários` (modelos limpos independentes com busca, criação a partir de `Terreno Aberto` ou `Base Interna Limpa`, duplicação, exclusão confirmada e isolamento de falhas por arquivo) e `Criaturas & Importados`.
  - **Scene Builder 3D:** plano-base configurável (`20`/`30`/`50 m` × `4` superfícies), posicionamento híbrido (grade configurável `0,25–2,0 m` / `15°–90°` + modo livre `G`), seleção única/múltipla, arraste direto no plano, atalhos (`,`/`.`, `PageUp`/`PageDown`, `Ctrl+D`, `Ctrl+G`/`Ctrl+Shift+G`, `H`, `Alt+H`, `Delete`), Inspetor numérico, interatividade padrão de portas/luminárias e `24` comandos `$type` com `Undo/Redo` (`100` passos).
  - **Pavimentos, atmosfera e câmera dupla:** até `10` pavimentos discretos (`2,0–6,0 m`) com filtro rápido que desabilita cliques em andares superiores; `4` presets atmosféricos + luz global/neblina + orçamento unificado de `32` luzes localizadas / `8` com sombra; câmera dupla instantânea (`Superior / Isométrica` ↔ `Livre 3D`, tecla `C` / `R`) e `3` perfis PSX.
  - **Biblioteca `core-m2-scenes` v1.0.0 (`CC0-1.0`):** `96` peças modulares de cenário (`32` por eixo nos `13` slots estruturais, incluindo `core.m2.floor.stone_slab`) + `8` criaturas prontas (`3+3+2`) = **`104` `.glb` + `104` miniaturas 2D `128×128` PNG** pré-geradas, favoritos globais persistidos e prévia 3D orbital somente inspeção.
  - **Importação segura `glTF 2.0` (`.glb`/`.gltf`):** validação pré-instanciação em C# puro (`<= 25 MB`, `<= 50.000` tris, `<= 16` imagens/texturas, cabeçalho real PNG/JPEG/WebP `<= 2048×2048`, bloqueio de *path traversal* e esquemas externos), cópia staged com rollback em `imports/models/<id>/`, alinhamento de pivô à base, acabamento original vs. PSX e marcador seguro de fallback (`MissingAssetMarker`).
- **Marco M3 — Modo de Sessão e Dados *(Planejado)*:** movimentação de miniaturas, grade tática, régua 3D, rastreadores manuais, parser textual seguro de dados e empacotamento Windows.
- **Ondas Pós-MVP *(Planejadas)*:** dados 3D físicos e pacotes externos (Onda 1); Tela dos Jogadores, Fog of War manual, Linux/macOS e `en-US` (Onda 2); multiplayer online sobre comandos serializáveis (Onda 3).

---

## Pré-requisitos do Ambiente Local (Windows)

| Ferramenta | Versão verificada |
| :--- | :--- |
| **.NET 10 SDK** | `10.0.405` (fixado via `global.json`) |
| **Godot 4.8 `.NET`** | `4.8.stable.mono.official.6b1d9928d` |
| **Blender** | `5.3.1` (`C:\Program Files\Blender Foundation\Blender 5.3\blender.exe`) |
| **Hardware de referência** | Quad-core, 8 GB RAM+, GPU Vulkan 1.2 / Direct3D 12, `1280×720` min / `1920×1080` |

---

## Como Executar no Windows

Execute os comandos a partir da raiz do repositório (`PowerShell`).

### 1. Gerar os recursos 3D e texturas/miniaturas (Blender headless)

```powershell
# Personagens modulares (core-m0 v2.0.0)
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --python-exit-code 1 --python tools/blender/generate_m0_rig_assets.py

# Cenários multi-ambientação e criaturas prontas (core-m2-scenes v1.0.0: 104 .glb + 104 miniaturas 128x128)
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --python-exit-code 1 --python tools/blender/generate_m2_scene_assets.py
```

### 2. Compilar a solução e rodar os testes automatizados

```powershell
dotnet build RpgForge.sln
dotnet test RpgForge.sln
```

### 3. Importar recursos no Godot 4.8 `.NET` (headless)

```powershell
& "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe" --path src/RpgForge.Presentation --headless --import
```

> **Atenção:** não combine `--import` com `--quit` no modo headless.

### 4. Abrir o aplicativo desktop

```powershell
& "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe" --path src/RpgForge.Presentation
```

> **Importante (atalho WinGet):** não execute `WinGet\Links\godot.exe` diretamente. Como a pasta `GodotSharp\` fica ao lado do executável real no diretório do pacote, o atalho falha com `ERROR: .NET: Assemblies not found` (signal 11). Utilize sempre o caminho real acima em `WinGet\Packages\...`.

---

## Estrutura do Repositório

```text
.
├── docs/context/              # Visão do Produto v1.0 e referências visuais
├── specs/                     # Especificações, planos, contratos e tarefas (Spec Kit)
│   ├── 001-m0-foundation-rig/
│   ├── 002-m1-character-creator/
│   └── 003-m2-scene-builder/
├── src/
│   ├── RpgForge.Domain/
│   ├── RpgForge.Application/
│   ├── RpgForge.Infrastructure/
│   └── RpgForge.Presentation/ # Cenas, scripts Godot, shaders, i18n e assets/packs/{core-m0,core-m2-scenes}
├── tests/
│   ├── RpgForge.Domain.Tests/
│   ├── RpgForge.Application.Tests/
│   ├── RpgForge.Infrastructure.Tests/
│   └── RpgForge.Architecture.Tests/
├── tools/blender/             # Geradores Python reproduzíveis (M0/M1 e M2)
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
- [Guia de Validação do Marco M2](specs/003-m2-scene-builder/quickstart.md)
