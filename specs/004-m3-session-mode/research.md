# Research & Architectural Decisions: Modo de Sessão 3D, Sistema Seguro de Dados e Empacotamento do MVP (Marco M3)

**Branch**: `004-m3-session-mode` | **Date**: `2027-01-01` | **Spec**: [spec.md](./spec.md)

Este documento consolida as 10 decisões técnicas (`R-01` a `R-10`) da Fase 0 do planejamento do Marco M3, eliminando todas as incertezas antes da geração de contratos e tarefas.

---

### R-01 — Interpretador Seguro de Dados em C# Puro (Recursive-Descent + Trailing Label + Floor Division)

- **Decision:** Implementar lexer e parser *recursive-descent* 100% em C# puro dentro de `RpgForge.Domain.Dice` (sem `eval`, `DataTable.Compute`, Roslyn, scripts dinâmicos ou regex complexa sujeita a ReDoS). Suportar `NdX`, `d%` (= `d100`), múltiplos grupos, `+`, `-`, `*`, `/` (divisão inteira `floor` documentada), unário `+`/`-`, parênteses `(...)`, `kh`/`kl`/`dh`/`dl` (com `k = 1` implícito quando omitido) e rótulo textual opcional ao final da linha. Injetar aleatoriedade via porta `IDiceRandomSource` (`CryptoDiceRandomSource` usando `System.Security.Cryptography.RandomNumberGenerator.GetInt32` em `RpgForge.Infrastructure.System` e dublês determinísticos nos testes xUnit).
- **Rationale:**
  - Cumpre integralmente o Princípio VI (segurança por construção) e o Princípio VIII (testabilidade determinística pura via xUnit).
  - Extração sem ambiguidade do rótulo textual opcional: após consumir uma expressão matemática completa válida seguida de espaço em branco, caso o próximo caractere inicie texto que não seja operador (`+`, `-`, `*`, `/`, `)`) nem termo de dado (`d` seguido de dígito ou `%`), o restante da linha é validado como `Label` (`<= 80` caracteres, sem caracteres de controle). Entradas como `1d20 + Dano`, `1d20 5`, `1d20 d6`, `1d20; cmd` e `eval(1+1)` são recusadas com `DiceSyntaxInvalid`.
  - Divisão inteira com arredondamento explícito para baixo (`floor`): `q = a / b; if (r != 0 && ((a < 0) ^ (b < 0))) q--;` (por exemplo: `5 / 2 = 2`, `-5 / 2 = -3`), verificando explicitamente `b == 0` → `DiceDivisionByZero` e executando aritmética em `checked` (`long`) com retorno `DiceNumericOverflow` caso ultrapasse o intervalo seguro de `int` / `long`.
  - Limites rígidos de segurança: `1..100` dados por grupo, `2..1000` faces por dado, `<= 256` caracteres por expressão, profundidade de parênteses `<= 16`, total acumulado `<= 200` dados na expressão, `1 <= k <= N` para `kh`/`kl` e `1 <= k < N` para `dh`/`dl` (desempate determinístico pelo índice do dado no grupo).
- **Alternatives considered:**
  - *Avaliadores dinâmicos (`DataTable.Compute`, Roslyn, NCalc):* rejeitados por violarem explicitamente a Constituição (Princípio VI) e ampliarem superfície de ataque/dependências.
  - *Regex monolítica para parsear toda a expressão:* rejeitada por não lidar corretamente com precedência, parênteses aninhados até 16 níveis e risco de *catastrophic backtracking*.
  - *`System.Random` não criptográfico:* rejeitado em favor de `RandomNumberGenerator.GetInt32` (já incluso na BCL sem dependências externas, sem viés de módulo e seguro mesmo em chamadas rápidas consecutivas).

---

### R-02 — Persistência Isolada de Sessões (`sessions/<id>.json` v1) e Compatibilidade Retroativa M0/M1/M2

