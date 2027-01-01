# Data Model: Fundação do Aplicativo, Projetos Locais, Visual PSX e Personagem Modular (Marco M0)

**Feature**: `001-m0-foundation-modular-rig` | **Date**: `2026-12-31` | **Spec**: [spec.md](./spec.md)

Este documento define as entidades, value objects, regras de validação, invariantes e transições de estado do Marco M0 em `RpgForge.Domain` e `RpgForge.Infrastructure` (zero dependências de `Godot`). Os esquemas de serialização estão em [contracts/project-document.schema.json](./contracts/project-document.schema.json) e [contracts/asset-pack.schema.json](./contracts/asset-pack.schema.json).

---

## 1. Estrutura de Diretórios no Disco

### 1.1. Pasta de Projeto Local

```text
<PastaPaiEscolhida>/<NomeSanitizadoDoProjeto>/
├── project.json       # Metadados do projeto e estado salvo do Marco M0 (schemaVersion: 1)
├── project.json.bak   # Backup opcional da última versão válida antes da última substituição atômica
├── characters/        # Reservado para fichas/personagens (Marco M1)
├── scenes/            # Reservado para cenários limpos (Marco M2)
└── sessions/          # Reservado para sessões jogáveis (Marco M3)
```

- **Subpastas reservadas ausentes (`CHK003`):** ao abrir um `project.json` válido, o repositório garante a existência de `characters/`, `scenes/` e `sessions/` via `Directory.CreateDirectory` (tolerando pastas somente leitura com aviso não bloqueante `ProjectSubfoldersReadOnly`).

### 1.2. Lista Global de Projetos Recentes

```text
<LocalApplicationData>/RpgForge/
└── recent-projects.json   # Até 10 projetos recentes (schemaVersion: 1)
```

---

## 2. Entidades e Value Objects (`RpgForge.Domain`)

### 2.1. `ProjectName` (Value Object)
| Atributo | Tipo | Regras de Validação |
| :--- | :--- | :--- |
| `Value` | `string` | `Trim()` obrigatório; tamanho entre `1` e `80` caracteres; não pode conter caracteres inválidos de caminho Windows/POSIX (`< > : " / \ | ? *` e caracteres de controle `0x00–0x1F`); não pode terminar com ponto ou espaço; não pode coincidir (case-insensitive, com ou sem extensão) com nomes reservados do Windows (`CON`, `PRN`, `AUX`, `NUL`, `COM1`–`COM9`, `LPT1`–`LPT9`). |

- **Slug de pasta (`ToFolderName`):** gera sempre o nome da subpasta dedicada criada dentro da pasta-pai escolhida (`<PastaPaiEscolhida>/<ToFolderName>/`), mantendo o `ProjectName.Value` original para exibição. A criação é bloqueada caso a subpasta alvo já exista e não esteja vazia ou já contenha `project.json`.

### 2.2. `VisualProfile` (Enum)
| Valor | Chave `i18n` | Rótulo `pt-BR` | Descrição |
| :--- | :--- | :--- | :--- |
| `Clean` *(padrão)* | `visual_profile.clean` | `Limpo` | Resolução nativa do viewport 3D, texturas *nearest-neighbor* e luz dinâmica atmosférica |
| `PsxSoft` | `visual_profile.psx_soft` | `PSX Suave` | Redução discreta de resolução, *dithering* sutil e leve *vertex snap* |
| `PsxClassic` | `visual_profile.psx_classic` | `PSX Clássico` | Redução acentuada, *dithering* marcante, quantização clássica e *vertex snap* evidente |

### 2.3. `BodySilhouetteId` (Value Object / Constantes Canônicas)
| ID | Chave `i18n` | Rótulo `pt-BR` |
| :--- | :--- | :--- |
| `body_a` *(padrão)* | `silhouette.body_a` | `Corpo A` |
| `body_b` | `silhouette.body_b` | `Corpo B` |

- **Regra:** somente IDs registrados no catálogo de silhuetas válidas são aceitos.

