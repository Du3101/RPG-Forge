# Contratos de Aplicação, Comandos Serializáveis e Catálogo de Erros (`M0`)

**Feature**: `001-m0-foundation-modular-rig` | **Layers**: `RpgForge.Domain`, `RpgForge.Application`, `RpgForge.Infrastructure`

Estes contratos definem a fronteira limpa entre o núcleo C# puro e a camada `RpgForge.Presentation` (Godot 4.8 .NET), garantindo zero dependência de `Godot`, prontidão para multiplayer futuro (Princípio VII) e mensagens `i18n` sem texto hardcoded (Princípio III).

---

## 1. Tipo de Retorno Estruturado (`Result` / `Result<T>`)

Toda operação que pode falhar por validação ou I/O retorna um resultado explícito (sem lançar exceções para erros esperados de usuário):

- `AppError(ErrorCode Code, string? ContextKey = null, IReadOnlyDictionary<string, string>? Params = null)`
- `AppWarning(WarningCode Code, IReadOnlyDictionary<string, string>? Params = null)`
- `OpenProjectResult(ProjectDocument Document, IReadOnlyList<AppWarning> Warnings)`
- `LoadRecentProjectsResult(IReadOnlyList<RecentProjectEntry> Entries, AppWarning? Warning = null)`
- `Result`: `IsSuccess`, `Error` (`AppError?`)
- `Result<T>`: `IsSuccess`, `Value` (`T?`), `Error` (`AppError?`)

---

## 2. Contrato de Comandos Serializáveis (`IAppCommand`)

Todas as mutações do estado do workspace passam por comandos imutáveis serializáveis (JSON) contendo metadados estáveis:

```csharp
public interface IAppCommand
{
    Guid CommandId { get; }
    DateTimeOffset TimestampUtc { get; }
    Guid? ActorId { get; }
    Guid TargetProjectId { get; }
}
```

### Comandos do Marco M0
| Comando | Campos Específicos | Efeito no `ProjectDocument` |
| :--- | :--- | :--- |
| `SelectSilhouetteCommand` | `string SilhouetteId` | Atualiza `ProofCharacter.SilhouetteId`, valida compatibilidade de peças/acessórios ativos e marca `IsDirty = true`. |
| `EquipGarmentCommand` | `ModularSlot Slot`, `string AssetId` | Substitui `UpperPartId` ou `LowerPartId` após validar categoria, slot e compatibilidade com a silhueta atual. |
| `ToggleAccessoryCommand` | `string AssetId`, `bool IsEquipped` | Acopla (substituindo outro acessório no mesmo `AccessorySlot`, se houver) ou remove o acessório rígido especificado. |
| `SetVisualProfileCommand` | `VisualProfile Profile` | Atualiza `VisualProfile` (`Clean`, `PsxSoft`, `PsxClassic`) e marca `IsDirty = true`. |

- Todos os comandos são serializados via `System.Text.Json` (polimorfismo tipado com discriminador `$type`), registrados em histórico em memória da sessão de edição para eventual *Undo/Redo* e prontos para futura replicação em rede na Onda 3 (zero código de rede no M0).

---

## 3. Serviços e Portas da Camada `Application`

