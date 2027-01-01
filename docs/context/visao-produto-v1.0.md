# RPG Forge (codinome provisório) — Documento de Visão do Produto

- **Versão:** 1.0
- **Status:** Consolidada e aprovada após Grill-Me (pronta para a etapa de Constituição e Spec Kit).
- **Codinome provisório:** `RPG Forge` *(nome comercial definitivo será validado posteriormente quanto a marca/domínio; string de exibição isolada em `i18n` — D-06)*.
- **Linguagem principal:** C# (.NET)
- **Engine 3D:** Godot 4.6+ .NET (licença MIT — D-01)
- **Plataforma inicial (MVP):** Desktop Windows (código, caminhos e shaders portáveis para Linux/macOS pós-MVP — D-10)
- **Idioma inicial:** Português do Brasil (`pt-BR`), com infraestrutura de localização (`i18n`) desde o início (D-09)
- **Categoria:** Virtual Tabletop (VTT) 3D local-first, criação de personagens humanoides modulares e edição de cenários.
- **Rastreabilidade de decisões:** Todas as decisões consolidadas abaixo derivam de `docs/context/visao-produto-v0.1.md` e do registro completo das 43 questões investigadas em `docs/grill-me-decisoes.md` (`D-01` a `D-41`).

---

## 1. Visão geral do produto

O projeto consiste em desenvolver uma aplicação desktop local-first para criação de personagens tridimensionais humanoides modulares, construção de cenários tridimensionais e condução de sessões de RPG de mesa em um ambiente virtual 3D.

A aplicação permitirá que um mestre crie personagens personalizáveis, monte cenários internos e externos com iluminação atmosférica a partir de uma biblioteca multi-ambientação e utilize diretamente esses mesmos recursos durante suas sessões de RPG, com câmera dupla e rolagem personalizada de dados.

A identidade visual é **PSX Modernizado / Stylized Retro 3D**: geometria low-poly bem definida e texturas *nearest-neighbor* de baixa resolução combinadas com iluminação dinâmica moderna, sombras e atmosfera, com presets opcionais de pós-processamento retrô.

O produto é agnóstico a sistemas de regras e não restrito à fantasia medieval: oferece suporte visual a múltiplas ambientações (fantasia medieval, horror contemporâneo, paranormal, cyberpunk, ficção científica e contemporânea) sem implementar motores ou regras oficiais de sistemas comerciais.

### 1.1. Objetivo principal

Entregar uma aplicação desktop integrada na qual o mestre consiga:

1. Criar e personalizar personagens humanoides tridimensionais modulares.
2. Armazenar informações descritivas e campos livres de consulta para qualquer sistema de RPG.
3. Construir cenários tridimensionais internos e externos (incluindo múltiplos pavimentos) com peças modulares e iluminação atmosférica.
4. Organizar personagens, cenários e sessões em projetos locais portáveis.
5. Conduzir sessões locais utilizando os personagens e criaturas prontas como miniaturas móveis sobre os cenários criados.
6. Realizar rolagens personalizadas de dados com parser seguro e histórico persistido na sessão.

### 1.2. Proposta de valor e público-alvo

- **Proposta de valor:** Reunir em um único software leve e offline três fluxos normalmente fragmentados em ferramentas distintas — criação visual de personagens, construção de cenários 3D e condução de sessões — com identidade artística coesa e sem exigir conhecimento de modelagem 3D.
- **Público prioritário (`D-07`):** **Mestres iniciantes e experientes**, utilizando ergonomia de *progressive disclosure* — fluxo guiado, *grid snap* e presets prontos por padrão para reduzir o atrito inicial, combinados com ajustes precisos, posicionamento livre, controles de atmosfera e atalhos rápidos para usuários experientes.

---

## 2. Princípios fundamentais do produto

Os seguintes princípios orientam todas as decisões de Constituição, especificação, arquitetura e UX:

- **P1 — Identidade visual consistente:** Personagens, objetos e cenários compartilham a mesma direção artística PSX modernizada, independentemente da ambientação.
- **P2 — Liberdade de ambientação:** Suporte visual a múltiplos gêneros e épocas, com mistura livre entre temas na mesma cena ou personagem.
- **P3 — Foco na criação visual:** Priorizar a personalização de personagens e a construção/uso visual de cenários tridimensionais.
- **P4 — Experiência integrada:** Personagens e cenários são reutilizados diretamente nas sessões, sem exportações manuais intermediárias nem duplicação desnecessária.
- **P5 — Desenvolvimento local primeiro:** Todas as funcionalidades essenciais operam 100% localmente, sem exigir internet, conta ou servidor.
- **P6 — Preparação para expansão:** Arquitetura desacoplada por comandos serializáveis e contratos abertos de pacotes para suportar futuras expansões e multiplayer sem antecipar infraestrutura de rede na v1.
- **P7 — C# como linguagem principal:** Domínio, casos de uso, persistência e lógica de aplicação desenvolvidos prioritariamente em C# (.NET) puro.
- **P8 — Escopo controlado:** O projeto não se transformará em engine própria, editor profissional de modelagem/escultura 3D, editor de animação ou plataforma de motor de regras de RPG.