### 2.4. `ModularSlot` e `AccessorySlot` (Enums)
- `ModularSlot`:
  - `Upper` — segmento substituível de tronco/braços (mínimo de 2 opções em M0).
  - `Lower` — segmento substituível de quadril/pernas/calçados (mínimo de 2 opções em M0).
- `AccessorySlot`:
  - `Head` — anexo rígido no osso `Head` (ex.: boné/chapéu).
  - `Back` — anexo rígido no osso `Chest` (ex.: mochila tática).
  - `RightHand` — anexo rígido opcional no osso `Hand.R` (reservado para uso futuro/opcional).

### 2.5. `ModularCharacterConfig` (Value Object / Estado do Personagem de Prova)
| Campo | Tipo | Restrições |
| :--- | :--- | :--- |
| `CharacterId` | `Guid` | Identificador estável não vazio (`!= Guid.Empty`). |
| `SilhouetteId` | `string` | Deve ser `body_a` ou `body_b` (presente no catálogo). |
| `UpperPartId` | `string` | ID de `AssetDefinition` com `Category == CharacterSegment`, `Slot == Upper` e compatível com `SilhouetteId`. |
| `LowerPartId` | `string` | ID de `AssetDefinition` com `Category == CharacterSegment`, `Slot == Lower` e compatível com `SilhouetteId`. |
| `ActiveAccessoryIds` | `IReadOnlyList<string>` | IDs únicos, ordenados alfabeticamente para serialização determinística; cada item deve existir no catálogo com `Category == CharacterAccessory` e ser compatível com `SilhouetteId`. No máximo 1 acessório ativo por `AccessorySlot` no M0 (ao ativar novo no mesmo slot, substitui o anterior; ao alternar o mesmo, remove). |

### 2.6. `ProjectDocument` (Aggregate Root)
| Campo | Tipo | Restrições |
| :--- | :--- | :--- |
| `SchemaVersion` | `int` | Fixo em `1` neste marco (`CurrentSchemaVersion = 1`). Qualquer valor diferente na leitura dispara erro tipado `UnsupportedSchemaVersion`. |
| `Id` | `Guid` | Identificador único estável (`!= Guid.Empty`). |
| `Name` | `ProjectName` | Validado conforme 2.1. |
| `CreatedAtUtc` | `DateTimeOffset` | Definido na criação; imutável após criação. |
| `UpdatedAtUtc` | `DateTimeOffset` | Atualizado em cada salvamento bem-sucedido (`>= CreatedAtUtc`). |
| `VisualProfile` | `VisualProfile` | Valor válido do enum (`Clean` por padrão). |
| `ProofCharacter` | `ModularCharacterConfig` | Configuração validada contra o catálogo `core-m0`. |

### 2.7. `RecentProjectEntry` e `RecentProjectsDocument`
| Entidade | Campo | Tipo | Restrições |
| :--- | :--- | :--- | :--- |
| `RecentProjectsDocument` | `SchemaVersion` | `int` | Fixo em `1`. |
| `RecentProjectsDocument` | `Entries` | `IReadOnlyList<RecentProjectEntry>` | Máximo de `10` itens (`MaxRecentProjects = 10`), deduplicados por caminho normalizado (case-insensitive no Windows, case-sensitive no Linux), ordenados por `LastOpenedAtUtc` descendente. |
| `RecentProjectEntry` | `ProjectId` | `Guid` | `!= Guid.Empty`. |
| `RecentProjectEntry` | `Name` | `string` | Não vazio (snapshot do nome do projeto no último acesso). |
| `RecentProjectEntry` | `DirectoryPath` | `string` | Caminho absoluto normalizado da pasta do projeto. |
| `RecentProjectEntry` | `LastOpenedAtUtc` | `DateTimeOffset` | Atualizado na criação e em cada abertura bem-sucedida. |

- **Recuperação de arquivo corrompido (`CHK018`):** se `recent-projects.json` estiver ilegível, truncado ou com `schemaVersion != 1` na inicialização, preservar uma cópia em `recent-projects.json.corrupted.<timestamp>`, inicializar a lista vazia em memória sem bloquear o aplicativo e retornar o aviso `WarningCode.RecentProjectsCorrupted`.

