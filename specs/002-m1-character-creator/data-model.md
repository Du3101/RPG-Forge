# Data Model: Criador de Personagens Humanoides Modulares, Ficha Agnóstica e Documentação README (Marco M1)

**Feature**: `002-m1-character-creator` | **Date**: `2027-01-01` | **Spec**: [spec.md](./spec.md)

Este documento define as entidades, value objects, regras de validação, invariantes, migração M0 → M1 e transições de estado do Marco M1 em `RpgForge.Domain` e `RpgForge.Infrastructure` (zero dependências de `Godot`). Os esquemas JSON oficiais estão em [contracts/character-document.schema.json](./contracts/character-document.schema.json) e [contracts/asset-pack-v2.schema.json](./contracts/asset-pack-v2.schema.json).

---

## 1. Estrutura de Diretórios no Disco

### 1.1. Pasta de Projeto Local (`schemaVersion: 2`)

```text
<PastaPaiEscolhida>/<NomeSanitizadoDoProjeto>/
├── project.json                        # Metadados do projeto e VisualProfile (schemaVersion: 2)
├── project.json.bak                    # Backup da última substituição atômica
├── project.json.m0-backup.<timestamp>  # Criado automaticamente ao migrar projeto vindo do M0 (v1)
├── characters/
│   ├── <character-guid>.json           # Personagem completo individual (schemaVersion: 1)
│   └── <character-guid>.json.bak       # Backup da última gravação atômica do personagem
├── scenes/                             # Reservado para cenários limpos (Marco M2)
└── sessions/                           # Reservado para sessões jogáveis (Marco M3)
```

### 1.2. Arquivo Portável de Exportação/Importação

```text
<DestinoEscolhido>/<slug-do-nome>.rpgchar.json   # Envelope portável (schemaVersion: 1, format: "rpgforge-character-export")
```

---

## 2. Entidades e Value Objects (`RpgForge.Domain`)

### 2.1. Enums Canônicos de Personagem (`Characters/CharacterEnums.cs`)

| Enum | Valores | Wire Value |
| :--- | :--- | :--- |
| `CharacterRole` | `Pc`, `Npc`, `Enemy` | `"Pc"`, `"Npc"`, `"Enemy"` (`PJ`, `NPC`, `Inimigo`) |
| `CharacterPose` | `Idle`, `Walk`, `Neutral`, `Combat`, `Seated`, `Prone` | `"Idle"`, `"Walk"`, `"Neutral"`, `"Combat"`, `"Seated"`, `"Prone"` |
| `ModularSlot` | `Upper`, `Lower`, `Hands`, `Feet` | `"upper"`, `"lower"`, `"hands"`, `"feet"` |
| `AccessorySlot` | `Hair`, `Headwear`, `Facewear`, `Back`, `RightHand` | `"hair"`, `"headwear"`, `"facewear"`, `"back"`, `"right_hand"` |
| `FaceLayerCategory` | `Eyes`, `Eyebrows`, `Mouth`, `Detail` | `"eyes"`, `"eyebrows"`, `"mouth"`, `"detail"` |
| `AssetCategory` | `CharacterSilhouette`, `CharacterHead`, `FaceLayer`, `CharacterSegment`, `CharacterAccessory`, `SceneStructure`, `SceneProp`, `Creature` | nomes exatos |

> **Transição `rigContractVersion 1.0.0 → 2.0.0`:** o slot M0 `AccessorySlot.Head` (`"head"`) foi substituído no M1 pelos 3 slots distintos `Hair` (`"hair"`), `Headwear` (`"headwear"`) e `Facewear` (`"facewear"`), movendo `core.m0.acc.cap` para `"headwear"` (`hidesHair: false`, `attachBone: "Head"`). Não há alias `"head"` no schema v2; testes M0 que referenciam `AccessorySlot.Head` devem migrar para `AccessorySlot.Headwear`.

### 2.2. `HexColor` (Value Object)
| Atributo | Tipo | Regras |
| :--- | :--- | :--- |
| `Value` | `string` | Regex `^#[0-9A-Fa-f]{6}$`, normalizado em maiúsculas (`#RRGGBB`). Valores inválidos retornam `ErrorCode.InvalidColorFormat`. |

