# VTT 3D — Documento de Visão do Produto

- **Versão:** 0.1
- **Status:** Visão inicial, anterior ao Grill-Me e ao Spec Kit.
- **Linguagem principal:** C#
- **Categoria:** Virtual Tabletop (VTT) 3D, criação de personagens e edição de cenários.

---

## 1. Visão geral do produto

O projeto consiste em desenvolver uma aplicação desktop para criação de personagens tridimensionais, construção de cenários e condução de sessões de RPG de mesa em um ambiente virtual 3D.

A aplicação deverá permitir que um mestre crie personagens humanoides personalizáveis, construa cenários tridimensionais utilizando uma biblioteca de objetos e utilize esses mesmos recursos para conduzir suas sessões de RPG.

O produto terá uma identidade visual própria, baseada em uma estética retro 3D inspirada na geração PlayStation 1, mas com maior definição geométrica, texturas mais elaboradas e iluminação atmosférica.

A aplicação não será limitada à fantasia medieval. Deverá oferecer suporte visual a diferentes ambientações, incluindo fantasia medieval, horror contemporâneo, cenários paranormais, ficção científica e universos futuristas.

O foco será a criação visual e a utilização dos personagens e cenários durante as sessões, e não a implementação de sistemas de regras específicos.

### 1.1. Objetivo principal

Desenvolver uma ferramenta integrada na qual o usuário consiga:

1. Criar personagens humanoides tridimensionais.
2. Personalizar seus corpos, cabelos, roupas, acessórios e equipamentos.
3. Construir cenários tridimensionais para diferentes ambientações.
4. Organizar personagens e cenários em projetos ou campanhas.
5. Iniciar sessões utilizando os personagens e mapas previamente criados.
6. Realizar rolagens de dados personalizadas dentro do próprio ambiente.

### 1.2. Proposta de valor

O principal diferencial será reunir em uma única aplicação três atividades normalmente realizadas com ferramentas separadas: criação visual de personagens, construção de mapas tridimensionais e condução de sessões de RPG.

A aplicação deverá oferecer uma experiência visual consistente, liberdade criativa e uma curva de aprendizado adequada para mestres que não necessariamente possuem conhecimentos de modelagem 3D.

---

## 2. Princípios fundamentais do produto

Os seguintes princípios devem orientar todas as decisões posteriores de arquitetura, implementação e experiência do usuário:

- **P1 — Identidade visual consistente:** Personagens, objetos e cenários deverão compartilhar a mesma direção artística, independentemente da ambientação representada.
- **P2 — Liberdade de ambientação:** O produto deverá comportar personagens e cenários de diferentes gêneros e épocas, sem restringir a experiência à fantasia medieval.
- **P3 — Foco na criação visual:** O desenvolvimento deverá priorizar a personalização de personagens e a construção de ambientes tridimensionais.
- **P4 — Experiência integrada:** Os personagens criados deverão poder ser utilizados diretamente nos cenários e sessões, evitando duplicação desnecessária de informações.
- **P5 — Desenvolvimento local primeiro:** A primeira versão deverá funcionar localmente, sem exigir conexão com a internet ou infraestrutura de servidor para suas funcionalidades principais.
- **P6 — Preparação para expansão:** A arquitetura deverá permitir a implementação futura de multiplayer e novos recursos, sem exigir que essas funcionalidades sejam desenvolvidas no primeiro lançamento.
- **P7 — C# como linguagem principal:** A lógica de negócio e os componentes centrais da aplicação deverão ser desenvolvidos prioritariamente em C#.
- **P8 — Escopo controlado:** O projeto não deverá se transformar em uma engine própria, ferramenta profissional de modelagem 3D ou plataforma de implementação de sistemas de RPG.

---

## 3. Direção artística e identidade visual

### 3.1. Estilo gráfico

A direção artística será denominada provisoriamente **PSX Modernizado / Stylized Retro 3D**.

A proposta consiste em reinterpretar a estética tridimensional dos jogos da geração PlayStation 1, preservando características reconhecíveis daquela época, mas sem reproduzir suas limitações técnicas de maneira literal.

Características desejadas:

- Modelagem low-poly com geometria simplificada, mas bem definida.
- Texturas levemente pixeladas, sem excesso de resolução.
- Materiais estilizados.
- Iluminação atmosférica.
- Sombras e contrastes que contribuam para a ambientação.
- Personagens com silhuetas reconhecíveis.
- Cenários com identidade visual própria.
- Animações compatíveis com a direção artística.

A aplicação não deverá buscar realismo fotográfico ou modelos extremamente detalhados. A estética deverá resultar de escolhas artísticas deliberadas, e não simplesmente de uma redução indiscriminada da qualidade dos modelos.

**Referências visuais aprovadas (em `docs/context/refs/`):**

- `refs/image(3).webp` — Roupas e feições: personagem de jaqueta marrom em interior com móveis e iluminação suave; rosto, cabelo e camadas de roupa com contornos simples e cores bem separadas.
- `refs/image(4).webp` — Silhueta e equipamento: figura de corpo inteiro em roupa tática escura; equipamentos, proteções e botas formam volumes distintos sob iluminação azul-esverdeada.
- `refs/image(5).webp` — Cenário urbano: rua urbana vista de ponto elevado ao entardecer; prédios, árvores, postes e luzes pontuais definem os planos da cena com atmosfera forte.

### 3.2. Ambientações visuais

O produto deverá permitir a utilização de diferentes conjuntos de assets, mantendo a mesma identidade gráfica.

Ambientações inicialmente consideradas:

| Ambientação | Exemplos de conteúdo |
| :--- | :--- |
| Fantasia medieval | Cavaleiros, magos, tavernas, castelos e masmorras |
| Horror contemporâneo | Investigadores, policiais, casas abandonadas e cidades |
| Paranormal | Personagens comuns, criaturas e instalações misteriosas |
| Cyberpunk | Mercenários, implantes, roupas tecnológicas e cidades futuristas |
| Ficção científica | Exploradores, equipamentos tecnológicos e instalações espaciais |
| Contemporânea | Pessoas comuns, estabelecimentos e ambientes urbanos |

Essas categorias representam temas visuais e bibliotecas de assets, não sistemas de regras diferentes. O produto não deverá implementar automaticamente as regras oficiais de Ordem Paranormal, Cyberpunk ou outros sistemas comerciais.

---

## 4. Estrutura funcional do produto

O produto será organizado em três módulos principais, integrados por uma camada de aplicação compartilhada.

### 4.1. Character Creator — Criação de personagens

Módulo responsável pela criação, personalização, visualização e gerenciamento dos personagens.

**Personalização tridimensional**

O usuário deverá conseguir montar personagens humanoides a partir de componentes modulares. Categorias inicialmente previstas:

- Corpo.
- Cabeça e características faciais.
- Cabelos.
- Roupas.
- Calçados.
- Acessórios.
- Equipamentos.
- Armas e objetos carregados.

A personalização deverá permitir combinar diferentes componentes de maneira visualmente coerente. O sistema deverá permitir visualizar as alterações em tempo real ou durante a edição, sem exigir exportação intermediária do personagem.

**Informações do personagem**

Cada personagem deverá possuir informações complementares, como:

- Nome.
- Idade.
- Descrição física.
- Personalidade.
- História.
- Ocupação ou função.
- Anotações.
- Equipamentos.
- Informações adicionais.

A estrutura definitiva dessas informações permanecerá sujeita à etapa de esclarecimento de requisitos.

**Gerenciamento**

O usuário deverá conseguir:

- Criar personagens.
- Editar personagens existentes.
- Duplicar personagens.
- Salvar e carregar personagens.
- Visualizar a aparência tridimensional.
- Utilizar personagens em diferentes cenários.

### 4.2. Scene Builder — Construção de cenários

Módulo responsável pela criação e edição de ambientes tridimensionais. O usuário deverá construir cenários utilizando uma biblioteca de modelos e objetos disponibilizados pela aplicação.

**Ferramentas previstas**