---

## 3. Direção artística, identidade visual e interface

### 3.1. Estilo gráfico — PSX Modernizado (`D-11`)

A renderização 3D adota como base uma abordagem nítida e atmosférica inspirada em jogos indie PSX modernos, combinada com controles opcionais de nostalgia clássica:

- **Base padrão no viewport (estilo `Ref3.webp`):**
  - Resolução de tela limpa/nativa para manter legibilidade no editor de cenários e na câmera isométrica.
  - Modelagem low-poly com silhuetas limpas e legíveis.
  - Texturas de baixa resolução com filtragem *nearest-neighbor* (pixeladas e nítidas, sem borrão).
  - Iluminação dinâmica atmosférica (luz global, luzes pontuais/spot coloridas, sombras, neblina e presets de céu).
- **Presets/toggle opcionais de pós-processamento PSX:**
  - O usuário pode alternar por preferência ou cena entre perfis (ex.: **Limpo**, **PSX Suave**, **PSX Clássico**) que ativam gradualmente redução de resolução de viewport, *dithering* e *vertex snap* opcional, aproximando o visual de `Ref1.webp` e `Ref2.webp` sob demanda.

**Referências visuais aprovadas (`docs/context/refs/`):**

- `docs/context/refs/Ref1.webp` — **Roupas e feições:** baixa contagem poligonal, rosto resolvido por textura pintada sobre malha simples e camadas de roupa definidas por silhueta limpa e cores separadas.
- `docs/context/refs/Ref2.webp` — **Silhueta e equipamento:** figura de corpo inteiro com volumes marcantes de equipamento (colete, joelheiras, luvas, botas) ideais para modularidade por segmentos/anexos, sob iluminação direcional colorida de alto contraste.
- `docs/context/refs/Ref3.webp` — **Cenário urbano e referência principal de render:** rua vista de varanda elevada ao entardecer; arquitetura low-poly simples, texturas *nearest-neighbor*, props leves e iluminação dinâmica forte (tambores em chamas, postes, céu crepuscular).

### 3.2. Identidade visual da interface — UI (`D-08`)

- **UI moderna limpa de software criativo** em tema escuro de alta legibilidade, deixando a estética PSX brilhar por contraste no viewport 3D.
- Construída com controles nativos do Godot (`Control`) para ótima ergonomia em fichas, listas de assets, painéis de sessão e escalonamento em monitores modernos (Full HD / 2K / 4K), com toda string gerenciada via `i18n` (`D-09`).

### 3.3. Ambientações visuais e cobertura inicial (`D-20`, `D-23`)

As ambientações representam **tags e bibliotecas visuais**, nunca sistemas de regras. Os assets são organizados por metadados/tags múltiplas, permitindo combinar livremente peças de qualquer tema na mesma cena ou personagem (`D-20`).

Para cobrir visualmente os 6 gêneros da proposta inicial sem gargalo artístico no MVP, o núcleo inicial da biblioteca será estruturado em **3 eixos coesos e reutilizáveis** (`D-23`):

| Eixo inicial (MVP) | Ambientações cobertas | Exemplos de conteúdo |
| :--- | :--- | :--- |
| **Urbano / Horror-Paranormal** | Contemporânea, Horror contemporâneo, Paranormal | Investigadores, civis, tático, ruas, casas, escritórios, postes, móveis cotidianos, criaturas sombrias |
| **Fantasia Medieval** | Fantasia medieval | Guerreiros, magos, viajantes, tavernas, masmorras, paredes de pedra, tochas, móveis rústicos, criaturas |
| **Sci-Fi / Cyberpunk** | Ficção científica, Cyberpunk | Exploradores, mercenários, roupas tecnológicas, corredores/laboratórios metálicos, painéis, neon, drones |

---

## 4. Estrutura funcional consolidada

O produto é organizado em quatro módulos integrados sobre uma camada compartilhada de `Domain`, `Application` e `Infrastructure`.

### 4.1. Character Creator — Criação de personagens

- **Arquitetura modular (`D-02`):** Esqueleto humanoide único padrão compartilhado por todos os personagens, combinando:
  - **Troca de segmentos de malha** (cabeça, tronco/parte superior, pernas/parte inferior, mãos/luvas, pés/calçados) — evitando *clipping* entre pele e roupa.
  - **Anexos rígidos presos a ossos (`BoneAttachment3D`)** para cabelos, chapéus, óculos, mochilas, coldres, capas/coletes externos e armas/objetos carregados.
