# Phase 0 Research: Fundação do Aplicativo, Projetos Locais, Visual PSX e Personagem Modular (Marco M0)

**Feature**: `001-m0-foundation-modular-rig` | **Date**: `2026-12-31` | **Spec**: [spec.md](./spec.md)

Este documento consolida todas as decisões técnicas da Fase 0 para o Marco M0, sem deixar itens `NEEDS CLARIFICATION` em aberto. As decisões respeitam integralmente a [Constituição v1.0.0](../../.specify/memory/constitution.md), a [Visão do Produto v1.0](../../docs/context/visao-produto-v1.0.md) e o [registro do Grill-Me](../../docs/grill-me-decisoes.md).

---

## R-01 — Fixação de SDK `.NET 10` (`global.json`) com Godot 4.8 `.NET`

- **Decision:** Configurar todos os projetos C# mirando `net10.0` (com `LangVersion` padrão do SDK 10 / C# 14), `Godot.NET.Sdk/4.8.0` no projeto de apresentação, e incluir `global.json` na raiz do repositório fixando `"version": "10.0.405"` com `"rollForward": "latestMinor"`.
- **Rationale:** O ambiente local possui simultaneamente `.NET SDK 10.0.405` e `.NET SDK 11.0.101`. A build estável instalada (`Godot 4.8.stable.mono.official.6b1d9928d`) exige oficialmente o runtime/SDK `.NET 10`; sem `global.json`, o CLI `dotnet` selecionaria o SDK 11 por padrão, gerando incompatibilidades de carga de assembly (`System.Runtime` v11) ao compilar ou carregar o módulo .NET na engine.
- **Alternatives considered:**
  - *Desinstalar o `.NET 11`:* rejeitado porque o desenvolvedor pode usar `.NET 11` em outros projetos da máquina.
  - *Mirar `net8.0` (Godot 4.6):* rejeitado porque a versão instalada e validada no ambiente é `Godot 4.8 .NET`, cujo baseline oficial é `.NET 10`.
  - *Apenas configurar `TargetFramework=net10.0` sem `global.json`:* rejeitado por não garantir builds determinísticas entre diferentes terminais/IDEs com múltiplos SDKs instalados.

---

## R-02 — Arquitetura de Solução Multi-Projeto e Guarda Arquitetural

- **Decision:** Estruturar a solução `RpgForge.sln` com **4 projetos de produção** e **4 projetos de teste xUnit**:
  - `src/RpgForge.Domain` (`Microsoft.NET.Sdk`, zero dependências externas além da BCL)
  - `src/RpgForge.Application` (`Microsoft.NET.Sdk`, referencia apenas `Domain`)
  - `src/RpgForge.Infrastructure` (`Microsoft.NET.Sdk`, referencia `Domain` e `Application`; usa `System.Text.Json` da BCL)
  - `src/RpgForge.Presentation` (`Godot.NET.Sdk/4.8.0`, referencia `Domain`, `Application` e `Infrastructure`)
  - `tests/RpgForge.Domain.Tests` (xUnit)
  - `tests/RpgForge.Application.Tests` (xUnit)
  - `tests/RpgForge.Infrastructure.Tests` (xUnit)
  - `tests/RpgForge.Architecture.Tests` (xUnit verificando via reflexão/`Assembly.GetReferencedAssemblies()` e checagem de pacotes que `Domain`, `Application` e `Infrastructure` possuem **zero** referências a `GodotSharp` ou `Godot.NET.Sdk`, além de checar regras de dependência entre camadas).
  - Centralizar versões e configurações comuns (`TargetFramework`, `Nullable`, `ImplicitUsings`, `TreatWarningsAsErrors` controlado) em `Directory.Build.props`.
