# Contrato Técnico do Rig Humanoide Modular v2 (`2.0.0` — Marco M1)

**Feature**: `002-m1-character-creator` | **Format**: `glTF 2.0` (`.glb`) + PNG `64×64` RGBA | **Contract Version**: `2.0.0`

Este contrato evolui o contrato v1.0.0 do Marco M0 preservando **exatamente os mesmos 18 ossos canônicos e *rest pose***, adicionando cabeças substituíveis, composição facial `64×64` em camadas, 4 segmentos deformáveis independentes (`upper`, `lower`, `hands`, `feet`), tingimento por máscara alpha, 5 pontos de anexo rígido com regra `hidesHair`, 6 poses/animações e o catálogo inicial de 3 eixos (**57 opções modulares + 3 presets**).

---

## 1. Esqueleto Canônico de 18 Ossos e Sistema de Coordenadas

- Idêntico ao contrato M0 (`1 unidade = 1,0 m`, escala aplicada `(1,1,1)`, pivô no chão `(0,0,0)`, frente `-Y` no Blender → `+Z` no Godot).
- Ossos case-sensitive: `Root`, `Hips`, `Spine`, `Chest`, `Neck`, `Head`, `UpperArm.L`, `LowerArm.L`, `Hand.L`, `UpperArm.R`, `LowerArm.R`, `Hand.R`, `UpperLeg.L`, `LowerLeg.L`, `Foot.L`, `UpperLeg.R`, `LowerLeg.R`, `Foot.R`.
- **Escala global de altura/porte (`FR-006`):** aplicada uniformemente no nó raiz `ModularCharacterView` em `(0, 0, 0)` no intervalo `[0.85, 1.15]` (padrão `1.00`), mantendo os pés apoiados em `Y = 0` e os anexos rígidos proporcionalmente alinhados.

---

## 2. Cortes e Costuras dos 4 Segmentos Deformáveis + Cabeça

| Parte | Arquivo / Slot | Regra de Costura / Sobreposição | Peso de Costura |
| :--- | :--- | :--- | :--- |
| **Silhueta Base** (`body_a_base.glb`, `body_b_base.glb`) | `CharacterSilhouette` | Contém **apenas o pescoço** (`Z = 1.47 m → 1.545 m`, sobreposição interna de `2 cm` sob a gola e `1 cm` dentro da base da cabeça). | `Neck` / `Chest` |
| **Cabeça** (`head_*.glb`) | `CharacterHead` | `3` presets (`head_classic`, `head_angular`, `head_round`) cobrindo `Z = 1.535 m → topo` (`~1.75 m` / `1.71 m`), UV 360° real (costura atrás `u = 0.0 / 1.0`, frente exata `u = 0.50`). | `Head` (100%) |
| **Tronco / Superior** | `CharacterSegment` (`upper`) | Fecha na gola `Z = 1.49 m`, desce até `Z = 0.95 m` (`+1,5 cm` radial cobrindo a cintura), mangas terminam em `|X| = 0.66 m` (faixa UV lateral sólida sem estampar o peito). | `Neck`/`Chest`/`Hips`/`UpperArm`/`LowerArm` |
| **Pernas / Inferior** | `CharacterSegment` (`lower`) | Sobe até `Z = 0.99 m` (dentro do tronco), termina no tornozelo `Z = 0.14 m` (com sobreposição interna limpa de `2 cm` para os calçados). | `Hips`/`UpperLeg`/`LowerLeg` |
| **Mãos / Luvas** | `CharacterSegment` (`hands`) | Encaixa no punho `|X| = 0.65 m` (dentro da manga em `0.66 m`) até ponta da mão (`|X| = 0.76 m`). Mãos descobertas usam `SkinHex`; luvas/manoplas usam `HandsHex`. | `Hand.L/R` (85%), `LowerArm.L/R` (15%) |
| **Pés / Calçados** | `CharacterSegment` (`feet`) | Sobe até `Z = 0.16 m` (cobrindo o tornozelo em `0.14 m`) com sola plana tocando exatamente `Z = 0.00 m`. | `Foot.L/R` / `LowerLeg.L/R` |

---