### 2.8. `AssetPackManifest` e `AssetDefinition` (Contrato Aberto `asset-pack`)
| Entidade | Campo | Tipo | Restrições |
| :--- | :--- | :--- | :--- |
| `AssetPackManifest` | `SchemaVersion` | `int` | Fixo em `1`. |
| `AssetPackManifest` | `PackId` | `string` | Slug lowercase (`^[a-z0-9][a-z0-9_-]{1,63}$`). No M0: `core-m0`. |
| `AssetPackManifest` | `PackVersion` | `string` | SemVer (`1.0.0`). |
| `AssetPackManifest` | `DisplayNameKey` | `string` | Chave `i18n`. |
| `AssetPackManifest` | `License` | `string` | Identificador de licença (ex.: `CC0-1.0` ou `Proprietary-Original`). |
| `AssetPackManifest` | `Assets` | `IReadOnlyList<AssetDefinition>` | IDs únicos dentro do pacote. |
| `AssetDefinition` | `Id` | `string` | Identificador único namespaced (ex.: `core.m0.upper.jacket`). |
| `AssetDefinition` | `DisplayNameKey` | `string` | Chave `i18n`. |
| `AssetDefinition` | `Category` | `AssetCategory` | `CharacterSilhouette`, `CharacterSegment`, `CharacterAccessory` *(extensível em M2 para `SceneStructure`, `SceneProp`, `Creature`)*. |
| `AssetDefinition` | `SettingTags` | `IReadOnlyList<string>` | 1+ tags (ex.: `contemporary`, `horror`, `paranormal`, `tactical`). |
| `AssetDefinition` | `Slot` | `string?` | Obrigatório para `CharacterSegment` (`upper`/`lower`) e `CharacterAccessory` (`head`/`back`/`right_hand`). |
| `AssetDefinition` | `CompatibleSilhouettes` | `IReadOnlyList<string>` | Lista não vazia de IDs de silhueta suportados (`["body_a", "body_b"]`). |
| `AssetDefinition` | `AttachBone` | `string?` | Obrigatório para `CharacterAccessory` (`Head`, `Chest`, `Hand.R`). |
| `AssetDefinition` | `ModelRelativePath` | `string` | Caminho relativo seguro (sem `..`, sem raiz absoluta), extensão `.glb` ou `.gltf`. |
| `AssetDefinition` | `License` | `string` | Licença auditável do asset individual. |
| `AssetDefinition` | `Author` | `string` | Origem/autoria (`RPG Forge Team — generated by generate_m0_rig_assets.py`). |

### 2.9. Catálogo Inicial `core-m0` (Assets do Portão M0)

| ID | Categoria | Slot | Ossos/Silhuetas | Arquivo `.glb` |
| :--- | :--- | :--- | :--- | :--- |
| `core.m0.rig.humanoid` | *(base rig)* | — | 18 ossos + `Idle` | `humanoid_rig_base.glb` |
| `core.m0.silhouette.body_a` | `CharacterSilhouette` | — | `body_a` | `body_a_base.glb` |
| `core.m0.silhouette.body_b` | `CharacterSilhouette` | — | `body_b` | `body_b_base.glb` |
| `core.m0.upper.jacket` | `CharacterSegment` | `upper` | `body_a`, `body_b` | `upper_jacket_body_a.glb` / `upper_jacket_body_b.glb` *(via `silhouetteModels` no manifesto ou ID único por silhueta — ver nota abaixo)* |
| `core.m0.upper.tactical` | `CharacterSegment` | `upper` | `body_a`, `body_b` | `upper_tactical_body_a.glb` / `upper_tactical_body_b.glb` |
| `core.m0.lower.jeans` | `CharacterSegment` | `lower` | `body_a`, `body_b` | `lower_jeans_body_a.glb` / `lower_jeans_body_b.glb` |
| `core.m0.lower.tactical` | `CharacterSegment` | `lower` | `body_a`, `body_b` | `lower_tactical_body_a.glb` / `lower_tactical_body_b.glb` |
| `core.m0.acc.cap` | `CharacterAccessory` | `head` | `Head` (`body_a`, `body_b`) | `acc_cap.glb` |
| `core.m0.acc.backpack` | `CharacterAccessory` | `back` | `Chest` (`body_a`, `body_b`) | `acc_backpack.glb` |

