# Data Model: Editor de Cenários 3D e Catálogo Multi-Ambientação (Marco M2)

**Feature**: `003-m2-scene-builder` | **Date**: `2027-01-01` | **Spec**: [spec.md](./spec.md)

Todas as entidades e value objects abaixo residem em C# puro (`RpgForge.Domain` / `RpgForge.Application`), sem qualquer dependência do namespace `Godot`, com imutabilidade preferencial e validação explícita via `Result<T>`.

---

## 1. Extensões Retrocompatíveis de Catálogo (`RpgForge.Domain.Assets`)

### 1.1 `SceneStructuralSlot` (enum + wire values)

Usado em `AssetDefinition.Slot` quando `Category` é `SceneStructure`, `SceneProp` ou `Creature`.

| Enum | Wire Value (`pack.json`) | Categoria típica |
| :--- | :--- | :--- |
| `Floor` | `"floor"` | `SceneStructure` |
| `Wall` | `"wall"` | `SceneStructure` |
| `DoorWall` | `"door_wall"` | `SceneStructure` |
| `WindowWall` | `"window_wall"` | `SceneStructure` |
| `Pillar` | `"pillar"` | `SceneStructure` |
| `Stairs` | `"stairs"` | `SceneStructure` |
| `Roof` | `"roof"` | `SceneStructure` |
| `Ramp` | `"ramp"` | `SceneStructure` |
| `Elevation` | `"elevation"` | `SceneStructure` |
| `Furniture` | `"furniture"` | `SceneProp` |
| `Outdoor` | `"outdoor"` | `SceneProp` |
| `LightFixture` | `"light_fixture"` | `SceneProp` |
| `Prop` | `"prop"` | `SceneProp` |
| `Creature` | `"creature"` | `Creature` |

### 1.2 `SceneInteractivityKind` e `SceneLightKind`

- `SceneInteractivityKind`: `None`, `Door`, `LightSource`.
- `SceneLightKind`: `Point`, `Spot`.

### 1.3 `AssetFootprint` e `LightEmissionDefaults`

- `AssetFootprint(float WidthX, float HeightY, float DepthZ)` — dimensões nominais em metros (`> 0`, `float.IsFinite`).
- `LightEmissionDefaults(SceneLightKind Kind, HexColor ColorHex, float Intensity, float RangeMeters, float SpotAngleDeg, bool CastShadow, bool IsDefaultOn, float OffsetY = 0.8f)` — parâmetros iniciais sugeridos para peças `LightFixture` (`Interactivity == LightSource`), com `OffsetY` em `0.0f..6.0f` metros indicando a altura local de emanação da luz.

### 1.4 Extensões em `AssetDefinition` (opcionais, 100% compatíveis com `core-m0`)

- `string? ThumbnailRelativePath = null` — caminho relativo seguro `.png` (`128×128`) sob a raiz do pack.
- `AssetFootprint? Footprint = null` — dimensões nominais em metros.
- `SceneInteractivityKind Interactivity = SceneInteractivityKind.None` — indica se a peça suporta estado interativo padrão.
- `LightEmissionDefaults? DefaultLight = null` — obrigatório quando `Interactivity == SceneInteractivityKind.LightSource`.

---

## 2. Entidades e Value Objects de Cenário (`RpgForge.Domain.Scenes`)

### 2.1 `Vec3Value`

- Campos: `float X`, `float Y`, `float Z`.
- Invariantes: todos finitos (`float.IsFinite`); `Vec3Value.Zero = (0, 0, 0)`.

### 2.2 `BasePlaneConfig`

- `BasePlaneSize` (`int`): `Small20 = 20`, `Medium30 = 30` (padrão), `Large50 = 50`.
- `BasePlaneSurface`: `Grass`, `DirtStone`, `UrbanAsphalt`, `NeutralGrid`.
- `SceneStarterTemplate`: `OpenTerrain` (`30×30 m`, `Grass`, `AtmospherePreset.Day`) | `CleanIndoorBase` (`30×30 m`, `NeutralGrid`, `AtmospherePreset.DarkInterior` com bloco inicial `3×3` de `core.m2.floor.stone_slab` de `2×2 m` centrado em `(-2, 0, -2)..(+2, 0, +2)` totalizando `6×6 m` no `Térreo`; se o ativo padrão não existir no catálogo, cria o cenário com `Térreo` limpo sem falhar).

### 2.3 `FloorDefinition`