- **Modelos base e tipos corporais (`D-12`):** **2 silhuetas base** no mesmo esqueleto (**Corpo A** e **Corpo B**) com costuras padronizadas, permitindo compartilhamento amplo de cabeças, cabelos, calçados, mãos e acessórios, além de ajuste de altura e variação de tons de pele.
- **Rosto, proporções e cores (`D-13`):** Presets de cabeça low-poly + **texturas faciais combináveis** (olhos, sobrancelhas, boca, barba/cicatriz/maquiagem, no estilo `Ref1.webp`) + paletas de cores customizáveis (pele, olhos, cabelo, roupas) + escala global controlada de altura/porte. Sem escultura facial detalhada nem BlendShapes sincronizados por peça no MVP.
- **Poses e animações (`D-38`):** Conjunto mínimo compartilhado no rig padrão — ciclo `Idle`, animação básica de deslocamento e **3 a 5 poses práticas selecionáveis** (ex.: Neutro, Combate/Pronto, Sentado, Caído/Inconsciente), sem editor de animações.
- **Ficha de informações do personagem (`D-14`):**
  - *Campos descritivos fixos:* Nome, Tipo/Papel (`PJ`, `NPC`, `Inimigo`), Idade, Ocupação/Função, Descrição física, Personalidade, História, Equipamentos (texto/lista) e Anotações.
  - *Campos livres opcionais:* Seção simples de pares chave-valor criados pelo mestre (ex.: `PV: 24/30`, `Sanidade: 55`, `CA: 15`), puramente informativos e sem cálculos ou regras automáticas.
- **Personagens não humanoides (`D-15`):** O Character Creator é 100% focado em humanoides no MVP; criaturas, animais e robôs entram no Session Mode como **modelos prontos da biblioteca** (ou importados via `.glb`) utilizáveis como miniaturas móveis com nome, escala/cor e ficha básica.
- **Gerenciamento:** Criar, editar, duplicar, salvar, carregar, visualizar em 3D em tempo real e exportar/importar personagem (JSON) entre projetos (`D-28`).

### 4.2. Scene Builder — Construção de cenários e catálogo de assets

- **Posicionamento híbrido (`D-16`):** *Grid snap* configurável (incrementos de posição e ângulo) ativo por padrão para encaixe preciso de estruturas, com alternância instantânea para **posicionamento livre** na decoração e ajustes finos.
- **Construção modular (`D-17`):** Montagem baseada em **peças arquitetônicas modulares pré-prontas** (pisos, paredes, paredes com porta/janela, pilares, escadas, telhados, rampas e blocos de desnível) sobre plano-base configurável, sem modelagem livre, desenho procedural de paredes nem escultura *heightmap* no MVP.
- **Ambientes internos e externos (`D-18`):** Conjunto unificado na mesma cena com presets de céu/atmosfera e neblina, luz global direcional, luzes pontuais/spot posicionáveis e estruturas fecháveis/tetos ocultáveis.
- **Pavimentos / múltiplos andares (`D-19`):** **Camadas discretas de pavimento** (`Térreo`, `1º Andar`, `2º Andar`...) com altura padrão configurável (`FloorIndex` em cada objeto) e controle rápido de visibilidade para exibir até o andar ativo, ocultando andares superiores e telhados durante edição e mestragem.
- **Manipulação e organização:** Selecionar, remover, mover, rotacionar, redimensionar, duplicar, agrupar objetos, alternar entre câmera superior/isométrica e câmera livre, desfazer/refazer (*Undo/Redo* apoiado nos comandos de `Application` — `D-36`), salvar e carregar cenários limpos.
- **Catálogo e biblioteca inicial (`D-20`, `D-23`, `D-39`):**
  - Navegação por metadados/tags múltiplas (Categoria estrutural + Tags de Ambientação + Slot/Tipo + Busca e Favoritos), estruturada internamente sobre o contrato aberto `asset-pack`.
  - Núcleo inicial curado no MVP em 3 eixos: aproximadamente **80–120 peças de cenário**, **40–60 peças modulares de personagem** e **6–10 criaturas/modelos prontos**.
- **Importação de modelos externos no MVP (`D-21`, `D-22`):**
  - Formato oficial: **`glTF 2.0`** (`.glb` binário autocontido preferencial + `.gltf` suportado).
  - No MVP, habilitada para **objetos estáticos de cenário e miniaturas prontas** (props/criaturas), com validação estrita de segurança/limites (`NFR-006`: tamanho máximo de arquivo, contagem de triângulos, sanitização de caminhos e cópia para a pasta do projeto) e ajuste básico de escala, pivô e material PSX opcional.
  - Importação de peças modulares rigadas para o Character Creator fica para pós-MVP.

### 4.3. Session Mode — Ambiente de mestragem local

- **Hierarquia e organização (`D-28`):**
  - `Projeto` (1 pasta local, representando uma campanha ou *one-shot*) contém:
    - `Personagens` (classificados como `PJ`, `NPC` ou `Inimigo`),
    - `Cenários` (modelos limpos e reutilizáveis),
    - `Sessões` (instâncias jogáveis que salvam miniaturas inseridas, posições, poses, visibilidade, estados de portas/luzes, fila de iniciativa e histórico de dados sem sobrescrever o cenário-base).