> **Nota de modelagem:** Como `Corpo A` e `Corpo B` compartilham exatamente os mesmos 18 ossos e *rest pose*, peças de vestuário com ajuste de silhueta próprio utilizam o mapa opcional `modelPathsBySilhouette` no `AssetDefinition` (caindo em `modelRelativePath` quando uma única malha serve para ambas as silhuetas, como ocorre com os acessórios rígidos). Assim o usuário troca livremente entre `Corpo A` e `Corpo B` preservando exatamente o mesmo `UpperPartId`/`LowerPartId` escolhido.

---

## 3. Invariantes de Domínio

1. `ProjectDocument.SchemaVersion` deve ser igual a `1`.
2. **Abertura resiliente vs mutação (`CHK019`):**
   - Em **mutação** (comandos em runtime), `UpperPartId`, `LowerPartId` e `ActiveAccessoryIds` devem apontar para peças válidas compatíveis com `SilhouetteId` (retornando `ErrorCode.IncompatibleAsset` se inválidos).
   - Na **abertura** de um `project.json` estruturalmente válido cujo `ProofCharacter` referencie ID de silhueta, peça ou acessório ausente ou incompatível no catálogo atual, aplicar *fallback* automático para a opção padrão compatível (ou omitir o acessório ausente), retornar `OpenProjectResult` contendo `WarningCode.MissingAssetFallbackApplied`, marcar `IsDirty = true` e **não** sobrescrever `project.json` automaticamente até o usuário salvar.
3. `ProjectDocument.ProofCharacter.ActiveAccessoryIds` não contém duplicatas nem dois acessórios no mesmo `AccessorySlot`.
4. `RecentProjectsDocument.Entries.Count <= 10`, sem caminhos duplicados após normalização.
5. `UpdatedAtUtc >= CreatedAtUtc`.
6. Nenhum caminho relativo em `AssetPackManifest` pode escapar da raiz do pacote (`..`, caminho absoluto, unidade Windows ou prefixo UNC são rejeitados).

---

## 4. Transições de Estado do Workspace (`Application`)

> **Nota de concorrência/UX (`CHK005`, `CHK016`):** Os estados transitórios `[LoadingProject]` e `[Saving]` bloqueiam novos comandos e acionamentos duplicados até o retorno da operação. Se o usuário escolher **Salvar e continuar** em `[ConfirmUnsavedChanges]` e o salvamento entrar em `[SaveError]`, a navegação ou o fechamento pendente é **cancelado**, exibindo o erro amigável e retornando a `[WorkspaceDirty]` com as alterações preservadas em tela.

```text
  [Home]
    │
    ├── CreateProject (sucesso) ──────────────┐
    ├── OpenProject (sucesso) ────────────────┤
    ├── OpenRecent (erro: ausente/inválido)   │
    │     └── Exibe erro + opção remover ──┐  │
    │         entrada da lista             │  │
    │         └── [Home] ◄─────────────────┘  │
    │                                         ▼
    │                                 [WorkspaceClean]  (IsDirty = false)
    │                                         │
    │                     Executa comando     │ (SelectSilhouette / EquipGarment /
    │                     serializável        │  ToggleAccessory / SetVisualProfile)
    │                                         ▼
    │                                 [WorkspaceDirty]  (IsDirty = true)
    │                                   │           │
    │                         Save      │           │ Voltar/Trocar/Fechar
    │                                   ▼           ▼
    │                              [Saving]   [ConfirmUnsavedChanges]
    │                              │      │     ├── Salvar e continuar ──► [Saving] → destino (ou cancela se SaveError)
    │                     sucesso  │      │     ├── Descartar e continuar ──────────► destino
    │                     ┌────────┘      │     └── Cancelar ─────────────► [WorkspaceDirty]
    │                     ▼               ▼ falha (permissão / I/O / espaço)
    │             [WorkspaceClean]   [SaveError]
    │             (UpdatedAtUtc++    (mantém IsDirty = true, cancela saída
    │              e disco íntegro)   pendente e preserva project.json válido)
```
