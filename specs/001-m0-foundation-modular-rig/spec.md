# Feature Specification: Fundação do Aplicativo, Projetos Locais, Visual PSX e Personagem Modular (Marco M0)

**Feature Branch**: `001-m0-foundation-modular-rig`

**Created**: 2026-12-30

**Status**: Draft

**Input**: User description: "Fundação do aplicativo desktop local, gerenciamento inicial de projetos, apresentação visual PSX modernizada e validação do personagem humanoide modular (Marco M0). Cobrir: (1) experiência inicial e gerenciamento de projetos locais offline em português do Brasil com visual moderno escuro e nome configurável; (2) visualização 3D interativa com iluminação atmosférica, alternância em tempo real entre Limpo, PSX Suave e PSX Clássico e controles de câmera; (3) validação do personagem humanoide modular (Portão M0) com 2 silhuetas (Corpo A e Corpo B), pelo menos 2 opções independentes de vestuário por segmento, pelo menos 2 acessórios rígidos acopláveis/removíveis e animação contínua de repouso, com persistência do estado ao reabrir; (4) metas de experiência e qualidade offline, carregamento < 3 s, meta >= 60 FPS em Full HD e mensagens amigáveis em português do Brasil."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Criar, Abrir e Gerenciar Projetos Locais Offline (Priority: P1)

Como mestre de RPG utilizando o aplicativo no meu computador sem depender de internet, quero abrir a tela inicial em português do Brasil, criar um novo projeto local em uma pasta de minha escolha, abrir projetos já existentes e acessar rapidamente meus projetos recentes, recebendo avisos claros sempre que algo estiver inválido ou ausente.

**Why this priority**: Sem um fluxo confiável de criação, abertura e gerenciamento de projetos locais, o usuário não consegue sequer acessar o ambiente de trabalho nem preservar o que foi configurado.

**Independent Test**: Pode ser testada isoladamente iniciando o aplicativo sem conexão com a internet, criando um projeto novo em uma pasta vazia, retornando à tela inicial, conferindo a presença do projeto na lista de recentes, reabrindo-o e verificando o comportamento diante de nome inválido, conflito de pasta e projeto recente removido manualmente.

**Acceptance Scenarios**:

1. **Given** que o aplicativo é aberto sem conexão com a internet, **When** a tela inicial carrega, **Then** o usuário visualiza o nome de exibição configurável do produto (provisoriamente "RPG Forge"), interface em visual moderno escuro de alta legibilidade, 100% dos textos em português do Brasil e opções claras para criar projeto, abrir projeto existente e acessar projetos recentes.
2. **Given** que o usuário está na tela de criação de projeto, **When** informa um nome válido e escolhe uma localização disponível sem projeto existente, **Then** o aplicativo cria o projeto local, registra-o na lista de projetos recentes e abre imediatamente o ambiente principal.
3. **Given** que o usuário tenta criar um projeto, **When** deixa o nome em branco, usa apenas espaços, insere caracteres inválidos ou escolhe um destino que já contém um projeto, **Then** o aplicativo bloqueia a criação, não sobrescreve dados existentes e exibe uma mensagem clara orientando como corrigir.
4. **Given** que existem projetos registrados na lista de recentes, **When** o usuário seleciona um projeto válido, **Then** o projeto é aberto em menos de 3 segundos no computador de referência.
5. **Given** que um projeto da lista de recentes foi movido, excluído ou teve seus dados alterados para um formato inválido ou incompatível fora do aplicativo, **When** o usuário tenta abri-lo, **Then** o aplicativo não trava, exibe uma mensagem amigável explicando o problema sem jargão técnico interno e oferece a opção de remover a entrada da lista de recentes.

---

### User Story 2 - Validar Personagem Humanoide Modular Animado em Tempo Real (Priority: P1)

Como mestre ou avaliador do produto (Portão M0), quero inspecionar dentro de um projeto aberto um personagem humanoide modular animado em tempo real, alternando entre duas silhuetas base, trocando peças de vestuário independentes e acoplando/removendo acessórios rígidos para confirmar que todas as combinações permanecem visualmente alinhadas e sem atravessamentos.

