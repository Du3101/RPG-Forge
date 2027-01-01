# RPG Forge *(codinome provisório)*

Mesa virtual 3D (VTT) **local-first**, **offline** e **agnóstica a sistemas de regras**, combinando criação modular de personagens humanoides com estética **PSX modernizada** e suporte a múltiplas ambientações (**Urbano / Horror-Paranormal**, **Fantasia Medieval** e **Sci-Fi / Cyberpunk**).

---

## Visão Geral e Pilares

- **100% Local-First e Offline:** projetos salvos como pastas locais com JSON versionado e escrita atômica (arquivo temporário + backup `.bak` + substituição). Sem conta, internet ou servidor.
- **Identidade PSX Modernizada:** geometria low-poly, texturas *nearest-neighbor* `64×64`, tingimento por máscara alpha em tempo real e três perfis visuais alternáveis (`Limpo`, `PSX Suave` e `PSX Clássico`).
- **Multi-Ambientação:** catálogo organizado por categorias/slots e múltiplas tags de ambientação com liberdade total para misturar temas no mesmo personagem.
- **Agnóstico a Sistemas:** fichas descritivas com campos fixos e pares livres chave-valor puramente informativos — sem motor de regras, cálculos automáticos ou fórmulas.
- **Prontidão Arquitetural:** toda mutação passa por comandos serializáveis (`$type` + `Guid` estável) em C# puro, sustentando `Undo/Redo` local e futura evolução sem reescrita.

---

## Arquitetura em Camadas

O núcleo C# (`.NET 10`) não possui qualquer dependência do namespace `Godot` (validado automaticamente em `RpgForge.Architecture.Tests`).

| Camada | Projeto | Responsabilidade |
| :--- | :--- | :--- |
| **Domain** | `src/RpgForge.Domain` | Entidades imutáveis, value objects (`HexColor`, `CharacterAppearance`, `CharacterSheet`, `ProjectDocument`), invariantes e códigos de erro/aviso. |
| **Application** | `src/RpgForge.Application` | Portas (`IAssetCatalog`, repositórios), `14` comandos `$type`, `UndoRedoCommandHistory`, `CharacterFallbackResolver`, `CharacterGalleryService` e `CharacterEditorService`. |
| **Infrastructure** | `src/RpgForge.Infrastructure` | Persistência JSON atômica (`project.json` v2, `characters/<id>.json`), migração automática M0 → M1, exportação/importação `.rpgchar.json`, catálogo multi-pack e validação anti-*path traversal*. |
| **Presentation** | `src/RpgForge.Presentation` | Interface Godot 4.8 `.NET` em `pt-BR` (`translations.csv`), renderização 3D (`Forward+`), shaders PSX, composição facial `64×64` e `ModularCharacterView`. |

---

## Status do Roadmap

- **Marco M0 — Fundação e Rig Modular *(Concluído)*:** projetos locais offline, perfis PSX modernizados e protótipo vertical do rig humanoide canônico de 18 ossos.
- **Marco M1 — Criador de Personagens Humanoides *(Atual)*:** Galeria de Personagens, migração automática M0 → M1, catálogo `core-m0` v2.0.0 (`57` opções + `3` presets nos `3` eixos), rosto em camadas `64×64`, tingimento por máscara alpha, `5` pontos de acessório (`hidesHair`), `6` poses/animações, ficha agnóstica, `Undo/Redo` (`100` passos), exportação/importação `.rpgchar.json` e este `README.md`.
- **Marco M2 — Editor de Cenários *(Planejado)*:** Scene Builder modular, pavimentos discretos e importação estática externa `.glb`/`.gltf`.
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

### 1. Gerar os recursos 3D e texturas modulares (Blender headless)

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --python-exit-code 1 --python tools/blender/generate_m0_rig_assets.py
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
├── src/
│   ├── RpgForge.Domain/
│   ├── RpgForge.Application/
│   ├── RpgForge.Infrastructure/
│   └── RpgForge.Presentation/ # Cenas, scripts Godot, shaders, i18n e assets/packs/core-m0
├── tests/
│   ├── RpgForge.Domain.Tests/
│   ├── RpgForge.Application.Tests/
│   ├── RpgForge.Infrastructure.Tests/
│   └── RpgForge.Architecture.Tests/
├── tools/blender/             # Gerador Python reproduzível dos assets modulares
├── global.json
└── RpgForge.sln
```

---

## Documentação de Referência

- [Visão do Produto v1.0](docs/context/visao-produto-v1.0.md)
- [Constituição do Projeto v1.0.0](.specify/memory/constitution.md)
- [Decisões do Grill-Me](docs/grill-me-decisoes.md)
- [Especificação do Marco M1](specs/002-m1-character-creator/spec.md)
- [Guia de Validação do Marco M1](specs/002-m1-character-creator/quickstart.md)
