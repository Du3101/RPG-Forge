# Research & Technical Decisions: Criador de Personagens Humanoides Modulares (Marco M1)

**Feature**: `002-m1-character-creator` | **Date**: `2027-01-01` | **Spec**: [spec.md](./spec.md)

Este documento consolida todas as decisões técnicas da Fase 0 para o Marco M1 de **RPG Forge (codinome provisório)**, garantindo aderência integral à [Constituição v1.0.0](../../.specify/memory/constitution.md) e à [Visão do Produto v1.0](../../docs/context/visao-produto-v1.0.md).

---

### R-01 — Evolução de Schema (`project.json` v2) e Migração Automática M0 → M1

- **Decision:** Evoluir `project.json` para `schemaVersion: 2` (removendo o campo único `proofCharacter` e preservando `id`, `name`, `createdAtUtc`, `updatedAtUtc` e `visualProfile`) e armazenar cada personagem como documento independente em `characters/<characterId>.json` (`schemaVersion: 1`). Na primeira abertura de um projeto M0 (`schemaVersion: 1`), o serviço de migração (`IProjectMigrationService` + `JsonProjectRepository`) copia `project.json` para `project.json.m0-backup.<yyyyMMddHHmmssfff>`, grava `characters/<proofCharacterId>.json` preservando `CharacterId`, `SilhouetteId`, `UpperPartId`, `LowerPartId`, `ActiveAccessoryIds`, `VisualProfile` e timestamps do projeto M0 (`CreatedAtUtc`, `UpdatedAtUtc`), e completa os novos campos do M1 com defaults canônicos: `Name` via `i18n` `migration.m0_default_character_name = "Personagem Migrado (M0)"`, `Role = CharacterRole.Pc`, `HeightScale = 1.0f`, `PreferredPose = CharacterPose.Idle`, `Face = (core.m1.head.classic, core.m1.face.eyes.determined, core.m1.face.brows.neutral, core.m1.face.mouth.neutral, null)`, `HandsPartId = core.m1.hands.bare`, `FeetPartId = core.m1.feet.boots_urban` e `CharacterColorPalette.Default`. Em seguida grava `project.json` v2 atomicamente e retorna `WarningCode.ProjectMigratedFromM0`. Se a pasta estiver somente leitura, a migração ocorre apenas em memória sem erro, emitindo `WarningCode.ProjectMigratedReadOnly`: a Galeria exibe o personagem migrado em memória (mesmo sem arquivo em `characters/`), **Exportar** para outra pasta gravável segue disponível e qualquer ação de escrita na pasta do projeto (`Criar`, `Duplicar`, `Excluir`, `Importar`, `Salvar`) retorna `ErrorCode.SaveFailedPermission` preservando o estado em memória e o `project.json` v1 intacto em disco. Valores `schemaVersion` ausentes, `<= 0` ou `> 2` continuam rejeitados com `ErrorCode.UnsupportedSchemaVersion`.
- **Rationale:** Atende diretamente à clarificação `Q2` (`FR-003`), preserva o modelo de armazenamento em arquivos individuais definido na Visão v1.0 §9.2 (`characters/<id>.json`), permite isolar corrupção de um único personagem (`FR-005`) e mantém backup auditável do estado exato do M0.
- **Alternatives considered:**
  - *Manter todos os personagens dentro de `project.json`*: dificulta isolamento de arquivos corrompidos, aumenta risco de conflito futuro (M2/M3/Onda 3) e diverge da Visão v1.0 §9.2.
  - *Migração apenas em memória até salvar manualmente*: descartada na clarificação `Q2` porque impediria duplicar/exportar imediatamente na Galeria de Personagens.

---

### R-02 — Pacote Base Evoluído (`core-m0` v2.0.0) e Compatibilidade Total de IDs

