# RPG Forge (codinome provisório) Constitution

## Core Principles

### I. Separação Estrita entre Núcleo C# (.NET) e Engine Godot
- Toda lógica de domínio, entidades, parser de dados, casos de uso, comandos de sessão e persistência DEVE residir em projetos C# (.NET) puros (`Domain`, `Application`, `Infrastructure`) sem qualquer dependência do namespace `Godot`.
- A camada `Presentation` (Godot 4.6+ .NET) DEVE atuar exclusivamente como interface visual, renderização 3D, entrada de usuário e projeção de estado, sendo PROIBIDO mutar estado de domínio diretamente a partir de nós ou controles da engine.

**Justificativa:** Garante testabilidade rápida fora da engine (`NFR-005`), manutenibilidade independente entre camadas (`NFR-004`) e longevidade do núcleo C# caso a camada de apresentação evolua.

### II. Arquitetura Local-First e Persistência Confiável
- Todas as funcionalidades essenciais DEVEM operar 100% localmente e offline, sem exigir conta, internet ou servidor.
- Projetos DEVEM ser armazenados como pastas locais com documentos JSON legíveis e explicitamente versionados (`schemaVersion`), utilizando obrigatoriamente escrita atômica (arquivo temporário + substituição) e tratamento gracioso de referências ausentes ou corrompidas.
- A hierarquia de dados DEVE separar estritamente `Projeto` → `Personagens` (`PJ`/`NPC`/`Inimigo`), `Cenários` (modelos limpos reutilizáveis) e `Sessões` (instâncias jogáveis com estado de miniaturas, visibilidade, iniciativa e histórico de dados), garantindo que jogar uma sessão NUNCA sobrescreva o cenário-base.

**Justificativa:** Protege contra perda ou corrupção de dados (`NFR-003`), preserva portabilidade/offline-first (`D-04`, `D-28`) e mantém cenários reutilizáveis entre múltiplas sessões.

### III. Identidade PSX Modernizada, Multi-Ambientação e UI Limpa
- A direção visual 3D DEVE seguir o padrão PSX Modernizado (base nítida estilo `Ref3.webp` com geometria low-poly, texturas *nearest-neighbor* e iluminação dinâmica atmosférica + presets opcionais de pós-processamento retrô com *downscale*, *dithering* e *vertex snap*), sendo PROIBIDO migrar para fotorealismo.
- O produto DEVE suportar múltiplas ambientações sem restringir-se à fantasia medieval, organizando assets por metadados/tags múltiplas sobre um contrato aberto de `asset-pack` com liberdade total para misturar temas na mesma cena ou personagem.
- A interface (UI) DEVE adotar visual moderno, escuro e legível com *progressive disclosure* (atendendo iniciantes e experientes); todos os textos visíveis (incluindo o nome de exibição do produto, mantido provisoriamente como `RPG Forge`) DEVEM passar por infraestrutura de localização (`i18n`, idioma inicial `pt-BR`), sendo PROIBIDAS strings hardcoded na UI.

**Justificativa:** Assegura consistência estética (`P1`, `D-11`), liberdade temática (`P2`, `D-20`), conforto de leitura em uso prolongado (`D-08`) e baixo custo para tradução futura (`D-09`) e renomeação comercial (`D-06`).

### IV. Pipeline Modular Padronizado de Assets 3D (`glTF 2.0`)
- Personagens humanoides DEVEM compartilhar um esqueleto padrão único com 2 silhuetas base (Corpo A e Corpo B), costuras padronizadas, troca de segmentos de malha e anexos rígidos (`BoneAttachment3D`) para evitar *clipping*; o Character Creator do MVP é estritamente humanoide, enquanto criaturas/não humanoides entram no Session Mode como modelos prontos móveis.
- `glTF 2.0` (`.glb` binário autocontido preferencial + `.gltf` suportado) DEVE ser o formato oficial único do pipeline interno e de importação externa.
- Todos os assets do pipeline híbrido (personagens/roupas autorais no Blender + estruturas/props CC0/licenciados adaptados) DEVEM obedecer ao guia de normalização (escala `1 unidade = 1 metro`, pivôs padronizados, texturas *nearest-neighbor*, shader PSX unificado e registro auditável de licença/atribuição).