- **Miniaturas e grade tática (`D-26`):**
  - Inserir personagens humanoides criados e criaturas/modelos prontos como miniaturas móveis.
  - Movimentação híbrida (arraste livre + *snap* opcional + suporte a pisos/elevações), rotação e seleção de pose (`D-38`).
  - **Grade tática quadrada opcional** sobreposta no MVP (escala e opacidade configuráveis); grade hexagonal adiada para pós-MVP.
- **Ferramentas de mesa local (`D-24`, `D-27`):**
  - Câmera dupla (superior/isométrica + câmera livre).
  - **Régua de medição de distância 3D**.
  - **Troca rápida de cena** e de **presets de clima/iluminação** na sessão.
  - **Alternância simples de objetos interativos** (abrir/fechar portas, ligar/desligar luzes).
  - **Ocultação manual direta** de miniaturas, objetos/grupos e pavimentos (`D-19`, `D-27`). *Fog of War* fica para quando houver Tela dos Jogadores ou multiplayer.
  - Consulta e edição rápida da ficha do personagem (`D-14`).
- **Rastreadores leves e agnósticos a sistema (`D-25`):**
  - Fila manual de turnos/iniciativa (lista reordenável por valor livre).
  - 1 a 2 barras/contadores visuais opcionais na miniatura (rótulo e valores livres, ex.: PV/Sanidade).
  - Etiquetas livres de condição (ex.: "Caído", "Ferido"), sem automação de regras.

### 4.4. Dice Roller — Sistema de rolagem de dados

- **Escopo no MVP (`D-05`, `D-29`, `D-30`, `D-31`, `D-33`):** Parser C# próprio e seguro (sem execução de código arbitrário) com interface textual detalhada integrada à sessão:
  - **Gramática base (`D-29`):** `NdX` para qualquer número positivo dentro de limites seguros (ex.: `1..100` dados e `2..1000` faces), `d%` (= `d100`), múltiplos grupos combinados, modificadores inteiros e rótulo textual opcional (ex.: `1d20 + 5 Percepção`, `3d10 + 2d4 + 5`).
  - **Operadores matemáticos (`D-30`):** `+`, `-`, `*`, `/` (divisão inteira com regra explícita de arredondamento documentada, ex.: `floor`, e tratamento seguro de divisão por zero) e parênteses `(...)` com precedência padrão.
  - **Seleção e atalhos (`D-31`):** `kh`/`kl` (*keep highest/lowest*) e `dh`/`dl` (*drop highest/lowest*), cobrindo nativamente Vantagem (`2d20kh1`), Desvantagem (`2d20kl1`), `4d6kh3` e rolagens de múltiplos dados pegando maior/menor, além de atalho rápido na UI para Vantagem/Desvantagem.
  - **Apresentação e histórico (`D-33`):** Card detalhado no painel da sessão (expressão, rótulo, valores individuais destacando mantidos/descartados e extremos naturais, modificadores, total e horário), persistido no JSON da `Sessão` com limite rotativo configurável (ex.: últimas 300 rolagens) e opção de limpar.
- **Evolução pós-MVP (`D-05`, `D-32`, `D-41`):**
  - Rolagem visual com **dados 3D físicos** e personalização visual baseada em **conjuntos (*sets*) temáticos/customizáveis + sobrescrita opcional por tipo de dado** (ex.: destacar o `d20`).
  - Operadores avançados de rolagem: explosão (`!`), *reroll* condicional (`r`), contagem de sucessos (`>=`) e repetição em lote (`Nx(...)`).

---

## 5. Recorte do MVP (Primeiro Produto Funcional — Vertical Slice)

Resolvendo a divergência anterior entre a Seção 5.2 e a Seção 12 da v0.1 (`D-05`), a primeira versão funcional será construída como um **Vertical Slice integrado**: em vez de adiar o sistema de dados para uma release distante, o MVP fecha todo o fluxo principal com **parser e histórico textual de dados**, deixando os **dados 3D físicos** para a primeira onda pós-MVP.

### 5.1. Critério de conclusão do MVP (fluxo demonstrável ponta-a-ponta)

O primeiro produto funcional será considerado concluído quando um usuário, no Windows e 100% offline, conseguir:

