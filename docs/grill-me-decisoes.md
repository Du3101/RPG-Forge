# Grill-Me — Registro de Decisões do Produto

- **Documento base:** `docs/context/visao-produto-v0.1.md`
- **Status:** Aprovado pelo usuário — consolidado em `docs/context/visao-produto-v1.0.md` (**43/43** questões da Seção 13 + pontos complementares resolvidos)
- **Objetivo:** Consolidar todas as decisões confirmadas pelo usuário durante o Grill-Me para produzir a **Visão do Produto v1.0**, preservando as decisões já fixadas e rastreando as 43 questões abertas da Seção 13.

---

## 1. Decisões pré-confirmadas (preservadas da v0.1)

- **Linguagem principal:** C# (.NET)
- **Identidade visual:** Estética **PSX Modernizado / Stylized Retro 3D** (não fotorealista)
- **Ambientações:** Múltiplas ambientações (não restrito à fantasia medieval)
- **Personagens:** Humanoides modulares
- **Regras de RPG:** Sem motor de sistemas de regras comerciais ou criador de sistemas
- **Operação inicial:** Local primeiro (sem servidor/multiplayer obrigatório no MVP; arquitetura preparada para multiplayer futuro)
- **Câmeras:** Câmera dupla (superior/isométrica + câmera livre)
- **Sistema de dados:** Parser próprio/seguro de expressões personalizadas de dados

---

## 2. Fatos técnicos verificados no início do Grill-Me

- **Ambiente local:** Windows com `.NET SDK 11.0.101` instalado; `godot` e `blender` ainda não estão no `PATH`; repositório limpo apenas com `docs/` e `.specify/`.
- **Referências visuais reais em `docs/context/refs/`:** os arquivos são `Ref1.webp`, `Ref2.webp` e `Ref3.webp` (corrigir referência desatualizada `image(3..5).webp` ao consolidar a Visão v1.0).
  - `Ref1.webp`: low-poly com feições faciais pintadas em textura, camadas de roupa limpas na silhueta e viewport fortemente pixelado.
  - `Ref2.webp`: silhueta marcante com volumes de equipamento bem recortados (colete, joelheiras, luvas, botas) e iluminação direcional colorida.
  - `Ref3.webp`: cenário urbano PSX modernizado com geometria simples, texturas *nearest-neighbor* e iluminação dinâmica moderna (luzes pontuais, sombras, névoa/entardecer) em viewport mais limpo.