### 2.3. `FaceConfig` (Value Object)
| Campo | Tipo | Restrições |
| :--- | :--- | :--- |
| `HeadId` | `string` | ID de `AssetDefinition` (`Category == CharacterHead`) compatível com `SilhouetteId`. |
| `EyesId` | `string` | ID de `AssetDefinition` (`Category == FaceLayer`, `FaceLayerCategory == Eyes`). |
| `EyebrowsId` | `string` | ID de `AssetDefinition` (`Category == FaceLayer`, `FaceLayerCategory == Eyebrows`). |
| `MouthId` | `string` | ID de `AssetDefinition` (`Category == FaceLayer`, `FaceLayerCategory == Mouth`). |
| `DetailId` | `string?` | Opcional (`null` = nenhum); quando preenchido, ID de `FaceLayer` com `FaceLayerCategory == Detail`. |

### 2.4. `CharacterColorPalette` (Value Object)
| Campo | Tipo | Padrão | Uso |
| :--- | :--- | :--- | :--- |
| `SkinHex` | `HexColor` | `#D4AD90` | Base de pele (rosto, pescoço, mãos descobertas) |
| `EyesHex` | `HexColor` | `#3A2E26` | Íris dos olhos na camada facial |
| `HairHex` | `HexColor` | `#3B281E` | Cabelos, sobrancelhas e barba (quando aplicável) |
| `UpperHex` | `HexColor` | `#7A5236` | Cor principal da máscara alpha do tronco/parte superior |
| `LowerHex` | `HexColor` | `#4A6588` | Cor principal da máscara alpha das pernas/parte inferior |
| `HandsHex` | `HexColor` | `#5C4A3C` | Cor principal de luvas/manoplas (ignorado se mão descoberta) |
| `FeetHex` | `HexColor` | `#3C3028` | Cor principal de botas/calçados |
| `AccessoryHex` | `HexColor` | `#5C5442` | Cor principal de acessórios rígidos tingíveis |

### 2.5. `CharacterAppearance` (Value Object)
| Campo | Tipo | Restrições |
| :--- | :--- | :--- |
| `SilhouetteId` | `string` | `body_a` ou `body_b` (`BodySilhouetteId.IsCanonical`). |
| `HeightScale` | `float` | `0.85f <= HeightScale <= 1.15f` (padrão `1.0f`, finito; fora da faixa retorna `ErrorCode.InvalidHeightScale`). |
| `Face` | `FaceConfig` | Validado contra o catálogo em mutação; *fallback* seguro na abertura/importação. |
| `UpperPartId` | `string` | `CharacterSegment` (`slot: "upper"`). |
| `LowerPartId` | `string` | `CharacterSegment` (`slot: "lower"`). |
| `HandsPartId` | `string` | `CharacterSegment` (`slot: "hands"`). |
| `FeetPartId` | `string` | `CharacterSegment` (`slot: "feet"`). |
| `ActiveAccessoryIds` | `IReadOnlyList<string>` | Únicos, ordenados alfabeticamente, máximo 1 por `AccessorySlot` (`hair`, `headwear`, `facewear`, `back`, `right_hand`). Igualdade estrutural por `SequenceEqual`. |
| `Colors` | `CharacterColorPalette` | 8 cores `HexColor` válidas. |

> **Regra `Chapéu/Elmo` × `Cabelo` (`Q3`):** `ActiveAccessoryIds` preserva **ambos** os IDs (o cabelo escolhido continua salvo no personagem). Na projeção visual (`ModularCharacterView`), se o item equipado em `headwear` possuir `HidesHair == true`, o nó 3D do `hair` é ocultado automaticamente e volta a aparecer ao remover ou trocar o `headwear` por um item com `HidesHair == false`. Na UI, a seção `Cabelo` exibe um aviso discreto localizado (`editor.hair_hidden_by_headwear`) e mantém o seletor editável para pré-escolher o cabelo.