- **Rationale:** Cumpre diretamente os Princípios **I** e **VIII** da Constituição, automatizando o Portão #1 (`zero referências a Godot`) a cada execução de `dotnet test`, sem depender de pacotes de terceiros desnecessários para testes arquiteturais.
- **Alternatives considered:**
  - *Projeto único monolítico do Godot (`RpgForge.csproj`):* rejeitado por violar explicitamente o Princípio I e impedir testes rápidos sem inicializar a engine.
  - *Biblioteca externa de ArchUnit (`NetArchTest`/`ArchUnitNET`):* rejeitada para o M0 por YAGNI — checar `GetReferencedAssemblies()` e namespaces em xUnit puro é determinístico, instantâneo e sem dependência NuGet extra.
  - *Apenas 1 projeto de testes unificado:* rejeitado porque separar os 4 assemblies de teste deixa a propriedade e o isolamento de cada camada explícitos e facilita evolução nos marcos M1–M3.

---

## R-03 — Composição Modular de Personagens no Godot 4.8 (`Skeleton3D` + `Skin` + `BoneAttachment3D`)

- **Decision:** Adotar um **esqueleto humanoide canônico único** (18 ossos — detalhado em [contracts/modular-rig-contract.md](./contracts/modular-rig-contract.md)) exportado em `.glb`. No pacote interno `core-m0`, as peças deformáveis (`Corpo A`, `Corpo B`, segmentos `Upper` e `Lower`) são exportadas cada uma com a mesma armature canônica e importadas no Godot com `skins/use_named_skins=true` nos arquivos `.glb.import`. Em runtime:
  - A cena mestre do personagem instancia o `Skeleton3D` base e seu `AnimationPlayer` (carregando o ciclo `Idle`).
  - Cada segmento modular ativo é instanciado a partir do `PackedScene` pré-importado, extraindo `MeshInstance3D.Mesh` e `MeshInstance3D.Skin`, criando/reutilizando um slot `MeshInstance3D` filho do `Skeleton3D` mestre com `Skeleton = new NodePath("..")` e aplicando o material PSX padronizado (texturas *nearest-neighbor*).
  - Cada acessório rígido (`Head`, `Chest`, `Hand.R`) é acoplado como filho de um `BoneAttachment3D` correspondente ao osso canônico no `Skeleton3D` mestre, com transformada local zerada/documentada.
  - Para os assets internos embutidos do `core-m0`, usar `PackedScene` pré-importado pelo Godot; reservar `GLTFDocument`/`GLTFState` (`AppendFromBuffer` / `AppendFromFile`) para importação externa em runtime no **Marco M2** e pacotes externos na **Onda 1**.
- **Rationale:** `skins/use_named_skins=true` vincula os pesos por nome de osso em vez de índice numérico, evitando distorção ao combinar peças de arquivos `.glb` distintos. Reutilizar um único `Skeleton3D` garante que a animação `Idle` dirija todas as peças simultaneamente com custo mínimo de CPU. Usar pré-importação no pacote interno `core-m0` elimina tempo de parsing `.glb` em runtime (ajudando `SC-002`: abertura < 3 s) e mantém a configuração de importação versionada no Git.
- **Alternatives considered:**
  - *Instanciar múltiplos `Skeleton3D` sincronizados:* rejeitado por maior custo de CPU, risco de dessincronia de frame e complexidade desnecessária.
  - *Roupas em camadas sobrepostas com máscara de ocultação de pele:* rejeitado já no Grill-Me (`D-02`) por alto risco de *clipping* e custo elevado de *weight painting*.
  - *`GLTFDocument` em runtime já para os assets internos `core-m0`:* rejeitado para M0 porque a importação externa só entra em M2 (`D-21`); pré-importar com `.glb.import` aproveita o cache nativo da engine e reduz o tempo de abertura do projeto.

---

## R-04 — Pipeline Reproduzível Blender 5.3.1 Headless → `.glb`