1. Criar um `Projeto` local.
2. Criar um personagem humanoide modular escolhendo silhueta, rosto/textura facial, cabelo, roupas, acessórios, cores e ficha (campos fixos + livres) e salvá-lo.
3. Construir um cenário tridimensional com peças modulares (incluindo pelo menos 1 pavimento elevado ou interior com iluminação atmosférica), importar opcionalmente um prop/criatura `.glb` validado e salvar o cenário limpo.
4. Criar/abrir uma `Sessão` baseada nesse cenário sem sobrescrever o cenário original.
5. Inserir o personagem humanoide e uma criatura pronta como miniaturas na cena.
6. Alternar entre câmera superior/isométrica e câmera livre, ocultar/exibir pavimento, movimentar miniaturas (com e sem grade quadrada), medir distância com a régua e alternar uma porta/luz ou ocultar uma miniatura.
7. Controlar turnos/condições nos rastreadores leves e consultar a ficha do personagem.
8. Executar rolagens personalizadas de dados (ex.: `2d20kh1 + 5 Investigação`, `(2d6 + 4) / 2`) visualizando o detalhamento individual e o total.
9. Fechar o aplicativo, reabrir o `Projeto` e encontrar personagem, cenário, estado da sessão e histórico de dados intactos.

---

## 6. Requisitos funcionais consolidados

| ID | Requisito | Escopo | Referência |
| :--- | :--- | :--- | :--- |
| FR-001 | Criar, abrir e gerenciar projetos locais em pasta estruturada | Essencial (MVP) | D-04, D-28 |
| FR-002 | Criar personagens humanoides modulares (2 silhuetas, esqueleto único, segmentos + anexos rígidos) | Essencial (MVP) | D-02, D-12 |
| FR-003 | Personalizar cabeças, texturas faciais combináveis, cabelos, roupas, acessórios, cores e escala global | Essencial (MVP) | D-13 |
| FR-004 | Visualizar personagens em 3D em tempo real com ciclo `Idle` e poses selecionáveis | Essencial (MVP) | D-38 |
| FR-005 | Salvar, editar, duplicar, carregar e exportar/importar personagens entre projetos | Essencial (MVP) | D-04, D-28 |
| FR-006 | Armazenar ficha descritiva fixa + campos livres (chave-valor sem regras automáticas) | Essencial (MVP) | D-14 |
| FR-007 | Criar cenários 3D internos e externos com peças modulares, iluminação/atmosfera e pavimentos discretos | Essencial (MVP) | D-17, D-18, D-19 |
| FR-008 | Inserir e manipular objetos 3D com *grid snap* configurável, modo livre, agrupamento e *Undo/Redo* | Essencial (MVP) | D-16, D-36 |
| FR-009 | Navegar na biblioteca inicial (3 eixos / 6 gêneros) por metadados, tags múltiplas e busca | Essencial (MVP) | D-20, D-23 |
| FR-010 | Salvar e carregar cenários limpos independentes das sessões | Essencial (MVP) | D-04, D-28 |
| FR-011 | Alternar entre câmera superior/isométrica e câmera livre + presets de filtro PSX | Essencial (MVP) | D-11 |
| FR-012 | Criar, salvar e retomar sessões separadas do cenário-base no Session Mode | Essencial (MVP) | D-28 |
| FR-013 | Inserir personagens humanoides e criaturas/modelos prontos como miniaturas móveis | Essencial (MVP) | D-15 |
| FR-014 | Movimentar/rotacionar miniaturas (livre + *snap* + grade quadrada opcional) com régua 3D, portas/luzes alternáveis e ocultação manual | Essencial (MVP) | D-24, D-26, D-27 |
| FR-015 | Rastreadores leves e agnósticos na sessão (iniciativa manual, 1–2 barras livres, etiquetas de condição) | Essencial (MVP) | D-25 |
| FR-016 | Interpretar expressões personalizadas de dados (`NdX`, `d%`, `+ - * /`, `()`, `kh/kl`, `dh/dl`, rótulo) em parser seguro | Essencial (MVP) | D-29, D-30, D-31 |
| FR-017 | Exibir resultados detalhados das rolagens e persistir histórico rotativo na `Sessão` | Essencial (MVP) | D-33 |
| FR-018 | Importar modelos externos `glTF 2.0` (`.glb`/`.gltf`) estáticos e miniaturas prontas com validação de limites | Essencial (MVP) | D-21, D-22 |
| FR-019 | Rolagem visual com dados 3D físicos e personalização por conjuntos + sobrescrita por tipo de dado | Pós-MVP (Onda 1) | D-05, D-32 |
| FR-020 | Gerenciador de `asset-packs` externos e instalação offline de novos pacotes de ambientação | Pós-MVP (Onda 1) | D-39, D-40 |
| FR-021 | Operadores avançados de dados (`!`, `r`, `>=`, `Nx(...)`) | Pós-MVP (Onda 1) | D-31, D-41 |
| FR-022 | Tela dos Jogadores (2ª janela) e Fog of War manual | Pós-MVP (Onda 2) | D-27, D-41 |
| FR-023 | Grade hexagonal, importação de peças rigadas, novas silhuetas, builds Linux/macOS e idioma `en-US` | Pós-MVP (Onda 2) | D-09, D-10, D-21, D-26 |
| FR-024 | Multiplayer online host-cliente sincronizando comandos da `Session` | Pós-MVP (Onda 3) | D-36, D-41 |