- **Decision:** Evoluir o manifesto `src/RpgForge.Presentation/assets/packs/core-m0/pack.json` para `packVersion: "2.0.0"` e `rigContractVersion: "2.0.0"`, **preservando todos os 8 IDs do M0** (`core.m0.silhouette.body_a`, `core.m0.silhouette.body_b`, `core.m0.upper.jacket`, `core.m0.upper.tactical`, `core.m0.lower.jeans`, `core.m0.lower.tactical`, `core.m0.acc.cap`, `core.m0.acc.backpack`), e adicionar suporte em `JsonAssetCatalog` para descobrir e carregar múltiplos pacotes (`assets/packs/*/pack.json`), novos slots deformáveis (`hands`, `feet`), categorias (`CharacterHead`, `FaceLayer`), 5 slots de acessórios rígidos (`hair`, `headwear`, `facewear`, `back`, `right_hand`), campo booleano `hidesHair` em itens `headwear` (clarificação `Q3`) e lista `presets` (`AppearancePresetDefinition`). Na transição `rigContractVersion: 1.0.0 → 2.0.0`, o slot M0 `"head"` (`AccessorySlot.Head`) é substituído pelos 3 slots distintos `"hair"`, `"headwear"` e `"facewear"`, movendo `core.m0.acc.cap` para `"slot": "headwear"` (`hidesHair: false`, `attachBone: "Head"`); como `project.json` v1 armazena apenas IDs em `activeAccessoryIds` (sem nome de slot), a migração M0 → M1 resolve `core.m0.acc.cap` sem *fallback*, sem manter alias morto `"head"` no schema v2, e os testes unitários do M0 que referenciam `AccessorySlot.Head` serão atualizados para `AccessorySlot.Headwear`.
- **Rationale:** Preservar os IDs `core.m0.*` garante migração M0 → M1 sem nenhum *fallback* indesejado nem quebra de projetos existentes. Manter descoberta multi-pacote já deixa o contrato `asset-pack` pronto para a Onda 1 sem criar UI gerenciadora externa agora (respeitando o Princípio V).
- **Alternatives considered:**
  - *Criar um pacote paralelo `core-m1` com novos IDs*: exigiria tabela de tradução de IDs M0 → M1 e duplicaria manutenção do rig base.
  - *Ocultar cabelo sempre ao equipar qualquer chapéu*: descartada na clarificação `Q3`.

---

### R-03 — Composição Facial 64×64 em Memória e Tingimento em Tempo Real por Máscara Alpha

- **Decision:** Resolver feições faciais combináveis (`FR-007`) compondo camadas PNG `64×64` RGBA *nearest-neighbor* em memória (`base pele` → `sobrancelhas` tingidas pela cor do cabelo → `olhos` com íris tingida → `boca` → `detalhe opcional` barba/cicatriz/maquiagem/sardas) via `Godot.Image` + `ImageTexture` com cache em memória indexado por `(FaceConfig, SkinHex, EyesHex, HairHex)`. Para tingimento em tempo real de roupas, cabelos, luvas e calçados (`FR-011`), estender `psx_surface.gdshader` para interpretar `tex.a` como máscara de tingimento (`mix(tex.rgb, tex.rgb * albedo_color.rgb, tex.a)`): áreas tingíveis usam `alpha = 1.0` em escala de cinza/neutro luminoso; detalhes fixos (fivelas, zíperes, solas, peles expostas) usam `alpha = 0.0` (ou valor parcial para mistura suave), preservando total compatibilidade com PNGs opacos RGB do M0.
- **Rationale:** Elimina qualquer necessidade de BlendShapes faciais (proibidos no M1), mantém nitidez *nearest-neighbor* autêntica estilo `Ref1.webp`, roda em `< 0,1 ms` em cache sem alocação por frame (sustentando ≥ 60 FPS em 1080p) e evita "lavar" detalhes contrastantes de roupa/armadura ao trocar paletas de cor.
- **Alternatives considered:**
  - *Multiplicar cor globalmente sobre toda a textura RGB*: deixa fivelas, olhos, camisas brancas internas e costuras manchadas na cor escolhida.
  - *Criar 1 textura pré-gerada por combinação facial*: explosão combinatória (`4×4×4×5 = 320` texturas sem contar cores).

---

### R-04 — Catálogo Inicial de 3 Eixos (~57 Opções Modulares) via Blender 5.3.1 Headless