**Why this priority**: A compatibilidade modular do personagem humanoide é o maior risco do produto e pré-requisito obrigatório antes da produção do criador completo de personagens e da biblioteca de roupas (Marco M1).

**Independent Test**: Pode ser testada isoladamente com um projeto aberto percorrendo a matriz de combinações (2 silhuetas × opções de parte superior × opções de parte inferior × presença/ausência de 2 acessórios rígidos), observando o personagem de frente, lado e costas durante a animação contínua de repouso.

**Acceptance Scenarios**:

1. **Given** que um projeto está aberto no ambiente principal, **When** a cena inicial é exibida, **Then** um personagem humanoide modular aparece centralizado em animação contínua de repouso fluida, com silhueta e vestuário legíveis.
2. **Given** que o personagem está em exibição, **When** o usuário alterna entre "Corpo A" e "Corpo B", **Then** a silhueta corporal muda imediatamente mantendo alinhamento ao chão, animação contínua de repouso e proporções/encaixe coerentes das peças e acessórios ativos.
3. **Given** que uma silhueta está selecionada, **When** o usuário troca independentemente a opção de vestuário da parte superior (mínimo de 2 opções) e da parte inferior (mínimo de 2 opções), **Then** as peças são substituídas instantaneamente sem atravessamento visual entre pele e roupa e sem frestas aparentes nas junções do tronco, braços, cintura ou pernas.
4. **Given** que qualquer combinação de silhueta e vestuário está ativa, **When** o usuário acopla ou remove cada um dos acessórios externos rígidos disponíveis (mínimo de 2 acessórios, como item de cabeça/cabelo e item nas costas ou mãos), **Then** o acessório acompanha exatamente os movimentos da região correspondente durante toda a animação de repouso sem flutuar, afundar ou descolar.
5. **Given** que o usuário alterna rapidamente entre silhuetas, peças e acessórios em sequência, **When** cada mudança é aplicada, **Then** o personagem permanece íntegro, sem peças duplicadas, sem peças invisíveis indevidamente e sem travamentos perceptíveis.

---

### User Story 3 - Inspecionar Ambiente 3D com Perfis Visuais PSX Modernizado e Câmera Interativa (Priority: P2)

Como mestre, quero inspecionar o personagem e o ambiente de prova com iluminação atmosférica e controles fluidos de câmera, alternando em tempo real entre os perfis visuais "Limpo", "PSX Suave" e "PSX Clássico" para avaliar a direção artística do produto.

**Why this priority**: Valida a identidade visual PSX modernizada e o conforto de visualização/desempenho antes da construção do editor de cenários completo (Marco M2), sem bloquear o funcionamento básico dos projetos.

**Independent Test**: Pode ser testada isoladamente abrindo um projeto, orbitando e aproximando/afastando a câmera ao redor do personagem, acionando o reenquadramento inicial e alternando entre os três perfis visuais em janela Full HD.

**Acceptance Scenarios**:

1. **Given** que o ambiente principal está aberto, **When** o usuário observa a cena, **Then** o espaço exibe iluminação atmosférica (luz principal global, luzes pontuais e sensação de profundidade) sobre geometria simplificada com texturas nítidas de baixa resolução.
2. **Given** que o ambiente 3D está ativo, **When** o usuário alterna entre os perfis visuais "Limpo", "PSX Suave" e "PSX Clássico", **Then** a aparência da cena muda imediatamente: "Limpo" preserva nitidez total; "PSX Suave" aplica acabamento retrô discreto mantendo boa leitura; "PSX Clássico" aplica de forma mais acentuada redução de definição, pontilhado de cor e aparência clássica de vértices.
3. **Given** que o usuário interage com a área 3D, **When** executa comandos de orbitar, aproximar/afastar ou reenquadrar a visão inicial, **Then** a câmera responde imediatamente dentro de limites confortáveis que impedem atravessar o chão ou perder o personagem de vista, e o reenquadramento restaura exatamente a visão padrão.

---

### User Story 4 - Persistir e Restaurar o Estado do Projeto com Segurança (Priority: P2)