---

## 7. Requisitos não funcionais consolidados

- **NFR-001 — Consistência visual:** Todos os modelos, materiais, texturas (*nearest-neighbor*) e ambientes devem respeitar o guia de estilo PSX modernizado (`D-11`) e o guia de normalização de assets (`D-03`).
- **NFR-002 — Desempenho e hardware-alvo (`D-35`):**
  - *Hardware-alvo mínimo:* PC/Notebook com CPU quad-core moderna, 8 GB de RAM e GPU compatível com Vulkan 1.2 / Direct3D 12 (integrada recente como Intel Iris Xe / Ryzen Vega ou dedicada de entrada como GTX 1050+).
  - *Metas numéricas:* Manter **≥ 60 FPS em 1080p** em uma cena típica (~500 objetos modulares e ~20 miniaturas) no renderizador `Forward+` (com opção de qualidade reduzida) e carregamento de projeto/cena em **< 3 segundos**.
- **NFR-003 — Persistência confiável (`D-04`):** Documentos JSON com `schemaVersion` explícito, gravação via escrita atômica (arquivo temporário + substituição), backups simples e tratamento gracioso de referências ausentes.
- **NFR-004 — Manutenibilidade:** Separação clara entre `Domain`, `Application`, `Infrastructure` e `Presentation`, permitindo evolução independente dos módulos.
- **NFR-005 — Testabilidade (`D-34`):** `Domain`, `Application` e `Infrastructure` devem ser 100% testáveis em C# puro via `dotnet test` (xUnit), sem inicializar a engine Godot, complementados por roteiro estruturado de *smoke test* manual na engine.
- **NFR-006 — Segurança e limites (`D-21`, `D-29`):** Parser de dados livre de avaliação de código arbitrário com limites rígidos (`1..100` dados, `2..1000` faces, limite de profundidade/tamanho de expressão); importação `.glb`/`.gltf` com validação estrita de formato, tamanho máximo, contagem de triângulos/texturas e proteção contra *path traversal*.
- **NFR-007 — Compatibilidade de assets (`D-02`, `D-22`):** Padrão documentado de escala (`1 unidade = 1 metro`), pivôs, orientação, costuras de segmentos humanoides, nomes de ossos do rig padrão e materiais PSX em `glTF 2.0`.
- **NFR-008 — Extensibilidade (`D-20`, `D-39`, `D-40`):** Catálogo construído desde o início sobre o contrato aberto `asset-pack` (`pack.json` + `.glb` + thumbnails) e metadados/tags múltiplas, permitindo adicionar novos conjuntos de ambientação sem alterar código dos módulos centrais.
- **NFR-009 — Funcionamento local e distribuição offline (`D-10`, `D-37`):** Operação 100% offline com build Windows autocontida (runtime .NET embutido) entregue via instalador simples e pacote `.zip` portável.
- **NFR-010 — Prontidão para multiplayer (`D-36`):** Mutações de sessão modeladas como comandos serializáveis na camada `Application` sobre entidades com `Guid` estável e estado desacoplado da interface, sem introduzir código de rede na v1.

---

## 8. Itens fora de escopo (v1 e filosofia do produto)

Os itens abaixo não fazem parte do MVP nem da proposta central do produto:

- Engine própria de jogos ou motor próprio de física 3D.
- Editor profissional de modelagem, escultura 3D ou editor de animação/rigging.
- Motor de regras de RPG, criador de sistemas comerciais ou automação de cálculos de regras/combate.
- Inteligência artificial generativa para criar personagens ou cenários.
- Marketplace integrado de modelos 3D.
- Chat de voz, vídeo ou hospedagem própria de partidas.
- Sistema completo de gerenciamento narrativo/wiki de campanhas.
- Suporte Web/HTML5 em C# (limitação técnica conhecida e aceita do Godot 4 .NET — `D-01`).

---

## 9. Arquitetura técnica consolidada

### 9.1. Engine e plataforma (`D-01`, `D-10`, `D-37`)

- **Engine:** **Godot 4.6+ .NET** (licença MIT), escolhida pelo suporte desktop C# maduro, sistema de UI (`Control`) adequado a software de edição, `Skeleton3D`/`BoneAttachment3D` e importação nativa de `glTF 2.0` em runtime (`GLTFDocument`/`GLTFState`).
- **Plataforma e empacotamento:** Windows validado oficialmente no MVP, mantendo caminhos (`Path.Combine`, `user://`) e shaders portáveis para Linux/macOS pós-MVP. Distribuição autocontida com runtime .NET embutido via instalador Windows simples (ex.: Inno Setup) + `.zip` portável em GitHub Releases / itch.io.