**Justificativa:** Evita incompatibilidade de rigs, *clipping* e desarmonia visual entre assets de fontes distintas (`D-02`, `D-03`, `D-22`, `NFR-007`), mantendo a produção viável.

### V. Agnóstico a Sistemas de Regras e Escopo Controlado
- O produto NÃO DEVE implementar motor de regras de RPG, criador de sistemas comerciais, cálculos automáticos de dano/combate, IA generativa, editor de modelagem/escultura 3D, editor de animações, marketplace ou sistema narrativo completo.
- Fichas de personagem DEVEM conter apenas campos descritivos fixos + campos livres informativos (chave-valor sem fórmulas); rastreadores de sessão (iniciativa manual, 1–2 barras/contadores livres, etiquetas livres de condição) DEVEM permanecer 100% manuais e agnósticos.
- Nenhuma funcionalidade DEVE ser incorporada apenas por ser comum em outros VTTs; recursos como Fog of War, Tela dos Jogadores, grade hexagonal, dados 3D físicos e multiplayer DEVEM permanecer estritamente em suas respectivas ondas pós-MVP.

**Justificativa:** Mantém o foco na criação visual e uso prático na mesa (`P3`, `P8`), prevenindo inflação de escopo que comprometa o MVP.

### VI. Segurança por Construção em Entradas e Arquivos Externos
- O sistema de dados DEVE usar parser próprio seguro em C# puro (PROIBIDO `eval` ou execução dinâmica de código), aplicando limites rígidos (`1..100` dados, `2..1000` faces, limite de tamanho/profundidade de expressão, tratamento seguro de divisão por zero e arredondamento inteiro documentado).
- Toda importação externa de modelos `.glb`/`.gltf` (limitada no MVP a objetos estáticos de cenário e miniaturas prontas) DEVE passar por validação estrita antes da instanciação na engine (formato, tamanho máximo de arquivo, limite de triângulos/texturas e sanitização contra *path traversal* na cópia para a pasta do projeto).

**Justificativa:** Mitiga travamentos, esgotamento de memória, execução arbitrária de código e escrita indevida em disco ao processar entradas do usuário (`NFR-006`, `D-21`, `D-29`, `D-30`).

### VII. Prontidão para Multiplayer sem Antecipar Rede
- Toda mutação relevante de cena e sessão (`AddToken`, `MoveToken`, `SetVisibility`, `ToggleInteractiveObject`, `UpdateInitiative`, `RollDice`, entre outras) DEVE ser modelada como comando explícito e serializável na camada `Application` operando sobre entidades identificadas por `Guid` estável e metadado opcional de autoria/dono (sustentando também *Undo/Redo* local).
- É PROIBIDO introduzir código de rede, sockets, protocolo cliente-servidor, loopback de rede, lobbies ou autenticação no MVP.

**Justificativa:** Viabiliza evolução futura para multiplayer online (Onda 3) sem refatoração estrutural e entrega *Undo/Redo* e testabilidade já no MVP (`P6`, `NFR-010`, `D-36`).

### VIII. Testabilidade Pura e Entrega em Vertical Slice
- As camadas `Domain`, `Application` e `Infrastructure` DEVEM possuir cobertura automatizada rápida via `dotnet test` (xUnit) cobrindo parser de dados, serialização/migração/escrita atômica JSON, comandos de cena/sessão, catálogo por tags e validadores de importação `.glb`, sem dependência de inicialização do Godot.
- O desenvolvimento DEVE avançar em Vertical Slice convergindo para o fluxo ponta-a-ponta do MVP (incluindo parser textual e histórico de dados), validado por roteiro estruturado de *smoke test* manual na engine Godot antes de cada marco.

**Justificativa:** Reduz risco de integração tardia, protege o núcleo crítico com feedback rápido e valida o valor central do produto logo no primeiro marco (`D-05`, `D-34`, `NFR-005`).

