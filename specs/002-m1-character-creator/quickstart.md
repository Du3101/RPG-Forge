# Quickstart & Guia de Validação: Marco M1 (`002-m1-character-creator`)

Este guia documenta como gerar os recursos modulares, compilar, testar e validar ponta-a-ponta o **Marco M1** de **RPG Forge**, referenciando [data-model.md](./data-model.md) e os [contratos](./contracts/).

---

## 1. Pré-requisitos do Ambiente Local

| Ferramenta | Versão verificada |
| :--- | :--- |
| `.NET 10 SDK` | `10.0.405` (fixado via `global.json`) |
| `Godot 4.8 .NET` | `4.8.stable.mono.official.6b1d9928d` |
| `Blender` | `5.3.1` (`C:\Program Files\Blender Foundation\Blender 5.3\blender.exe`) |
| SO de referência | Windows x64 (`1280×720` min / `1920×1080`, 8 GB RAM+, GPU Vulkan 1.2 / D3D12) |

---

## 2. Sequência de Execução e Testes Automatizados

Execute a partir da raiz do repositório:

1. **Gerar os recursos modulares M1 (57 opções, 3 cabeças, 16 camadas faciais, 6 poses/animações):**
   ```powershell
   & "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --python-exit-code 1 --python tools/blender/generate_m0_rig_assets.py
   ```
   *Resultado esperado:* `.glb` e texturas RGBA geradas em `src/RpgForge.Presentation/assets/packs/core-m0/`, `0` normais invertidas e máximo montado `<= 1.900` triângulos.

2. **Compilar e rodar a suíte xUnit completa (incluindo isolamento arquitetural):**
   ```powershell
   dotnet build RpgForge.sln
   dotnet test RpgForge.sln
   ```
   *Resultado esperado:* `0` avisos, `0` erros e 100% dos testes verdes nas 4 suítes (`Domain`, `Application`, `Infrastructure`, `Architecture`).

3. **Importar recursos no Godot 4.8 `.NET` (headless):**
   ```powershell
   & "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe" --path src/RpgForge.Presentation --headless --import
   ```
   *(Não combine `--import` com `--quit`. Todos os `.glb` deformáveis devem manter `skins/use_named_skins=true`.)*

4. **Executar o aplicativo desktop (binário real fora do atalho WinGet):**
   ```powershell
   & "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe" --path src/RpgForge.Presentation
   ```

---

## 3. Roteiro Estruturado de *Smoke Test* (`US1`–`US5` e `SC-001`–`SC-010`)

### A. Galeria, Migração M0 → M1 e Múltiplos Personagens (`US1`, `SC-002`, `SC-008`)
- [ ] Abrir um projeto novo vazio: confirmar abertura na **Galeria de Personagens** com estado vazio amigável em `pt-BR`.
- [ ] Abrir um projeto legado do Marco M0 (`schemaVersion: 1`): confirmar migração automática com criação de `project.json.m0-backup.<timestamp>`, aviso discreto em `pt-BR` e preservação exata da aparência e do perfil visual na galeria (`SC-008`).
- [ ] Criar/duplicar personagens até 20 itens variados (`PJ`, `NPC`, `Inimigo`), testar busca por nome, filtro por papel e limpeza de filtros: confirmar cartões leves (nome, selo de papel, ocupação e amostras de cor) e carregamento/alternância `< 3 s` (`SC-002`).
- [ ] Duplicar um personagem, editar a cópia e excluir outro (testar cancelar com `Esc` e confirmar). Confirmar exclusão do último personagem retornando ao estado vazio.