| Interface / Serviço | Operações | Responsabilidade |
| :--- | :--- | :--- |
| `IProjectRepository` | `CreateAsync(ProjectDocument, string directoryPath)`, `LoadAsync(string directoryPath) -> Result<OpenProjectResult>`, `SaveAsync(ProjectDocument, string directoryPath)` | Persistência atômica de `project.json`, criação/recriação resiliente de subpastas (`characters/`, `scenes/`, `sessions/`) e validação de `schemaVersion`. |
| `IRecentProjectsStore` | `GetAllAsync() -> LoadRecentProjectsResult`, `AddOrTouchAsync(RecentProjectEntry)`, `RemoveAsync(string directoryPath)` | Gerencia até 10 entradas persistidas atomicamente em `LocalApplicationData/RpgForge/recent-projects.json` (com recuperação `.corrupted.<timestamp>`). |
| `IAssetCatalog` | `GetSilhouettes()`, `GetSegments(ModularSlot, string silhouetteId)`, `GetAccessories(string silhouetteId)`, `FindById(string assetId)`, `ResolveModelPath(string assetId, string silhouetteId)` | Lê e indexa `pack.json` do pacote `core-m0` em memória por categoria, slot, tags e silhueta. |
| `IProjectWorkspaceService` | `CreateProjectAsync(name, parentDirectory)`, `OpenProjectAsync(directoryPath) -> Result<OpenProjectResult>`, `SaveProjectAsync()`, `ApplyCommand(IAppCommand)`, `DiscardUnsavedChanges()`, `CloseProject()`, evento `StateChanged` | Orquestra casos de uso, aplica *fallback* com aviso em referências ausentes na abertura, mantém o estado `Home`/`Loading`/`Clean`/`Dirty`/`Saving`/`Error` e notifica a camada `Presentation`. |

---

## 4. Catálogo Fechado de `ErrorCode` → Chaves `i18n` (`pt-BR`)

A camada `Presentation` traduz cada código usando `TranslationServer` (`translations.csv`), nunca exibindo mensagens de exceção cruas ao usuário final:

| `ErrorCode` | Chave `i18n` | Cenário |
| :--- | :--- | :--- |
| `ProjectNameEmpty` | `error.project_name_empty` | Nome em branco ou apenas espaços |
| `ProjectNameTooLong` | `error.project_name_too_long` | Nome com mais de 80 caracteres |
| `ProjectNameInvalidChars` | `error.project_name_invalid_chars` | Caracteres inválidos ou nome reservado |
| `ProjectDirectoryInvalid` | `error.project_directory_invalid` | Caminho vazio ou diretório pai inexistente |
| `ProjectAlreadyExists` | `error.project_already_exists` | Destino já contém um `project.json` ou projeto existente |
| `ProjectNotFound` | `error.project_not_found` | Pasta ou `project.json` ausente (inclui recente movido/excluído) |
| `ProjectFileCorrupted` | `error.project_file_corrupted` | JSON malformado ou campos obrigatórios ausentes/inválidos |
| `UnsupportedSchemaVersion` | `error.unsupported_schema_version` | `schemaVersion != 1` |
| `SaveFailedPermission` | `error.save_failed_permission` | Sem permissão de escrita na pasta de destino |
| `SaveFailedDiskFull` | `error.save_failed_disk_full` | Espaço insuficiente em disco |
| `SaveFailedIo` | `error.save_failed_io` | Erro genérico de leitura/gravação |
| `NoOpenProject` | `error.no_open_project` | Tentativa de comando ou salvamento sem projeto aberto |
| `AssetNotFound` | `error.asset_not_found` | Silhueta, peça ou acessório não encontrado no catálogo |
| `IncompatibleAsset` | `error.incompatible_asset` | Peça/acessório incompatível com slot ou silhueta selecionada |
| `CatalogLoadFailed` | `error.catalog_load_failed` | Manifesto `pack.json` ausente ou inválido |

### Catálogo de `WarningCode` (operações concluídas com ajuste/recuperação)
| `WarningCode` | Chave `i18n` | Cenário |
| :--- | :--- | :--- |
| `RecentProjectsCorrupted` | `warning.recent_projects_corrupted` | `recent-projects.json` corrompido preservado em cópia e reiniciado vazio |
| `MissingAssetFallbackApplied` | `warning.missing_asset_fallback` | Projeto válido referenciava silhueta/peça/acessório ausente ou incompatível; ajustado para padrão compatível (ou acessório omitido) sem sobrescrever o arquivo |
| `ProjectSubfoldersReadOnly` | `warning.project_subfolders_readonly` | Subpastas auxiliares ausentes não puderam ser recriadas por permissão somente leitura |