- **Decision:** Versionar o script `tools/blender/generate_m0_rig_assets.py`, executável de forma reprodutível em modo headless (`blender -b --python tools/blender/generate_m0_rig_assets.py`), para gerar as texturas pixeladas (PNG low-res 64×64 / 128×128), o esqueleto canônico de 18 ossos, as 2 silhuetas base (`body_a`, `body_b`), 2 opções de vestuário superior (`upper_jacket`, `upper_tactical`), 2 opções de vestuário inferior (`lower_jeans`, `lower_tactical`), 2 acessórios rígidos (`acc_cap`, `acc_backpack`) — além de opcionalmente permitir fácil extensão para `Hand.R` — e o ciclo contínuo `Idle` (60 frames a 30 fps = 2,0 s). O script segue estritamente as regras do **Blender 5.x**:
  - Criação explícita de **Slotted Actions**: `action = bpy.data.actions.new(...)`, `slot = action.slots.new(id_type="OBJECT")` (quando vazio) e atribuição de `armature_obj.animation_data.action_slot = slot`, inserindo keyframes via `pose_bone.keyframe_insert(...)`.
  - Em modo headless, limpar seleção (`select_all(action='DESELECT')`), selecionar explicitamente a armature + malha alvo, definir `view_layer.objects.active`, aplicar `transform_apply(location=False, rotation=True, scale=True)` antes de exportar, e invocar `bpy.ops.export_scene.gltf(export_format='GLB', use_selection=True, export_animations=True, export_force_sampling=True, export_frame_range=True)`.