Como mestre, quero que a última combinação escolhida de silhueta, peças de vestuário, acessórios rígidos e perfil visual fique salva com segurança no projeto para que, ao fechar e reabrir o aplicativo, eu retome exatamente o mesmo estado sem risco de perder alterações.

**Why this priority**: Comprova a confiabilidade do salvamento local e protege o usuário contra corrupção ou perda acidental de trabalho já desde o primeiro marco.

**Independent Test**: Pode ser testada isoladamente alterando todas as seleções (silhueta, parte superior, parte inferior, acessórios e perfil visual), salvando o projeto, fechando o aplicativo completamente, reabrindo o mesmo projeto e confirmando restauração idêntica, além de testar a tentativa de sair com alterações não salvas.

**Acceptance Scenarios**:

1. **Given** que o usuário alterou a silhueta, as peças de vestuário, os acessórios ou o perfil visual, **When** executa a ação de salvar o projeto, **Then** o aplicativo grava as alterações de forma segura (evitando deixar o projeto parcialmente gravado em caso de interrupção) e indica claramente que não há alterações pendentes.
2. **Given** que um projeto foi salvo com uma combinação específica (por exemplo: Corpo B, vestuário superior 2, vestuário inferior 1, ambos acessórios ativos e perfil "PSX Suave"), **When** o usuário fecha o aplicativo completamente e reabre o mesmo projeto, **Then** todas essas escolhas são restauradas exatamente como estavam no momento do salvamento.
3. **Given** que o usuário fez alterações ainda não salvas, **When** tenta retornar à tela inicial, abrir outro projeto ou fechar o aplicativo, **Then** recebe uma confirmação clara oferecendo salvar, descartar ou cancelar a ação.
4. **Given** que uma gravação falha (por exemplo, pasta protegida contra escrita ou disco sem espaço), **When** o usuário tenta salvar, **Then** os dados previamente salvos do projeto permanecem intactos e uma mensagem amigável explica que não foi possível salvar.

---

### Edge Cases