- **Decision:** Manter `project.json` em `schemaVersion: 2` (sem migração destrutiva) e persistir cada sessão em `sessions/<id:D>.json` (`schemaVersion: 1`) por meio de `JsonSessionRepository`, reutilizando `AtomicFileWriter` (arquivo temporário + substituição + `.bak`) e isolando falhas de leitura/corrupção por arquivo (`WarningCode.SomeSessionsCorrupted`). Nunca escrever em `scenes/<id>.json` a partir do fluxo de sessão.
- **Rationale:**
  - `JsonProjectRepository` já cria e reserva as pastas `["characters", "scenes", "sessions", "imports"]` desde o M0/M1/M2.
  - Projetos legados criados nos Marcos M0, M1 e M2 abrem diretamente com a nova aba **Sessões** em estado vazio amigável, sem perda de dados nem recriação.
  - O isolamento por arquivo garante que uma sessão corrompida não bloqueie o acesso às demais sessões, cenários ou personagens do projeto.
- **Alternatives considered:**
  - *Armazenar todas as sessões em um único arquivo `sessions.json`:* rejeitado por ampliar o raio de corrupção e degradar carregamento em projetos com muitas sessões/históricos de até 300 rolagens.
  - *Incrementar `project.json` para `schemaVersion: 3`:* rejeitado porque `project.json` não precisa de novos campos obrigatórios no M3, preservando compatibilidade direta com M1/M2.

---

### R-03 — Separação Estrita entre `UndoRedoHistory<SessionDocument>` e `DiceHistory`

- **Decision:** Reutilizar o utilitário genérico `UndoRedoHistory<SessionDocument>` (capacidade `100` passos, superando o mínimo de `50` exigido) para todas as mutações reversíveis de mesa. Modelar `RollDiceCommand` e `ClearDiceHistoryCommand` como comandos `IAppCommand` serializáveis (prontidão para a Onda 3), mas **fora** da pilha de Undo/Redo. Ao executar `Undo()` ou `Redo()`, `SessionModeService` restaura o snapshot do histórico e preserva explicitamente o `DiceHistory` corrente (`restored.WithDiceHistory(current.DiceHistory)`). O indicador `IsDirty` combina `!_history.IsAtSavedPoint || _hasUnsavedDiceChanges || _isVisualProfileDirty`.
- **Rationale:**
  - Garante `FR-023`, `FR-024` e `SC-006`: desfazer movimentação, iniciativa ou troca de cena nunca apaga, altera ou duplica rolagens já registradas no histórico rotativo de 300 entradas.
  - Mantém o salvamento condicional explícito consistente com o padrão aprovado no M2 (`SaveAsync` grava `SessionDocument` e/ou `ProjectDocument.VisualProfile` apenas quando sujos, preservando a parte já gravada em caso de falha parcial).
- **Alternatives considered:**
  - *Colocar rolagens dentro da pilha de Undo/Redo:* rejeitado explicitamente pelo requisito de auditoria (`FR-023` e `SC-006`).
  - *Persistir rolagens em arquivo separado `rolls/<id>.json`:* rejeitado porque `visao-produto-v1.0.md` e a spec determinam persistir o histórico rotativo dentro da própria `Session` (arquivo único por sessão com limite de 300 entradas).

---

### R-04 — Múltiplas Instâncias do Mesmo Personagem Humanoide e Ficha Rápida Sincronizada (Q2 Opção A)

- **Decision:** Permitir múltiplos `SessionToken`s com `Id` (`Guid`) próprio apontando para o mesmo `CharacterId` (`SessionTokenSourceKind.ProjectCharacter`). Cada miniatura possui nome exibido, posição, rotação, escala, pavimento, pose, visibilidade, barras livres (`0..2`) e condições (`0..12`) independentes. Editar e confirmar a **Ficha Rápida** de uma miniatura vinculada grava diretamente via `ICharacterRepository.SaveAsync`, atualiza o cache local da sessão e chama `ICharacterGalleryService.UpsertInMemorySummary`, exibindo aviso discreto (`WarningCode.QuickSheetSharedByMultipleTokens`) sempre que `2` ou mais miniaturas na mesma sessão compartilharem aquele `CharacterId`.
- **Rationale:**
  - Atende com zero duplicação desnecessária o caso real de mestres colocando vários guardas/cultistas/soldados com a mesma aparência e ficha-base.
  - Mantém a edição da ficha rápida isolada do salvamento pendente da sessão (gravar ficha não descarta edições de mapa em aberto e vice-versa).
