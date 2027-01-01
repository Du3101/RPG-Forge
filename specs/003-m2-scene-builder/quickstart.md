# Quickstart & Validation Guide: Editor de Cenários 3D e Catálogo Multi-Ambientação (Marco M2)

**Feature**: `003-m2-scene-builder` | **Date**: `2027-01-01` | **Spec**: [spec.md](./spec.md)

Guia objetivo de execução e validação ponta-a-ponta do Marco M2 no Windows. Para detalhes de entidades e contratos, consulte [data-model.md](./data-model.md), [scene-commands-and-services-m2.md](./contracts/scene-commands-and-services-m2.md) e [gltf-import-security-contract.md](./contracts/gltf-import-security-contract.md).

---

## Pré-requisitos (Windows)

- **.NET 10 SDK:** `10.0.405` (fixado em `global.json`)
- **Blender:** `5.3.1` em `C:\Program Files\Blender Foundation\Blender 5.3\blender.exe`
- **Godot 4.8 `.NET`:** executável real em `$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.8-stable_mono_win64\` *(nunca usar `WinGet\Links\godot.exe`)*

---

## Comandos de Preparação, Compilação e Testes

```powershell
# 1. Gerar o pacote modular de cenários, criaturas e miniaturas 2D (core-m2-scenes)
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --python-exit-code 1 --python tools/blender/generate_m2_scene_assets.py

# 2. Compilar toda a solução e executar testes automatizados (M0 + M1 + M2)
dotnet build RpgForge.sln
dotnet test RpgForge.sln

# 3. Importar recursos no Godot 4.8 .NET (headless — NÃO combinar --import com --quit)
& "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe" --path src/RpgForge.Presentation --headless --import