## 3. Composição Facial `64×64` e Máscara Alpha de Tingimento

### 3.1. Composição Facial em Camadas (`FaceLayer` PNG `64×64` RGBA *nearest-neighbor*)
Ordem de composição em memória (`Image.BlendRect`):
1. **Base de pele:** fundo preenchido com `SkinHex` (com leve sombreado de contorno na mandíbula/nariz) + topo e costas de cabelo preenchidos com `HairHex` (base neutra opcional quando sem `hair` rígido).
2. **`eyebrows` (`4` opções):** sobrancelhas na região frontal `y = 20..25`, `x = 24..40`, tingidas por `HairHex`.
3. **`eyes` (`4` opções):** esclera fixa + íris tingida por `EyesHex` (`y = 25..29`, `x = 25..39`).
4. **`mouth` (`4` opções):** boca frontal (`y = 37..42`, `x = 28..36`).
5. **`detail` (`4` opções + `null`):** `detail_beard` (tingido por `HairHex`), `detail_scar`, `detail_makeup`, `detail_freckles`.

### 3.2. Tingimento por Máscara Alpha (`psx_surface.gdshader`)
- `tex.a == 1.0`: região **tingível** (`tex.rgb * albedo_color.rgb`) — tecido principal, armadura, cabelo, luva, bota.
- `tex.a == 0.0`: região **protegida** (`tex.rgb` original) — fivelas metálicas, zíperes, pele exposta, olhos brancos, camiseta interna.
- Fórmula do fragment shader: `ALBEDO = mix(tex.rgb, tex.rgb * albedo_color.rgb, tex.a);` (compatível com RGB opaco do M0 onde `tex.a == 1.0` e `albedo_color = white`).

---

## 4. Pontos de Anexo Rígido (`BoneAttachment3D` — 5 Slots)

| Slot | Osso Alvo | Máx. Ativo | Regra Especial |
| :--- | :--- | :-: | :--- |
| `hair` | `Head` | 1 | Tingido com `HairHex`; ocultado automaticamente se o `headwear` ativo tiver `hidesHair: true` (seleção preservada). |
| `headwear` | `Head` | 1 | Declara `hidesHair` no `pack.json` (`helmet_medieval: true`; `cap`, `fedora`, `visor_cyber: false`). |
| `facewear` | `Head` | 1 | Óculos, máscara tática e visor mono alinhados à frente (`+Z` Godot / `-Y` Blender) sem atravessar nariz/queixo. |
| `back` | `Chest` | 1 | Mochila, capa e pack cibernético com folga traseira segura para todos os torsos `body_a`/`body_b`. |
| `right_hand` | `Hand.R` | 1 | Lanterna, espada curta e tablet/datapad com pivô na empunhadura. |

> **Nota de migração (`v1.0.0 → v2.0.0`):** o slot M0 `"head"` (`AccessorySlot.Head`) foi substituído pelos slots `"hair"`, `"headwear"` e `"facewear"`, movendo `core.m0.acc.cap` para `"headwear"` (`hidesHair: false`, `attachBone: "Head"`). Como `project.json` v1 armazena apenas IDs em `activeAccessoryIds`, a migração M0 → M1 preserva `core.m0.acc.cap` sem *fallback*.

---

## 5. Poses e Animações Compartilhadas (`humanoid_rig_base.glb`)

Todas criadas via *Slotted Actions* + faixas NLA no Blender 5.3.1:

| Nome (`CharacterPose`) | Duração (`30 fps`) | Loop | Descrição / Contato no Chão |
| :--- | :-: | :-: | :--- |
| `Idle` | 60 frames (2,0 s) | `Linear` | Respiração sutil, braços relaxados (`-1.08 rad`), pés fixos em `Y = 0`. |
| `Walk` | 40 frames (1,33 s) | `Linear` | Ciclo básico de caminhada (balanço alternado de pernas e braços), pés tocam `Y = 0` no apoio. |
| `Neutral` | 2 frames | Estática | Postura neutra ereta, simétrica, ideal para inspeção de roupas e proporções. |
| `Combat` | 2 frames | Estática | Base aberta flexionada, braço direito pronto à frente, equilíbrio firme em `Y = 0`. |
| `Seated` | 2 frames | Estática | Quadris e joelhos flexionados a ~90° em altura de assento, pés próximos ao plano `Y = 0`. |
| `Prone` | 2 frames | Estática | Personagem caído/inconsciente deitado paralelo ao plano do chão (`Y >= 0.08`). |