| Categoria | Funcionalidades |
| :--- | :--- |
| Seleção | Selecionar e remover objetos |
| Transformação | Mover, girar e redimensionar |
| Construção | Inserir pisos, paredes, portas e janelas |
| Decoração | Inserir móveis e objetos |
| Ambientação | Configurar iluminação e atmosfera |
| Organização | Agrupar e organizar objetos |
| Visualização | Alternar entre perspectivas de câmera |
| Persistência | Salvar e carregar cenários |

O editor deverá permitir a construção de ambientes internos e externos. A possibilidade de construir diferentes pavimentos e alterar a altura do terreno deverá ser avaliada durante o esclarecimento dos requisitos.

**Biblioteca de assets**

O produto deverá possuir uma biblioteca de elementos tridimensionais organizados por categorias e ambientações. Exemplos:

- Estruturas arquitetônicas.
- Móveis.
- Vegetação.
- Decoração.
- Equipamentos.
- Objetos cotidianos.
- Elementos futuristas.
- Elementos de fantasia.

Deverá ser avaliada a possibilidade de importar assets externos, além da utilização dos modelos fornecidos pela aplicação.

### 4.3. Session Mode — Ambiente de mestragem

Módulo responsável por utilizar os personagens e cenários criados para conduzir sessões de RPG. A primeira versão funcionará localmente, tendo o mestre como operador principal.

**Gerenciamento de personagens e miniaturas**

O mestre deverá conseguir:

- Carregar personagens previamente criados.
- Inserir personagens em um cenário.
- Inserir NPCs e inimigos.
- Selecionar miniaturas.
- Movimentar e rotacionar miniaturas.
- Consultar informações dos personagens.

**Controle do ambiente**

Deverá ser possível alternar entre as perspectivas de câmera previstas (isométrica/superior e câmera livre) e controlar elementos básicos do cenário. O nível de controle de iluminação, visibilidade, portas, objetos e outras interações será definido durante o Grill-Me.

**Gerenciamento da sessão**

O módulo deverá oferecer ferramentas para auxiliar a condução da sessão, sem assumir a função de um sistema completo de regras. O escopo exato de funcionalidades como iniciativa, pontos de vida, condições de personagens e controle de combates permanecerá em aberto.

### 4.4. Dice Roller — Sistema de rolagem de dados

O produto deverá incluir um sistema de rolagem de dados integrado ao ambiente tridimensional. O sistema deverá permitir expressões personalizadas, incluindo a combinação de dados com diferentes quantidades de faces.

Exemplos:

- `1d20 + 10`
- `2d6 + 5`
- `2d8 + 1d4`
- `4d6 - 2`
- `3d10 + 2d4 + 5`

**Funcionalidades previstas**

- Inserção de expressões de dados.
- Validação da expressão.
- Interpretação dos dados e modificadores.
- Geração dos resultados.
- Exibição da composição da rolagem.
- Histórico de resultados.
- Rolagem visual com dados tridimensionais.
- Personalização visual dos dados.

A interpretação das expressões deverá ser feita por um parser próprio ou biblioteca apropriada, sem execução de código arbitrário ou avaliação insegura de expressões. A primeira versão deverá priorizar a notação básica de dados e modificadores; recursos avançados de rolagem permanecerão sujeitos ao esclarecimento dos requisitos.

---

## 5. Escopo do primeiro produto funcional

A primeira entrega deverá representar uma experiência completa, ainda que limitada em conteúdo. O objetivo não é disponibilizar imediatamente todas as funcionalidades imaginadas, mas permitir que o usuário percorra o fluxo principal do produto.

### 5.1. Funcionalidades essenciais propostas

**Projeto e persistência**

- Criar um projeto local.
- Organizar personagens e cenários.
- Salvar e carregar informações.

**Personagens**

- Criar um humanoide utilizando componentes disponíveis.
- Personalizar cabelo, roupas, acessórios e equipamentos.
- Visualizar o modelo tridimensional.
- Salvar e reutilizar o personagem.

**Cenários**

- Criar um ambiente tridimensional.
- Inserir e manipular objetos.
- Utilizar uma biblioteca inicial de assets.
- Alternar perspectivas de câmera.
- Salvar e carregar o cenário.

**Sessões**

