# Contratos de Aplicação, Comandos Serializáveis, Undo/Redo e Erros (Marco M1)

**Feature**: `002-m1-character-creator` | **Layers**: `RpgForge.Domain`, `RpgForge.Application`, `RpgForge.Infrastructure`

Evolui os contratos do Marco M0 preservando zero dependência de `Godot` nas 3 camadas puras (Princípio I), prontidão multiplayer via comandos serializáveis `$type` (Princípio VII) e tradução integral via `i18n` `pt-BR` (Princípio III).

---

## 1. Comandos Serializáveis (`IAppCommand` — Discriminador `$type`)

Todos implementam `Guid CommandId`, `DateTimeOffset TimestampUtc`, `Guid? ActorId`, `Guid TargetProjectId` (e `Guid TargetCharacterId` para comandos de personagem):

| Comando | `$type` | Efeito no `CharacterDocument` / `ProjectDocument` |
| :--- | :--- | :--- |
| `SelectSilhouetteCommand` | `"select_silhouette"` | Atualiza `Appearance.SilhouetteId` (valida compatibilidade de cabeça/segmentos/acessórios). |
| `SetHeightScaleCommand` | `"set_height_scale"` | Atualiza `Appearance.HeightScale` (`[0.85..1.15]`). |
| `UpdateFaceCommand` | `"update_face"` | Atualiza `Appearance.Face` (`HeadId`, `EyesId`, `EyebrowsId`, `MouthId`, `DetailId?`). |
| `EquipGarmentCommand` | `"equip_garment"` | Substitui `UpperPartId`, `LowerPartId`, `HandsPartId` ou `FeetPartId`. |
| `ToggleAccessoryCommand` | `"toggle_accessory"` | Acopla (substituindo ocupante no mesmo `AccessorySlot`) ou remove acessório nos 5 slots. |
| `SetColorPaletteCommand` | `"set_color_palette"` | Atualiza 1 ou mais cores `HexColor` em `Appearance.Colors`. |
| `ApplyAppearancePresetCommand` | `"apply_appearance_preset"` | Aplica preset completo de aparência validado pelo catálogo (1 único passo de *Undo*). |
| `SetCharacterPoseCommand` | `"set_character_pose"` | Atualiza `PreferredPose` (`Idle`, `Walk`, `Neutral`, `Combat`, `Seated`, `Prone`). |
| `UpdateSheetFieldsCommand` | `"update_sheet_fields"` | Atualiza um ou mais dos 9 campos fixos da ficha (`Name`, `Role`, `Age`, etc.). |
| `AddFreeFieldCommand` | `"add_free_field"` | Adiciona `FreeFieldEntry` (valida chave não vazia e limite `<= 50`). |
| `UpdateFreeFieldCommand` | `"update_free_field"` | Edita chave/valor de um `FreeFieldEntry` existente. |
| `RemoveFreeFieldCommand` | `"remove_free_field"` | Remove um `FreeFieldEntry` pelo `Id`. |
| `ReorderFreeFieldCommand` | `"reorder_free_field"` | Move um `FreeFieldEntry` para um novo índice válido (`0..Count-1`). |
| `SetVisualProfileCommand` | `"set_visual_profile"` | Atualiza `ProjectDocument.VisualProfile` (`Clean`, `PsxSoft`, `PsxClassic`). |

---

## 2. Histórico `UndoRedoCommandHistory` (Cap = `100` passos)

- Armazena pilhas `_undoStack` e `_redoStack` de `CharacterEditEntry(IAppCommand Command, CharacterDocument Before, CharacterDocument After)`.
- **`VisualProfile` fica explicitamente fora da pilha `UndoRedoCommandHistory`** (que versiona apenas `CharacterDocument`, conforme `FR-016`), porém participa de `IsDirty`, `SaveAsync` e `DiscardUnsavedChanges` (revertendo para `_lastSavedVisualProfile`).
- Ao executar comando válido: empurra para `_undoStack` (descartando o item mais antigo se `Count > 100`), limpa `_redoStack`.
- `Undo()` / `Redo()`: restaura snapshot `Before` / `After` e recalcula `IsDirty` por igualdade estrutural contra `_lastSavedCharacter` (e `_lastSavedVisualProfile`).
- **Precedência de foco e *flush* de texto:** `R`, `Ctrl+Z` e `Ctrl+Y` mantêm comportamento nativo quando qualquer `LineEdit`/`TextEdit` está em foco (ficha, campos livres e busca do catálogo). Edições textuais da ficha consolidam `UpdateSheetFieldsCommand` na pilha global ao perder foco (ou `Enter` em linha única) quando alteradas; `Ctrl+S` / **Salvar** executam *flush* imediato do campo em foco antes de validar e gravar.
- `Clear()`: chamado ao abrir novo personagem, descartar alterações ou fechar o editor.

---

## 3. Portas e Serviços da Camada `Application`

