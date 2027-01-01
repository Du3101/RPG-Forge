# Research & Technical Decisions: Editor de Cenários 3D e Catálogo Multi-Ambientação (Marco M2)

**Feature**: `003-m2-scene-builder` | **Date**: `2027-01-01` | **Spec**: [spec.md](./spec.md)

Este documento consolida as decisões técnicas (`R-01`–`R-10`) da Fase 0 para o Marco M2 de **RPG Forge *(codinome provisório)***. Todos os aspectos desconhecidos do contexto técnico foram resolvidos em conformidade com a [Constituição v1.0.0](../../.specify/memory/constitution.md) e a [Visão do Produto v1.0](../../docs/context/visao-produto-v1.0.md).

---

## R-01 — Persistência Local e Compatibilidade Retroativa M0/M1

- **Decision**: Manter `project.json` em `schemaVersion: 2` (sem quebra de projetos M0 ou M1) e adicionar `"imports"` às subpastas reservadas do projeto (criadas na criação do projeto ou sob demanda com aviso `WarningCode.ProjectSubfoldersReadOnly` em pastas somente leitura). Armazenar cenários limpos em `scenes/<id:D>.json` (`schemaVersion: 1`), o índice de modelos externos importados em `imports/index.json` (`schemaVersion: 1`) com arquivos isolados em `imports/models/<importId:D>/`, e os favoritos globais do catálogo em `%LOCALAPPDATA%\RpgForge\catalog-favorites.json` (`schemaVersion: 1`, mesmo padrão de `JsonRecentProjectsStore`). Todas as gravações utilizam `AtomicFileWriter` (arquivo temporário + backup `.bak` + substituição atômica) e isolamento de falhas por arquivo (`WarningCode.SomeScenesCorrupted`, `WarningCode.CatalogFavoritesCorrupted`, `WarningCode.ImportedAssetsIndexCorrupted`).
- **Rationale**: Preserva compatibilidade total com projetos já criados nos Marcos M0 (via migração automática existente) e M1 sem exigir nova migração de `project.json`. Manter um arquivo por cenário impede que um cenário corrompido ou incompatível bloqueie os demais cenários ou personagens (`FR-003`, `FR-004`). Manter favoritos fora da pasta individual do projeto faz com que peças preferidas do mestre acompanhem todas as suas campanhas (`Assumptions`).
- **Alternatives considered**:
  - *Incrementar `project.json` para `schemaVersion: 3`*: rejeitado porque introduziria migração desnecessária em projetos M1 sem necessidade de alterar nenhum campo raiz do projeto.
  - *Embutir todos os cenários dentro de `project.json`*: rejeitado porque degradaria isolamento de falhas, aumentaria risco de perda em escrita e inflaria o tempo de abertura.
  - *Armazenar favoritos dentro de cada projeto*: rejeitado porque obrigaria o mestre a refavoritar as mesmas peças a cada campanha nova.

---

## R-02 — Novo Asset-Pack `core-m2-scenes` e Miniaturas 2D Pré-Geradas (`Q5`)

- **Decision**: Manter `src/RpgForge.Presentation/assets/packs/core-m0/` v2.0.0 completamente intacto e adicionar um pacote irmão `src/RpgForge.Presentation/assets/packs/core-m2-scenes/pack.json` (`schemaVersion: 1`, `packId: "core-m2-scenes"`, `packVersion: "1.0.0"`, `license: "CC0-1.0"`). Estender `AssetDefinition` em `RpgForge.Domain.Assets` com propriedades opcionais retrocompatíveis: `ThumbnailRelativePath`, `Footprint` (`WidthX`, `HeightY`, `DepthZ`), `Interactivity` (`None` | `Door` | `LightSource`) e `DefaultLight` (`LightEmissionDefaults?`). Compor o núcleo inicial com **104 ativos**:
  - **96 peças modulares de cenário** (`32` por eixo × `3` eixos: **Urbano / Horror-Paranormal**, **Fantasia Medieval**, **Sci-Fi / Cyberpunk**), distribuídas por eixo como: `3 floor`, `3 wall`, `2 door_wall`, `2 window_wall`, `2 pillar`, `1 stairs`, `2 roof`, `1 ramp`, `2 elevation`, `5 furniture`, `3 outdoor`, `3 light_fixture` e `3 prop`.
  - **8 criaturas prontas não humanoides**: `3` Urbano / Horror-Paranormal (`Cão Sombrio`, `Entidade Aberrante`, `Rastejante Paranormal`), `3` Fantasia Medieval (`Lobo Selvagem`, `Cubo Gelatinoso`, `Gárgula de Pedra`) e `2` Sci-Fi / Cyberpunk (`Drone de Segurança`, `Autômato Quadrúpede`).
  Gerar todos os `.glb` (`1 unidade = 1 metro`, pivô apoiado na base `min_y = 0`, `<= 800` triângulos por peça de cenário, `<= 1.200` triângulos por criatura, texturas `64×64` *nearest-neighbor*) e **miniaturas 2D `128×128` PNG** (`thumbnails/<id>.png`) por meio de `tools/blender/generate_m2_scene_assets.py` (Blender 5.3.1 headless), usando um rasterizador isométrico determinístico em software (z-buffer + sombreamento direcional) diretamente sobre a geometria exportada.