- **Alternatives considered:**
  - *Restringir a 1 miniatura por personagem:* rejeitado na clarificação Q2 (exigiria duplicar personagens na galeria).
  - *Clonar cópia local desconectada da ficha na sessão:* rejeitado na clarificação Q2 por divergir do cadastro oficial do personagem.

---

### R-05 — Política de Troca Rápida de Cenário Ativo (Q3 Opção A)

- **Decision:** Ao acionar **Trocar Cenário Ativo**, apresentar diálogo rápido (cancelável com `Esc`) oferecendo 3 opções de `SceneSwitchTokenPolicy`: `KeepAll` (Manter todas as miniaturas), `KeepPcsOnly` (Manter apenas os PJs, mantendo personagens vinculados com `CharacterRole.Pc`) e `ClearAll` (Limpar miniaturas do mapa). O comando serializável `SwitchSessionSceneCommand` recebe `TargetSceneId`, `TargetSceneName`, `TargetGroundFloorId`, `TokenPolicy`, `BasePlaneSizeMeters` e o conjunto de `CharacterId`s com papel `Pc`. Miniaturas mantidas são reposicionadas em formação limpa em grade espaçada de `1,5 m` centrada em `(0, 0)` no pavimento `Térreo` (`FloorIndex == 0`) dentro dos limites do novo plano-base; entradas de iniciativa vinculadas a miniaturas removidas são retiradas (preservando entradas livres e vinculadas às mantidas); `SceneOverrides` é limpo; `DiceHistory` é preservado; toda a troca é um único passo reversível via `Ctrl+Z`.
- **Rationale:**
  - Evita miniaturas fora dos limites do novo plano-base ou presas em pavimentos inexistentes.
  - Dá controle imediato em transições de cena (viagem do grupo, início de combate em outro local ou limpeza de mapa) sem risco de perda acidental graças ao `Ctrl+Z`.
- **Alternatives considered:**
  - *Manter coordenadas X/Y/Z antigas:* rejeitado porque mapas têm tamanhos e pavimentos diferentes, podendo deixar miniaturas invisíveis ou flutuando.
  - *Sempre manter todas ou sempre limpar:* rejeitadas na clarificação Q3 em favor da escolha explícita.

---

### R-06 — Modelo de Interação no Viewport 3D sem Conflitos de Clique (Q1 Opção A)

- **Decision:** Estruturar os colliders do `SessionViewportStage` em camadas explícitas de picking (`TokenCollider` com prioridade, `InteractiveObjectCollider` para portas e luminárias e plano matemático do pavimento ativo). No modo padrão: clicar/arrastar uma miniatura a seleciona e movimenta no plano do pavimento ativo (com snap opcional à grade tática, consolidando exatamente 1 `MoveTokenCommand` ao soltar); clique simples sem arraste (`< 6 px` de deslocamento) em uma porta ou luminária alterna seu estado via `ToggleInteractiveObjectCommand`. Ativar a **Régua 3D (`M`)** entra em modo dedicado suspendendo arraste de miniaturas e cliques em portas/luzes (`Esc` sai do modo). Uma aba lateral **Cena** lista todas as portas, luzes e objetos/grupos ocultáveis do cenário para controle garantido mesmo quando obstruídos ou distantes.
- **Rationale:**
  - Combina agilidade direta no mapa 3D com acesso determinístico pelo painel lateral, eliminando frustração de misclicks durante arraste de miniaturas ou medições.
  - Reutiliza integralmente o escalonamento de coordenadas `ToSubViewportPos(containerPos, containerSize)` já comprovado no Marco M2 para garantir picking preciso sob `Clean` (`shrink=1`), `PsxSoft` (`shrink=2`) e `PsxClassic` (`shrink=3`).
- **Alternatives considered:**
  - *Alternância manual obrigatória entre modos separados:* rejeitada na clarificação Q1 por aumentar fricção durante a mestragem.
  - *Controle de cenário apenas no painel lateral:* rejeitado na clarificação Q1 por reduzir imersão espacial ao abrir portas/acender luzes.

---

### R-07 — Camada 2D Nítida (`SessionOverlay2D`) Acima do Pós-Processamento PSX (Q4 Opção A)

