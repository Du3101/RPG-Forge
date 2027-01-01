# Contrato Técnico do Rig Humanoide Modular (`v1.0.0`)

**Feature**: `001-m0-foundation-modular-rig` | **Format**: `glTF 2.0` (`.glb` binário) | **Contract Version**: `1.0.0`

Este contrato define a especificação obrigatória para o esqueleto canônico, as 2 silhuetas base, os segmentos de vestuário substituíveis, os acessórios rígidos e a animação `Idle` do **Portão M0** (e base reutilizável no Marco M1).

---

## 1. Sistema de Coordenadas, Escala e Origem

- **Unidade:** `1 unidade = 1,0 metro` (sem escala de objeto não aplicada — `scale = (1, 1, 1)`).
- **Eixos:**
  - **Blender:** `+Z` para cima, `-Y` para frente.
  - **Godot (pós-exportação padrão `export_yup=True` no glTF 2.0):** `+Y` para cima, `-Z` para frente.
- **Pivô:** exatamente em `(0, 0, 0)` no centro entre as solas dos pés, tocando o plano do chão (`Y = 0` no Godot / `Z = 0` no Blender).
- **Alturas de referência:**
  - **Corpo A (`body_a` — ombros mais largos, quadril reto):** `~1,75 m`
  - **Corpo B (`body_b` — cintura mais fina, ombros levemente mais estreitos, silhueta esguia):** `~1,68–1,72 m`
  - **Regra crítica de `Skin`:** ambas as silhuetas compartilham **exatamente a mesma armature de 18 ossos com a mesma *rest pose***; a diferença entre Corpo A e Corpo B é feita na **modelagem das malhas** (largura de ombros, tórax, cintura, quadril e espessura de membros), garantindo zero distorção de `Skin` ao alternar peças e silhuetas em runtime.

---

## 2. Hierarquia Canônica dos 18 Ossos

Todos os arquivos `.glb` de malha deformável (`humanoid_rig_base.glb`, silhuetas e segmentos) DEVEM preservar exatamente esta hierarquia e nomenclatura (case-sensitive):

| # | Nome do Osso | Osso Pai | Altura aprox. Blender Z (`head → tail`) | Função |
| :-: | :--- | :--- | :--- | :--- |
| 1 | `Root` | *(raiz)* | `(0, 0, 0) → (0, 0, 0.10)` | Raiz no chão |
| 2 | `Hips` | `Root` | `(0, 0, 0.92) → (0, 0, 1.04)` | Pelve / centro de massa |
| 3 | `Spine` | `Hips` | `(0, 0, 1.04) → (0, 0, 1.24)` | Abdômen |
| 4 | `Chest` | `Spine` | `(0, 0, 1.24) → (0, 0, 1.46)` | Tórax + ponto de anexo `back` |
| 5 | `Neck` | `Chest` | `(0, 0, 1.46) → (0, 0, 1.54)` | Pescoço |
| 6 | `Head` | `Neck` | `(0, 0, 1.54) → (0, 0, 1.75)` | Cabeça + ponto de anexo `head` |
| 7 | `UpperArm.L` | `Chest` | `(0.19, 0, 1.42) → (0.43, 0, 1.42)` | Braço esquerdo (A/T-pose) |
| 8 | `LowerArm.L` | `UpperArm.L` | `(0.43, 0, 1.42) → (0.66, 0, 1.42)` | Antebraço esquerdo |
| 9 | `Hand.L` | `LowerArm.L` | `(0.66, 0, 1.42) → (0.76, 0, 1.42)` | Mão esquerda |
| 10 | `UpperArm.R` | `Chest` | `(-0.19, 0, 1.42) → (-0.43, 0, 1.42)` | Braço direito |
| 11 | `LowerArm.R` | `UpperArm.R` | `(-0.43, 0, 1.42) → (-0.66, 0, 1.42)` | Antebraço direito |
| 12 | `Hand.R` | `LowerArm.R` | `(-0.66, 0, 1.42) → (-0.76, 0, 1.42)` | Mão direita + ponto de anexo `right_hand` |
| 13 | `UpperLeg.L` | `Hips` | `(0.10, 0, 0.90) → (0.10, 0, 0.48)` | Coxa esquerda |
| 14 | `LowerLeg.L` | `UpperLeg.L` | `(0.10, 0, 0.48) → (0.10, 0, 0.08)` | Canela esquerda |
| 15 | `Foot.L` | `LowerLeg.L` | `(0.10, 0, 0.08) → (0.10, -0.18, 0.02)` | Pé esquerdo |
| 16 | `UpperLeg.R` | `Hips` | `(-0.10, 0, 0.90) → (-0.10, 0, 0.48)` | Coxa direita |
| 17 | `LowerLeg.R` | `UpperLeg.R` | `(-0.10, 0, 0.48) → (-0.10, 0, 0.08)` | Canela direita |
| 18 | `Foot.R` | `LowerLeg.R` | `(-0.10, 0, 0.08) → (-0.10, -0.18, 0.02)` | Pé direito |