| Campo | Tipo | Invariante |
| :--- | :--- | :--- |
| `Id` | `Guid` | Não vazio (`!= Guid.Empty`), único no cenário |
| `Index` | `int` | Sequencial `0..9` (`0` = `Térreo`) |
| `Name` | `string` | `Trim()`, `1..40` caracteres (`FloorNameEmpty`) |
| `HeightMeters` | `float` | `2.0f..6.0f`, padrão `3.0f` (`InvalidFloorHeight`) |

- **Regra de elevação acumulada:** `ElevationOf(floorIndex) = Σ Floors[i].HeightMeters` para `0 <= i < floorIndex`.
- **Cardinalidade:** mínimo `1` pavimento (`SceneCannotDeleteLastFloor`), máximo `10` (`SceneFloorLimitExceeded`).

### 2.4 `AtmosphereConfig` e `AtmospherePreset`

- `AtmospherePreset`: `Day`, `Dusk`, `Night`, `DarkInterior`.
- Campos:
  - `Preset`: `AtmospherePreset`
  - `SkyTopColorHex`: `HexColor`
  - `SkyHorizonColorHex`: `HexColor`
  - `AmbientColorHex`: `HexColor`
  - `AmbientEnergy`: `float` (`0.0f..2.0f`)
  - `SunColorHex`: `HexColor`
  - `SunEnergy`: `float` (`0.0f..4.0f`)
  - `SunPitchDeg`: `float` (`-85.0f..-5.0f`)
  - `SunYawDeg`: `float` (`[0, 360)`, normalizado)
  - `FogEnabled`: `bool`
  - `FogColorHex`: `HexColor`
  - `FogDensity`: `float` (`0.0f..0.1f`)
- **Presets padrão curados (`AtmosphereConfig.FromPreset(...)`):**
  - `Day`: céu azul claro, sol quente (`1.4`), neblina suave desativada.
  - `Dusk`: crepúsculo estilo `Ref3.webp` (topo violeta escuro, horizonte âmbar-salmão, sol baixo `0.95`, neblina suave `0.012`).
  - `Night`: azul noturno profundo, luar frio (`0.45`), neblina `0.018`.
  - `DarkInterior`: ambiente fechado escuro, luz global mínima (`0.22`), neblina `0.015`.

### 2.5 `SceneTransform`

| Campo | Tipo | Invariante |
| :--- | :--- | :--- |
| `Position` | `Vec3Value` | Finito; `X`/`Z` em `[-100.0f, 100.0f]` m e `Y` em `[-2.0f, 20.0f]` m relativo à base do pavimento (`InvalidSceneTransform`) |
| `RotationYDeg` | `float` | Finito, normalizado para `[0, 360)` |
| `Scale` | `float` | `0.25f..4.0f` (`InvalidSceneTransform`) |

### 2.6 `LightEmissionConfig` e `ObjectInteractiveState`

- `LightEmissionConfig` (altura local `OffsetY` das luminárias físicas é resolvida em runtime via catálogo `AssetDefinition.DefaultLight?.OffsetY ?? 0.8f`, mantendo este registro enxuto e idêntico entre luminárias e luzes livres):
  - `Kind`: `SceneLightKind` (`Point` | `Spot`)
  - `ColorHex`: `HexColor`
  - `Intensity`: `float` (`0.1f..8.0f`)
  - `RangeMeters`: `float` (`1.0f..40.0f`)
  - `SpotAngleDeg`: `float` (`15.0f..85.0f`, usado quando `Spot`)
  - `CastShadow`: `bool`
  - `IsDefaultOn`: `bool`
- `ObjectInteractiveState`:
  - `bool? DefaultDoorOpen` — usado quando ativo possui `Interactivity == Door`.
  - `bool? DefaultLightOn` — mantido sincronizado com `LightEmission.IsDefaultOn` quando `Interactivity == LightSource`.

### 2.7 `SceneObject`

| Campo | Tipo | Invariante |
| :--- | :--- | :--- |
| `Id` | `Guid` | Estável, único no cenário |
| `AssetSource` | `SceneAssetSource` | `InternalCatalog` ou `ProjectImport` |
| `AssetId` | `string` | ID não vazio do catálogo ou `importId:D` |
| `Label` | `string?` | Opcional, até `80` chars |
| `FloorId` | `Guid` | DEVE referenciar um `FloorDefinition.Id` existente |
| `GroupId` | `Guid?` | Se preenchido, DEVE referenciar `SceneObjectGroup.Id` no **mesmo** `FloorId` |
| `Transform` | `SceneTransform` | Posição relativa ao pavimento, rotação Y e escala `0.25..4.0` |
| `IsVisibleInEditor` | `bool` | Padrão `true` (ocultação temporária no editor) |
| `InteractiveState` | `ObjectInteractiveState?` | Opcional (para portas e luminárias) |
| `LightEmission` | `LightEmissionConfig?` | Opcional (para luminárias físicas do catálogo) |