- **Decision:** Reaproveitar o padrão comprovado de `SceneGridOverlay` criando `SessionOverlay2D : Control` posicionado acima de `PostOverlay` (`mouse_filter = Ignore`, `clip_contents = true`), utilizando recorte contra o plano próximo da câmera (`z <= -0.2f` em espaço local) e projeção `UnprojectPosition(worldPt) * (Size / vpSize)`. Desenhar em resolução nativa (100% nítida mesmo sob `PSX Clássico`):
  1. **Grade tática quadrada** (`1,0 m`, `1,5 m`, `2,0 m`; opacidade `10%..100%`) no plano do pavimento ativo.
  2. **Régua 3D** (pontos A/B, linha tracejada/sólida nítida e etiqueta com distância em metros e quadrados equivalentes quando a grade estiver ativa).
  3. **Placas compactas sobre miniaturas visíveis** (nome curto, `0..2` barras livres marcadas com `ShowOnMap`, até `2` etiquetas de condição resumidas + chip `+N` e borda dourada de destaque no turno ativo), filtradas pelo seletor rápido de densidade (`AllTokens`, `SelectedOrActiveTurn`, `Hidden`).
- **Rationale:**
  - Mantém total fidelidade à direção PSX modernizada no 3D sem comprometer a legibilidade operacional de texto, grade, medições e contadores (corrige preventivamente o problema já visto no M2 antes da refatoração de `SceneGridOverlay`).
  - Zero overhead de múltiplas `ViewportTexture`s ou `Label3D` pixelados; desenha com excelente desempenho para `~20` miniaturas (`>= 60 FPS`).
- **Alternatives considered:**
  - *`Label3D` e malhas de grade dentro do `SubViewport`:* rejeitados porque sofrem *downscale* `2×`/`3×` e *dithering* nos perfis `PSX Suave` e `PSX Clássico`, tornando números e linhas ilegíveis.

---

### R-08 — Sobrescritas ao Vivo, Orçamento de Iluminação e Fallback de Referências Ausentes

- **Decision:** Representar em `SessionSceneOverrides` apenas deltas sobre o cenário-base: `DoorStates` (`Dictionary<Guid, bool>`), `LightStates` (`Dictionary<Guid, bool>`), `HiddenObjectIds` (`HashSet<Guid>`), `HiddenGroupIds` (`HashSet<Guid>`) e `AtmosphereOverride` (`AtmosphereConfig?`, onde `null` usa a atmosfera original do cenário-base). Em `SessionViewportStage`, respeitar rigorosamente o orçamento herdado de `32` luzes localizadas / `8` com sombra já garantido pelo `SceneDocument`. Tratar referências ausentes sem exceção:
  - Personagem excluído → `MissingAssetMarker` na posição/pavimento preservando nome, barras, condições e iniciativa + `WarningCode.MissingSessionCharacterReference`.
  - Criatura importada excluída → `MissingAssetMarker` + `WarningCode.MissingSessionCreatureReference`.
  - Ativo interno ausente → `MissingAssetMarker` + `WarningCode.MissingAssetFallbackApplied`.
  - Cenário-base excluído → plano-base seguro `30×30 m` (superfície `NeutralGrid`, pavimento `Térreo`) permitindo trocar rapidamente para outro cenário existente + `WarningCode.MissingSessionBaseScene`.
  - Sobrescritas que referenciem IDs removidos de um cenário editado posteriormente → ignoradas silenciosamente (sem erro e sem alterar o cenário).
- **Rationale:**
  - Garante `FR-003`, `FR-009`, `FR-013`, `FR-014` e `SC-004` (cenário-base 100% inalterado byte a byte).
  - Permite editar cenários limpos no futuro sem quebrar sessões salvas anteriormente.
- **Alternatives considered:**
  - *Clonar o cenário inteiro dentro da sessão:* rejeitado por duplicar dados, impedir melhorias pontuais no cenário-base e dificultar a reconciliação de sobrescritas.

---

### R-09 — Resolução Dual-Mode de Assets em Build Standalone Windows Exportada