### B. Personalização Modular Multi-Ambientação (`US2`, `SC-001`, `SC-003`, `SC-004`)
- [ ] **Verificação automatizada headless (`SC-003`):** executar o roteiro headless M1 no Godot 4.8 cruzando `body_a`/`body_b` × `3` cabeças × `3` combinações multi-eixo nos `4` segmentos × `5` slots de acessório (incluindo `hidesHair: true` e `false`) × escalas `0,85×`/`1,15×` × `6` poses × `3` perfis visuais — resultado esperado: `0` erros, `18` ossos, `<= 1.900` tris no pior caso montado, `0` normais invertidas, `skins/use_named_skins=true` e `Aabb.Position.Y >= -0.02`.
- [ ] **Limiares da inspeção visual (`SC-003`):** zero buracos de costura (pescoço, cintura, punho e tornozelo), zero atravessamento de pele sob roupa nas 6 poses e zero descolamento de acessório em `0,85×` e `1,15×`.
- [ ] Criar personagem completo e salvar em `< 3 min` (`SC-001`).
- [ ] Alternar `Corpo A`/`Corpo B` e altura (`0,85×`, `1,00×`, `1,15×`): pés permanecem apoiados no chão e proporções íntegras.
- [ ] Trocar entre os 3 presets de cabeça e combinar camadas faciais (olhos, sobrancelhas, boca, barba/cicatriz/maquiagem/sardas).
- [ ] Misturar peças dos 3 eixos (Urbano/Horror-Paranormal, Fantasia Medieval, Sci-Fi/Cyberpunk) entre `Superior`, `Inferior`, `Mãos` e `Pés`, usando filtros de tags e busca textual.
- [ ] Testar os 5 pontos de acessório (`Cabelo`, `Chapéu/Elmo`, `Óculos/Máscara`, `Costas`, `Mão Direita`), confirmando que **`Elmo Medieval` (`hidesHair: true`)** oculta o cabelo preservando a seleção, e que remover ou trocar por `Boné` restaura o cabelo automaticamente.
- [ ] Alterar cores em tempo real (pele, olhos, cabelo, roupas, acessórios) e confirmar que detalhes protegidos por máscara alpha (fivelas/solas/pele) permanecem nítidos.

### C. Poses, Animações, Ficha, Undo/Redo e Salvamento (`US3`, `SC-003`–`SC-005`, `SC-007`)
- [ ] Percorrer `Repouso`, `Caminhada`, `Neutro`, `Combate/Pronto`, `Sentado` e `Caído/Inconsciente` com `0,85×` e `1,15×` observando câmera orbital, perfis `Limpo`/`PSX Suave`/`PSX Clássico` e **≥ 60 FPS em 1080p** (`SC-004`).
- [ ] Preencher os 9 campos fixos da ficha e adicionar/editar/reordenar/remover campos livres (incluindo `"PV: 24/30"` sem avaliação automática). Testar digitar `R`, `Ctrl+Z`, `Ctrl+Y` dentro de campos de texto.
- [ ] Realizar mudanças estruturadas de aparência, cores, pose e ficha e validar Desfazer/Refazer (`Ctrl+Z`/`Ctrl+Y` e botões) restaurando estados e limpando o indicador `IsDirty` ao voltar ao estado salvo (`SC-007`).
- [ ] Tentar voltar à galeria/início ou fechar com alterações pendentes (testando Cancelar, `Esc`, falha simulada somente leitura e salvamento com restauração idêntica após reiniciar o app — `SC-005`).

### D. Exportação, Importação e Isolamento de Falhas (`US4`, `SC-006`, `SC-009`)
- [ ] Exportar personagem para `.rpgchar.json` e importar em outro projeto (e no mesmo): confirmar cópia independente com nova identidade interna e fidelidade total.
- [ ] Testar importação de arquivo corrompido, `schemaVersion: 99` e personagem com ID de peça ausente: confirmar `0` crashes, preservação do arquivo de origem, fallback automático com aviso claro (`SC-006`).
- [ ] Corromper manualmente um único arquivo em `characters/`: confirmar que os demais personagens continuam carregando com aviso discreto (`SC-009`).

### E. Offline, `pt-BR`, Responsividade e `README.md` (`US5`, `SC-009`, `SC-010`)
- [ ] Confirmar operação 100% offline, UI legível em `1280×720` e `1920×1080` e `0` strings hardcoded em inglês.
- [ ] Revisar `README.md` na raiz do repositório confirmando todas as seções obrigatórias e comandos executáveis no Windows (`SC-010`).