---

## 3. Cortes e Costuras Modulares (Zero Clipping / Zero Fresta)

Para impedir pele atravessando roupa ou frestas visíveis durante a animação:

- **Malha Base (`body_a_base.glb` / `body_b_base.glb`):** contém **apenas cabeça, pescoço e mãos descobertas** (ou cabeça + pescoço + região acima de `Z = 1.49 m` e mãos abaixo do punho), pois tronco/braços são **integralmente substituídos** pelo segmento `Upper` e quadril/pernas/pés são **integralmente substituídos** pelo segmento `Lower`.
- **Costura Pescoço ↔ Upper (`Z = 1.49 m`):**
  - A gola/pescoço da base desce até `Z = 1.47 m` (com sobreposição interna limpa de `2 cm`).
  - O topo de todo segmento `Upper` fecha em `Z = 1.49 m` com anel de pescoço vinculado 100% ao peso de `Neck`/`Chest` idêntico ao da silhueta correspondente.
- **Costura Cintura: Upper ↔ Lower (`Z = 0.96 m`):**
  - O segmento `Lower` (calça/cinto) sobe até `Z = 0.99 m` (com anel superior alinhado a `Hips` 100%).
  - O segmento `Upper` (jaqueta/colete) termina em `Z = 0.95 m` (com borda inferior levemente mais larga, `+1,5 cm` radial, cobrindo o topo do cinto/calça e evitando qualquer fresta em flexão).
- **Costura Punho: Upper ↔ Mãos (`|X| = 0.66 m`):**
  - Mangas do segmento `Upper` fecham no punho `|X| = 0.66 m` vinculados 100% a `LowerArm.L/R`, sobrepondo levemente o início da mão (`|X| = 0.65 m`).

---

## 4. Pontos de Anexo Rígido (`BoneAttachment3D`)

Os acessórios rígidos são malhas estáticas **sem armature** exportadas com pivô no ponto exato de encaixe local ao osso pai:

| Slot | Osso Alvo | Acessório M0 | Orientação e Encaixe |
| :--- | :--- | :--- | :--- |
| `head` | `Head` | `acc_cap.glb` (Boné/Chapéu estilizado) | Pivô na base interna da copa, alinhado ao topo da cabeça (`Y` local relativo ao osso `Head`) com aba apontando para frente (`-Z` Godot / `-Y` Blender). |
| `back` | `Chest` | `acc_backpack.glb` (Mochila tática/explorador) | Pivô na face frontal das alças encostada nas costas do tórax (`+Z` Godot / `+Y` Blender), com margem calibrada para não atravessar `upper_jacket` nem `upper_tactical`. |
| `right_hand` | `Hand.R` | *(reservado para M1)* | Pivô na empunhadura. |

---

## 5. Animação de Repouso (`Idle`)

- **Duração:** `60` frames a `30 fps` (`2,0 s`), loop contínuo perfeito (frame `60` idêntico ao frame `0`).
- **Nome da ação/animação:** `Idle` (configurada com `LoopMode = Animation.LoopModeEnum.Linear` ao carregar no Godot).
- **Movimento:** respiração sutil em `Spine`/`Chest`, leve oscilação de `Head`, abaixamento natural dos braços a partir da T/A-pose (`UpperArm.L/R` e `LowerArm.L/R`) com balanço mínimo e estabilidade total de `Foot.L/R` e `Root` no chão (`Y = 0`).
- **Requisito Blender 5.3.1:** criada obrigatoriamente como **Slotted Action** com `action_slot` atribuído em `armature_obj.animation_data`.

---

## 6. Texturas, Orçamento de Triângulos e Importação no Godot

- **Texturas:** PNG embutido no `.glb`, resolução `64×64` ou `128×128` pixels, estilo blocos/sombras pintadas inspirados em `Ref1.webp`/`Ref2.webp`, filtragem **Nearest-Neighbor** (`filter_nearest`) no material PSX do Godot.
- **Orçamento low-poly (M0):**
  - Silhueta base (cabeça + pescoço + mãos): `<= 400` triângulos.
  - Segmento `Upper` ou `Lower`: `<= 500` triângulos cada.
  - Acessório rígido: `<= 250` triângulos cada.
  - Personagem completo montado: `<= 1.900` triângulos.
- **Configuração obrigatória `.glb.import` no Godot 4.8:**
  - `skins/use_named_skins=true` para todas as silhuetas e segmentos deformáveis.
  - `nodes/root_type=""` padrão preservando o `Skeleton3D` com os 18 nomes exatos.