- **Decision:** Preparar o código de carregamento de ativos para funcionar tanto em desenvolvimento (editor/console Godot) quanto em build Windows exportada (`.exe` + `.pck`):
  - Em `AppBootstrap.ResolvePacksDiskDirectory()`: testar primeiro `ProjectSettings.GlobalizePath("res://assets/packs")`; se o diretório não existir no disco (típico de build exportada com `.pck`), usar `Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath()) ?? AppContext.BaseDirectory, "assets", "packs")`.
  - Em `SceneAssetLoader.LoadInternalPackedScene()` e `LoadThumbnail()`: priorizar caminhos `res://assets/packs/<packId>/<relativePath>` via `ResourceLoader.Exists`/`Load<PackedScene>` e `Image`/`ResourceLoader.Load<Texture2D>` quando dentro do `.pck`, mantendo fallback para leitura em disco (`packRoot`).
  - No script de empacotamento (`tools/packaging/package-windows.ps1`), copiar `assets/packs/*/pack.json` e `assets/packs/*/thumbnails/*.png` para `<OutputDir>/assets/packs/` ao lado do executável exportado (garantindo que `JsonAssetCatalog` em C# puro continue lendo os manifestos offline sem nenhuma dependência de `Godot`).
- **Rationale:**
  - Corrige uma limitação real identificada na inspeção atual de `AppBootstrap.cs` e `SceneAssetLoader.cs` antes que o pacote Windows seja testado em máquina limpa.
  - Preserva 100% do isolamento de camadas (`JsonAssetCatalog` continua em `RpgForge.Infrastructure` sem nenhuma referência a `Godot`).
- **Alternatives considered:**
  - *Mover leitura de `pack.json` para `Godot.FileAccess` dentro de `Infrastructure`:* rejeitado por violar o Princípio I da Constituição.

---

### R-10 — Pipeline Reproduzível de Empacotamento Windows 64-bit com Detecção de Pré-Requisitos (Q5 Opção A)

- **Decision:** Entregar:
  1. `src/RpgForge.Presentation/export_presets.cfg` com preset `Windows Desktop (x64)` configurado para exportação Windows x64 `.NET 10` (`win-x64`) autocontida (`dotnet/embed_build_outputs=true`, `binary_format/architecture="x86_64"`, `include_filter` para `localization/translations.csv` e `assets/packs/*`).
  2. `tools/packaging/package-windows.ps1` (compatível com Windows PowerShell 5.1; flags `-Version`, `-CheckOnly`, `-SkipInstaller`, `-GodotExe`, `-OutputDir`): localiza o binário real `Godot_v4.8-stable_mono_win64_console.exe` (recusando o link quebrado `WinGet\Links\godot.exe`), valida `.NET 10 SDK`, templates de exportação (`%APPDATA%\Godot\export_templates\4.8.stable.mono`) e compilador Inno Setup (`ISCC.exe`); em `-CheckOnly` valida estrutura de `export_presets.cfg`, `rpg-forge-setup.iss` e status dos pré-requisitos retornando `0`; em modo completo roda build + testes, exporta a build autocontida, copia manifestos/thumbnails auxiliares, gera `RPG-Forge-<version>-win-x64-portable.zip` + arquivo `.sha256` e compila automaticamente o instalador quando `ISCC.exe` estiver instalado (ou conclui informando com clareza o passo de instalação do Inno Setup).
  3. `tools/packaging/rpg-forge-setup.iss` (Inno Setup 6): `PrivilegesRequired=lowest`, `ArchitecturesAllowed=x64compatible`, idioma `BrazilianPortuguese`, atalho no Menu Iniciar, atalho opcional na Área de Trabalho e desinstalador limpo.
- **Rationale:**
  - Verificado no ambiente local em `2027-01-01`: `.NET 10.0.405` e `Godot 4.8.stable.mono` estão instalados, enquanto `%APPDATA%\Godot\export_templates` está vazio e `ISCC.exe` não está instalado. A abordagem Q5 Opção A entrega um pipeline real, testável e sem bloqueio artificial no repositório, deixando tudo pronto para gerar `.zip` e `.exe` assim que os templates/Inno Setup estiverem presentes.
- **Alternatives considered:**
  - *Exigir download externo manual antes de aprovar M3:* rejeitado na clarificação Q5 (Opção B).
  - *Adiar o script do instalador para a Onda 1:* rejeitado na clarificação Q5 (Opção C).
