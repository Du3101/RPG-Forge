# Quickstart & Validation Guide: Modo de Sessão 3D, Sistema Seguro de Dados e Empacotamento do MVP (Marco M3)

**Branch**: `004-m3-session-mode` | **Date**: `2027-01-01` | **Spec**: [spec.md](./spec.md)

Guia conciso de validação ponta-a-ponta do Marco M3 (fechando o Vertical Slice do MVP definido em `docs/context/visao-produto-v1.0.md §5.1`). Consulte [data-model.md](./data-model.md) e `contracts/` para esquemas, gramática e assinaturas completas.

---

## 1. Pré-requisitos Locais (Windows x64)

- **.NET 10 SDK** (`10.0.405` fixado em `global.json`).
- **Godot 4.8 `.NET` (binário real do pacote WinGet):**
  - Console (headless): `$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe`
  - GUI (desktop): `$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe`
  - **Nunca** execute `WinGet\Links\godot.exe` (causa falha `Assemblies not found` / signal 11).
- **Opcionais para geração binária do pacote Windows (Q5 Opção A):**
  - Templates de exportação **Godot 4.8 `.NET`** em `%APPDATA%\Godot\export_templates\4.8.stable.mono`.
  - **Inno Setup 6** (`ISCC.exe`) para compilar automaticamente `rpg-forge-setup.iss`.

---

## 2. Verificações Automatizadas

```powershell
# 1. Compilar toda a solução (.NET 10) sem avisos ou erros
dotnet build RpgForge.sln

# 2. Executar suíte xUnit completa (M0 + M1 + M2 + M3 + isolamento Godot + benchmark < 3 s)
dotnet test RpgForge.sln --no-build

# 3. Validar projeto Godot 4.8 .NET em modo headless (passos separados!)
$godotConsole = "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe"
& $godotConsole --headless --path src/RpgForge.Presentation --import
& $godotConsole --headless --path src/RpgForge.Presentation --quit

# 4. Verificar pré-requisitos e definições de empacotamento Windows (Q5 Opção A)
powershell -ExecutionPolicy Bypass -File tools/packaging/package-windows.ps1 -CheckOnly

# 5. (Opcional, com templates instalados) Gerar build autocontida + .zip + instalador
powershell -ExecutionPolicy Bypass -File tools/packaging/package-windows.ps1 -Version "0.3.0-mvp"
```

**Critério esperado:** `0` erros e `0` avisos no build; `100%` dos testes xUnit verdes (incluindo `LayerIsolationTests`, cobertura de gramática/segurança em [dice-grammar-and-security-contract.md](./contracts/dice-grammar-and-security-contract.md) e benchmark `< 3 s` para `10` sessões + cena de `500` objetos / `20` miniaturas); saída `0` no `--headless --quit`; saída `0` no `-CheckOnly`.

---

## 3. Roteiro de Smoke Test Ponta-a-Ponta do MVP (`S1`–`S9`)

- **S1 — Compatibilidade e Aba Sessões (`US1`, `FR-001`..`FR-005`):** Abrir projeto criado em M0/M1/M2 e conferir integridade das abas `Personagens`, `Cenários`, `Criaturas & Importados` e `Sessões`. Testar estado vazio sem cenários (atalho para `Cenários`), criação de sessão, busca, duplicação (`(Cópia)`, `(Cópia 2)`), exclusão (`Esc` cancela) e diálogo de alterações pendentes (`Salvar`/`Descartar`/`Cancelar`).
- **S2 — Miniaturas Humanoides e Criaturas (`US2`, `FR-006`..`FR-008`, Q2):** Inserir duas instâncias do mesmo personagem humanoide (`PJ`/`Inimigo`), uma criatura interna e uma miniatura importada `.glb`. Conferir fidelidade visual modular M1, edição independente de nome/pose/visibilidade, arraste livre e com snap, e troca de pavimento.
- **S3 — Ferramentas de Mesa, Grade Tática e Régua (`US3`, `FR-010`..`FR-012`, Q1, Q4):** Alternar câmera (`C`), reenquadrar (`R`), alternar `Limpo` / `PSX Suave` / `PSX Clássico`, ativar grade tática quadrada (`G`, `1,0`/`1,5`/`2,0 m`, opacidade `10%..100%`), medir distância com a Régua 3D (`M` — metros e quadrados) e alternar densidade das placas sobre miniaturas (`Todas` / `Selecionada / Turno` / `Ocultas`). Confirmar nitidez total sob `PSX Clássico`.
- **S4 — Interatividade ao Vivo e Isolamento do Cenário-Base (`US3`, `FR-003`, `FR-013`, `FR-014`):** Abrir/fechar porta e ligar/desligar luz tanto por clique direto no mapa (sem arraste) quanto pela aba lateral `Cena`. Ocultar um objeto/grupo e restaurar todos. Salvar a sessão, reabrir o cenário-base no Editor de Cenários e confirmar que está 100% inalterado.
- **S5 — Troca Rápida de Cena e Clima (`US3`, `FR-015`, Q3):** Testar preset de atmosfera e `Trocar Cenário Ativo` nas 3 opções (`Manter todas`, `Manter apenas PJs`, `Limpar miniaturas`), confirmando reposicionamento no `Térreo`, limpeza de overrides antigos, preservação do histórico de dados e reversão integral via `Ctrl+Z`.
- **S6 — Ficha Rápida Sincronizada (`US3`, `FR-016`, Q2):** Editar campo fixo e campo livre chave-valor na Ficha Rápida de uma miniatura compartilhada por `2` instâncias, conferir aviso discreto de ficha compartilhada e persistência imediata no personagem do projeto.
- **S7 — Rastreadores Leves Agnósticos (`US5`, `FR-017`..`FR-019`):** Adicionar miniaturas e entrada livre na iniciativa, ordenar por valor, subir/descer manualmente, avançar/voltar turnos conferindo incremento/decremento de rodada, configurar `2` barras livres (ex.: `PV` e `Sanidade`) e adicionar/remover condições (`Caído`, `Ferido`).
- **S8 — Parser Seguro e Histórico de Dados (`US4`, `FR-020`..`FR-023`):** Testar `1d20 + 5 Percepção`, `3d10 + 2d4 + 5`, `1d%`, `(2d6 + 4) / 2 Metade`, `2d20kh1`, `2d20kl1`, `4d6kh3`, `4d6dl1` e atalhos rápidos. Testar recusas (`10 / 0`, `101d6`, `1d1001`, `2d20kh3`, `1d20 + Dano`, `eval(1+1)`, excesso de `()`/`chars`). Confirmar que `Ctrl+Z` nunca apaga rolagens e que fechar/reabrir restaura as últimas `300` rolagens.
- **S9 — Referências Ausentes e Offline Windows (`US2`, `US6`, `FR-009`, `FR-026`, `FR-027`):** Simular remoção de personagem, criatura importada e cenário-base referenciados por uma sessão salva e confirmar abertura com marcador seguro + aviso claro em `pt-BR`. Conferir fluxo completo do MVP offline e `README.md` atualizado na raiz.