- Abrir um cenário criado anteriormente.
- Inserir personagens como miniaturas.
- Movimentar e selecionar miniaturas.
- Utilizar ferramentas básicas de mestragem.

**Dados**

- Inserir expressões personalizadas.
- Realizar rolagens.
- Visualizar resultados individuais e totais.
- Consultar o histórico.

### 5.2. Critério de conclusão do primeiro produto funcional

Uma demonstração deverá permitir que um usuário:

1. Crie um personagem humanoide.
2. Personalize sua aparência.
3. Salve o personagem.
4. Construa um cenário tridimensional.
5. Salve o cenário.
6. Abra o ambiente de mestragem.
7. Insira o personagem no cenário.
8. Movimente a miniatura.
9. Realize uma rolagem personalizada de dados.

Esse fluxo será a principal referência para verificar se o produto realmente entrega sua proposta central.

---

## 6. Requisitos funcionais iniciais

Os requisitos abaixo representam uma primeira catalogação. Eles deverão ser refinados, divididos e priorizados durante a etapa de esclarecimento.

| ID | Requisito | Prioridade proposta |
| :--- | :--- | :--- |
| FR-001 | Criar e gerenciar projetos locais | Essencial |
| FR-002 | Criar personagens humanoides modulares | Essencial |
| FR-003 | Personalizar aparência dos personagens | Essencial |
| FR-004 | Visualizar personagens em 3D | Essencial |
| FR-005 | Salvar, editar e carregar personagens | Essencial |
| FR-006 | Armazenar informações descritivas dos personagens | Essencial |
| FR-007 | Criar cenários tridimensionais | Essencial |
| FR-008 | Inserir e manipular objetos 3D | Essencial |
| FR-009 | Utilizar uma biblioteca de assets | Essencial |
| FR-010 | Salvar e carregar cenários | Essencial |
| FR-011 | Alternar entre câmera superior/isométrica e câmera livre | Essencial |
| FR-012 | Abrir cenários no ambiente de mestragem | Essencial |
| FR-013 | Inserir personagens como miniaturas | Essencial |
| FR-014 | Movimentar e selecionar miniaturas | Essencial |
| FR-015 | Interpretar expressões personalizadas de dados | Essencial |
| FR-016 | Exibir resultados detalhados das rolagens | Essencial |
| FR-017 | Registrar histórico de rolagens | Desejável |
| FR-018 | Personalizar aparência dos dados | Desejável |
| FR-019 | Gerenciar diferentes sessões e campanhas | A validar |
| FR-020 | Importar assets externos | A validar |

---

## 7. Requisitos não funcionais iniciais

- **NFR-001 — Consistência visual:** todos os modelos, materiais e ambientes deverão respeitar a direção artística estabelecida.
- **NFR-002 — Desempenho:** a aplicação deverá manter uma experiência fluida durante a manipulação de cenários e personagens. Metas numéricas de desempenho deverão ser definidas após a identificação do ambiente-alvo.
- **NFR-003 — Persistência:** personagens e cenários deverão ser salvos de maneira confiável, com proteção contra perda de dados.
- **NFR-004 — Manutenibilidade:** a arquitetura deverá permitir a evolução independente dos módulos funcionais.
- **NFR-005 — Testabilidade:** regras de negócio, cálculos e interpretação de dados deverão ser testáveis sem depender da renderização tridimensional.
- **NFR-006 — Segurança:** entradas e arquivos externos deverão ser validados antes de serem processados.
- **NFR-007 — Compatibilidade de assets:** modelos tridimensionais deverão seguir padrões documentados de escala, materiais, transformações e componentes modulares.
- **NFR-008 — Extensibilidade:** o produto deverá permitir adicionar novos conjuntos de assets e ambientações sem reestruturar os módulos principais.
- **NFR-009 — Funcionamento local:** as funcionalidades essenciais deverão estar disponíveis sem conexão com a internet.
- **NFR-010 — Evolução multiplayer:** as responsabilidades da aplicação deverão ser organizadas de maneira que a futura sincronização de sessões não dependa diretamente da interface gráfica.

---

## 8. Itens fora do escopo inicial