### 2.6. `FreeFieldEntry` e `CharacterSheet` (Value Objects)
| Entidade | Campo | Tipo | Restrições |
| :--- | :--- | :--- | :--- |
| `FreeFieldEntry` | `Id` | `Guid` | Estável, `!= Guid.Empty`. |
| `FreeFieldEntry` | `Key` | `string` | `Trim()` obrigatório; `1..60` caracteres (vazio retorna `ErrorCode.FreeFieldKeyEmpty`). |
| `FreeFieldEntry` | `Value` | `string` | Texto puramente informativo; `0..240` caracteres (sem fórmulas/avaliação). |
| `CharacterSheet` | `Name` | `string` | `Trim()` obrigatório; `1..80` caracteres (`CharacterNameEmpty` / `CharacterNameTooLong`). |
| `CharacterSheet` | `Role` | `CharacterRole` | `Pc` (`PJ`), `Npc` (`NPC`) ou `Enemy` (`Inimigo`). |
| `CharacterSheet` | `Age` | `string` | `0..40` chars (texto livre, ex.: `"28 anos"`). |
| `CharacterSheet` | `Occupation` | `string` | `0..80` chars. |
| `CharacterSheet` | `PhysicalDescription` | `string` | `0..1000` chars. |
| `CharacterSheet` | `Personality` | `string` | `0..1000` chars. |
| `CharacterSheet` | `Backstory` | `string` | `0..4000` chars. |
| `CharacterSheet` | `Equipment` | `string` | `0..2000` chars. |
| `CharacterSheet` | `Notes` | `string` | `0..4000` chars. |
| `CharacterSheet` | `FreeFields` | `IReadOnlyList<FreeFieldEntry>` | Lista ordenada, máx. `50` itens (`FreeFieldLimitExceeded`). Igualdade estrutural por `SequenceEqual`. |

### 2.7. `CharacterDocument` (Aggregate Root) e `CharacterSummary` (Read Model)
| Campo | Tipo | Restrições |
| :--- | :--- | :--- |
| `SchemaVersion` | `int` | Fixo em `1` (`CurrentSchemaVersion = 1`). |
| `Id` | `Guid` | `!= Guid.Empty`. |
| `CreatedAtUtc` | `DateTimeOffset` | UTC, imutável após criação. |
| `UpdatedAtUtc` | `DateTimeOffset` | UTC, `>= CreatedAtUtc`. |
| `PreferredPose` | `CharacterPose` | Padrão `CharacterPose.Idle`. |
| `Appearance` | `CharacterAppearance` | Aparência modular completa. |
| `Sheet` | `CharacterSheet` | Ficha descritiva agnóstica completa. |

- **`CharacterSummary`** (usado nos cartões leves da Galeria — `Q5`): `(Guid Id, string Name, CharacterRole Role, string Occupation, HexColor SkinHex, HexColor HairHex, HexColor UpperHex, HexColor LowerHex, DateTimeOffset UpdatedAtUtc)`.
- **Ordenação padrão da Galeria:** `UpdatedAtUtc` decrescente (mais recente primeiro), com desempate por `Name` (*case-insensitive*) e `Id`.
- **Convenções determinísticas de nomeação (máx. `80` chars, truncando a base se necessário):**
  - **Criação:** chave `character.default_name = "Novo Personagem"` (`"Novo Personagem 2"`, `"3"`, ... em colisão *case-insensitive*).
  - **Duplicação:** `"<Nome> (Cópia)"`, `"<Nome> (Cópia 2)"`, `"<Nome> (Cópia 3)"` (normalizando sufixo `(Cópia...)` prévio).
  - **Importação em colisão:** preserva o nome original se não existir na Galeria; caso colida (*case-insensitive*), aplica `"<Nome> (Importado)"`, `"<Nome> (Importado 2)"`, etc.