- **Nome de projeto inválido:** nome vazio, composto apenas por espaços, longo demais ou contendo caracteres reservados do sistema operacional deve ser rejeitado com orientação clara em português antes de criar qualquer pasta.
- **Conflito de localização ao criar projeto:** escolher um diretório que já contenha um projeto válido ou arquivos incompatíveis nunca deve sobrescrever ou apagar dados existentes.
- **Projeto recente ausente, movido ou renomeado:** abrir uma entrada recente cujo destino não existe mais deve exibir aviso amigável e permitir remover a entrada obsoleta da lista sem interromper a tela inicial.
- **Lista local de projetos recentes corrompida ou ilegível:** na inicialização, preservar uma cópia de segurança do registro danificado, iniciar normalmente com a lista vazia (sem bloquear a abertura do aplicativo) e exibir aviso discreto em português do Brasil.
- **Subpastas internas auxiliares ausentes:** se subpastas vazias da estrutura auxiliar de um projeto válido tiverem sido removidas externamente, restaurá-las automaticamente ao abrir o projeto, sem tratá-lo como corrompido (tolerando pastas somente leitura com aviso não bloqueante).
- **Dados de projeto corrompidos ou incompatíveis:** abrir manualmente ou via recentes um projeto com metadados incompletos, ilegíveis ou de versão não suportada deve recusar a abertura com mensagem clara sem travar o aplicativo e sem sobrescrever o arquivo original.
- **Referência a ativo ausente ou incompatível em projeto válido:** ao abrir um projeto salvo que aponte para silhueta, peça de vestuário ou acessório inexistente ou incompatível com o catálogo atual, abrir aplicando automaticamente a opção padrão compatível (ou omitindo o acessório ausente), sinalizar alterações pendentes sem sobrescrever automaticamente o registro salvo e exibir aviso claro com o ajuste realizado.
- **Combinação rápida de peças e perfis:** acionar repetidamente em curto intervalo as trocas de silhueta, vestuário superior/inferior, acessórios e perfis visuais não deve deixar peças órfãs, sobrepostas ou dessincronizadas da interface.
- **Falha durante salvamento (inclusive ao sair):** indisponibilidade de permissão de escrita ou falta de espaço durante o salvamento deve preservar intacta a última versão salva válida do projeto; se o salvamento falhar a partir do diálogo de saída com alterações pendentes, a saída ou troca de projeto é cancelada mantendo o estado atual em tela.
- **Redimensionamento de janela:** redimensionar a janela desktop (a partir da resolução mínima `1280×720`, incluindo tela cheia e Full HD) deve preservar legibilidade dos painéis laterais/superiores (com rolagem vertical automática quando necessário) e a proporção correta da área 3D.
- **Ambiente sem internet:** o aplicativo deve iniciar, criar projetos, alternar recursos visuais, salvar e reabrir sem qualquer tentativa de conexão externa ou mensagem de erro de rede.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: O sistema DEVE apresentar uma tela inicial em visual moderno escuro de alta legibilidade, em português do Brasil, exibindo o nome de exibição do produto de forma configurável (mantido provisoriamente como "RPG Forge"), com indicador visual claro de foco nos elementos interativos, suporte à tecla `Esc` para cancelar diálogos abertos e centralização de todos os textos visíveis em estrutura preparada para tradução futura.
- **FR-002**: O sistema DEVE permitir criar um novo projeto local informando nome e pasta-pai de destino, validando nome vazio, composto apenas por espaços ou com caracteres inválidos, criando automaticamente uma nova subpasta dedicada com o nome sanitizado dentro da pasta escolhida, exibindo o caminho final previsto antes da confirmação e bloqueando a criação caso essa subpasta já exista e não esteja vazia ou já contenha um projeto.
- **FR-003**: O sistema DEVE permitir abrir um projeto existente selecionado pelo usuário e manter uma lista persistente de projetos recentes exibindo nome, localização e acesso rápido para abertura ou remoção da entrada (deixando explícito que a remoção apaga apenas o atalho da lista, preservando os arquivos no computador), exibindo um estado vazio amigável em português do Brasil na primeira execução orientando a criar o primeiro projeto ou abrir um existente.
- **FR-004**: O sistema DEVE tratar de forma amigável e sem travamento: (a) projetos recentes ou selecionados movidos, excluídos, corrompidos, incompletos ou de versão incompatível, exibindo mensagens claras em português do Brasil sem jargão técnico interno e sem alterar o arquivo original; (b) registro local da lista de recentes corrompido ou ilegível na inicialização, preservando uma cópia do registro danificado, iniciando com a lista vazia e exibindo aviso discreto; e (c) projetos válidos que referenciem silhueta, peça ou acessório ausente ou incompatível no catálogo atual, abrindo com ajuste automático para a opção padrão compatível (ou omissão do acessório ausente), sinalizando alterações pendentes sem sobrescrever o arquivo salvo e exibindo aviso claro do ajuste.
- **FR-005**: O sistema DEVE operar integralmente offline, sem exigir conexão com internet, criação de conta, autenticação ou serviço externo para qualquer funcionalidade do Marco M0.
- **FR-006**: O sistema DEVE exibir uma área de visualização 3D interativa com iluminação atmosférica (luz global, luzes pontuais e sensação de profundidade/ambiente) coerente com a estética retrô-moderna estilizada (geometria simplificada e texturas nítidas de baixa resolução).
- **FR-007**: O sistema DEVE permitir alternar em tempo real entre três perfis visuais: "Limpo" (nitidez total), "PSX Suave" e "PSX Clássico" (aplicando progressivamente redução de definição, pontilhado de cor e aparência clássica de vértices).
- **FR-008**: O sistema DEVE fornecer controles responsivos de câmera na área 3D permitindo orbitar 360° ao redor do personagem (arrastando com o mouse na área 3D), aproximar/afastar (roda do mouse) entre `1,2 m` e `6,0 m` de distância, manter a elevação vertical limitada entre `5°` e `80°` (impedindo atravessar o chão ou inverter o topo) e reenquadrar para a visão inicial padrão por botão dedicado e pela tecla `R` (quando nenhum campo de texto estiver em foco).
- **FR-009**: O sistema DEVE permitir alternar em tempo real entre 2 silhuetas corporais base humanoides distintas ("Corpo A" e "Corpo B") mantendo alinhamento correto no plano do chão e coerência de proporções.
- **FR-010**: O sistema DEVE permitir substituir de forma independente peças de vestuário em pelo menos 2 segmentos distintos do corpo (no mínimo parte superior e parte inferior), disponibilizando pelo menos 2 opções por segmento sem atravessamento visual entre pele e roupa e sem frestas aparentes nas junções.
- **FR-011**: O sistema DEVE permitir acoplar e remover independentemente pelo menos 2 acessórios externos rígidos presos às regiões correspondentes do personagem (por exemplo, item de cabeça/cabelo e item nas costas ou mãos), acompanhando fielmente o movimento durante a animação sem descolar.
- **FR-012**: O sistema DEVE executar uma animação contínua e fluida de repouso aplicada de forma consistente em ambas as silhuetas e em todas as combinações possíveis de vestuário e acessórios.
- **FR-013**: O sistema DEVE disponibilizar salvamento explícito do projeto (por botão e atalho `Ctrl+S`), indicador claro de alterações pendentes, feedback visual de operação em andamento bloqueando acionamentos duplicados durante criação, abertura e salvamento, confirmação breve em português do Brasil ao concluir o salvamento e gravação segura para que falhas ou interrupções não corrompam a última versão válida salva.
- **FR-014**: O sistema DEVE persistir e restaurar exatamente a última combinação salva de silhueta corporal, opções de vestuário por segmento, acessórios ativos e perfil visual escolhido ao fechar e reabrir o projeto ou o aplicativo.
- **FR-015**: O sistema DEVE solicitar confirmação amigável (salvar, descartar ou cancelar) sempre que o usuário tentar voltar à tela inicial, abrir outro projeto ou fechar o aplicativo com alterações não salvas; caso o usuário escolha **Salvar** e a gravação falhe, o sistema DEVE cancelar a saída ou troca, exibir mensagem de erro amigável e manter o projeto aberto com as alterações preservadas em tela.
- **FR-016**: O sistema DEVE manter a interface responsiva e legível a partir da resolução mínima de janela `1280×720` (incluindo `1920×1080` e resoluções superiores), garantindo rolagem vertical automática nos painéis laterais quando a altura for reduzida, sem sobreposição ou corte de controles essenciais.