- **Decision:** Estender o gerador reproduzível `tools/blender/generate_m0_rig_assets.py` (mantendo execução headless com `--python-exit-code 1` e `bmesh.ops.recalc_face_normals` garantindo 0 normais invertidas) para produzir as **57 opções modulares** do Marco M1 cobrindo os 3 eixos temáticos (**Urbano / Horror-Paranormal**, **Fantasia Medieval**, **Sci-Fi / Cyberpunk**):
  - `2` silhuetas base (`body_a`, `body_b` — pescoço e esqueleto canônico de 18 ossos);
  - `3` presets de cabeça (`head_classic`, `head_angular`, `head_round`);
  - `16` camadas faciais `64×64` (`4` olhos, `4` sobrancelhas, `4` bocas, `4` detalhes opcionais + opção `nenhum`);
  - `19` segmentos deformáveis (cada um exportado para `body_a` e `body_b`): `6` superiores (`jacket`, `tactical`, `tunic`, `gambeson`, `cyber_coat`, `hoodie`), `5` inferiores (`jeans`, `tactical`, `medieval_trousers`, `greaves_pants`, `cyber_cargo`), `4` mãos/luvas (`bare`, `leather_gloves`, `gauntlets`, `cyber_gloves`) e `4` pés/calçados (`boots_urban`, `boots_tactical`, `boots_medieval`, `boots_cyber`);
  - `17` acessórios rígidos (`BoneAttachment3D`): `4` cabelos (`short`, `ponytail`, `bob`, `mohawk`), `4` chapéus/elmos (`cap` [`hidesHair: false`], `fedora` [`hidesHair: false`], `helmet_medieval` [`hidesHair: true`], `visor_cyber` [`hidesHair: false`]), `3` óculos/máscaras (`glasses`, `mask_tactical`, `visor_mono`), `3` costas (`backpack`, `cape`, `cyber_pack`) e `3` mão direita (`flashlight`, `sword`, `data_pad`);
  - `3` presets prontos de aparência (`Investigador Urbano`, `Aventureiro Medieval`, `Agente Cyberpunk`).
  Todos os `.glb` respeitam `<= 1.900` triângulos no personagem completo montado e `skins/use_named_skins=true` no Godot 4.8.
- **Rationale:** Cumpre o alvo de `40–60` peças da Visão v1.0 §4.2 com rastreabilidade 100% reproduzível via script Python, autoria/licença auditáveis (`Proprietary-Original`) e consistência visual PSX entre todos os eixos.
- **Alternatives considered:**
  - *Modelagem manual fora de script*: inviabiliza regeneração determinística de UVs, costuras e máscaras alpha em caso de ajustes finos.
  - *Baixar pacotes CC0 heterogêneos para o personagem*: alto risco de rig/costura incompatíveis e violação do Princípio IV (`NFR-007`).

---

### R-05 — 6 Poses/Animações no Rig Canônico e Escala Uniforme Ancorada no Chão

- **Decision:** Exportar em `humanoid_rig_base.glb` **6 trilhas NLA** baseadas em *Slotted Actions* (Blender 5.3.1): `Idle` (loop 60 frames / 30 fps), `Walk` (loop 40 frames / 30 fps) e 4 poses estáticas em loop de 2 frames (`Neutral`, `Combat`, `Seated`, `Prone`), todas calibradas com `Foot.L/R` ou pelve/tronco coerentes com o plano `Y = 0` (`Seated` desce `Hips` para posição de assento acima do piso; `Prone` deita o corpo rente ao chão em `Y >= 0.08`). A escala global de altura/porte (`0.85f..1.15f`) é aplicada de forma uniforme no nó raiz `ModularCharacterView` posicionado em `(0, 0, 0)` para manter pés cravados no chão e acessórios rígidos proporcionalmente alinhados em todas as poses.
- **Rationale:** Um único `humanoid_rig_base.glb` com todas as 6 animações compartilhadas evita retargeting em runtime, garante zero descolamento de `BoneAttachment3D` e cumpre `FR-006`, `FR-013` e `SC-003`.
- **Alternatives considered:**
  - *Escalar ossos individuais (altura ≠ largura)*: distorce *bind poses*, quebra costuras e desalinha acessórios rígidos.
  - *Arquivos `.glb` separados por animação*: aumenta tempo de carregamento e complexidade de sincronização de `AnimationLibrary`.

---

### R-06 — Histórico Undo/Redo por Snapshot, Fronteira Híbrida de Salvamento e Cartões Leves

- **Decision:** Implementar `UndoRedoCommandHistory` em `RpgForge.Application` (capacidade máxima de `100` passos, superando o mínimo de `50` de `SC-007`) armazenando `(IAppCommand Command, CharacterDocument Before, CharacterDocument After)` para cada mutação do personagem aberto (aparência, cores, pose preferida e ficha). **`VisualProfile` fica explicitamente fora da pilha `UndoRedoCommandHistory`** (que versiona somente `CharacterDocument`, conforme `FR-016`), mas entra em `IsDirty`, `SaveAsync` e `DiscardUnsavedChanges` (revertendo para `_lastSavedVisualProfile`). O indicador `IsDirty` é derivado por igualdade estrutural (`currentCharacter != _lastSavedCharacter || currentProfile != _lastSavedVisualProfile`), garantindo que desfazer até o estado salvo (com `VisualProfile` inalterado) limpe `IsDirty`. Seguindo as clarificações `Q1`, `Q4` e `Q5`:
  - **Navegação:** `HomeScreen` → `ProjectGalleryScreen` (central do projeto com cartões leves: nome, selo de papel, ocupação e 4 amostras de cor — sem retratos 2D) → `CharacterEditorScreen` (com abas `Aparência` / `Cores` / `Poses` / `Ficha` e retorno explícito para a Galeria).
  - **Persistência híbrida:** ações da Galeria (`Create`, `Duplicate`, `Delete`, `Import`) gravam imediatamente e atomicamente em `characters/<id>.json`; edições no Criador 3D usam salvamento explícito (`Ctrl+S`/botão) com modal **Salvar / Descartar / Cancelar** (`Esc`) ao voltar à galeria, voltar ao início ou fechar o app (cancelando saída se salvar falhar).