---

## 6. Inventário do Catálogo Inicial M1 (57 Opções + 3 Presets)

- **Silhuetas (`2`):** `core.m0.silhouette.body_a`, `core.m0.silhouette.body_b`
- **Cabeças (`3`):** `core.m1.head.classic`, `core.m1.head.angular`, `core.m1.head.round`
- **Camadas faciais (`16`):**
  - Olhos (`4`): `core.m1.face.eyes.determined`, `core.m1.face.eyes.sharp`, `core.m1.face.eyes.wide`, `core.m1.face.eyes.tired`
  - Sobrancelhas (`4`): `core.m1.face.brows.neutral`, `core.m1.face.brows.serious`, `core.m1.face.brows.arched`, `core.m1.face.brows.thick`
  - Bocas (`4`): `core.m1.face.mouth.neutral`, `core.m1.face.mouth.smile`, `core.m1.face.mouth.stern`, `core.m1.face.mouth.open`
  - Detalhes (`4` + `null`): `core.m1.face.detail.beard`, `core.m1.face.detail.scar`, `core.m1.face.detail.makeup`, `core.m1.face.detail.freckles`
- **Superior (`6`):** `core.m0.upper.jacket`, `core.m0.upper.tactical`, `core.m1.upper.tunic`, `core.m1.upper.gambeson`, `core.m1.upper.cyber_coat`, `core.m1.upper.hoodie`
- **Inferior (`5`):** `core.m0.lower.jeans`, `core.m0.lower.tactical`, `core.m1.lower.medieval_trousers`, `core.m1.lower.greaves_pants`, `core.m1.lower.cyber_cargo`
- **Mãos (`4`):** `core.m1.hands.bare`, `core.m1.hands.leather_gloves`, `core.m1.hands.gauntlets`, `core.m1.hands.cyber_gloves`
- **Pés (`4`):** `core.m1.feet.boots_urban`, `core.m1.feet.boots_tactical`, `core.m1.feet.boots_medieval`, `core.m1.feet.boots_cyber`
- **Cabelo (`4`):** `core.m1.hair.short`, `core.m1.hair.ponytail`, `core.m1.hair.bob`, `core.m1.hair.mohawk`
- **Chapéu/Elmo (`4`):** `core.m0.acc.cap` (slot `"head"` no M0 → `"headwear"` no M1, `hidesHair: false`), `core.m1.headwear.fedora` (`false`), `core.m1.headwear.helmet_medieval` (`true`), `core.m1.headwear.visor_cyber` (`false`)
- **Óculos/Máscara (`3`):** `core.m1.facewear.glasses`, `core.m1.facewear.mask_tactical`, `core.m1.facewear.visor_mono`
- **Costas (`3`):** `core.m0.acc.backpack`, `core.m1.back.cape`, `core.m1.back.cyber_pack`
- **Mão Direita (`3`):** `core.m1.hand.flashlight`, `core.m1.hand.sword`, `core.m1.hand.data_pad`
- **Presets (`3`):** `preset.urban_investigator`, `preset.medieval_adventurer`, `preset.cyber_agent`

### Orçamento, Importação Godot 4.8 e Protocolo Headless (`SC-003`)
- Todos os `.glb` deformáveis devem manter `skins/use_named_skins=true` e `0` normais invertidas (`bmesh.ops.recalc_face_normals`).
- Personagem completo montado (silhueta + cabeça + 4 segmentos + 5 acessórios): **`<= 1.900` triângulos**.
- **Matriz representativa headless (Godot 4.8):** cruzar `body_a`/`body_b` × `3` cabeças × `3` combinações multi-eixo nos `4` segmentos × `5` slots de acessório (incluindo `hidesHair: true` e `false`) × escalas `0,85×`/`1,15×` × `6` poses × `3` perfis visuais, exigindo `0` erros, `18` ossos e `Aabb.Position.Y >= -0.02`.