# 4. Abrir o aplicativo desktop
& "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe" --path src/RpgForge.Presentation
```

---

## Roteiro de Validação Ponta-a-Ponta (8 Cenários)

1. **Compatibilidade M0/M1 e Central do Projeto (`US1`, `SC-008`):**
   - Abrir um projeto existente do Marco M1 (e um projeto legado M0 se disponível).
   - Confirmar que a aba **Personagens** preserva todos os personagens e fluxo de edição do M1 sem regressões.
   - Alternar para **Cenários** e verificar o estado vazio amigável em português do Brasil.

2. **CRUD, Persistência e Isolamento de Cenários (`US1`, `SC-004`, `SC-008`):**
   - Criar `Taverna da Encruzilhada` (`Base Interna Limpa`) e `Rua Crepuscular` (`Terreno Aberto`).
   - Duplicar um cenário (`(Cópia)`), confirmar independência, excluir a cópia (`Esc` cancela; confirmação remove).
   - Testar gravação inválida/nome vazio e diálogo **Salvar / Descartar / Cancelar (`Esc`)** ao sair com alterações pendentes.
   - Injetar um JSON inválido em `scenes/corrompido.json` e confirmar que os demais cenários abrem com aviso amigável mantendo o arquivo intacto.

3. **Montagem Modular, Grade/Livre, Grupos, Interatividade e Undo/Redo (`US2`, `SC-001`, `SC-005`):**
   - Posicionar 15+ peças misturando os 3 eixos temáticos sobre o plano-base; alterar tamanho (`20`/`30`/`50 m`) e superfície (`Grama`/`Terra / Pedra`/`Asfalto Urbano`/`Grade Neutra / Vazio`).
   - Arrastar no plano do pavimento com grade (`1,0 m` / `90°`), alternar modo livre (`G`), rotacionar (`,`/`.`), elevar (`PageUp`/`PageDown`) e ajustar valores exatos no Inspetor (`Scale 0,25×–4,0×`).
   - Selecionar múltiplos objetos, agrupar (`Ctrl+G`), mover em bloco, ocultar (`H`), localizar/reexibir pela lista **Itens do Pavimento** e via `Alt+H` (**"Mostrar todos ocultos"**), desagrupar (`Ctrl+Shift+G`), alternar estado inicial de porta (`aberta`/`fechada`) e luminária (`ligada`/`desligada`).
   - Executar >= 50 passos de edição + `Ctrl+Z` / `Ctrl+Y` confirmando sincronia do indicador de pendências.

4. **Pavimentos, Atmosfera, Orçamento 32/8 Luzes, Câmera Dupla e PSX (`US3`, `SC-003`):**
   - Criar `1º Andar` e `2º Andar`, configurar altura (`2,0 m–6,0 m`), posicionar peças e alternar filtro rápido de pavimentos verificando que andares ocultos não sofrem clique acidental.
   - Testar presets `Dia`, `Entardecer / Crepúsculo`, `Noite` e `Interior Sombrio`, luz global e neblina.
   - Adicionar luminárias físicas e emissores livres (`Point`/`Spot`) até testar o teto `8` sombras (aviso automático em luminária física / bloqueio em ativação explícita) e `32` luzes (bloqueio com aviso claro).
   - Alternar **Câmera Superior / Isométrica** ↔ **Câmera Livre 3D** (`C`), reenquadrar (`R`), digitar em campos de texto garantindo precedência total sobre atalhos e alternar `Limpo`, `PSX Suave` e `PSX Clássico`.

5. **Biblioteca Multi-Ambientação (`96 + 8`), Miniaturas 2D, Favoritos e Prévia 3D de Criaturas (`US4`, `SC-006`):**
   - Conferir `96` peças de cenário e `8` criaturas prontas distribuídas pelos 3 eixos, todas com miniatura 2D `128×128`.
   - Testar filtros por categoria/slot, múltiplas tags (`OU`), busca textual e favoritos (fechar e reabrir o app confirmando persistência em `%LOCALAPPDATA%\RpgForge\catalog-favorites.json`).
   - Abrir a aba **Criaturas & Importados**, inspecionar criaturas no diálogo 3D orbital com escala `1 m` e perfis PSX e confirmar que não são inseridas no cenário limpo.

6. **Importação Externa `.glb`/`.gltf` e Fallback (`US5`, `SC-007`):**
   - Importar um `.glb` válido como `Objeto Estático de Cenário` (com `AlignPivotToGround` e acabamento PSX) e inseri-lo em um cenário.
   - Importar um `.gltf` válido como `Miniatura / Criatura Pronta` e inspecioná-lo na prévia 3D.
   - Editar metadados de um modelo importado confirmando que a classificação permanece imutável, e testar exclusão confirmando o alerta de fallback em cenários que o referenciem.
   - Confirmar recusa segura sem resíduos para os 6 casos: extensão inválida, arquivo corrompido, `> 25 MB`, `> 50.000` triângulos, `> 16` texturas / `> 2048×2048` px e `.gltf` com URI insegura (`../`, absoluta ou `https://`).
   - Remover manualmente a pasta de um modelo importado em `imports/models/<id>/` e reabrir o cenário: confirmar marcador seguro `MissingAssetMarker`, aviso claro e integridade dos demais objetos.

7. **Desempenho e Isolamento de Camadas (`SC-002`, `SC-003`, `SC-009`):**
   - Confirmar `LayerIsolationTests` verde (`0` refs a `Godot` em `Domain`/`Application`/`Infrastructure`), `0` strings hardcoded na UI (`translations.csv` `pt-BR`), janela mínima `1280×720` sem cortes e benchmark automatizado de `10` cenários / `500` objetos `< 3 s`.
   - Conferir em Full HD (`1920×1080`) cena com ~500 objetos modulares e luzes dentro do orçamento mantendo `>= 60 FPS`.

8. **Documentação (`US6`, `SC-010`):**
   - Revisar `README.md` na raiz confirmando M1 concluído, M2 documentado e todos os comandos Windows copiáveis e válidos.