### 2.8 `SceneObjectGroup`

| Campo | Tipo | Invariante |
| :--- | :--- | :--- |
| `Id` | `Guid` | Estável, único no cenário |
| `Name` | `string` | `1..60` chars (padrão localizado `"Grupo"` / `"Grupo N"`) |
| `FloorId` | `Guid` | Mesmo pavimento de todos os membros |
| `IsVisibleInEditor` | `bool` | Padrão `true` |

- **Regra de cardinalidade e planicidade:** grupos são estritamente planos (1 nível, sem grupos aninhados). Criar grupo exige `>= 2` objetos no mesmo pavimento (`GroupRequiresAtLeastTwoObjects`, `GroupRequiresSameFloor`). Se a seleção no mesmo pavimento já contiver objetos pertencentes a outros grupos, todos são unificados em um único grupo plano dissolvendo os grupos absorvidos. Se exclusão de objetos deixar um grupo com `< 2` membros, o grupo é desfeito automaticamente preservando eventual membro restante sem `GroupId`.

### 2.9 `SceneLight` (emissor livre sem malha física)

| Campo | Tipo | Invariante |
| :--- | :--- | :--- |
| `Id` | `Guid` | Estável, único no cenário |
| `Label` | `string` | `1..60` chars |
| `FloorId` | `Guid` | Referencia `FloorDefinition.Id` existente |
| `Position` | `Vec3Value` | Posição relativa ao pavimento (`X`/`Z` em `[-100.0f, 100.0f]` m, `Y` em `[-2.0f, 20.0f]` m) |
| `PitchDeg` | `float` | `-90.0f..90.0f` (usado em `Spot`) |
| `YawDeg` | `float` | `[0, 360)` (usado em `Spot`) |
| `Emission` | `LightEmissionConfig` | Parâmetros completos da luz |
| `IsVisibleInEditor` | `bool` | Padrão `true` |

### 2.10 `SceneLightingBudget` (regras de orçamento unificado)

- `MaxLocalizedLights = 32` — soma de `Objects` com `LightEmission != null` + `Lights.Count`.
- `MaxShadowCastingLights = 8` — soma de `Objects` com `LightEmission?.CastShadow == true` + `Lights` com `Emission.CastShadow == true`.
- Ao inserir nova luminária física quando `CurrentShadowCount >= 8` e o default tem `CastShadow == true`, a peça é inserida com `CastShadow = false` e retorna aviso `WarningCode.ShadowBudgetAutoDisabled`.
- Ao tentar ligar `CastShadow = true` explicitamente além de `8`: `ErrorCode.SceneShadowLightLimitExceeded`.
- Ao tentar adicionar qualquer luz localizada além de `32`: `ErrorCode.SceneLightLimitExceeded`.

### 2.11 `SceneDocument` e `SceneSummary`

- `SceneDocument` (`CurrentSchemaVersion = 1`):
  - `SchemaVersion` (`int`), `Id` (`Guid`), `Name` (`string`, `Trim()`, `1..80` chars — `SceneNameEmpty` / `SceneNameTooLong`), `CreatedAtUtc`, `UpdatedAtUtc` (`>= CreatedAtUtc`), `BasePlane` (`BasePlaneConfig`), `Atmosphere` (`AtmosphereConfig`), `Floors` (`IReadOnlyList<FloorDefinition>`), `Objects` (`IReadOnlyList<SceneObject>`), `Groups` (`IReadOnlyList<SceneObjectGroup>`), `Lights` (`IReadOnlyList<SceneLight>`).
- `SceneSummary` (projeção leve para a galeria):
  - `Id`, `Name`, `ObjectCount`, `FloorCount`, `LightCount`, `BasePlaneSize`, `BasePlaneSurface`, `UpdatedAtUtc`.
- **Ordenação da galeria:** `UpdatedAtUtc` decrescente, desempate por `Name` alfabético (`StringComparer.CurrentCultureIgnoreCase`).
- **Sufixos determinísticos de duplicação:** `<Nome> (Cópia)`, `<Nome> (Cópia 2)`, ... truncando a base se necessário para respeitar `80` caracteres.

---

## 3. Ativos Importados e Favoritos