### 2.8. `CharacterExportPackage` (Envelope Portável)
| Campo | Tipo | Restrições |
| :--- | :--- | :--- |
| `SchemaVersion` | `int` | Fixo em `1`. |
| `Format` | `string` | Fixo em `"rpgforge-character-export"`. |
| `ExportedAtUtc` | `DateTimeOffset` | UTC. |
| `Character` | `CharacterDocument` | Registro completo; na importação recebe novo `Id` e novos `FreeFieldEntry.Id`s. |

### 2.9. `ProjectDocument` v2 (`Projects/ProjectDocument.cs`)
- `CurrentSchemaVersion = 2` (lê `v1` exclusivamente via migração automática M0 → M1).
- Campos: `SchemaVersion`, `Id`, `Name`, `CreatedAtUtc`, `UpdatedAtUtc`, `VisualProfile`. (`ProofCharacter` removido no `v2`, migrado para `characters/<proofCharacterId>.json`).
- **Defaults canônicos da conversão M0 → M1 (`R-01`):** preserva `CharacterId`, `SilhouetteId`, `UpperPartId`, `LowerPartId`, `ActiveAccessoryIds` (com `core.m0.acc.cap` resolvido no slot `headwear` sem *fallback*), `VisualProfile`, `CreatedAtUtc` e `UpdatedAtUtc`; define `Name` via `migration.m0_default_character_name = "Personagem Migrado (M0)"`, `Role = CharacterRole.Pc`, `HeightScale = 1.0f`, `PreferredPose = CharacterPose.Idle`, `Face = (core.m1.head.classic, core.m1.face.eyes.determined, core.m1.face.brows.neutral, core.m1.face.mouth.neutral, null)`, `HandsPartId = core.m1.hands.bare`, `FeetPartId = core.m1.feet.boots_urban` e `CharacterColorPalette.Default`.

### 2.10. Extensões de `AssetPackManifest` / `AssetDefinition`
- `AssetDefinition` adiciona: `bool HidesHair = false` (usado por `headwear`) e `string? TextureRelativePath = null` (usado por `FaceLayer`, validado por `SafePathValidator` para PNG).
- `AssetPackManifest` adiciona: `IReadOnlyList<AppearancePresetDefinition> Presets` (opcional, padrão vazio).
- `AppearancePresetDefinition`: `(string Id, string DisplayNameKey, IReadOnlyList<string> SettingTags, CharacterAppearance TemplateAppearance)`.

---

## 3. Invariantes de Domínio

1. `ProjectDocument.SchemaVersion == 2` em memória e em novas gravações (`v1` é migrado automaticamente com backup `project.json.m0-backup.<timestamp>`).
2. `CharacterDocument.SchemaVersion == 1`; `UpdatedAtUtc >= CreatedAtUtc`; `Id != Guid.Empty`.
3. `HeightScale` sempre finito e dentro de `[0.85, 1.15]`.
4. `ActiveAccessoryIds` contém no máximo 1 acessório por `AccessorySlot` (`hair`, `headwear`, `facewear`, `back`, `right_hand`), sem duplicatas e em ordem ordinal determinística.
5. `FreeFields` contém no máximo `50` itens, todos com `Key.Trim().Length` em `[1, 60]` e `Value.Length <= 240`, sem avaliação de fórmulas.
6. Em **mutações** via comandos, todos os IDs de ativos referenciados devem existir e ser compatíveis com `SilhouetteId`/slot. Em **abertura** e **importação**, IDs ausentes ou incompatíveis recebem *fallback* seguro emitindo `WarningCode.MissingAssetFallbackApplied`:
   - **Diferença de `IsDirty`:** na **abertura** de `characters/<id>.json` existente, o *fallback* é aplicado apenas em memória (`IsDirty = true`, sem sobrescrever o arquivo automaticamente); na **importação** de `.rpgchar.json`, o novo `characters/<novo-guid>.json` já normalizado é gravado imediatamente (`IsDirty = false`, `Q4`) sem jamais alterar o arquivo de origem.
   - **Tabela canônica de *fallback* (11 campos):** `SilhouetteId` → `body_a`; `HeadId` → `core.m1.head.classic`; `EyesId` → `core.m1.face.eyes.determined`; `EyebrowsId` → `core.m1.face.brows.neutral`; `MouthId` → `core.m1.face.mouth.neutral`; `DetailId` inválido → `null`; `UpperPartId` → `core.m0.upper.jacket`; `LowerPartId` → `core.m0.lower.jeans`; `HandsPartId` → `core.m1.hands.bare`; `FeetPartId` → `core.m1.feet.boots_urban`; `ActiveAccessoryIds` → omite ausentes/incompatíveis (e, se houver 2 no mesmo `AccessorySlot`, mantém o 1º em ordem ordinal).