Os itens abaixo não deverão ser implementados como parte do primeiro produto funcional:

- Engine própria de jogos.
- Editor profissional de modelagem e escultura 3D.
- Sistema completo de animação e rigging.
- Motor próprio de física tridimensional.
- Criação de sistemas de regras de RPG pelo usuário.
- Implementação de regras oficiais de múltiplos sistemas comerciais.
- Inteligência artificial para gerar personagens e cenários.
- Marketplace de modelos tridimensionais.
- Multiplayer online.
- Sistema de voz e comunicação entre jogadores.
- Hospedagem própria de partidas.
- Sistema completo de campanhas e gerenciamento narrativo.

Esses itens poderão ser reavaliados em versões futuras, desde que não comprometam os objetivos centrais.

---

## 9. Arquitetura inicial proposta

A arquitetura deverá aproveitar o ecossistema .NET e manter a lógica central separada da engine gráfica. A engine será responsável pela experiência tridimensional, enquanto os componentes de domínio e aplicação permanecerão independentes sempre que possível.

### 9.1. Engine 3D

**Candidato principal (a validar):** Godot .NET (Stride aparece como alternativa em aberto).

Responsabilidades esperadas:

- Renderização tridimensional.
- Gerenciamento de cenas.
- Câmeras.
- Entrada de teclado e mouse.
- Interfaces gráficas.
- Animações.
- Física e colisões.
- Instanciação de modelos.
- Interação com o ambiente.

A escolha definitiva da engine deverá ser validada durante a etapa de planejamento técnico.

### 9.2. Camada de domínio — Domain

Responsável pelas entidades e regras centrais do produto. Entidades conceituais previstas:

- `Character`
- `CharacterAppearance`
- `CharacterEquipment`
- `AssetDefinition`
- `SceneDocument`
- `SceneObject`
- `Campaign` ou `Project`
- `Session`
- `DiceExpression`
- `DiceRoll`
- `DiceRollResult`

As entidades não deverão depender diretamente de tipos ou componentes da engine gráfica.

### 9.3. Camada de aplicação — Application

Responsável pelos casos de uso e pela coordenação das operações. Exemplos:

- `CreateCharacter`
- `UpdateCharacterAppearance`
- `SaveCharacter`
- `LoadCharacter`
- `CreateScene`
- `PlaceSceneObject`
- `SaveScene`
- `LoadScene`
- `StartSession`
- `AddCharacterToSession`
- `MoveToken`
- `RollDice`

A camada deverá centralizar as operações do produto, evitando que as regras sejam implementadas diretamente nos controles visuais.

### 9.4. Camada de infraestrutura — Infrastructure

Responsável pelos mecanismos de armazenamento e integração:

- Persistência local.
- Gerenciamento de arquivos.
- Catálogo de assets.
- Importação de modelos.
- Serialização e desserialização.
- Backups.
- Histórico de operações quando necessário.

A tecnologia de persistência definitiva deverá ser avaliada antes da implementação.

### 9.5. Camada de apresentação — Presentation

Responsável pela interface da aplicação e integração com a engine:

- Character Creator UI.
- Scene Builder UI.
- Session Mode UI.
- Asset Browser.
- Dice Interface.
- Camera Controller.
- Character Preview.
- Scene Renderer.

### 9.6. Organização conceitual

    VTT Application
    ├── Presentation   (Engine / 3D Interface)
    ├── Application    (Use Cases)
    ├── Domain         (Entities and Business Rules)
    └── Infrastructure (Persistence, Asset Management, Import/Export)

Essa é uma proposta de separação de responsabilidades, e não uma obrigação de criar camadas excessivamente complexas. A organização final dos projetos, assemblies e namespaces deverá ser decidida no planejamento técnico.

---

## 10. Arquitetura de assets tridimensionais

O gerenciamento de modelos será uma parte importante do projeto. A aplicação dependerá de uma biblioteca organizada de personagens, peças modulares e objetos de cenário.

Deverá existir um padrão para:

- Escala dos modelos.
- Posicionamento e pontos de origem.
- Materiais e texturas.
- Slots de equipamentos.
- Componentes de personagens.
- Compatibilidade entre peças.
- Esqueletos e animações, quando utilizados.
- Identificação e metadados dos assets.