- **Verificação oficial de engines C# (2026):**
  - **Godot 4.6+ .NET:** licença MIT; suporte desktop C# maduro (Windows/Linux/macOS); **Web/HTML5 em C# não suportado** em Godot 4; mobile experimental; possui `GLTFDocument`/`GLTFState` nativo para importação glTF em runtime, `Skeleton3D`/`BoneAttachment3D` e sistema de UI (`Control`) maduro para ferramentas desktop. Baseline de SDK `.NET 8+` (4.6) migrando para `.NET 10+` (4.7+).
  - **Stride 3D (4.4 estável / 4.5 beta):** 100% C#/.NET 10 nativo (MIT), editor cross-platform Avalonia em beta na 4.5; comunidade menor; UI de editor complexo e glTF em runtime dependem mais de extensões da comunidade.
  - **Unity 6 LTS:** Personal gratuito até US\$ 200 mil/ano (sem Runtime Fee), porém proprietária e ainda em transição de Mono (`.NET Standard 2.1` / C# 9) para CoreCLR (previsto nativo no Unity 7).

---

## 3. Decisões confirmadas por rodada

### Rodada 1 — Maiores riscos técnicos e recorte do MVP

#### D-01 — Engine 3D (Questão #32)
- **Decisão:** Adotar **Godot 4.6+ .NET** como engine 3D da camada `Presentation`.
- **Justificativa e consequências:**
  - Licença aberta (MIT) e suporte maduro a C# em desktop.
  - Sistema de UI nativo (`Control`) adequado para aplicativos estilo editor (Character Creator, Scene Builder, Session Mode).
  - Importação glTF 2.0 nativa em runtime (`GLTFDocument`), facilitando catálogo modular e futura importação externa.
  - Restrição conhecida aceita: **sem exportação Web/HTML5 em C#** no Godot 4 (compatível com a estratégia desktop local-first).
  - Lógica de `Domain` e `Application` permanecerá em projetos C# puros desacoplados da engine.

#### D-02 — Arquitetura técnica de encaixe modular de personagens (Questões #9 e #10)
- **Decisão:** **Esqueleto padrão único + troca de segmentos de malha** (cabeça, tronco, pernas, mãos/luvas, pés/calçados) **+ anexos rígidos presos a ossos** (*BoneAttachment* para cabelos, chapéus, óculos, mochilas, coldres, armas e acessórios externos).
- **Justificativa e consequências:**
  - Evita *clipping* de pele atravessando roupas sem exigir sistema complexo de camadas sobrepostas e máscaras de ocultação no MVP.
  - Permite combinar livremente peças de diferentes ambientações (ex.: calça tática + casaco medieval + mochila sci-fi) desde que respeitem o mesmo esqueleto e pontos de corte padrão.
  - Roupas em múltiplas camadas no mesmo segmento (ex.: camisa + jaqueta aberta) serão tratadas como variantes de segmento de tronco ou peças rígidas anexadas, mantendo o pipeline viável.

#### D-03 — Origem e pipeline de produção da biblioteca inicial de assets 3D (Questão #37)
- **Decisão:** **Pipeline híbrido** — base humanoide, esqueleto padrão e peças modulares de personagem produzidos **autoralmente no Blender**, combinados com **estruturas arquitetônicas e props CC0/licenciados** curados e adaptados ao mesmo padrão de escala, pivô, textura low-res e shader PSX.
- **Justificativa e consequências:**
  - Protege a parte tecnicamente mais crítica (compatibilidade do rig e cortes modulares dos personagens).
  - Torna viável entregar biblioteca útil em múltiplas ambientações sem travar o projeto modelando todos os objetos de cenário do zero.
  - Exige documentação de guia técnico de assets (escala, orientação, pivôs, texturas) e registro de licenças/atribuições de todos os assets de terceiros adaptados.

#### D-04 — Estratégia de persistência e versionamento local (Questões #33, #34 e #35)
- **Decisão:** **Pasta de projeto com documentos JSON versionados (`schemaVersion`) + escrita atômica e referências/thumbnails locais**.
- **Justificativa e consequências:**
  - Projetos armazenados como diretório estruturado (metadados do projeto + subpastas de personagens, cenas e sessões em arquivos JSON legíveis e versionados).
  - Proteção contra corrupção via escrita atômica (arquivo temporário + substituição) e estratégia simples de backup.
  - Facilita testes automatizados em C# puro, inspeção manual, controle de versão (Git) e futura exportação/compartilhamento individual de personagens ou cenas.
  - Exige validação de referências na abertura (tratamento gracioso para asset/personagem ausente ou movido).

#### D-05 — Recorte do MVP e alinhamento de roadmap (Seção 5.2 vs Seção 12)
- **Decisão:** **Vertical Slice integrado no MVP**, preservando integralmente o fluxo ponta-a-ponta da **Seção 5.2** (criar e personalizar personagem → salvar → construir e salvar cenário → abrir sessão → inserir e movimentar miniatura → realizar rolagem personalizada de dados com **parser + exibição detalhada + histórico textual**), deixando **dados 3D físicos e personalização visual de dados (FR-018)** para release pós-MVP.
- **Justificativa e consequências:**
  - Resolve a divergência entre a Seção 5.2 (`FR-015`/`FR-016` no primeiro produto funcional) e a Seção 12 (que adiava dados para a Release 4).
  - A Seção 12 será reformulada na Visão v1.0 para refletir entregas incrementais convergindo para o MVP completo (com parser textual) e releases posteriores para aprofundamento (dados 3D físicos, mais ferramentas de cena/sessão, mais ambientações e multiplayer).

### Rodada 2 — Produto, Experiência e Plataforma

#### D-06 — Nome do produto (Questão #1)
- **Decisão:** Manter **`RPG Forge` como codinome provisório** durante a fase de produto/desenvolvimento inicial e definir o nome comercial oficial posteriormente (após verificação de marca/domínio).
- **Justificativa e consequências:**
  - Evita travar a Visão v1.0 por questões de branding/registro de marca e impede colisão precipitada com produtos existentes.
  - O nome de exibição ficará centralizado em configuração/localização (`i18n`), sem exigir refatoração futura.

#### D-07 — Público prioritário (Questão #2)
- **Decisão:** **Ambos (mestres iniciantes e experientes)**, adotando ergonomia de *progressive disclosure*: fluxo guiado e presets prontos por padrão para iniciantes, com controles avançados, ajustes precisos e atalhos acessíveis para experientes.
- **Justificativa e consequências:**
  - Honra a proposta de valor da Seção 1.2 (acessível sem conhecimento prévio de modelagem 3D) sem limitar o controle de mestres veteranos.

#### D-08 — Identidade visual da interface / UI (Questão #3)
- **Decisão:** **UI moderna limpa de software criativo** (tema escuro legível e funcional), deixando a estética PSX brilhar no viewport 3D.
- **Justificativa e consequências:**
  - Prioriza legibilidade e conforto visual em sessões longas, edição de fichas e listas de assets, aproveitando nativamente os controles `Control` do Godot com baixo custo de arte 2D no MVP (possibilidade futura de temas/acentos retrô sutis sem alterar layout).

#### D-09 — Idioma inicial da aplicação (Questão #4)
- **Decisão:** **Português do Brasil (`pt-BR`)** como idioma inicial no MVP, construindo toda a UI com **infraestrutura de localização (`i18n` / chaves de tradução)** desde o início.
- **Justificativa e consequências:**
  - Acelera validação com o público local e mantém baixo custo para adicionar Inglês (`en-US`) e outros idiomas após o MVP sem retrabalho estrutural.

#### D-10 — Plataforma desktop alvo da v1 (Questão #5)
- **Decisão:** **Windows** como plataforma oficialmente validada e empacotada no MVP, mantendo **código, caminhos de arquivo e shaders portáveis** para viabilizar builds Linux e macOS pós-MVP.
- **Justificativa e consequências:**
  - Concentra testes e empacotamento no ambiente real disponível no desenvolvimento, evitando custos/bloqueios imediatos de QA multiplataforma e assinatura/notarização macOS, sem introduzir dependências exclusivas de Windows.

### Rodada 3 — Calibração Visual PSX e Character Creator

#### D-11 — Calibração técnica do visual PSX modernizado no viewport (Refs 1–3 / P1 / NFR-001)
- **Decisão:** **Base nítida estilo `Ref3.webp`** (resolução limpa + geometria low-poly + texturas *nearest-neighbor* + iluminação dinâmica atmosférica com sombras/luzes pontuais/névoa) **+ presets/toggle opcionais de pós-processamento PSX** (redução de resolução, *dithering* e *vertex snap* opcional).
- **Justificativa e consequências:**
  - Garante alta legibilidade no Scene Builder e na câmera isométrica do Session Mode, mantendo fidelidade à atmosfera de `Ref3` e permitindo ativar o efeito retrô mais intenso de `Ref1`/`Ref2` sob demanda.

#### D-12 — Modelos humanoides básicos e tipos corporais no MVP (Questões #6 e #7)
- **Decisão:** **2 silhuetas base compartilhando o mesmo esqueleto** (Corpo A e Corpo B) com costuras de encaixe padronizadas + ajuste de altura e variação de tons de pele.
- **Justificativa e consequências:**
  - Evita explosão combinatória de modelagem sob D-02, mantendo cabeças, cabelos, calçados, mãos e acessórios compartilháveis entre as duas silhuetas.
  - Tipos corporais adicionais (ex.: robusto/corpulento) ficam como expansão futura sobre o mesmo esqueleto.

#### D-13 — Proporções corporais e características faciais (Questão #8)
- **Decisão:** **Presets de cabeça low-poly + texturas faciais combináveis (estilo `Ref1.webp`) + paletas de cores customizáveis + escala global controlada de altura/porte** (sem escultura facial detalhada nem BlendShapes complexos sincronizados por roupa no MVP).
- **Justificativa e consequências:**
  - Mantém fidelidade à estética PSX, elimina riscos de brechas nas costuras ou desencaixe de acessórios e agiliza a criação de personagens/NPCs.

#### D-14 — Estrutura da ficha de informações do personagem (Questão #11)
- **Decisão:** **Campos descritivos fixos essenciais** (`Nome`, `Tipo: PJ/NPC/Inimigo`, `Idade`, `Ocupação/Função`, `Descrição física`, `Personalidade`, `História`, `Equipamentos`, `Anotações`) **+ seção opcional de campos livres simples (chave-valor informativos, sem cálculos nem regras automáticas)**.
- **Justificativa e consequências:**
  - Suporta qualquer sistema de RPG sem violar a decisão de não implementar motor de regras, tornando a ficha realmente útil na mesa durante o Session Mode.

#### D-15 — Personagens não humanoides na v1 (Questão #12)
- **Decisão:** **Character Creator 100% focado em humanoides modulares no MVP**, porém o **Session Mode permite instanciar modelos prontos de criaturas, animais ou robôs da biblioteca como miniaturas/tokens móveis** (com nome, escala/cor e ficha básica).
- **Justificativa e consequências:**
  - Preserva o rig único humanoide (D-02) sem impedir o uso de monstros, animais ou drones em sessões de fantasia, horror paranormal ou ficção científica.

### Rodada 4 — Scene Builder (Construção, Grade, Ambientes e Pavimentos)

#### D-16 — Grade vs posicionamento livre na construção (Questão #13)
- **Decisão:** **Modo híbrido** — *grid snap* configurável (incrementos de posição e ângulo) ativo por padrão para alinhamento arquitetônico, com **alternância instantânea para posicionamento livre** na decoração e ajustes finos.
- **Justificativa e consequências:**
  - Combina facilidade para iniciantes (D-07) na montagem de pisos/paredes sem frestas com naturalidade orgânica para objetos decorativos (estilo `Ref3.webp`).

#### D-17 — Construção de terrenos, paredes e estruturas (Questão #14)
- **Decisão:** **Peças arquitetônicas modulares pré-prontas** (pisos, paredes, paredes com porta/janela, pilares, escadas, telhados, rampas e blocos de desnível) sobre plano-base configurável (sem desenho procedural de paredes nem escultura *heightmap* no MVP).
- **Justificativa e consequências:**
  - Evita transformar o editor em ferramenta de modelagem 3D (P8), mantém serialização simples em JSON (D-04) e preserva total fidelidade às formas limpas da estética PSX.

#### D-18 — Ferramentas para ambientes internos e externos (Questão #15)
- **Decisão:** **Conjunto unificado essencial** suportando interiores e exteriores na mesma cena: presets de céu/atmosfera e neblina, luz global direcional, luzes pontuais/spot posicionáveis e peças de solo/estruturas fecháveis (sem pincéis de folhagem em massa, clima animado ou estradas por spline no MVP).
- **Justificativa e consequências:**
  - Reproduz com baixo esforço a iluminação atmosférica de `Ref2` e `Ref3` em todas as ambientações previstas.

#### D-19 — Funcionamento de pavimentos / múltiplos andares (Questão #16)
- **Decisão:** **Camadas discretas de pavimento** (`Térreo`, `1º Andar`, `2º Andar`...) com altura padrão configurável + controle rápido de visibilidade para exibir até o andar ativo (ocultando andares superiores/telhados durante edição e mestragem).
- **Justificativa e consequências:**
  - Suporta sobrados, tavernas de dois andares e varandas elevadas (`Ref3.webp`) apenas com índice de pavimento no JSON (`FloorIndex`) e controle de visibilidade na engine, sem necessidade de *shaders* complexos de recorte dinâmico.

### Rodada 5 — Biblioteca de Assets, Ambientações Iniciais e Importação Externa

#### D-20 — Organização dos conjuntos de assets (Questão #17)
- **Decisão:** **Catálogo orientado a metadados e tags múltiplas** (Categoria estrutural + Tags de Ambientação + Slot/Tipo + Busca e Favoritos), permitindo combinar livremente peças de qualquer ambientação na mesma cena ou personagem.
- **Justificativa e consequências:**
  - Evita duplicação de objetos compartilhados entre temas (ex.: Contemporâneo/Horror/Paranormal), preserva liberdade criativa (P2) e facilita a inclusão futura de pacotes externos.

#### D-21 — Importação de modelos 3D externos (Questão #18 / FR-020)
- **Decisão:** **Importação no MVP habilitada apenas para objetos estáticos de cenário e miniaturas prontas (props/criaturas)**, com validação de segurança/limites (NFR-006: tamanho de arquivo, contagem de triângulos, sanitização de caminhos e cópia para a pasta do projeto) e ajuste básico de escala/pivô/material PSX; **importação de peças modulares rigadas para o Character Creator fica para pós-MVP**.
- **Justificativa e consequências:**
  - Aproveita o `GLTFDocument` nativo do Godot 4 (D-01) com risco contido, reduz a pressão sobre o tamanho da biblioteca embutida inicial e evita validação complexa de esqueletos arbitrários no MVP.

#### D-22 — Formatos de arquivo 3D aceitos (Questão #19)
- **Decisão:** Padronizar **`glTF 2.0`** (`.glb` binário autocontido como formato preferencial + `.gltf` suportado) tanto no pipeline interno quanto na importação externa.
- **Justificativa e consequências:**
  - Elimina dependências proprietárias (FBX) e problemas de texturas externas quebradas (OBJ), garantindo pipeline único, seguro e nativo no Godot 4 e no Blender.

#### D-23 — Escopo e tamanho inicial da biblioteca de assets no MVP (Questão #20)
- **Decisão:** **Núcleo curado enxuto organizado em 3 grandes eixos de ambientação** (~80–120 peças de cenário + ~40–60 peças modulares de personagem + ~6–10 criaturas/modelos prontos): **Urbano / Horror-Paranormal**, **Fantasia Medieval** e **Sci-Fi / Cyberpunk**.
- **Justificativa e consequências:**
  - Cobre visualmente os 6 gêneros previstos na Seção 3.2 por meio de 3 kits coesos e reutilizáveis, mantendo o esforço de arte proporcional ao Vertical Slice do MVP (D-05).

### Rodada 6 — Session Mode / Mestragem

#### D-24 — Recursos indispensáveis de sessão local (Questão #21)
- **Decisão:** Além de miniaturas, câmera dupla, pavimentos, ficha rápida e dados, incluir no MVP um **pacote enxuto de mesa local**: **régua de medição de distância 3D**, **troca rápida de cena e de presets de clima/iluminação** e **alternância simples de objetos interativos** (abrir/fechar portas, ligar/desligar luzes). Segunda janela ("Tela dos Jogadores"), áudio/trilha e VFX de área ficam para pós-MVP.
- **Justificativa e consequências:**
  - Garante fluidez real em uma sessão de mesa sem inflar o MVP com duplo viewport ou engine de áudio.

#### D-25 — Controle de iniciativa, PV e condições (Questão #22)
- **Decisão:** **Rastreadores leves e 100% agnósticos a sistema**: fila manual de turnos/iniciativa (ordenável por valor livre), **1 a 2 barras/contadores visuais opcionais na miniatura** (rótulo e valores livres) e **etiquetas livres de condição** (sem cálculos nem automação de regras).
- **Justificativa e consequências:**
  - Atende combates de qualquer sistema de RPG preservando integralmente a decisão de não construir motor de regras (P8 / Regra 3).

#### D-26 — Posicionamento de miniaturas e grade tática (Questões #23 e #24)
- **Decisão:** **Movimentação híbrida** (arraste livre + *snap* opcional à grade + suporte a pisos/elevações) com **grade tática quadrada opcional** sobreposta no MVP; **grade hexagonal adiada para pós-MVP**.
- **Justificativa e consequências:**
  - Alinha-se ao *grid snap* quadrado do Scene Builder (D-16) e atende tanto mesas táticas quanto narrativas sem duplicar sistemas de coordenadas no MVP.

#### D-27 — Ferramentas de visibilidade e ocultação (Questão #25)
- **Decisão:** **Ocultação manual direta** de miniaturas, objetos/grupos e pavimentos (D-19) no MVP; **Fog of War (manual ou dinâmico) adiado** para quando houver modo multi-tela ("Tela dos Jogadores") ou multiplayer.
- **Justificativa e consequências:**
  - Evita construir sistemas pesados de visibilidade antes de existir separação real entre visão do mestre e visão dos jogadores (Regra 11).

#### D-28 — Organização de projetos/campanhas, sessões, NPCs e personagens (Questão #26 / FR-019)
- **Decisão:** **Hierarquia enxuta:** `Projeto` (1 pasta local, representando campanha ou *one-shot*) contendo `Personagens` (classificados como `PJ`, `NPC` ou `Inimigo`) + `Cenários` (modelos limpos reutilizáveis) + `Sessões` (instâncias jogáveis que salvam miniaturas, posições, visibilidade, iniciativa e histórico de dados sem sobrescrever o cenário-base), com ação simples de exportar/importar personagem entre projetos.
- **Justificativa e consequências:**
  - Separa template de mapa do estado da partida, mantém a portabilidade por pasta (D-04), prepara a entidade `Session` para multiplayer futuro e evita expandir para sistema de gestão narrativa (Seção 8).

### Rodada 7 — Sistema de Dados

#### D-29 — Gramática básica e limites de segurança do parser (Questão #27)
- **Decisão:** **Gramática padrão de VTT com limites de segurança**: `NdX` para qualquer número positivo de faces dentro de limites seguros (ex.: 1–100 dados e 2–1000 faces) + `d%` (= `d100`) + múltiplos grupos combinados + modificadores inteiros + rótulo textual opcional (ex.: `1d20 + 5 Percepção`), sem referências acopladas à ficha (`@Atributo`) no MVP.
- **Justificativa e consequências:**
  - Cobre praticamente qualquer dado de RPG com proteção contra entradas abusivas (NFR-006) em parser C# puro 100% testável (NFR-005).

#### D-30 — Operações matemáticas além de adição e subtração (Questão #28)
- **Decisão:** Suportar **aritmética básica completa com precedência segura** (`+`, `-`, `*`, `/` com regra explícita de arredondamento inteiro documentada, ex.: `floor`, e parênteses `(...)`) já no MVP; funções matemáticas avançadas e condicionais ficam fora do MVP.
- **Justificativa e consequências:**
  - Resolve casos cotidianos como metade/dobro de dano em poucas linhas de parser *recursive-descent* sem risco de execução arbitrária.

#### D-31 — Vantagem, desvantagem, seleção e repetição de resultados (Questão #29)
- **Decisão:** Incluir no MVP **seleção de resultados (`kh`/`kl` e `dh`/`dl`) + atalho de Vantagem/Desvantagem**; adiar **explosão (`!`), *reroll* condicional (`r`), contagem de sucessos (`>=`) e repetição em lote (`Nx(...)`)** para pós-MVP.
- **Justificativa e consequências:**
  - Atende amplamente rolagens de fantasia, horror e investigação (incluindo múltiplos d20 mantendo maior/menor e `4d6kh3`) mantendo o parser enxuto e seguro contra loops.

#### D-32 — Personalização visual dos dados (Questão #30 — Escopo pós-MVP conforme D-05)
- **Decisão:** Quando os dados 3D físicos forem entregues (pós-MVP), adotar **conjuntos (*sets*) temáticos/customizáveis de cor e material como padrão + opção de sobrescrever individualmente por tipo de dado** (ex.: destacar o `d20`).
- **Justificativa e consequências:**
  - Equilibra simplicidade de configuração com personalização expressiva sem inflar a UI cosmética.

#### D-33 — Apresentação e armazenamento dos resultados (Questão #31)
- **Decisão:** Exibir **card detalhado no painel de histórico da sessão** (expressão, rótulo, valores individuais destacando mantidos/descartados e extremos naturais, modificadores, total e horário) e **persistir o histórico no JSON da `Sessão`** com limite rotativo configurável (ex.: últimas 300 rolagens) e opção de limpar (sem painel estatístico/gráficos no MVP).
- **Justificativa e consequências:**
  - Garante rastreabilidade e continuidade entre sessões preservando arquivos JSON leves (D-04 / D-28).

### Rodada 8 — Qualidade Técnica, Hardware, Preparação Multiplayer e Distribuição

#### D-34 — Estratégia de testes (Questão #36 / NFR-005)
- **Decisão:** **Pirâmide prática**: testes unitários e de integração rápidos em C# puro (`dotnet test` / xUnit) cobrindo `Domain`, `Application` e `Infrastructure` (parser de dados, serialização/migração JSON e escrita atômica, comandos de sessão, catálogo e validação de importação glTF) + **roteiro estruturado de *smoke test* manual na engine Godot** validando o fluxo ponta-a-ponta da Seção 5.2 (testes *headless* no Godot ficam para pós-MVP).
- **Justificativa e consequências:**
  - Cumpre `NFR-005` com feedback rápido e alta cobertura no núcleo lógico sem manutenção frágil de testes de UI 3D durante o MVP.

#### D-35 — Requisitos mínimos de hardware e metas de desempenho (Questão #38 / NFR-002)
- **Decisão:** Alvo em **PC/Notebook intermediário-acessível** (CPU quad-core moderna, 8 GB RAM, GPU compatível com Vulkan 1.2 / Direct3D 12 — integrada recente como Intel Iris Xe / Ryzen Vega ou dedicada de entrada como GTX 1050+), usando renderizador `Forward+` com opção de qualidade reduzida e **metas numéricas**: **≥ 60 FPS em 1080p** em cena típica (~500 objetos e ~20 miniaturas) e carregamento de projeto/cena em **< 3 segundos**.
- **Justificativa e consequências:**
  - Aproveita a leveza natural do estilo PSX modernizado para permanecer acessível a notebooks comuns sem sacrificar a iluminação atmosférica de `Ref3.webp`.

#### D-36 — Preparação arquitetural para multiplayer sem antecipar complexidade (Questão #39 / P6 / NFR-010)
- **Decisão:** **Comandos/ações explícitas e serializáveis na camada `Application` + estado da `Session` completamente isolado da UI/Godot + IDs estáveis (`Guid`) e metadado simples de autoria/dono opcional**, mantendo **zero código ou infraestrutura de rede no MVP**.
- **Justificativa e consequências:**
  - Cumpre integralmente a Seção 11 e a Regra 6 sem antecipar rede; já entrega benefício prático imediato no MVP ao viabilizar testabilidade pura e base limpa para *Undo/Redo*.

#### D-37 — Instalação e distribuição da primeira versão (Questão #40)
- **Decisão:** **Build Windows autocontida** (runtime .NET embutido, sem exigir instalação manual do .NET SDK) distribuída via **instalador Windows simples (ex.: Inno Setup) + pacote portável `.zip`** em GitHub Releases / itch.io; publicação em loja comercial (Steam), auto-updater e assinatura de código paga ficam para pós-MVP (alinhado a D-06).
- **Justificativa e consequências:**
  - Reduz atrito para testes e adoção inicial sem custo/burocracia comercial prematura e mantém operação 100% offline (`P5`/`NFR-009`).

### Rodada 9 — Poses/Animações e Estratégia de Expansão

#### D-38 — Poses e animações de personagens/miniaturas no MVP (Seções 3.1, 8 e 10)
- **Decisão:** **Conjunto mínimo compartilhado no esqueleto humanoide padrão (D-02)**: ciclo `Idle` (respiração/postura viva) + animação básica de deslocamento + **3 a 5 poses práticas selecionáveis na sessão** (ex.: Neutro, Combate/Pronto, Sentado, Caído/Inconsciente), **sem editor de animações** (criaturas prontas da D-15 podem usar `Idle`/pose estática no MVP).
- **Justificativa e consequências:**
  - Reutilizado automaticamente por 100% dos humanoides montados no Character Creator, garantindo vida estilo PS1 com esforço único no Blender.

#### D-39 — Suporte a pacotes de assets externos (Questão #41 / NFR-008)
- **Decisão:** Projetar o catálogo interno já sobre um **formato aberto de pacote local (`asset-pack`: pasta ou `.zip` com manifesto `pack.json` + `.glb` + thumbnails)**, porém **adiar a UI de gerenciamento/instalação de pacotes externos para pós-MVP** (no MVP o usuário usa a biblioteca oficial embutida + importação individual de `.glb` conforme D-21).
- **Justificativa e consequências:**
  - Assegura extensibilidade real (`NFR-008`) sem refatoração futura e sem adicionar gestão de dependências/conflitos de pacotes no MVP.

#### D-40 — Disponibilização de novos conjuntos de ambientações (Questão #42)
- **Decisão:** Novos conjuntos temáticos pós-MVP serão entregues como **pacotes modulares instaláveis/baixáveis sob demanda** (no mesmo formato `asset-pack`), **separados do executável principal** e mantidos **100% offline após instalados**.
- **Justificativa e consequências:**
  - Evita inflar o instalador principal conforme novas ambientações surgirem e preserva o princípio local-first (`P5`/`NFR-009`).

#### D-41 — Priorização pós-primeiro lançamento / Roadmap Pós-MVP (Questão #43)
- **Decisão:** Evolução **Local-First em 3 ondas**:
  1. **Onda 1 (Pós-MVP imediato):** Dados 3D físicos + personalização visual por sets/sobrescrita (D-32 / FR-018) + modificadores avançados de dados (`!`, `r`, `>=`, `Nx`) + gerenciador de `asset-packs` externos e novos conjuntos de ambientação.
  2. **Onda 2 (Mesa Híbrida e Alcance):** Segunda janela dedicada ("Tela dos Jogadores" para TV/OBS) + Fog of War manual + builds oficiais Linux/macOS (D-10) + tradução `en-US` (D-09) + grade hexagonal (D-26) + importação de peças modulares rigadas / novas silhuetas corporais.
  3. **Onda 3 (Multiplayer Online):** Sincronização host-cliente sobre os comandos serializáveis de `Session` (D-36), visão separada de jogadores e permissões.
- **Justificativa e consequências:**
  - Entrega valor visual e prático contínuo (inclusive atendendo mesas presenciais/streaming via Tela dos Jogadores) antes de assumir a complexidade de rede distribuída.

---

## 4. Rastreabilidade das 43 questões da Seção 13

### Produto e experiência
- [x] #1 Nome oficial do produto → **D-06** (`RPG Forge` provisório)
- [x] #2 Público prioritário → **D-07**
- [x] #3 Identidade visual da interface → **D-08**
- [x] #4 Idioma inicial → **D-09**
- [x] #5 Plataformas desktop iniciais → **D-10**

### Criação de personagens
- [x] #6 Quantidade inicial de modelos humanoides básicos → **D-12**
- [x] #7 Definição dos tipos corporais → **D-12**
- [x] #8 Alteração de proporções corporais e características faciais → **D-13**
- [x] #9 Roupas/equipamentos independentes vs conjuntos predefinidos → **D-02**
- [x] #10 Compatibilidade entre roupas, corpos e acessórios → **D-02**
- [x] #11 Informações na ficha do personagem → **D-14**
- [x] #12 Suporte a personagens não humanoides na v1 → **D-15**

### Cenários
- [x] #13 Grade, posicionamento livre ou combinação → **D-16**
- [x] #14 Construção de terrenos, paredes e estruturas → **D-17**
- [x] #15 Ferramentas para ambientes internos e externos → **D-18**
- [x] #16 Funcionamento de pavimentos → **D-19**
- [x] #17 Organização dos conjuntos de assets → **D-20**
- [x] #18 Importação de modelos próprios → **D-21**
- [x] #19 Formatos de arquivo aceitos → **D-22**
- [x] #20 Tamanho inicial da biblioteca de objetos → **D-23**

### Mestragem
- [x] #21 Recursos indispensáveis para sessão local → **D-24**
- [x] #22 Controle de iniciativa, PV e condições → **D-25**
- [x] #23 Posicionamento de miniaturas → **D-26**
- [x] #24 Grade quadrada, hexagonal ou ambas → **D-26**
- [x] #25 Ferramentas de visibilidade e ocultação → **D-27**
- [x] #26 Organização de campanhas, sessões, NPCs e personagens → **D-28**

### Sistema de dados
- [x] #27 Gramática inicial de expressões → **D-29**
- [x] #28 Operações além de adição e subtração → **D-30**
- [x] #29 Suporte a vantagem, desvantagem, repetição e seleção de resultados → **D-31**
- [x] #30 Personalização visual de dados (individual vs conjuntos) → **D-32**
- [x] #31 Apresentação e armazenamento dos resultados → **D-33**

### Tecnologia e arquitetura
- [x] #32 Escolha da engine 3D → **D-01**
- [x] #33 Estratégia de persistência → **D-04**
- [x] #34 Armazenamento de projetos, personagens, cenas e assets → **D-04**
- [x] #35 Versionamento dos arquivos de projeto → **D-04**
- [x] #36 Estratégia de testes → **D-34**
- [x] #37 Fluxo de criação e licenciamento de assets → **D-03**
- [x] #38 Requisitos mínimos de hardware → **D-35**
- [x] #39 Preparação arquitetural para multiplayer sem antecipar complexidade → **D-36**

### Expansão
- [x] #40 Instalação e distribuição → **D-37**
- [x] #41 Suporte a pacotes de assets externos → **D-39**
- [x] #42 Disponibilização de novos conjuntos de ambientações → **D-40**
- [x] #43 Priorização pós-primeiro lançamento → **D-41**

### Pontos complementares verificados e decididos
- [x] Alinhamento Seção 5.2 vs Seção 12 (Vertical Slice com parser textual no MVP) → **D-05**
- [x] Calibração visual das referências `Ref1..Ref3.webp` (base `Ref3` + presets PSX opcionais) → **D-11**
- [x] Escopo de poses e animações no MVP → **D-38**
- [x] Correção dos nomes reais das referências (`Ref1.webp`, `Ref2.webp`, `Ref3.webp`) → Seção 2

---

## 5. Separação consolidada de escopo (Regra 9 da Seção 14)

### Essencial no MVP (Primeiro Produto Funcional — Vertical Slice)
- **Fundação e Persistência:** Godot 4.6+ .NET (Windows validado, código portável), `Domain`/`Application`/`Infrastructure` em C# puro, pasta de `Projeto` com JSONs versionados + escrita atômica, `i18n` (`pt-BR`), UI moderna escura limpa, testes `dotnet test` + smoke test Godot, build autocontida (instalador + `.zip`).
- **Direção Visual PSX:** Render base estilo `Ref3.webp` (low-poly, texturas *nearest-neighbor*, iluminação dinâmica atmosférica, meta ≥ 60 FPS em 1080p) + presets opcionais de filtro PSX.
- **Character Creator (Humanoides):** 2 silhuetas base no esqueleto padrão único, troca de segmentos + anexos rígidos, presets de cabeça + texturas faciais combináveis + cores + altura/porte global, `Idle` + deslocamento + 3–5 poses, ficha com campos fixos + campos livres (chave-valor sem regras), salvar/editar/duplicar/exportar personagem.
- **Scene Builder e Catálogo:** Peças arquitetônicas modulares sobre plano-base, *grid snap* configurável + modo livre, presets de céu/neblina + luz global + luzes pontuais/spot, camadas discretas de pavimento com ocultação de andares superiores, catálogo por metadados/tags sobre contrato `asset-pack`, núcleo curado em 3 eixos (~80–120 peças de cenário, ~40–60 peças de personagem, ~6–10 criaturas prontas), importação `.glb`/`.gltf` validada para props estáticos e miniaturas prontas.
- **Session Mode:** Entidade `Sessão` separada do cenário-base, inserção de humanoides e criaturas prontas como miniaturas móveis, câmera dupla (superior/isométrica + livre), movimentação livre + *snap* opcional + grade tática quadrada opcional, régua 3D, troca rápida de cena/clima, portas/luzes alternáveis, ocultação manual de miniaturas/objetos/andares, fila manual de iniciativa, 1–2 barras/contadores livres opcionais e etiquetas de condição, comandos serializáveis em `Application` (sem rede).
- **Sistema de Dados (Textual no MVP):** Parser C# puro seguro com `NdX` (limites seguros), `d%`, combinações, `+`, `-`, `*`, `/` (arredondamento documentado), parênteses, `kh`/`kl`, `dh`/`dl`, atalho Vantagem/Desvantagem, rótulo opcional, card detalhado e histórico persistido na `Sessão`.

### Expansões Pós-MVP (Priorizadas por D-41)
- **Onda 1:** Dados 3D físicos + personalização visual por sets/sobrescrita (`FR-018`), operadores avançados de dados (`!`, `r`, `>=`, `Nx`), UI gerenciadora de `asset-packs` externos e novos pacotes de ambientação offline.
- **Onda 2:** Tela dos Jogadores (2ª janela TV/OBS), Fog of War manual, builds oficiais Linux/macOS, idioma `en-US`, grade hexagonal, importação de peças rigadas, novas silhuetas corporais, testes automatizados *headless* no Godot, nome comercial definitivo e eventual loja/auto-updater.
- **Onda 3:** Multiplayer online host-cliente sobre os comandos de `Session` (D-36).

### Explicitamente Fora de Escopo (Preservado da Seção 8)
- Engine própria, editor de modelagem/escultura 3D, editor completo de animação/rigging, motor de física próprio, motor/criador de sistemas de regras de RPG, IA generativa de personagens/cenários, marketplace, voz integrada, hospedagem própria e sistema completo de gestão narrativa/wiki de campanhas.

---

## 6. Dependências críticas e principais riscos técnicos mapeados (Regras 8 e 10)

1. **Rig padrão e costuras modulares (D-02 → D-12, D-13, D-23, D-38):** É o gargalo técnico #1. Antes de produzir peças de roupa, é obrigatório validar um **protótipo vertical de esqueleto + 2 silhuetas + 2 roupas + 2 anexos rígidos + 1 animação `Idle`** exportado do Blender em `.glb` e montado em runtime no Godot (`Skeleton3D` + `BoneAttachment3D`).
2. **Padronização de assets híbridos (D-03 → D-11, D-20, D-22, D-23):** Assets CC0/licenciados vindos de fontes distintas quebram a coerência visual (`P1`) se não passarem por um **guia rígido de normalização** (escala `1 unidade = 1 metro`, pivô no chão/encaixe, texturas low-res *nearest-neighbor*, material/shader PSX unificado e registro de licença).
3. **Contrato de comandos na camada `Application` (D-01, D-04, D-28, D-36):** Todo caso de uso de cena/sessão deve ser isolado em C# puro com `Guid` estável e escrita atômica JSON, garantindo simultaneamente testabilidade (`D-34`), proteção contra perda de dados (`NFR-003`) e prontidão para *Undo/Redo* e multiplayer futuro (`NFR-010`).
4. **Segurança e limites na importação `.glb` (D-21, D-22 → NFR-006):** Importar arquivos externos em runtime requer validação estrita antes da instanciação (extensão/assinatura, tamanho máximo em MB, limite de triângulos/texturas, bloqueio de *path traversal* ao copiar para a pasta do projeto).
5. **Orçamento de iluminação dinâmica no estilo `Ref3` (D-11, D-18 → D-35):** Muitas luzes pontuais com sombra em cenas grandes podem derrubar o alvo de 60 FPS em GPUs integradas (Intel Iris Xe / Vega); o Scene Builder precisará de boas práticas/limites claros de sombras por luz e opções de qualidade.