7. Todos os records contendo `IReadOnlyList<T>` implementam igualdade estrutural (`Equals`/`GetHashCode` com `SequenceEqual`) para cálculo exato de `IsDirty` e `Undo/Redo`.
8. Arquivos corrompidos individuais em `characters/` nunca impedem a abertura da Galeria nem são alterados (`WarningCode.SomeCharactersCorrupted`).

---

## 4. Transições de Estado e Navegação (`Q1`, `Q4`)

```text
  [Home]
    ├── CreateProject / OpenProject (v2, ou v1 migrado c/ backup) ──► [ProjectGallery]
    └── Error (ausente/corrompido/schema inválido) ──────────────────► [Home] (diálogo amigável)

  [ProjectGallery]  (central do projeto; ações gravam imediatamente e atomicamente; flag isBusy bloqueia cliques duplicados)
    ├── CreateCharacter (nome padrão "Novo Personagem [N]", grava characters/<id>.json) ──► [CharacterEditorClean]
    ├── ImportCharacter (valida + fallback + desambigua nome + grava novo ID) ─────────────► [CharacterEditorClean] (IsDirty = false + aviso se fallback)
    ├── DuplicateCharacter ("<Nome> (Cópia [N])", grava cópia independente) ──────────────► [ProjectGallery]
    ├── DeleteCharacter (confirma → apaga .json) ─────────────────────────────────────────► [ProjectGallery]
    ├── ExportCharacter (grava .rpgchar.json; funciona em modo somente leitura) ──────────► [ProjectGallery] (toast sucesso/erro)
    ├── OpenCharacter ────────────────────────────────────────────────────────────────────► [CharacterEditorClean]
    └── BackHome ─────────────────────────────────────────────────────────────────────────► [Home]

  [CharacterEditorClean]  (UndoStack / RedoStack em memória, cap = 100; VisualProfile fora do Undo/Redo, porém rastreado em IsDirty)
    ├── ApplyCommand (aparência / cores / pose / ficha / perfil) ──► [CharacterEditorDirty]
    ├── Undo / Redo (se estado voltar ao salvo e perfil igual) ────► [CharacterEditorClean]
    └── BackToGallery / BackHome / Quit ───────────────────────────► destino direto

  [CharacterEditorDirty]
    ├── Save (Ctrl+S / botão; flush do texto focado; bloqueia cliques duplicados via isBusy)
    │       ├── Nome vazio/espaços ──► CharacterNameEmpty (foca campo Nome, mantém IsDirty = true, cancela saída)
    │       └── [Saving] (gravação condicional: characters/<id>.json primeiro, depois project.json v2 se VisualProfile mudou;
    │                     atualiza _lastSavedCharacter e _lastSavedVisualProfile de forma independente após cada sucesso)
    │               ├── sucesso total ─► [CharacterEditorClean]
    │               └── falha parcial/total ─► [SaveError] (mantém IsDirty = true para o que falhou e cancela saída pendente)
    ├── Undo até snapshot salvo (com VisualProfile inalterado) ► [CharacterEditorClean]
    └── BackToGallery / BackHome / Quit ──► [ConfirmUnsavedChanges]
            ├── Salvar ─────────► validação Nome → [Saving] → destino (ou cancela em [SaveError]/CharacterNameEmpty)
            ├── Descartar ──────► reverte CharacterDocument e VisualProfile para o último estado salvo,
            │                     limpa pilhas e preserva personagem recém-criado na Galeria (Q4) → destino
            └── Cancelar (Esc) ─► [CharacterEditorDirty]
```