### 3.1 `ImportedAssetDefinition` e `ProjectImportsIndexDocument` (`imports/index.json`)

- `ImportedAssetClassification`: `SceneStaticObject` | `ReadyCreature`.
- `ImportedAssetFinishMode`: `KeepOriginal` | `ApplyPsxModernized`.
- `ImportedAssetDefinition`:
  - `Id` (`Guid` estável)
  - `Name` (`1..80` chars, único com desambiguação automática na colisão)
  - `Classification` (`ImportedAssetClassification`)
  - `Slot` (`SceneStructuralSlot` compatível: `Creature` para `ReadyCreature`; `Prop`/`Furniture`/`Outdoor`/estrutura para `SceneStaticObject`)
  - `SettingTags` (`IReadOnlyList<string>`, mín. 1 tag válida)
  - `ModelRelativePath` (ex.: `models/<id:D>/<sanitizedFileName>`)
  - `InitialScale` (`float`, `0.1f..10.0f`, padrão `1.0f`)
  - `AlignPivotToGround` (`bool`, padrão `true`)
  - `FinishMode` (`ImportedAssetFinishMode`, padrão `ApplyPsxModernized`)
  - `TriangleCount` (`int`, `0..50_000`)
  - `TextureCount` (`int`, `0..16`)
  - `FileSizeBytes` (`long`, `1..26_214_400`)
  - `SourceFormat` (`"glb"` | `"gltf"`)
  - `ImportedAtUtc` (`DateTimeOffset`)
- `ProjectImportsIndexDocument` (`CurrentSchemaVersion = 1`): `SchemaVersion`, `Items` (`IReadOnlyList<ImportedAssetDefinition>`).

### 3.2 `CatalogFavoritesDocument` (`%LOCALAPPDATA%\RpgForge\catalog-favorites.json`)

- `SchemaVersion = 1`.
- `FavoriteAssetIds`: lista ordenada e sem duplicatas de strings `assetId` **exclusivamente da biblioteca interna** (nunca GUIDs de modelos importados específicos de um projeto, que possuem filtro próprio `"Importados do Projeto"`).

---

## 4. Fluxo de Navegação e Transições de Estado

```mermaid
stateDiagram-v2
    [*] --> Home
    Home --> ProjectHub_Characters: Abrir/Criar Projeto
    ProjectHub_Characters --> ProjectHub_Scenes: Aba Cenários
    ProjectHub_Scenes --> ProjectHub_Creatures: Aba Criaturas & Importados
    ProjectHub_Creatures --> ProjectHub_Characters: Aba Personagens
    ProjectHub_Characters --> CharacterEditor: Criar/Abrir/Importar Personagem
    CharacterEditor --> ProjectHub_Characters: Voltar (confirma se dirty)
    ProjectHub_Scenes --> SceneEditor: Criar/Abrir Cenário
    SceneEditor --> ProjectHub_Scenes: Voltar (confirma se dirty)
    ProjectHub_Creatures --> CreaturePreviewDialog: Inspecionar 3D (somente leitura)
    CreaturePreviewDialog --> ProjectHub_Creatures: Fechar (Esc)
    SceneEditor --> Home: Fechar Projeto (confirma se dirty)
    CharacterEditor --> Home: Fechar Projeto (confirma se dirty)
    ProjectHub_Scenes --> Home: Voltar ao Início
```

- **Regra de persistência híbrida (`FR-004`, `FR-005`):**
  - Ações da Central do Projeto (`Cenários`: criar, duplicar, excluir; `Criaturas & Importados`: importar, editar metadados, excluir importado) persistem **imediatamente** via escrita atômica.
  - Edições dentro do `SceneEditorScreen` passam por `UndoRedoHistory<SceneDocument>` (`cap = 100`) e usam **salvamento explícito** (`Ctrl+S` / botão) com indicador de pendências e diálogo **Salvar / Descartar / Cancelar (`Esc`)** — onde **Descartar** reverte apenas edições não salvas sem excluir um cenário recém-criado na galeria.
  - Preferência `VisualProfile` continua pertencendo ao `ProjectDocument` (fora da pilha de `Undo/Redo` de cada cenário). No `SaveAsync`, `scenes/<id>.json` e `project.json` v2 são gravados **condicionalmente** (apenas a parte alterada em relação a `_lastSavedScene` e `_lastSavedVisualProfile`); em falha parcial, a parte gravada com sucesso mantém seu checkpoint atualizado, a parte não gravada permanece pendente com erro claro e qualquer navegação/saída pendente é cancelada.