- **Rationale:** Snapshots imutáveis eliminam bugs de inversão parcial de comandos (ex.: substituição de acessório no mesmo slot ou reordenação de campos livres) mantendo todos os comandos `IAppCommand` serializáveis para futura sincronização na Onda 3.
- **Alternatives considered:**
  - *Comandos inversos manuais (`Undo()` em cada comando)*: mais código e propenso a divergência de estado em mutações compostas (`ApplyAppearancePreset`, `SelectSilhouette`, `ReorderFreeField`).
  - *Captura de retratos 2D para galeria*: descartada na clarificação `Q5`.

---

### R-07 — Exportação/Importação Portável (`.rpgchar.json`) e Isolamento de Corrupção

- **Decision:** Definir envelope JSON versionado `.rpgchar.json` (`schemaVersion: 1`, `format: "rpgforge-character-export"`, `exportedAtUtc`, `character`), gravado via `AtomicFileWriter` no caminho escolhido pelo usuário (com `use_native_dialog = true`). Na importação, validar JSON estrito, `format`, `schemaVersion == 1`, campos obrigatórios e invariantes de domínio; gerar sempre novo `Guid` (`character.id`) e novos `Guid`s nos campos livres para nunca sobrescrever personagens existentes; se já existir personagem com o mesmo nome na Galeria (comparação *case-insensitive*), aplicar sufixo localizado determinístico `"<Nome> (Importado)"`, `"<Nome> (Importado 2)"`, etc. (truncando a base se necessário para respeitar `80` chars); aplicar *fallback* compatível para ativos ausentes/incompatíveis retornando `WarningCode.MissingAssetFallbackApplied` e gravar imediatamente o novo `characters/<novo-guid>.json` já normalizado na Galeria (`IsDirty = false` ao abrir, `Q4`) sem jamais alterar o `.rpgchar.json` de origem. Na listagem da galeria, se algum arquivo individual em `characters/` estiver corrompido ou incompatível, ignorá-lo na lista sem modificá-lo e emitir `WarningCode.SomeCharactersCorrupted`.
- **Rationale:** Atende `FR-004`, `FR-005` e `SC-006` usando a mesma camada de validação e escrita atômica testada via xUnit fora do Godot.
- **Alternatives considered:**
  - *Sobrescrever personagem com mesmo ID na importação*: alto risco de perda silenciosa de trabalho do usuário.

---

### R-08 — Estratégia do `README.md` na Raiz do Repositório

- **Decision:** Criar `README.md` em português do Brasil na raiz do repositório contendo: apresentação e codinome provisório (`RPG Forge`), pilares e direção artística PSX modernizada, arquitetura em 4 camadas, status do roadmap (`M0` concluído, `M1` em entrega, `M2`, `M3` e Ondas pós-MVP), pré-requisitos (`.NET 10 SDK`, `Godot 4.8 .NET`, `Blender 5.3.1`), comandos passo a passo no Windows (gerar assets via Blender, `dotnet build`/`dotnet test`, Godot `--headless --import` sem `--quit`, execução direta de `Godot_v4.8-stable_mono_win64.exe` explicando o bug do atalho `WinGet\Links\godot.exe` sem `GodotSharp\`), estrutura do repositório e links relativos para `docs/context/visao-produto-v1.0.md` e `.specify/memory/constitution.md`.
- **Rationale:** Fecha `US5`, `FR-018` e `SC-010`, consolidando todo o conhecimento operacional descoberto no Marco M0 em um único ponto de entrada para o repositório.
- **Alternatives considered:**
  - *Manter instruções espalhadas apenas em `specs/*/quickstart.md`*: usuários e colaboradores olham primeiro para o `README.md` na raiz do GitHub.
