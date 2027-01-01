# Quickstart & Guia de Validação: Marco M0 (`001-m0-foundation-modular-rig`)

Este guia documenta como validar ponta-a-ponta a entrega do Marco M0 após a implementação (`/speckit-implement`), referenciando o [modelo de dados](./data-model.md) e os [contratos](./contracts/).

---

## 1. Pré-requisitos do Ambiente Local (verificados)

| Ferramenta | Versão mínima / verificada | Verificação |
| :--- | :--- | :--- |
| `.NET 10 SDK` | `10.0.405` (fixado via `global.json`) | `dotnet --list-sdks` |
| `Godot 4.8 .NET` | `4.8.stable.mono.official.6b1d9928d` | `godot_console --version` |
| `Blender` | `5.3.1` (`C:\Program Files\Blender Foundation\Blender 5.3\blender.exe`) | `& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --version` |
| SO de referência | Windows x64 (1920×1080, 8 GB RAM+, GPU Vulkan 1.2 / D3D12) | — |

---

## 2. Sequência de Execução e Testes Automatizados

Execute a partir da raiz do repositório (`c:\Coisas Importantes\Projetos\RPG Forge`):

1. **Gerar (ou regenerar) os assets `.glb` e texturas pixeladas do Portão M0 via Blender headless:**
   ```powershell
   & "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --python tools/blender/generate_m0_rig_assets.py
   ```
   *Resultado esperado:* arquivos `.glb` e texturas PNG low-res criados em `src/RpgForge.Presentation/assets/packs/core-m0/models/` e `textures/` conforme [contracts/modular-rig-contract.md](./contracts/modular-rig-contract.md).

2. **Compilar e rodar toda a suíte C# pura + guarda arquitetural:**
   ```powershell
   dotnet build RpgForge.sln
   dotnet test RpgForge.sln
   ```
   *Resultado esperado:* `0` erros de compilação; 100% dos testes verdes em `Domain.Tests`, `Application.Tests`, `Infrastructure.Tests` e `Architecture.Tests` (confirmando **zero referências a `Godot`** nas 3 camadas puras).

3. **Importar recursos no Godot 4.8 `.NET` (headless):**
   ```powershell
   godot_console --path src/RpgForge.Presentation --headless --import
   ```
   *(Não combine `--import` com `--quit`. Se `godot_console` não estiver no `PATH` da sessão atual, utilize o executável completo: `C:\Users\Eduardo\AppData\Local\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe`.)*
   *Resultado esperado:* importação concluída com código `0` e sem erros em `stderr`; arquivos `translations.pt_BR.translation` e `.glb.import` gerados, com os 11 `.glb` deformáveis configurados com `skins/use_named_skins=true`.

4. **Executar o aplicativo desktop:**
   ```powershell
   & "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe" --path src/RpgForge.Presentation
   ```
   *(Não utilize o atalho `WinGet\Links\godot.exe`: como ele fica separado da pasta `GodotSharp\`, o Godot `.NET` falha com `ERROR: .NET: Assemblies not found`.)*

---

## 3. Roteiro Estruturado de *Smoke Test* Manual (`US1`–`US4` e `SC-001`–`SC-008`)

### A. Offline e Tela Inicial (`US1`, `FR-001`, `FR-005`, `SC-006`, `SC-007`)
- [ ] Desconectar internet (ou modo avião). Abrir o app.
- [ ] Confirmar título e cabeçalho exibindo `"RPG Forge"` em tema escuro moderno legível, 100% em português do Brasil, sem strings em inglês ou mensagens técnicas cruas.

### B. Criação, Validações e Abertura de Projetos (`US1`, `FR-002`–`FR-004`, `SC-001`, `SC-002`, `SC-008`)
- [ ] Tentar criar projeto com nome vazio, apenas espaços, caracteres inválidos (`Test<>`) e nome reservado (`CON`): confirmar bloqueio com mensagem clara em `pt-BR`.
- [ ] Criar um projeto válido (ex.: `Mesa Teste M0`) em uma pasta nova e cronometrar: deve abrir o ambiente 3D em **< 1 minuto** (`SC-001`).
- [ ] Verificar no disco a estrutura `project.json` (`schemaVersion: 1`), `characters/`, `scenes/`, `sessions/` conforme [data-model.md](./data-model.md).
- [ ] Tentar criar outro projeto sobre a mesma pasta: confirmar bloqueio sem sobrescrever `project.json`.
- [ ] Voltar à tela inicial, confirmar o projeto na lista de recentes, fechá-lo e reabri-lo: deve carregar em **< 3 segundos** (`SC-002`).
- [ ] Criar uma cópia de teste do projeto e: (a) mover/excluir a pasta fora do app; (b) corromper `project.json` (texto inválido); (c) alterar `"schemaVersion": 99`. Tentar abrir cada caso pela lista de recentes / seletor: confirmar **0 crashes**, mensagem amigável em `pt-BR` e opção de remover da lista de recentes (sem sobrescrever o arquivo corrompido).

### C. Matriz do Portão M0 — Personagem Modular (`US2`, `FR-009`–`FR-012`, `SC-003`)
Percorrer as **32 combinações** abaixo, observando frente, lado e costas durante **3 ciclos completos da animação `Idle`** (6 s):
- `2` silhuetas (`Corpo A`, `Corpo B`) × `2` superiores (`Jaqueta`, `Tática`) × `2` inferiores (`Jeans`, `Tática`) × `4` estados de acessórios (`nenhum`, `só Boné`, `só Mochila`, `Boné + Mochila`).
- [ ] Em **100% das 32 combinações**: zero atravessamento entre pele e roupa, zero fresta no pescoço/cintura/punho, zero descolamento/flutuação dos acessórios e loop contínuo fluido em `Idle`.
- [ ] Alternar rapidamente entre silhuetas, peças e acessórios: zero peças duplicadas ou dessincronizadas da UI.

### D. Visual PSX Modernizado, Câmera e Desempenho (`US3`, `FR-006`–`FR-008`, `FR-016`, `SC-004`)
- [ ] Confirmar iluminação atmosférica (luz direcional + luzes pontuais + céu/profundidade) e texturas *nearest-neighbor* nítidas.
- [ ] Alternar em tempo real entre `Limpo`, `PSX Suave` e `PSX Clássico`: confirmar progressão visual imediata preservando a UI 100% nítida.
- [ ] Orbitar, aproximar/afastar (testar limites mínimo/máximo e proteção contra atravessar o chão) e clicar em reenquadrar.
- [ ] Redimensionar a janela e testar em Full HD (`1920×1080`): confirmar UI sem cortes e taxa de quadros **≥ 60 FPS** durante rotação de câmera e trocas em tempo real (`SC-004`).

### E. Persistência Segura e Alterações Não Salvas (`US4`, `FR-013`–`FR-015`, `SC-005`, `SC-008`)
- [ ] Alterar para `Corpo B`, segunda peça superior, primeira inferior, ambos acessórios ativos e perfil `PSX Suave`. Confirmar indicador de alterações pendentes.
- [ ] Tentar voltar à tela inicial / fechar janela: confirmar diálogo com **Salvar**, **Descartar** e **Cancelar**; testar **Cancelar**.
- [ ] Salvar o projeto, confirmar limpeza do indicador de pendência, fechar o app completamente e reabrir o mesmo projeto: confirmar restauração idêntica de todas as escolhas (`SC-005`).
- [ ] Marcar `project.json` como somente leitura (ou simular pasta protegida) no Windows, alterar uma seleção e tentar salvar: confirmar mensagem amigável em `pt-BR`, **0 crashes** e preservação intacta do `project.json` anterior (`SC-008`).