### 9.2. Camadas da aplicação

    RPG Forge (.NET Solution + Godot 4.6+ .NET)
    ├── Domain         (C# puro: entidades, value objects, regras do parser e invariantes)
    ├── Application    (C# puro: casos de uso, comandos serializáveis, Undo/Redo, contratos)
    ├── Infrastructure (C# puro: persistência JSON atômica, migrações, catálogo asset-pack, validação glTF)
    └── Presentation   (Godot .NET: UI Control, viewports 3D, câmeras, shaders PSX, Skeleton3D, GLTFDocument)

- **`Domain`:** `Project`, `Character`, `CharacterAppearance`, `CharacterSheet`, `AssetDefinition`, `AssetPackManifest`, `SceneDocument`, `SceneObject`, `FloorDefinition`, `Session`, `SessionToken`, `InitiativeEntry`, `DiceExpression`, `DiceRollResult`. Totalmente livre de dependências do namespace `Godot`.
- **`Application`:** Casos de uso e comandos explícitos/serializáveis (`CreateCharacter`, `UpdateCharacterAppearance`, `PlaceSceneObject`, `StartSession`, `AddToken`, `MoveToken`, `SetVisibility`, `ToggleInteractiveObject`, `UpdateInitiative`, `RollDice`), identificados por `Guid`, emitindo eventos de estado para `Presentation` (`D-36`).
- **`Infrastructure`:**
  - **Persistência local (`D-04`):** Pasta por projeto contendo `project.json` (com `schemaVersion`), `characters/<id>.json`, `scenes/<id>.json`, `sessions/<id>.json`, pasta local de assets importados/thumbnails e escrita atômica.
  - **Catálogo e importação (`D-20`, `D-21`, `D-39`):** Leitura de manifestos `asset-pack`, indexação em memória por tags/categorias e pipeline de validação/cópia de arquivos `.glb`/`.gltf` importados pelo usuário.
- **`Presentation`:** Interfaces do Character Creator, Scene Builder, Session Mode, Asset Browser, Dice Panel, controlador de câmera dupla, pipeline de shader PSX (`D-11`), montador modular de personagem (`Skeleton3D`/`BoneAttachment3D`) e renderizador de cenas/pavimentos.

### 9.3. Estratégia de testes (`D-34`)

- **Camadas C# puras (`Domain`, `Application`, `Infrastructure`):** Suíte automatizada rápida em `dotnet test` (xUnit) cobrindo gramática/limites do parser de dados, serialização/migração/escrita atômica JSON, comandos de cena/sessão, catálogo por tags e validações de segurança da importação glTF.
- **Camada `Presentation` (Godot):** Roteiro estruturado de *smoke test* manual validando o fluxo ponta-a-ponta da Seção 5.1 antes de cada marco/release (testes automatizados *headless* no Godot planejados para a Onda 2).

---

## 10. Pipeline e arquitetura de assets 3D modulares

- **Origem híbrida (`D-03`):**
  - **Autorais no Blender:** Esqueleto humanoide padrão, 2 silhuetas base (`D-12`), cabeças/texturas faciais (`D-13`), roupas/segmentos modulares, acessórios principais e ciclo mínimo de animações/poses (`D-38`).
  - **Curados e adaptados (CC0/licenciados):** Estruturas arquitetônicas, móveis, vegetação, props e criaturas prontas, normalizados para o padrão visual do projeto e com controle documentado de licenças e atribuições.
- **Formato oficial (`D-22`):** `glTF 2.0` (`.glb` binário autocontido preferencial; `.gltf` suportado).
- **Padrão técnico obrigatório (`NFR-007`):**
  - Escala unificada (`1 unidade = 1 metro`, frente padronizada, pivô de apoio no chão/encaixe).
  - Cortes de malha e nomenclatura de ossos padronizados entre Corpo A e Corpo B.
  - Texturas low-res com filtragem *nearest-neighbor* e mapeamento para o shader/material PSX unificado.
  - Metadados de asset seguindo o contrato `asset-pack` (`id`, `nome`, `categoria`, `tags de ambientação`, `slot`/`compatibilidade`, `dimensões`, `interativo`, `licença`).

---

## 11. Preparação para multiplayer futuro (`D-36`)

O multiplayer não será implementado no MVP (Regra 6 / `P5`). A preparação arquitetural limita-se deliberadamente a boas práticas que também beneficiam o uso local:

- Todas as operações de sessão passam por **comandos explícitos e serializáveis** na camada `Application`.
- O estado da `Session` vive em C# puro, completamente desacoplado da árvore de nós do Godot.
- Entidades e objetos possuem **identificadores estáveis (`Guid`)** e metadado simples de autoria/dono opcional.
- **Zero código de rede, sockets, lobbies, autenticação ou servidor embutido** na primeira versão.

---

## 12. Roadmap consolidado

### 12.1. Marcos internos até o MVP (Vertical Slice — Windows)

| Marco | Objetivo | Entrega demonstrável |
| :--- | :--- | :--- |
| **M0 — Fundação e Protótipo Vertical** | Estruturar solução .NET + Godot 4.6+ .NET, persistência JSON atômica, shader PSX (`Ref3` + presets) e **validar o protótipo de rig modular no Blender → `.glb` → Godot** (2 silhuetas + 2 roupas + 2 anexos + `Idle`) | Protótipo técnico executável + suíte `dotnet test` inicial validando o maior risco técnico (`D-02`) |
| **M1 — Character Creator** | Montagem modular completa (segmentos, anexos, rosto/cores, altura, poses), ficha (campos fixos + livres) e persistência de personagens no `Projeto` | Criar, editar, duplicar, salvar e reabrir personagens humanoides modulares |
| **M2 — Scene Builder e Catálogo** | Construção modular, *grid snap* + modo livre, atmosfera/luzes, camadas de pavimento, câmera dupla, *Undo/Redo*, biblioteca inicial (3 eixos) e importação validada `.glb` | Montar, iluminar e salvar cenas internas/externas multi-andar com biblioteca + props importados |
| **M3 — Session Mode, Dados e Fechamento do MVP** | Entidade `Sessão` separada, miniaturas (humanoides + criaturas), grade quadrada, régua 3D, portas/luzes, ocultação manual, rastreadores leves, parser de dados + histórico persistido, `i18n` (`pt-BR`) e empacotamento Windows (instalador + `.zip`) | Fluxo completo da Seção 5.1 aprovado + build distribuível do primeiro produto funcional |

### 12.2. Evolução Pós-MVP (`D-41`)

| Onda | Foco estratégico | Principais entregas |
| :--- | :--- | :--- |
| **Onda 1 — Aprofundamento Local & Conteúdo** | Elevar impacto visual e expansibilidade offline | Dados 3D físicos + personalização por sets/sobrescrita (`FR-019`), operadores avançados de dados (`!`, `r`, `>=`, `Nx`), UI gerenciadora de `asset-packs` externos e novos pacotes de ambientação baixáveis/offline |
| **Onda 2 — Mesa Híbrida & Alcance** | Atender mesas presenciais/streaming e ampliar alcance | Tela dos Jogadores (2ª janela para TV/OBS) + Fog of War manual, builds oficiais Linux e macOS, tradução `en-US`, grade hexagonal, importação de peças rigadas, novas silhuetas corporais, testes *headless* no Godot e definição de marca/distribuição comercial |
| **Onda 3 — Multiplayer Online** | Sessões remotas nativas | Sincronização host-cliente sobre os comandos de `Session` (`D-36`), visão separada de jogadores, controle de permissões e transmissão de estado/assets |

---

## 13. Riscos técnicos críticos e mitigações

| Risco | Impacto | Mitigação obrigatória |
| :--- | :--- | :--- |
| **1. Incompatibilidade de rig e costuras modulares** (`D-02`, `D-12`) | Quebra a personalização de personagens ou causa *clipping* severo | Validar o protótipo vertical Blender → `.glb` → Godot logo em **M0** antes de produzir o catálogo de roupas |
| **2. Desarmonia visual nos assets híbridos** (`D-03`, `P1`) | Cenários com cara de "colcha de retalhos" entre assets CC0 e autorais | Seguir guia estrito de normalização (escala, pivô, textura *nearest-neighbor*, paleta/shader PSX unificado e auditoria de licença) |
| **3. Orçamento de iluminação dinâmica em GPUs integradas** (`D-11`, `D-35`) | Queda abaixo de 60 FPS em notebooks com muitas luzes pontuais com sombra | Definir limites práticos de luzes com sombra simultânea, presets de qualidade e testes em cena-referência (~500 objetos / ~20 miniaturas) |
| **4. Segurança e estabilidade na importação `.glb`** (`D-21`, `NFR-006`) | Travamentos, uso excessivo de RAM ou escrita fora do projeto | Validador dedicado em `Infrastructure` antes da instanciação (limites de tamanho/triângulos/texturas e sanitização de caminhos) |
| **5. Colisão futura de nome comercial** (`D-06`) | Retrabalho de marca se `RPG Forge` colidir com produto existente | Tratar `RPG Forge` como codinome provisório com strings isoladas em `i18n` até validação formal antes da distribuição comercial |

---

## 14. Critérios gerais de sucesso e próximo passo

O produto será considerado bem-sucedido no MVP quando cumprir integralmente o fluxo ponta-a-ponta da Seção 5.1 mantendo consistência estética PSX modernizada, desempenho fluido (≥ 60 FPS em 1080p no hardware-alvo), persistência local confiável sem perda de dados e arquitetura limpa pronta para as ondas pós-MVP.

**Próxima etapa recomendada:** Elaborar a **Constituição do Projeto** (`/speckit-constitution`) com base nesta Visão v1.0 e em `docs/grill-me-decisoes.md`, seguida pelas especificações funcionais, plano técnico e tarefas no Spec Kit.