- **Rationale:** Blender 5.3.1 já está instalado no ambiente local (`C:\Program Files\Blender Foundation\Blender 5.3\blender.exe`). Gerar os assets de prova do Portão M0 por script versionado garante reprodutibilidade exata, permite ajustar rapidamente costuras de pescoço/cintura ou pesos caso o smoke test detecte qualquer fresta/*clipping*, e evita commitar artefatos binários opacos sem fonte reproduzível.
- **Alternatives considered:**
  - *Modelagem manual apenas em `.blend` binário sem script:* rejeitado para a geração inicial de prova do M0 por dificultar ajustes iterativos precisos de coordenadas de costura e tornar diffs opacos no Git (peças artísticas definitivas em M1 poderão combinar `.blend` autoral + checklist de exportação baseado no mesmo contrato).
  - *Script legado usando API pré-Blender 4.4 sem `action.slots`:* rejeitado porque no Blender 5.x ações sem slot ativo/atribuído são omitidas silenciosamente pelo exportador glTF.

---

## R-05 — Renderização PSX Modernizada + UI Moderna Nítida

- **Decision:** Separar a nitidez da interface (`Control`) da resolução opcionalmente reduzida do mundo 3D:
  - A janela principal renderiza em resolução nativa (ex.: 1920×1080) aplicando `dark_modern_theme.tres` (tema escuro limpo, legível e responsivo).
  - O viewport 3D vive dentro de um `SubViewportContainer` (`Stretch = true`, `TextureFilter = CanvasItem.TextureFilterEnum.Nearest`) envolvendo um `SubViewport` com renderizador `Forward+`, `WorldEnvironment` (céu/entardecer atmosférico + fog suave), `DirectionalLight3D` (com sombras) e 2 `OmniLight3D` coloridas de destaque (reproduzindo o contraste atmosférico de `Ref2.webp` / `Ref3.webp`).
  - Os materiais 3D utilizam um shader espacial unificado `psx_surface.gdshader` com amostragem `filter_nearest` e parâmetro global/por material `vertex_snap_strength`.
  - O acabamento pós-processamento roda em um `ColorRect` de tela cheia sobre o `SubViewport` usando `psx_post.gdshader` (matriz Bayer 4×4 + quantização de cor configurável).
  - **Câmera orbital de inspeção (`OrbitCameraController`):** `alvo = (0, 0.95, 0)`, `distanciaInicial = 2,8 m`, `minDist = 1,2 m`, `maxDist = 6,0 m`, `pitch = [5°, 80°]`, órbita 360° por arraste do mouse na área 3D, zoom por roda do mouse e reset via botão **Reenquadrar** ou tecla `R` (quando nenhum campo de texto estiver em foco).
  - **Alternância em tempo real entre os 3 perfis (`VisualProfile`) sem recarregar cena:**

| Perfil | `StretchShrink` | `psx_vertex_snap_strength` | Dithering Bayer | Níveis de cor/canal | Efeito visual |
| :--- | :---: | :---: | :---: | :---: | :--- |
| `Clean` (`Limpo`) | `1` | `0.0` | Desligado (`0.0`) | Sem quantização (`0`) | Nitidez total com texturas *nearest-neighbor* e luz dinâmica (base `Ref3.webp`) |
| `PsxSoft` (`PSX Suave`) | `2` | `0.0025` | Sutil (`0.35`) | `40` | Acabamento retrô discreto preservando excelente leitura |
| `PsxClassic` (`PSX Clássico`) | `3` | `0.0075` | Acentuado (`0.85`) | `20` | Estética PS1 clássica marcante (próxima de `Ref1.webp`/`Ref2.webp`) |

- **Rationale:** Mantém a UI 100% nítida em Full HD / 2K / 4K (Princípio III / `D-08`) enquanto reduz dinamicamente a carga de fill-rate nos modos retrô (auxiliando GPUs integradas a manter ≥ 60 FPS conforme `D-35`). Alternar apenas uniforms/propriedades garante resposta instantânea sem stutter.
- **Alternatives considered:**
  - *Reduzir a resolução da janela inteira (`display/window/stretch`):* rejeitado por pixelizar textos e botões da UI, causando fadiga visual e violando `D-08`.
  - *Shaders completamente separados por perfil:* rejeitado por aumentar custo de compilação de shaders e causar travamentos na primeira troca.

---

## R-06 — Persistência Local Atômica, Versionamento e Lista de Recentes

- **Decision:**
  - **Pasta de projeto:** Cada projeto reside em `<PastaPaiEscolhida>/<NomeSanitizadoDoProjeto>/` (bloqueando se a subpasta já existir e não estiver vazia ou já contiver `project.json`), contendo `project.json` (`schemaVersion: 1`) e os subdiretórios `characters/`, `scenes/` e `sessions/` (criados na criação e restaurados via `Directory.CreateDirectory` ao abrir um projeto válido, tolerando pasta somente leitura com aviso não bloqueante).
  - **Escrita atômica (`AtomicFileWriter` em `Infrastructure`):**
    1. Serializar o JSON (UTF-8 sem BOM, indentado para legibilidade) em um `MemoryStream`/byte array validado antes de tocar o disco.
    2. Gravar em `<destino>.tmp.<guid>` no **mesmo diretório** do arquivo final (garantindo mesmo volume/filesystem para substituição atômica).
    3. Executar `FileStream.Flush(flushToDisk: true)` e fechar o stream.
    4. Antes de substituir em caso de arquivo já existente, manter opcionalmente backup simples `.bak` (cópia do último válido) e executar `File.Move(tempPath, targetPath, overwrite: true)`.
    5. Em qualquer exceção (`UnauthorizedAccessException`, `IOException`), remover o `.tmp` no `finally` (melhor esforço), preservar intacto o arquivo original e retornar `Result.Failure(ErrorCode.SaveFailedPermission | SaveFailedDiskFull | SaveFailedIo)`.
  - **Leitura e validação (`JsonProjectRepository`):** Rejeitar arquivos ausentes, JSON malformado, campos obrigatórios ausentes ou `schemaVersion != 1` com `ErrorCode` específico (sem nunca sobrescrever o arquivo original).
  - **Projetos recentes (`JsonRecentProjectsStore`):** Armazenado em `Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RpgForge", "recent-projects.json")` (`schemaVersion: 1`, máximo 10 entradas, ordenado por `lastOpenedAtUtc` descendente, usando o mesmo `AtomicFileWriter`). Se o arquivo estiver corrompido ou ilegível na inicialização, preservá-lo como `recent-projects.json.corrupted.<timestamp>`, iniciar com lista vazia sem bloquear o app e emitir aviso `RecentProjectsCorrupted`. Não utiliza Registro do Windows para manter portabilidade Linux/macOS (`D-10`).
- **Rationale:** Garante `NFR-003` (zero corrupção/perda de dados), legibilidade humana para debug/Git, conformidade com o Princípio II e portabilidade multiplataforma sem APIs exclusivas do Windows.
- **Alternatives considered:**
  - *`File.WriteAllText` direto sobre `project.json`:* rejeitado porque uma falha de I/O ou crash no meio da gravação trunca o arquivo e destrói o projeto salvo.
  - *SQLite para metadados/recentes:* rejeitado já no Grill-Me (`D-04`).
  - *Registro do Windows para projetos recentes:* rejeitado por quebrar portabilidade para Linux/macOS (Onda 2).

---

## R-07 — Localização (`i18n`) e Nome Configurável

- **Decision:** Centralizar todos os textos visíveis em `src/RpgForge.Presentation/localization/translations.csv` (formato nativo de tradução CSV do Godot, importado em recursos `.translation` e registrado no `project.godot` sob `internationalization/locale/translations` com locale inicial `pt_BR`). Incluir a chave `app.display_name` com valor `"RPG Forge"` (usada no título da janela via `DisplayServer.WindowSetTitle(Tr("app.display_name"))` e no cabeçalho da tela inicial). As camadas `Domain`, `Application` e `Infrastructure` retornam **apenas códigos estruturados (`ErrorCode`) e metadados**, nunca texto final em português; `Presentation` traduz cada `ErrorCode` via `ILocalizationService` / `Tr(...)`.
- **Rationale:** Cumpre estritamente o Princípio III (`zero strings hardcoded na UI`), `D-06` (codinome provisório isolado), `D-09` (`pt-BR` com infraestrutura pronta para `en-US` na Onda 2) e `SC-007` (mensagens amigáveis sem jargão técnico).
- **Alternatives considered:**
  - *Arquivos `.resx` do .NET:* viáveis em C# puro, mas o `TranslationServer` + CSV nativo do Godot integra diretamente com nós `.tscn`, troca de locale em runtime e é o padrão idiomático da engine.
  - *Strings embutidas nas exceções de domínio:* rejeitado por misturar idioma com lógica de negócio e dificultar tradução futura.

---

## R-08 — Comandos Serializáveis na Camada `Application` (Multiplayer-Ready sem Rede)

- **Decision:** Modelar todas as mutações do estado do ambiente de prova em M0 como comandos explícitos e serializáveis implementando `IAppCommand` (records C# imutáveis com `CommandId: Guid`, `TimestampUtc: DateTimeOffset`, `ActorId: Guid?`, `TargetProjectId: Guid`), processados por `ProjectWorkspaceService` em `RpgForge.Application`:
  - `SelectSilhouetteCommand`
  - `EquipGarmentCommand`
  - `ToggleAccessoryCommand`
  - `SetVisualProfileCommand`
  O serviço valida o comando contra o `AssetCatalog` e as invariantes de domínio, atualiza o agregado `ProjectDocument` em memória, marca `IsDirty = true`, publica um evento de alteração de estado (`WorkspaceStateChanged`) para `Presentation` projetar na tela/3D e mantém os comandos fora de qualquer referência a rede ou nós do Godot.
- **Rationale:** Cumpre o Princípio **VII** (`D-36`), prepara a base natural para *Undo/Redo* em M2 e multiplayer na Onda 3, e mantém 100% da lógica testável via `dotnet test`.
- **Alternatives considered:**
  - *Métodos imperativos diretos chamados a partir dos botões Godot mutando propriedades soltas:* rejeitado por violar os Princípios I e VII.
  - *Event sourcing completo ou barramento de rede loopback:* rejeitado por sobre-engenharia e proibição explícita de código de rede no MVP (Princípio VII).