A arquitetura deverá distinguir a definição de um asset de sua representação visual dentro da engine. Por exemplo, uma definição de personagem poderá referenciar um conjunto de componentes, enquanto a camada gráfica será responsável por instanciar esses componentes no modelo tridimensional.

Formatos de arquivo, ferramentas de produção e fluxo de importação deverão ser definidos no planejamento técnico.

---

## 11. Preparação para multiplayer futuro

O multiplayer não fará parte do primeiro produto funcional. Entretanto, a arquitetura deverá evitar que a lógica da sessão fique diretamente acoplada aos controles locais.

As operações importantes deverão poder ser representadas como ações da aplicação, por exemplo:

- Adicionar personagem à sessão.
- Mover miniatura.
- Alterar posição de objeto.
- Realizar rolagem.
- Alterar visibilidade de elementos.

Em uma versão futura, essas operações poderão ser transmitidas entre um mestre e os jogadores conectados. O sistema de comunicação, hospedagem, sincronização, autenticação e permissões não será projetado definitivamente neste documento. A intenção é preservar a possibilidade de expansão, não implementar infraestrutura de rede antecipadamente.

---

## 12. Evolução prevista do produto

A ordem abaixo representa uma proposta de desenvolvimento, sujeita ao refinamento do Grill-Me:

| Etapa | Objetivo |
| :--- | :--- |
| Release 0 | Fundação técnica e protótipo visual |
| Release 1 | Character Creator |
| Release 2 | Scene Builder |
| Release 3 | Session Mode e miniaturas |
| Release 4 | Sistema de dados e ferramentas adicionais |
| Release 5 | Aprimoramentos gráficos e funcionais |
| Release 6 | Multiplayer e recursos online |

Cada release deverá produzir uma entrega funcional, testável e demonstrável.

---

## 13. Questões deliberadamente abertas

As questões abaixo não deverão ser respondidas por suposição. Elas deverão ser investigadas durante o Grill-Me.

### Produto e experiência

1. Qual será o nome oficial do produto?
2. Qual será o público prioritário: mestres iniciantes, experientes ou ambos?
3. A interface deverá seguir uma identidade moderna de software ou incorporar elementos visuais da estética retro?
4. Qual será o idioma inicial da aplicação?
5. A primeira versão será exclusiva para Windows ou deverá funcionar em outros sistemas desktop?

### Criação de personagens

6. Quantos modelos humanoides básicos deverão existir inicialmente?
7. Como serão definidos os tipos corporais?
8. O usuário poderá alterar proporções corporais e características faciais?
9. As roupas e equipamentos serão peças independentes ou conjuntos predefinidos?
10. Como será realizada a compatibilidade entre roupas, corpos e acessórios?
11. Quais informações deverão aparecer na ficha do personagem?
12. Haverá suporte a personagens não humanoides desde a primeira versão?

### Cenários

13. A construção será baseada em grade, posicionamento livre ou uma combinação dos dois?
14. Como serão construídos terrenos, paredes e estruturas?
15. Quais ferramentas serão necessárias para ambientes internos e externos?
16. Como funcionarão os pavimentos?
17. Como serão organizados os conjuntos de assets?
18. Será possível importar modelos próprios?
19. Quais formatos de arquivo serão aceitos?
20. Qual será o tamanho inicial da biblioteca de objetos?

### Mestragem

21. Quais recursos são indispensáveis para conduzir uma sessão local?
22. O sistema deverá controlar iniciativa, pontos de vida e condições?
23. Como serão posicionadas as miniaturas?
24. Será necessária uma grade quadrada, hexagonal ou ambas?
25. Quais ferramentas de visibilidade e ocultação serão necessárias?
26. Como serão organizadas campanhas, sessões, NPCs e personagens?

### Sistema de dados

27. Qual gramática de expressões será aceita inicialmente?
28. Serão permitidas operações além de adição e subtração?
29. Haverá suporte a vantagem, desvantagem, repetição e seleção de resultados?
30. Os dados terão personalização visual individual ou por conjuntos?
31. Como serão apresentados e armazenados os resultados?

