# Contract: Comandos Serializáveis, Portas e Serviços da Sessão (Marco M3)

**Feature**: `004-m3-session-mode` | **Layers**: `RpgForge.Domain`, `RpgForge.Application`, `RpgForge.Infrastructure` (100% C# puro; zero código de rede)

---

## 1. Novos Comandos `IAppCommand` (`25` discriminadores `$type`)

Todos implementam `IAppCommand` (`CommandId`, `TimestampUtc`, `ActorId`, `TargetProjectId`) em `src/RpgForge.Application/Commands/SessionCommands.cs` e são registrados em `IAppCommand.cs` (`[JsonDerivedType]`):

| # | Classe | `$type` | Undo/Redo | Efeito |
|---:|---|---|:---:|---|
| 1 | `RenameSessionCommand` | `rename_session` | Sim | Renomeia sessão (`1..80` chars). |
| 2 | `AddTokenCommand` | `add_token` | Sim | Insere miniatura (humanoide, criatura interna ou importada). |
| 3 | `MoveTokenCommand` | `move_token` | Sim | Move miniatura no plano do pavimento (1 passo ao soltar arraste). |
| 4 | `RotateTokenCommand` | `rotate_token` | Sim | Atualiza `RotationYDeg` normalizado em `[0, 360)`. |
| 5 | `UpdateTokenDetailsCommand` | `update_token_details` | Sim | Atualiza nome exibido, escala (`0.25..4.0`), tonalidade opcional e notas. |
| 6 | `SetTokenPoseCommand` | `set_token_pose` | Sim | Atualiza pose/animação (humanoide: 6 opções; criatura: `Idle`). |
| 7 | `SetTokenFloorCommand` | `set_token_floor` | Sim | Move miniatura para outro pavimento discreto. |
| 8 | `DuplicateTokenCommand` | `duplicate_token` | Sim | Cria cópia independente deslocada no mesmo pavimento. |
| 9 | `SetTokenVisibilityCommand` | `set_token_visibility` | Sim | Alterna ocultação manual direta da miniatura. |
| 10 | `RemoveTokenCommand` | `remove_token` | Sim | Remove miniatura e entradas vinculadas da iniciativa. |
| 11 | `UpdateTokenTrackersCommand` | `update_token_trackers` | Sim | Substitui `0..2` barras livres da miniatura. |
| 12 | `UpdateTokenConditionsCommand` | `update_token_conditions` | Sim | Substitui `0..12` etiquetas livres únicas da miniatura. |
| 13 | `ToggleInteractiveObjectCommand` | `toggle_interactive_object` | Sim | Sobrescreve porta (`DoorStates`) ou luz (`LightStates`) na sessão. |
| 14 | `SetSceneElementSessionVisibilityCommand` | `set_scene_element_session_visibility` | Sim | Oculta/exibe objeto ou grupo do cenário na sessão, ou restaura todos. |
| 15 | `UpdateSessionAtmosphereCommand` | `update_session_atmosphere` | Sim | Aplica sobrescrita de atmosfera/preset ou `null` para restaurar cenário-base. |
| 16 | `SwitchSessionSceneCommand` | `switch_session_scene` | Sim | Troca cenário ativo com política `KeepAll`/`KeepPcsOnly`/`ClearAll`, limpa overrides e preserva `DiceHistory`. |
| 17 | `UpdateTacticalGridCommand` | `update_tactical_grid` | Sim | Atualiza visibilidade, escala (`1.0`/`1.5`/`2.0`), opacidade (`0.1..1.0`), snap de tokens e modo de densidade de placas HUD (`TokenHudDensityMode?` opcional). |
| 18 | `AddInitiativeEntryCommand` | `add_initiative_entry` | Sim | Adiciona miniatura ou entrada livre na fila de iniciativa. |
| 19 | `UpdateInitiativeEntryCommand` | `update_initiative_entry` | Sim | Atualiza nome, valor numérico ou rótulo livre de ordem. |
| 20 | `RemoveInitiativeEntryCommand` | `remove_initiative_entry` | Sim | Remove entrada e mantém `ActiveEntryId` válido. |
| 21 | `ReorderInitiativeCommand` | `reorder_initiative` | Sim | `MoveUp`, `MoveDown` ou `SortByNumericDescending`. |
| 22 | `AdvanceInitiativeTurnCommand` | `advance_initiative_turn` | Sim | Avança/retrocede turno atualizando `RoundNumber` (`>= 1`). |
| 23 | `ResetInitiativeCommand` | `reset_initiative` | Sim | Limpa fila e reinicia `RoundNumber = 1`. |
| 24 | `RollDiceCommand` | `roll_dice` | **Não** | Avalia expressão via parser seguro e grava no histórico rotativo (`300`), protegido do Undo/Redo. |
| 25 | `ClearDiceHistoryCommand` | `clear_dice_history` | **Não** | Limpa explicitamente o histórico de rolagens após confirmação. |

> `SetVisualProfileCommand` (`set_visual_profile`, existente) continua sendo tratado fora do Undo/Redo da sessão, atualizando `ProjectDocument.VisualProfile`.

---

## 2. Portas & Serviços em `RpgForge.Application.Abstractions`

```csharp
public sealed record SessionListResult(
    IReadOnlyList<SessionSummary> Sessions,
    IReadOnlyList<AppWarning> Warnings);

public sealed record SessionModeState(
    SessionDocument? CurrentSession,
    SceneDocument? ActiveScene,
    bool IsActiveSceneMissing,
    VisualProfile CurrentVisualProfile,
    Guid ActiveFloorId,
    bool HideUpperFloors,
    bool IsDirty,
    bool IsSaving,
    bool CanUndo,
    bool CanRedo,
    IReadOnlyList<AppWarning> ActiveWarnings,
    AppError? LastError = null);

public interface IDiceRollerService
{
    Result<DiceRollResult> Evaluate(string rawExpression, Guid? actorId = null);
}

public interface ISessionRepository
{
    Task<Result<SessionListResult>> ListAsync(string projectDirectory, CancellationToken cancellationToken = default);
    Task<Result<SessionDocument>> LoadAsync(string projectDirectory, Guid sessionId, CancellationToken cancellationToken = default);
    Task<Result> SaveAsync(string projectDirectory, SessionDocument document, CancellationToken cancellationToken = default);
    Task<Result> DeleteAsync(string projectDirectory, Guid sessionId, CancellationToken cancellationToken = default);
}

public interface ISessionGalleryService
{
    IReadOnlyList<SessionSummary> CurrentSummaries { get; }
    IReadOnlyList<AppWarning> ActiveWarnings { get; }
    bool IsBusy { get; }

    Task<Result<IReadOnlyList<SessionSummary>>> RefreshAsync(CancellationToken cancellationToken = default);
    IReadOnlyList<SessionSummary> Filter(string? query);
    Task<Result<SessionDocument>> CreateAsync(string rawName, Guid initialSceneId, CancellationToken cancellationToken = default);
    Task<Result<SessionDocument>> OpenAsync(Guid sessionId, CancellationToken cancellationToken = default);
    Task<Result<SessionDocument>> DuplicateAsync(Guid sourceId, string copySuffixWord, CancellationToken cancellationToken = default);
    Task<Result> DeleteAsync(Guid sessionId, CancellationToken cancellationToken = default);
    void ClearWarnings();
}

public interface ISessionModeService
{
    SessionModeState CurrentState { get; }
    event EventHandler<SessionModeState>? StateChanged;

    void OpenSession(SessionDocument session, SceneDocument? activeScene, ProjectDocument project, IReadOnlyList<AppWarning>? initialWarnings = null);
    Result ApplyCommand(IAppCommand command);
    Result<DiceRollResult> RollDice(string rawExpression, Guid? actorId = null);
    void SetActiveFloor(Guid floorId);
    void SetHideUpperFloors(bool hide);
    void SetHudDensityMode(TokenHudDensityMode mode); // Internamente despacha UpdateTacticalGridCommand mantendo serialização e estado IsDirty.
    void UpdateActiveSceneContext(SceneDocument? scene, bool isMissing);
    bool Undo();
    bool Redo();
    Task<Result> SaveAsync(CancellationToken cancellationToken = default);
    void DiscardUnsavedChanges();
    void ClearWarnings();
    void CloseSession();
}
```

---

## 3. Novos Códigos de Erro (`32`) e Aviso (`6`) em `AppErrors.cs`

### `ErrorCode` (`+32`)
- **Sessão (10):** `SessionNotFound`, `SessionFileCorrupted`, `SessionNameEmpty`, `SessionNameTooLong`, `SessionRequiresScene`, `TokenNotFound`, `TokenTrackerLimitExceeded`, `TokenTrackerInvalid`, `TokenConditionLimitExceeded`, `TokenConditionDuplicate`
- **Iniciativa e Tokens (10):** `TokenNameEmpty`, `TokenNameTooLong`, `TokenConditionEmpty`, `TokenConditionTooLong`, `TokenInvalidScale`, `TokenInvalidPosition`, `TokenNotesTooLong`, `InitiativeEntryNotFound`, `InitiativeNameEmpty`, `InitiativeOrderLabelTooLong`
- **Dados (12):** `DiceExpressionEmpty`, `DiceExpressionTooLong`, `DiceParenthesisDepthExceeded`, `DiceCountOutOfRange`, `DiceFacesOutOfRange`, `DiceTotalCountExceeded`, `DiceSelectionInvalid`, `DiceLabelTooLong`, `DiceDivisionByZero`, `DiceNumericOverflow`, `DiceSyntaxInvalid`, `SessionActiveSceneMissing`

### `WarningCode` (`+6`)
- `SomeSessionsCorrupted`
- `MissingSessionBaseScene`
- `MissingSessionCharacterReference`
- `MissingSessionCreatureReference`
- `SessionTokenFloorFallbackApplied`
- `QuickSheetSharedByMultipleTokens`

Todos mapeados 1:1 em `ErrorMessageMapper.cs` e `src/RpgForge.Presentation/localization/translations.csv` (`pt-BR`).