### Key Entities

- **Projeto**: Unidade local de trabalho criada pelo usuário em uma pasta específica; contém identificador único, nome, versão do formato de dados, datas de criação/última atualização e o estado salvo do ambiente de prova (perfil visual e configuração do personagem modular).
- **Entrada de Projeto Recente**: Referência armazenada localmente pelo aplicativo contendo identificador, nome exibido, localização do projeto e data de último acesso para reabertura rápida na tela inicial.
- **Perfil Visual**: Preferência de acabamento retrô da visualização 3D selecionável entre três níveis predefinidos ("Limpo", "PSX Suave" e "PSX Clássico").
- **Personagem Modular de Prova**: Entidade exibida no ambiente 3D composta por uma silhueta corporal base ativa ("Corpo A" ou "Corpo B"), um conjunto de seleções de vestuário por segmento e uma lista de acessórios rígidos acoplados, todos compartilhando a mesma animação de repouso.
- **Segmento de Vestuário**: Opção substituível associada a uma região anatômica específica (como parte superior ou parte inferior), com identificador único, rótulo localizável e compatibilidade garantida com as silhuetas base.
- **Acessório Rígido**: Elemento externo opcional acoplado a um ponto anatômico de referência do personagem (como cabeça, costas ou mão), podendo ser ligado ou desligado sem afetar os demais segmentos.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Um usuário consegue criar um novo projeto local a partir da tela inicial e visualizar o personagem modular iluminado no ambiente 3D em menos de 1 minuto.
- **SC-002**: Reabrir um projeto existente pela lista de recentes (ou pelo seletor de abertura) conclui o carregamento completo em menos de 3 segundos no computador intermediário de referência.
- **SC-003**: 100% das combinações da matriz de prova (2 silhuetas × opções de parte superior × opções de parte inferior × 4 estados possíveis de 2 acessórios rígidos) passam em inspeção visual frontal, lateral e traseira sem atravessamento entre pele e roupa, sem frestas nas junções e sem descolamento durante 3 ciclos completos da animação de repouso.
- **SC-004**: Durante a inspeção contínua com câmera, alternância entre perfis visuais e troca de peças do personagem em resolução Full HD (1920×1080) no computador intermediário de referência, a visualização mantém fluidez mínima de 60 quadros por segundo sem congelamentos perceptíveis.
- **SC-005**: 100% das seleções salvas (silhueta, peças de vestuário, acessórios ativos e perfil visual) são restauradas de forma idêntica após encerrar completamente e reabrir o aplicativo.
- **SC-006**: 100% das operações previstas no Marco M0 funcionam sem acesso à internet e sem qualquer mensagem de erro de rede.
- **SC-007**: 100% dos rótulos, botões, confirmações e mensagens de erro exibidos ao usuário estão em português do Brasil claro, sem mistura de idiomas e sem exposição de jargão técnico interno.
- **SC-008**: Em tentativas simuladas de falha de abertura (projeto ausente, corrompido ou incompatível) e falha de salvamento (destino protegido contra escrita), 0% dos casos causam fechamento inesperado do aplicativo ou perda dos dados previamente salvos.