## Restrições Técnicas, Desempenho e Distribuição

- **Stack obrigatória:** C# (.NET moderno), Godot 4.6+ .NET (MIT), `glTF 2.0`, JSON versionado, xUnit (`dotnet test`). Exportação Web/HTML5 em C# está explicitamente fora de escopo.
- **Plataforma e portabilidade:** Windows é a plataforma oficialmente validada e empacotada no MVP (build autocontida com runtime .NET embutido via instalador Windows simples + `.zip` portável em GitHub Releases / itch.io); é PROIBIDO introduzir dependências de APIs exclusivas de Windows que impeçam a futura compilação para Linux e macOS (Onda 2).
- **Hardware-alvo e metas de desempenho:** Alvo mínimo em PC/Notebook quad-core, 8 GB RAM e GPU Vulkan 1.2 / Direct3D 12 (integrada recente como Intel Iris Xe / Ryzen Vega ou dedicada de entrada GTX 1050+); a aplicação DEVE manter ≥ 60 FPS em 1080p numa cena típica (~500 objetos modulares e ~20 miniaturas) no renderizador `Forward+` (com opção de qualidade reduzida) e carregamento de projeto/cena em < 3 segundos.
- **Alinhamento de roadmap:** MVP (Vertical Slice com parser textual, núcleo curado em 3 eixos, câmera dupla, pavimentos discretos, grade quadrada opcional e importação estática `.glb`) → Onda 1 (dados 3D físicos + sets cosméticos + operadores avançados + gerenciador de `asset-packs`/ambientações offline) → Onda 2 (Tela dos Jogadores + Fog of War manual + Linux/macOS + `en-US` + grade hexagonal + importação rigada/novas silhuetas + testes *headless*) → Onda 3 (Multiplayer online sobre comandos de `Session`).

## Fluxo de Desenvolvimento e Portões de Qualidade

- **Portão M0 obrigatório:** Antes da produção em escala de roupas e acessórios, o protótipo vertical de rig modular (Blender → `.glb` → Godot `Skeleton3D`/`BoneAttachment3D` com 2 silhuetas, 2 roupas, 2 anexos rígidos e ciclo `Idle`) DEVE ser validado.
- **Portões obrigatórios em toda feature/PR:**
  1. Zero referências a `Godot` em `Domain`, `Application` e `Infrastructure`.
  2. Suíte `dotnet test` 100% verde para novas regras, parser, persistência, comandos e validadores.
  3. Zero strings de interface fora do sistema `i18n`.
  4. Registro de licença e conformidade ao guia de normalização para qualquer novo asset 3D.
  5. Verificação de orçamento de desempenho e execução do roteiro de *smoke test* do Vertical Slice.
- **Fluxo Spec Kit:** Toda funcionalidade DEVE seguir `speckit-specify` → `speckit-plan` (com `Constitution Check`) → `speckit-tasks` → `speckit-implement`, referenciando `docs/context/visao-produto-v1.0.md` e esta Constituição.

## Governance

- Esta Constituição prevalece sobre práticas ad-hoc, atalhos de implementação e conveniências locais.
- **Versionamento semântico:** `MAJOR` para remoção ou redefinição incompatível de princípio; `MINOR` para adição de princípio ou expansão material de regra; `PATCH` para esclarecimentos e ajustes editoriais.
- **Processo de emenda:** Qualquer alteração exige justificativa documentada, registro de decisão/ADR correspondente, plano de migração quando impactar schemas JSON ou contratos de assets e aprovação explícita do mantenedor.
- **Conformidade:** Todo planejamento (`/speckit-plan`), análise (`/speckit-analyze`) e revisão de código DEVE verificar conformidade com os 8 princípios; qualquer exceção temporária DEVE ser registrada com justificativa técnica explícita. Para orientação de contexto e histórico de decisões, consultar `docs/context/visao-produto-v1.0.md` e `docs/grill-me-decisoes.md`.

**Version**: 1.0.0 | **Ratified**: 2026-12-30 | **Last Amended**: 2026-12-30
