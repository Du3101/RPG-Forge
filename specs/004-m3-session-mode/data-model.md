# Data Model: Modo de Sessão 3D, Sistema Seguro de Dados e Empacotamento do MVP (Marco M3)

**Branch**: `004-m3-session-mode` | **Date**: `2027-01-01` | **Spec**: [spec.md](./spec.md)

Este documento define as entidades, value objects, invariantes de validação e transições de estado das camadas `RpgForge.Domain.Dice` e `RpgForge.Domain.Sessions` (100% C# puro, sem dependência de `Godot`).

---

## 1. Namespace `RpgForge.Domain.Dice`

### 1.1 `DiceEvaluationLimits` (Constantes de segurança — `FR-020`..`FR-023`, `NFR-006`)

| Constante | Valor | Significado |
|---|---:|---|
| `MaxExpressionLength` | `256` | Tamanho máximo da string de entrada (após `Trim`). |
| `MaxParenthesisDepth` | `16` | Profundidade máxima de parênteses aninhados. |
| `MinDicePerGroup` | `1` | Quantidade mínima de dados em um grupo `NdX`. |
| `MaxDicePerGroup` | `100` | Quantidade máxima de dados em um grupo `NdX`. |
| `MinFaces` | `2` | Faces mínimas por dado (`d%` equivale a `d100`). |
| `MaxFaces` | `1000` | Faces máximas por dado. |
| `MaxTotalDicePerExpression` | `200` | Soma máxima de dados rolados na mesma expressão. |
| `MaxLabelLength` | `80` | Comprimento máximo do rótulo textual opcional ao final. |
| `MaxHistoryEntries` | `300` | Capacidade rotativa do histórico persistido na sessão. |

### 1.2 `DiceSelectionMode` (Enum)

- `None` — mantém todos os dados do grupo.
- `KeepHighest` (`kh`) — mantém os `k` maiores (`1 <= k <= N`).
- `KeepLowest` (`kl`) — mantém os `k` menores (`1 <= k <= N`).
- `DropHighest` (`dh`) — descarta os `k` maiores (`1 <= k < N`).
- `DropLowest` (`dl`) — descarta os `k` menores (`1 <= k < N`).

### 1.3 `IndividualDieRoll` (Record)

| Campo | Tipo | Invariante |
|---|---|---|
| `Index` | `int` | `>= 0` (ordem de rolagem; usado para desempate determinístico). |
| `Value` | `int` | `1 <= Value <= Faces`. |
| `IsKept` | `bool` | `true` se contabilizado na soma do grupo; `false` se descartado por `kh`/`kl`/`dh`/`dl`. |
| `IsNaturalMin` | `bool` | `Value == 1`. |
| `IsNaturalMax` | `bool` | `Value == Faces`. |

### 1.4 `DiceGroupRollResult` (Record)

| Campo | Tipo | Invariante |
|---|---|---|
| `Notation` | `string` | Ex.: `"2d20kh1"`, `"1d%"`, `"4d6dl1"`. |
| `DiceCount` | `int` | `1..100`. |
| `Faces` | `int` | `2..1000`. |
| `SelectionMode` | `DiceSelectionMode` | Modo aplicado ao grupo. |
| `SelectionCount` | `int?` | `null` quando `SelectionMode == None`; caso contrário validado conforme `DiceSelectionMode`. |
| `Rolls` | `IReadOnlyList<IndividualDieRoll>` | `Count == DiceCount`. |
| `Subtotal` | `long` | Soma apenas dos dados com `IsKept == true`. |

### 1.5 `DiceRollResult` (Aggregate Entry — Record)

| Campo | Tipo | Invariante |
|---|---|---|
| `Id` | `Guid` | `!= Guid.Empty`. |
| `Expression` | `string` | Expressão normalizada avaliada (ex.: `"2d20kh1 + 5"`), `<= 256` chars. |
| `Label` | `string?` | Rótulo opcional aparado (`<= 80` chars, sem chars de controle). |
| `Groups` | `IReadOnlyList<DiceGroupRollResult>` | `0..N` grupos (permite expressões aritméticas puras como `(4 + 6) / 2`). |
| `Total` | `long` | Resultado inteiro final após precedência `+ - * /` (`floor`). |
| `Breakdown` | `string` | Resumo legível das operações e modificadores (ex.: `"[18, 7] + 5 = 23"`). |
| `RolledAtUtc` | `DateTimeOffset` | Timestamp UTC da rolagem. |
| `ActorId` | `Guid?` | Autoria opcional (prontidão para Onda 3). |

### 1.6 `IDiceRandomSource` (Porta de Domínio)

- `int NextInt(int minInclusive, int maxExclusive)` — retorna valor no intervalo `[1, faces + 1)` ao rolar dados.

---

## 2. Namespace `RpgForge.Domain.Sessions`

### 2.1 Enums de Sessão

- **`SessionTokenSourceKind`**: `ProjectCharacter`, `InternalCreature`, `ImportedCreature`
- **`TokenHudDensityMode`**: `AllTokens`, `SelectedOrActiveTurn`, `Hidden`
- **`SceneSwitchTokenPolicy`**: `KeepAll`, `KeepPcsOnly`, `ClearAll`
- **`InitiativeMutationKind`**: `MoveUp`, `MoveDown`, `SortByNumericDescending`
- **`TurnAdvanceDirection`**: `Next`, `Previous`

### 2.2 `TokenTrackerBar` (Record — `FR-018`)

| Campo | Tipo | Invariante |
|---|---|---|
| `Id` | `Guid` | `!= Guid.Empty`. |
| `Label` | `string` | Não vazio após `Trim`, `<= 32` chars. |
| `CurrentValue` | `int` | Qualquer inteiro (permite `0` ou negativos para sistemas que os usam). |
| `MaxValue` | `int` | `>= 1`. |
| `ShowOnMap` | `bool` | Exibe na placa compacta `SessionOverlay2D` quando `true`. |

- Máximo de **`2`** barras por `SessionToken` (`MaxBarsPerToken = 2`).

### 2.3 `SessionToken` (Record — `FR-006`..`FR-008`, `FR-018`, `FR-019`)

| Campo | Tipo | Invariante |
|---|---|---|
| `Id` | `Guid` | `!= Guid.Empty` (único na sessão; permite múltiplas instâncias do mesmo personagem). |
| `SourceKind` | `SessionTokenSourceKind` | Origem do ativo. |
| `SourceId` | `string` | `Guid` do personagem (`ProjectCharacter`), ID do catálogo (`InternalCreature`) ou `Guid` do importado (`ImportedCreature`). |
| `DisplayName` | `string` | Não vazio, `<= 80` chars. |
| `FloorId` | `Guid` | Referência ao pavimento lógico do cenário ativo (fallback ao `Térreo` se o cenário mudar/não possuir o ID). |
| `Position` | `Vec3Value` | Finito; limites `-100..+100` horizontal e `-2..+20` vertical relativa ao pavimento. |
| `RotationYDeg` | `float` | Normalizado em `[0, 360)`. |
| `Scale` | `float` | Finito em `[0.25, 4.0]`. |
| `Pose` | `CharacterPose` | Para humanoides: qualquer dos 6 valores (`Idle`, `Walk`, `Neutral`, `Combat`, `Seated`, `Prone`). Para criaturas: `Idle`. |
| `IsVisible` | `bool` | Ocultação manual direta na sessão (`true` por padrão). |
| `TintColorHex` | `HexColor?` | Tonalidade opcional de destaque (especialmente útil para criaturas/cópias). |
| `Notes` | `string` | Notas leves na sessão (`<= 2000` chars). |
| `TrackerBars` | `IReadOnlyList<TokenTrackerBar>` | `0..2` barras livres opcionais. |
| `Conditions` | `IReadOnlyList<string>` | `0..12` etiquetas únicas (case-insensitive), cada uma não vazia e `<= 32` chars. |
| `OwnerActorId` | `Guid?` | Metadado opcional de autoria/dono (prontidão Onda 3). |

- **Duplicação determinística:** ao duplicar uma miniatura, gera novo `Id` (`Guid`), nome `<Nome> (Cópia)`, `<Nome> (Cópia 2)`... (respeitando `<= 80` chars), deslocamento `+1,0 m` em X no mesmo pavimento (limitado a `[-100, +100]`) e cópia independente de `TrackerBars` (com novos `Id`s) e `Conditions`.

### 2.4 `SessionSceneOverrides` (Record — `FR-013`..`FR-015`)

| Campo | Tipo | Semântica |
|---|---|---|
| `DoorStates` | `IReadOnlyDictionary<Guid, bool>` | `ObjectId` → `true` (aberta) / `false` (fechada), sobrescrevendo apenas durante a sessão. |
| `LightStates` | `IReadOnlyDictionary<Guid, bool>` | `ObjectId` (luminária física) ou `LightId` (emissor livre) → `true` (ligada) / `false` (desligada). |
| `HiddenObjectIds` | `IReadOnlySet<Guid>` | Objetos do cenário ocultos manualmente nesta sessão. |
| `HiddenGroupIds` | `IReadOnlySet<Guid>` | Grupos do cenário ocultos manualmente nesta sessão. |
| `AtmosphereOverride` | `AtmosphereConfig?` | `null` = herda atmosfera original do cenário-base; não nulo = sobrescreve apenas na sessão. |

### 2.5 `TacticalGridConfig` (Record — `FR-011`)

| Campo | Tipo | Invariante |
|---|---|---|
| `IsVisible` | `bool` | Desativada por padrão em novas sessões (`false`), alternável via botão ou atalho `G`. |
| `CellSizeMeters` | `float` | Valores permitidos: `1.0f`, `1.5f` ou `2.0f` (padrão `1.0f`). |
| `Opacity` | `float` | `[0.10, 1.0]` (padrão `0.35`). |
| `SnapTokensToGrid` | `bool` | Encaixe opcional ao **centro da célula** (`MathF.Floor(v / cell) * cell + cell * 0.5f`). |

### 2.6 `InitiativeEntry` & `InitiativeTrackerState` (Records — `FR-017`)

**`InitiativeEntry`**:

| Campo | Tipo | Invariante |
|---|---|---|
| `Id` | `Guid` | `!= Guid.Empty`. |
| `LinkedTokenId` | `Guid?` | `null` para entradas livres (ex.: `"Ação de Ambiente"`). |
| `DisplayName` | `string` | Não vazio, `<= 80` chars. |
| `NumericValue` | `int?` | Opcional; usado em `SortByNumericDescending` (entradas `null` vão ao final preservando ordem relativa). |
| `OrderLabel` | `string?` | Rótulo livre opcional (`<= 32` chars, ex.: `"Lento"`, `"1º"`). |

**`InitiativeTrackerState`**:

| Campo | Tipo | Invariante |
|---|---|---|
| `Entries` | `IReadOnlyList<InitiativeEntry>` | Lista ordenada da fila. |
| `ActiveEntryId` | `Guid?` | `null` se `Entries.Count == 0`; caso contrário DEVE existir em `Entries`. |
| `RoundNumber` | `int` | `>= 1` (inicia em `1`). |

### 2.7 `SessionDocument` (Aggregate Root — `sessions/<id:D>.json`, `schemaVersion: 1`)

| Campo | Tipo | Invariante |
|---|---|---|
| `SchemaVersion` | `int` | `1` (`CurrentSchemaVersion`). |
| `Id` | `Guid` | `!= Guid.Empty`. |
| `Name` | `string` | Não vazio após `Trim`, `<= 80` chars. |
| `CreatedAtUtc` | `DateTimeOffset` | UTC. |
| `UpdatedAtUtc` | `DateTimeOffset` | UTC, `>= CreatedAtUtc`. |
| `ActiveSceneId` | `Guid` | `!= Guid.Empty` (referencia `scenes/<id>.json`). |
| `LastKnownSceneName` | `string` | Snapshot informativo para exibição na galeria mesmo se o cenário-base for excluído posteriormente. |
| `Tokens` | `IReadOnlyList<SessionToken>` | IDs únicos. |
| `SceneOverrides` | `SessionSceneOverrides` | Sobrescritas exclusivas desta sessão. |
| `TacticalGrid` | `TacticalGridConfig` | Configuração da grade tática quadrada. |
| `HudDensityMode` | `TokenHudDensityMode` | Padrão `AllTokens`. |
| `Initiative` | `InitiativeTrackerState` | Fila manual de turnos e rodada. |
| `DiceHistory` | `IReadOnlyList<DiceRollResult>` | `0..300` registros em ordem cronológica (mais antiga descartada ao inserir a 301ª). |

### 2.8 `SessionSummary` (Read Model — Galeria `Sessões`)

`SessionSummary(Guid Id, string Name, Guid ActiveSceneId, string ActiveSceneName, bool IsActiveSceneMissing, int TokenCount, int RollCount, DateTimeOffset UpdatedAtUtc)`

---

## 3. Transições de Estado

### 3.1 Ciclo de Vida da Sessão (`SessionModeService`)

| Estado Atual | Evento / Ação | Próximo Estado | Notas |
|---|---|---|---|
| `Closed` | `OpenSession(...)` | `Clean` | Carrega cenário-base (ou fallback seguro se ausente) e limpa pilha Undo/Redo. |
| `Clean` | Comando reversível de mesa | `Dirty` | Empilha snapshot em `UndoRedoHistory<SessionDocument>` (`cap = 100`). |
| `Clean` | `RollDiceCommand` / `ClearDiceHistoryCommand` | `Dirty` | **Não** empilha em Undo/Redo; ativa `_hasUnsavedDiceChanges = true`. |
| `Clean` / `Dirty` | `SetVisualProfileCommand` | `Dirty` | Marca `_isVisualProfileDirty = true` (fora do Undo/Redo). |
| `Dirty` | `Undo()` / `Redo()` | `Clean` ou `Dirty` | Preserva `CurrentSession.DiceHistory` intacto; recalcula `IsDirty = !history.IsAtSavedPoint \|\| _hasUnsavedDiceChanges \|\| _isVisualProfileDirty`. |
| `Dirty` | `SaveAsync()` (sucesso total) | `Clean` | Salva apenas as partes sujas (sessão e/ou projeto), marca `history.MarkSaved()` e zera flags. |
| `Dirty` | `SaveAsync()` (falha parcial) | `Dirty` | Mantém gravada a parte bem-sucedida, mantém suja apenas a que falhou e cancela navegação/saída. |
| `Dirty` | `DiscardUnsavedChanges()` | `Clean` | Reverte sessão para o último snapshot salvo sem excluir sessão recém-criada na galeria. |

### 3.2 Ciclo de Turnos da Iniciativa

- **`NextTurn`:** Se `Entries` vazio, no-op. Se `ActiveEntryId == null`, ativa `Entries[0]`. Se no último índice, volta para `Entries[0]` e faz `RoundNumber++`; senão avança `index + 1`.
- **`PreviousTurn`:** Se `Entries` vazio, no-op. Se `ActiveEntryId == null`, ativa `Entries[0]`. Se no índice `0` e `RoundNumber > 1`, vai para `Entries[^1]` e faz `RoundNumber--`; se no índice `0` e `RoundNumber == 1`, permanece em `Entries[0]`, `RoundNumber = 1`; senão recua `index - 1`.
- **`RemoveToken`:** Remove também entradas de iniciativa cujo `LinkedTokenId == removedTokenId`. Se a entrada removida era a `ActiveEntryId`, aponta para a próxima entrada válida (ou anterior, ou `null` se a lista ficou vazia).
- **`ResetInitiative`:** Limpa `Entries`, define `ActiveEntryId = null` e `RoundNumber = 1`.

### 3.3 Troca Rápida de Cenário Ativo (`SwitchSessionSceneCommand`)

- `KeepAll`: mantém todos os tokens.
- `KeepPcsOnly`: mantém apenas tokens `SourceKind == ProjectCharacter` cujo `CharacterId` pertença ao conjunto de `CharacterRole.Pc`.
- `ClearAll`: remove todos os tokens.
- Para todos os modos:
  - Reposiciona tokens mantidos em grade espaçada `1,5 m` centrada em `(0, 0)` no pavimento `Térreo` (`TargetGroundFloorId`) dentro do tamanho do novo plano-base (`±(size/2 - 1)`).
  - Remove da iniciativa apenas entradas com `LinkedTokenId` apontando para tokens removidos (mantendo entradas livres e das mantidas).
  - Limpa `SceneOverrides` (`DoorStates`, `LightStates`, `HiddenObjectIds`, `HiddenGroupIds`, `AtmosphereOverride = null`).
  - Preserva integralmente `DiceHistory`.
  - Empilha como **1 único passo** no `UndoRedoHistory<SessionDocument>` para reversão integral via `Ctrl+Z`.