| Interface / Serviço | Operações Principais | Responsabilidade |
| :--- | :--- | :--- |
| `ICharacterRepository` | `ListAsync(projectDir)`, `LoadAsync(projectDir, id)`, `SaveAsync(projectDir, doc)`, `DeleteAsync(projectDir, id)` | Persistência atômica individual em `characters/<id>.json`; `ListAsync` isola arquivos corrompidos retornando `SomeCharactersCorrupted`. |
| `ICharacterTransferService` | `ExportAsync(doc, targetFilePath)`, `ImportAsync(sourceFilePath, projectDir)` | Gravação atômica de `.rpgchar.json`, validação de `format`/`schemaVersion == 1`, geração de novo `Guid` e *fallback* de ativos ausentes. |
| `IProjectMigrationService` | `MigrateM0ToM1IfNeeded(projectDir, rawM0Doc, catalog)` | Backup `project.json.m0-backup.<timestamp>`, criação de `characters/<id>.json` e upgrade para `project.json` v2 (tolerando somente leitura em memória). |
| `ICharacterGalleryService` | `RefreshAsync`, `Filter(query, role?)`, `CreateAsync`, `DuplicateAsync`, `DeleteAsync`, `ExportAsync`, `ImportAsync` | Central do projeto (`Q1`); ações de mutação gravam imediatamente e atomicamente (`Q4`). Sob `ProjectMigratedReadOnly`, exibe o personagem migrado em memória, permite `ExportAsync` para pasta gravável e retorna `SaveFailedPermission` nas operações de escrita. |
| `ICharacterEditorService` | `OpenCharacter`, `ApplyCommand`, `Undo`, `Redo`, `SaveAsync`, `DiscardUnsavedChanges`, `CloseEditor` | Edição com *Undo/Redo* (100 passos), salvamento explícito (`Ctrl+S` com validação prévia de `CharacterNameEmpty`), `IsDirty` estrutural, gravação condicional (`characters/<id>.json` primeiro, depois `project.json` v2 se `VisualProfile` mudou) com atualização independente de `_lastSavedCharacter`/`_lastSavedVisualProfile` em falha parcial e cancelamento de saída em erro. `DiscardUnsavedChanges` reverte `CharacterDocument` e `VisualProfile`. |
| `IAssetCatalog` *(estendido)* | `GetHeads`, `GetFaceLayers(FaceLayerCategory)`, `GetPresets`, `SearchAssets(category?, slot?, tags?, query?)`, além dos métodos M0 | Indexa um ou mais `pack.json` em memória com busca textual *case-insensitive* (nome traduzido e tags) e múltiplas tags em **união (`OR`)** combinadas em **interseção (`AND`)** com categoria/slot e busca. |

---

## 4. Catálogo Completo de `ErrorCode` (`25`) e `WarningCode` (`6`) → `i18n` (`pt-BR`)

*(Preserva integralmente os `15` `ErrorCode` e `3` `WarningCode` do Marco M0 e acrescenta os códigos do Marco M1.)*

### Novos `ErrorCode` do Marco M1
| `ErrorCode` | Chave `i18n` | Cenário |
| :--- | :--- | :--- |
| `CharacterNotFound` | `error.character_not_found` | Arquivo ou ID do personagem não existe no projeto |
| `CharacterFileCorrupted` | `error.character_file_corrupted` | JSON de personagem malformado ou com invariante inválida |
| `CharacterNameEmpty` | `error.character_name_empty` | Nome da ficha em branco ou apenas espaços |
| `CharacterNameTooLong` | `error.character_name_too_long` | Nome da ficha com mais de 80 caracteres |
| `InvalidHeightScale` | `error.invalid_height_scale` | Escala fora do intervalo `[0.85, 1.15]` |
| `InvalidColorFormat` | `error.invalid_color_format` | Cor fora do formato `#RRGGBB` |
| `FreeFieldKeyEmpty` | `error.free_field_key_empty` | Chave de campo livre em branco |
| `FreeFieldLimitExceeded` | `error.free_field_limit_exceeded` | Tentativa de exceder 50 campos livres ou limites de tamanho |
| `ImportFileInvalid` | `error.import_file_invalid` | Arquivo `.rpgchar.json` ausente, corrompido, formato ou versão inválida |
| `ExportFailedIo` | `error.export_failed_io` | Falha ao gravar arquivo `.rpgchar.json` de exportação |

### Novos `WarningCode` do Marco M1
| `WarningCode` | Chave `i18n` | Cenário |
| :--- | :--- | :--- |
| `ProjectMigratedFromM0` | `warning.project_migrated_m0` | Projeto v1 (M0) migrado automaticamente para v2 (M1) com cópia de segurança |
| `ProjectMigratedReadOnly` | `warning.project_migrated_readonly` | Projeto v1 (M0) aberto em modo somente leitura: Galeria exibe personagem migrado em memória, `Exportar` segue disponível e ações de escrita retornam `SaveFailedPermission` |
| `SomeCharactersCorrupted` | `warning.some_characters_corrupted` | Um ou mais arquivos em `characters/` estavam corrompidos e foram ignorados com segurança |