## Assumptions

- **Plataforma inicial de validação**: A validação oficial do Marco M0 ocorre em ambiente desktop Windows (computador intermediário-acessível com tela Full HD e janela mínima suportada `1280×720`), mantendo experiência portável para outros sistemas desktop em marcos futuros.
- **Acessibilidade mínima e atalhos no M0**: O Marco M0 inclui atalhos essenciais (`Ctrl+S` salvar, `R` reenquadrar câmera quando fora de campo de texto, `Esc` cancelar diálogos) e foco visual claro nos controles em tema escuro; recursos avançados de acessibilidade (como suporte completo a leitor de tela e temas de alto contraste customizados) ficam fora do escopo do M0.
- **Política de pasta de projeto**: Ao criar um projeto, o aplicativo sempre cria uma nova subpasta dedicada derivada do nome sanitizado dentro da pasta-pai escolhida pelo usuário, evitando misturar arquivos do projeto com arquivos soltos.
- **Perfil visual padrão inicial**: Novos projetos abrem com o perfil "Limpo" selecionado (base nítida com iluminação atmosférica e texturas pixeladas), podendo o usuário alternar imediatamente para "PSX Suave" ou "PSX Clássico".
- **Política de projetos recentes**: A tela inicial mantém até os 10 projetos abertos ou criados mais recentemente, ordenados do mais recente para o mais antigo, permitindo remover entradas manualmente sem excluir a pasta do projeto do computador.
- **Política de salvamento**: O Marco M0 adota salvamento explícito acionado pelo usuário (com indicador de alterações pendentes e confirmação ao sair/trocar de projeto), evitando gravações inesperadas enquanto o usuário experimenta combinações.
- **Nome de exibição configurável**: "RPG Forge" é adotado como codinome provisório e centralizado para fácil alteração futura sem impacto funcional.
- **Idioma inicial**: Português do Brasil é o único idioma entregue neste marco, porém todo texto visível já nasce estruturado para adição posterior de outros idiomas.
- **Modelos de prova incluídos**: Os ativos visuais do personagem modular de prova (2 silhuetas, 2+ opções por segmento de vestuário, 2+ acessórios rígidos e animação contínua de repouso) fazem parte da entrega do Marco M0 exclusivamente para validar o encaixe e a estética; a biblioteca completa multi-ambientação pertence aos marcos seguintes.
- **Limites explícitos fora de escopo do Marco M0**: Criador completo de personagens com rosto combinável, paletas de cores, múltiplas poses e ficha descritiva/campos livres (Marco M1); editor de cenários, biblioteca multi-ambientação completa, múltiplos pavimentos e importação de modelos externos (Marco M2); modo de sessão, movimentação de miniaturas, grade tática, régua, rastreadores, rolagem/parser de dados e empacotamento final de distribuição (Marco M3); dados 3D físicos, pacotes externos, Tela dos Jogadores, Fog of War, outros idiomas/sistemas operacionais e multiplayer (Ondas pós-MVP).