- **Rationale**: Reutiliza a descoberta multi-pack já existente em `JsonAssetCatalog.LoadFromPacksDirectory` sem tocar nos arquivos de personagens do M1 (respeitando o compromisso de não remodelar personagens M1). A geração determinística em software das miniaturas `128×128` roda em poucos segundos, não depende de GPU/contexto OpenGL no Blender headless e entrega identificação visual instantânea (`Q5`, `FR-015`, `FR-016`, `FR-017`).
- **Alternatives considered**:
  - *Misturar peças de cenário dentro de `core-m0`*: rejeitado porque acoplaria dois pipelines de geração distintos e elevaria risco de regressão no catálogo M1.
  - *Capturar thumbnails via `SubViewport` em tempo real no Godot*: rejeitado por `Q5` e por aumentar o custo de inicialização em GPUs integradas.
  - *Renderizar thumbnails com Cycles/EEVEE no Blender headless*: rejeitado por lentidão e instabilidade em ambientes headless sem aceleração gráfica.

---

## R-03 — Validador de Segurança `glTF 2.0` em C# Puro (`Infrastructure`)

- **Decision**: Implementar `GltfSecurityValidator` em `RpgForge.Infrastructure.Assets` (C# puro, zero dependência de `Godot`) para validar integralmente qualquer `.glb` ou `.gltf` **antes** da cópia para o projeto ou instanciação via `GLTFDocument`. Regras aplicadas em sequência: (1) extensão `.glb` ou `.gltf`; (2) limite de tamanho total `<= 25 MB` (`26_214_400` bytes, incluindo recursos externos referenciados em `.gltf`); (3) parsing estrutural estrito de cabeçalho binário GLB (`magic = 0x46546C67`, `version = 2`, comprimento total exato, chunks `JSON` e `BIN` consistentes) e `asset.version` `2.x`; (4) sanitização estrita de todas as `uri` em `buffers[]` e `images[]` rejeitando esquemas externos (`http://`, `https://`, `file://`, esquemas desconhecidos), caminhos absolutos, escapes `..` (incluindo *URL-encoded* `%2e%2e`), barras invertidas de raiz e arquivos externos ausentes, aceitando apenas `data:` URIs compatíveis dentro dos limites ou caminhos relativos contidos na pasta de origem; (5) contagem exata de triângulos `<= 50.000` (suportando `TRIANGLES`, `TRIANGLE_STRIP` e `TRIANGLE_FAN` com ou sem `indices`); (6) contagem de imagens/texturas `<= 16` e leitura real das dimensões nos cabeçalhos PNG (`IHDR`), JPEG (`SOF0`–`SOF15`) e WebP (`VP8`, `VP8L`, `VP8X`) garantindo `width <= 2048` e `height <= 2048`. Cópia isolada para `imports/models/<importId:D>/` com rollback completo (remoção do diretório temporário/parcial) em qualquer falha de I/O.
- **Rationale**: Atende integralmente ao Princípio VI da Constituição (`NFR-006`, `FR-019`) garantindo que arquivos malformados, maliciosos ou excessivamente pesados sejam barrados em C# puro com testes xUnit determinísticos, antes mesmo de tocar no parser nativo da engine.
- **Alternatives considered**:
  - *Validar apenas via `GLTFDocument.AppendFromFile` no Godot*: rejeitado porque já instanciaria recursos em memória antes de verificar triângulos/texturas/URIs e não poderia ser testado via `dotnet test` sem a engine.
  - *Aceitar apenas `.glb` e ignorar `.gltf`*: rejeitado porque a Visão v1.0 e `FR-018` exigem `.glb` preferencial com `.gltf` suportado.
  - *Confiar apenas no `size` do JSON sem checar dimensões reais das imagens*: rejeitado porque imagens comprimidas pequenas podem expandir para resoluções gigantes em VRAM.

---

## R-04 — Iluminação Localizada Unificada e Interatividade (`Q2`)

- **Decision**: Criar o serviço de domínio `SceneLightingBudget` em `RpgForge.Domain.Scenes` aplicando os tetos unificados `MaxLocalizedLights = 32` e `MaxShadowCastingLights = 8` sobre a soma de `SceneObject`s de luminárias físicas (`Interactivity == LightSource`) e `SceneLight`s livres (`Point` / `Spot`). Ao posicionar uma nova luminária física cujo default teria `CastShadow = true` quando as `8` sombras simultâneas já estiverem ocupadas, permitir a inserção desativando automaticamente a sombra da nova peça (`CastShadow = false`) e emitindo `WarningCode.ShadowBudgetAutoDisabled`. Ao tentar habilitar `CastShadow = true` explicitamente além de `8`, recusar com `ErrorCode.SceneShadowLightLimitExceeded`. Ao tentar inserir além de `32` fontes localizadas, recusar com `ErrorCode.SceneLightLimitExceeded`. Para portas (`Interactivity == Door`), armazenar `DefaultDoorOpen` (`bool`) e girar o sub-nó da folha da porta (`85°` no eixo Y) no editor como pré-visualização visual imediata.
- **Rationale**: Mantém o desempenho previsto (`>= 60 FPS` @ 1080p em GPUs integradas, `NFR-002`) sem impedir o mestre de continuar decorando a cena com postes ou velas quando o orçamento de sombras for atingido, ao mesmo tempo que dá feedback explícito ao tentar ultrapassar limites intencionalmente (`Q2`, `FR-009`, `FR-012`).
- **Alternatives considered**:
  - *Contabilizar luminárias físicas e emissores livres em tetos separados*: rejeitado porque dobraria o custo de renderização na GPU e violaria `Q2`.
  - *Bloquear completamente a inserção de luminárias físicas quando as 8 sombras estiverem cheias*: rejeitado porque geraria atrito desnecessário durante decoração; o *downgrade* automático com aviso é mais ergonômico.

---

## R-05 — Modelo de Cenário, Plano-Base (`Q3`), Pavimentos, Grupos e Undo/Redo Genérico

- **Decision**: Criar `UndoRedoHistory<TSnapshot>` em `RpgForge.Application.Commands` (`DefaultMaxSteps = 100`, preservando `UndoRedoCommandHistory` do M1 intacto para manter compatibilidade com todos os 93 testes existentes). Modelar `BasePlaneConfig` (`SizeMeters` ∈ `{20, 30, 50}`, padrão `30`; `Surface` ∈ `{Grass, DirtStone, UrbanAsphalt, NeutralGrid}`), `FloorDefinition` (`Index` `0..9`, `HeightMeters` `2.0..6.0`, padrão `3.0`; elevação acumulada = soma das alturas dos pavimentos inferiores; proibido excluir o último pavimento restante) e `SceneObjectGroup` vinculado a um único `FloorId` (agrupar objetos de pavimentos diferentes retorna `ErrorCode.GroupRequiresSameFloor`; mover grupo ou objeto agrupado entre pavimentos atualiza todo o grupo atomicamente). Definir **24 novos comandos `$type`** em `SceneCommands.cs`, todos com `Guid` estável e serializáveis via `System.Text.Json`.
- **Rationale**: Reaproveita o mesmo padrão comprovado de snapshot do Marco M1 com risco zero de regressão (`>= 50` passos garantidos, com margem de `100`). Vincular grupos a um único pavimento preserva a semântica inequívoca do filtro rápido de visibilidade por andar (`FR-011`, `Edge Cases`).
- **Alternatives considered**:
  - *Refatorar `UndoRedoCommandHistory` do M1 para genérico nesta entrega*: rejeitado para manter o diff focado e preservar testes existentes sem churn desnecessário.
  - *Permitir grupos atravessando múltiplos pavimentos*: rejeitado porque tornaria ambíguo ocultar um andar superior mantendo parte de um grupo selecionável.

---

## R-06 — Ergonomia de Edição no Plano + Inspetor (`Q1`), Câmera Dupla e Precedência de Texto

- **Decision**: Implementar manipulação no viewport 3D por **arraste direto no plano `(X, Z)` do pavimento ativo** (raycast sobre plano matemático `y = floorElevation`), respeitando o encaixe em grade (`0,25 / 0,5 / 1,0 / 2,0 m`, padrão `1,0 m`, ativo por padrão; incremento angular `15° / 45° / 90°`, padrão `90°`) ou modo livre, consolidando o arraste inteiro em um único comando `TransformSceneObjectsCommand` ao soltar o botão do mouse. Atalhos de teclado: `G` (alterna grade/livre), `,` / `.` (rotaciona objeto selecionado), `PageUp` / `PageDown` (eleva/rebaixa `Y`), `Ctrl+D` (duplicar), `Ctrl+G` / `Ctrl+Shift+G` (agrupar/desagrupar), `H` (ocultar/exibir temporariamente), `Alt+H` (**"Mostrar todos ocultos"**), `Delete` (remover), `R` (reenquadrar), `C` (alternar Câmera Superior/Isométrica ↔ Câmera Livre 3D), `Ctrl+Z` / `Ctrl+Y` (Desfazer/Refazer) e `Ctrl+S` (salvar). Complementar com Inspetor numérico lateral (`X/Y/Z`, `RotY`, `Escala 0,25–4,0`, pavimento, interatividade e parâmetros de luz) e seção **Itens do Pavimento** (lista leve de objetos, grupos e luzes do andar ativo com toggle individual de visibilidade para reexibir itens ocultos). Centralizar verificação `IsTextInputFocused()` bloqueando todos os atalhos de viewport quando `LineEdit`, `TextEdit`, `CodeEdit` ou `SpinBox` estiver em foco; edições textuais/numéricas (`Nome`, `Pavimento`, `Rótulo`, `SpinBox`) são consolidadas no `Undo/Redo` ao perder foco (ou `Enter`), e `Ctrl+S`/Salvar executa *flush* imediato do campo em foco antes de validar e gravar.
- **Rationale**: Cobre exatamente `Q1` (`FR-007`, `FR-008`, `FR-013`) entregando velocidade para iniciantes (arraste + snap) e precisão para experientes (atalhos + Inspetor numérico), sem complexidade nem fragilidade de gizmos 3D completos de 3 eixos no M2.
- **Alternatives considered**:
  - *Gizmos 3D completos com alças de translação/rotação/escala nos 3 eixos*: rejeitado por `Q1` devido ao maior risco de colisão de clique/UX e escopo excessivo no M2.
  - *Gravar um comando Undo a cada frame do arraste*: rejeitado porque poluiria os 100 passos de histórico com um único movimento.

---

## R-07 — Central do Projeto Expandida e Pré-Visualização 3D de Criaturas (`Q4`)

- **Decision**: Evoluir `ProjectGalleryScreen` para atuar como **Central do Projeto** com barra de navegação em 3 abas: **`Personagens`** (preservando integralmente a galeria e o editor do Marco M1), **`Cenários`** (galeria de cenários limpos, busca por nome, ordenação por última atualização, criação com diálogo **Novo Cenário** escolhendo `Terreno Aberto` ou `Base Interna Limpa`, duplicar, excluir com confirmação/`Esc` e abertura no `SceneEditorScreen`) e **`Criaturas & Importados`** (catálogo das `8` criaturas internas + modelos externos importados do projeto, botão **Importar Modelo 3D**, edição de metadados/escala/acabamento, exclusão de importados e diálogo `CreaturePreviewDialog` com `SubViewport` orbital, referência visual de escala `1 m` e alternância dos 3 perfis PSX somente para inspeção — jamais permitindo inserir criaturas nos cenários limpos).
- **Rationale**: Mantém a separação constitucional estrita entre `Personagens`, `Cenários` (limpos e reutilizáveis) e futuras `Sessões` (Marco M3), atende integralmente `Q4` (`FR-001`, `FR-015`, `FR-018`) e reaproveita a infraestrutura de tela já validada no M1.
- **Alternatives considered**:
  - *Criar uma nova tela intermediária `ProjectHubScreen` separada de `ProjectGalleryScreen`*: rejeitado por duplicar código de cabeçalho, avisos, toasts e estado `Busy`.
  - *Permitir arrastar criaturas prontas para dentro do cenário no M2*: rejeitado por `Q4` e pelo Princípio II (cenários limpos não devem armazenar miniaturas de sessão).

---

## R-08 — Instanciação Runtime `.glb`/`.gltf`, Acabamento PSX e Marcador de Fallback

- **Decision**: Implementar cache em memória (`SceneAssetLoader`) indexado por `assetId` (ativos internos carregados via `ResourceLoader`) e por `importId` (modelos externos carregados via `GLTFDocument`/`GLTFState` a partir da cópia isolada em `imports/models/<importId:D>/`). Aplicar `AlignPivotToGround` calculando a `Aabb` combinada das malhas filhas para centralizar em `X/Z` e posicionar `minY = 0`. Quando `FinishMode == ApplyPsxModernized`, substituir materiais por `ShaderMaterial` com `psx_surface.gdshader` preservando `albedo_texture` com `filter_nearest` e `albedo_color` original (respeitando `alpha = 1.0` para evitar tingimento acidental). Quando um ativo referenciado não existir ou falhar ao carregar, instanciar um marcador seguro `MissingAssetMarker` (`1×1×1 m` em contraste alto, selecionável e manipulável na mesma posição/rotação/escala/pavimento/grupo) e emitir `WarningCode.MissingSceneAssetFallbackApplied`, preservando o arquivo salvo sem sobrescrita automática.
- **Rationale**: Evita recarregamentos redundantes de disco ao duplicar ou inserir múltiplas cópias da mesma parede/prop (`< 3 s` de abertura) e garante resiliência total caso modelos importados sejam movidos ou excluídos externamente (`FR-020`, `FR-021`).
- **Alternatives considered**:
  - *Reutilizar `GLTFDocument` também para ativos internos*: rejeitado porque ativos internos já são empacotados/importados pelo Godot (`ResourceLoader`) e abrem mais rápido.
  - *Remover automaticamente do cenário objetos cujo modelo importado esteja ausente*: rejeitado porque destruiria posicionamentos e agrupamentos do mestre caso o arquivo seja restaurado depois.

---

## R-09 — Orçamento de Desempenho (`>= 60 FPS` @ 1080p em ~500 Objetos e `< 3 s` de Carga)

- **Decision**: Adotar quatro guardas concretas: (1) compartilhamento de `Mesh` e `ShaderMaterial` em cache por `assetId`/`importId` entre todas as instâncias da cena (criando material único apenas em objetos com estado especial de cor/luz embutida); (2) destaque visual de seleção via caixa/aro leve (`ImmediateMesh` ou contorno wireframe com `unshaded`) sem duplicar shaders pesados; (3) teto rígido `32` luzes localizadas / `8` com sombra simultânea (`R-04`); (4) miniaturas 2D estáticas `128×128` sem captura em runtime (`Q5`). Incluir teste automatizado de desempenho em `RpgForge.Infrastructure.Tests` verificando carregamento e filtragem de 10 cenários e desserialização de um cenário com `500` objetos modulares em `< 3 s` (margem ampla para I/O em SSD/HDD e `Forward+`).
- **Rationale**: Garante cumprimento real de `SC-002` e `SC-003` em GPUs integradas (`Intel Iris Xe` / `Ryzen Vega`) e hardware de referência (`GTX 1050+`), além de validar objetivamente a meta de tempo de carga em CI/`dotnet test`.
- **Alternatives considered**:
  - *Usar `MultiMeshInstance3D` para todos os objetos no M2*: rejeitado porque cada objeto modular precisa de seleção individual, transformação, interatividade de porta/luz e visibilidade independente; o ganho de complexidade não se justifica para ~500 meshes low-poly (`<= 800` tris) com materiais compartilhados.

---

## R-10 — Reuso de `VisualProfileApplier` e Helpers PSX Compartilhados

- **Decision**: Extrair o utilitário leve `PsxVisualHelper` em `src/RpgForge.Presentation/scripts/Viewport/PsxVisualHelper.cs` contendo a lógica comum de aplicação dos 3 perfis (`Clean`, `PsxSoft`, `PsxClassic` — `StretchShrink`, `psx_vertex_snap_strength`, `dither_strength`, `color_levels`, `pixel_scale`) e conversão de `StandardMaterial3D` para `ShaderMaterial` com `psx_surface.gdshader`. Manter a assinatura pública atual de `VisualProfileApplier` intacta (delegando ao helper) para não alterar o fluxo do `CharacterEditorController` do M1, e reutilizar o helper em `SceneEditorScreen` e `CreaturePreviewDialog`.
- **Rationale**: Elimina duplicação de parâmetros PSX entre as 3 telas com `SubViewport` e garante consistência visual absoluta (`P1`, Princípio III) sem risco de regressão no M1.
- **Alternatives considered**:
  - *Copiar os parâmetros numéricos de `VisualProfileApplier` para `SceneEditorScreen`*: rejeitado porque causaria divergência estética ao ajustar presets no futuro.