### Tecnologia e arquitetura

32. Qual engine oferece o melhor equilíbrio entre C#, desenvolvimento 3D, interface e manutenção?
33. Qual estratégia de persistência será adotada?
34. Como serão armazenados projetos, personagens, cenas e assets?
35. Como funcionará o versionamento dos arquivos de projeto?
36. Qual será a estratégia de testes?
37. Como será organizado o fluxo de criação e licenciamento de assets?
38. Quais requisitos mínimos de hardware serão estabelecidos?
39. Como a arquitetura será preparada para multiplayer sem antecipar complexidade desnecessária?

### Expansão

40. Como será realizada a instalação e distribuição da aplicação?
41. Haverá suporte a pacotes de assets externos?
42. Como serão disponibilizados novos conjuntos de ambientações?
43. Quais funcionalidades deverão ser priorizadas depois do primeiro lançamento?

---

## 14. Orientações para a etapa Grill-Me

A etapa Grill-Me deverá atuar como uma investigação dos requisitos e das decisões ainda não estabelecidas. As seguintes regras deverão ser respeitadas:

1. As decisões explicitamente confirmadas neste documento deverão ser preservadas.
2. Não transformar questões abertas em decisões definitivas sem consultar o usuário.
3. Não ampliar o projeto para um sistema completo de regras de RPG.
4. Não restringir o produto à fantasia medieval.
5. Não substituir a estética PSX modernizada por realismo fotográfico.
6. Não antecipar o desenvolvimento de multiplayer para o primeiro lançamento.
7. Avaliar alternativas tecnológicas com vantagens, limitações e consequências.
8. Identificar dependências entre funcionalidades.
9. Separar requisitos essenciais, desejáveis e expansões futuras.
10. Apontar riscos técnicos e de escopo.
11. Evitar criar funcionalidades apenas porque são comuns em outros VTTs.
12. Priorizar a experiência de criação de personagens, construção de cenários e utilização dos recursos na mesa virtual.

Ao final do Grill-Me, deverá existir uma visão consolidada, com as principais ambiguidades resolvidas e as decisões necessárias identificadas.

---

## 15. Critérios gerais de sucesso

O produto será considerado bem-sucedido quando conseguir entregar uma experiência integrada, na qual:

- O usuário consiga criar personagens com aparência tridimensional personalizável.
- Os personagens tenham uma identidade visual coerente com diferentes ambientações.
- O usuário consiga construir cenários tridimensionais sem precisar utilizar uma ferramenta externa de modelagem para as tarefas básicas.
- Os personagens possam ser utilizados diretamente nos cenários.
- O mestre consiga conduzir uma sessão localmente dentro da própria aplicação.
- O sistema de dados permita expressões personalizadas e apresente resultados compreensíveis.
- Personagens e cenários possam ser salvos, carregados e reutilizados.
- A aplicação mantenha uma identidade artística consistente.
- A arquitetura possibilite futuras expansões sem exigir a reescrita de seus componentes fundamentais.

---

## Notas complementares para o Grill-Me

- **Ponto crítico a investigar cedo:** dar atenção prioritária ao pipeline de criação, importação, compatibilidade e distribuição dos modelos 3D modulares (encaixe de roupas/corpos/acessórios, escalas, pivôs e materiais), pois isso impacta diretamente a arquitetura e a viabilidade do escopo.
- **Verificação técnica obrigatória:** versões de engines, requisitos de .NET e restrições de exportação citadas em conversas anteriores devem ser confirmadas na documentação oficial atual antes de qualquer decisão técnica definitiva.
- **Alinhamento de roadmap:** resolver a divergência entre a seção 5.2 / FR-015–FR-016 (que colocam o parser de dados no primeiro produto funcional) e a seção 12 (que empurra o sistema de dados para a Release 4).

*Fim do documento — Visão do Produto v0.1. Este documento estabelece a direção inicial do produto e não substitui a Constituição, as especificações funcionais, o planejamento técnico ou as tarefas que serão produzidas posteriormente pelo Spec Kit.*
