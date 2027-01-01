# Contract: Pipeline de Empacotamento Windows 64-bit (Marco M3)

**Feature**: `004-m3-session-mode` | **Spec**: `FR-026`, `SC-010`, Clarificação Q5 (Opção A)

---

## 1. Artefatos Entregues

1. **`src/RpgForge.Presentation/export_presets.cfg`**
   - Preset `0`: `Windows Desktop (x64)` (`platform="Windows Desktop"`, `runnable=true`, `binary_format/architecture="x86_64"`).
   - Exportação `.NET 10` autocontida (`dotnet/embed_build_outputs=true`, runtime `win-x64` embutido para execução offline sem SDK/runtime pré-instalado).
   - `include_filter="localization/translations.csv,assets/packs/*/*.json,assets/packs/*/*/*.png"`.
2. **`tools/packaging/package-windows.ps1`** (Windows PowerShell 5.1)
   - Parâmetros:
     - `-Version <string>` (padrão: `"0.3.0-mvp"`)
     - `-CheckOnly` (valida pré-requisitos + arquivos `export_presets.cfg` e `.iss` sem exportar)
     - `-SkipInstaller` (gera build autocontida + `.zip` portável sem acionar `ISCC.exe`)
     - `-GodotExe <string>` (override opcional; autodetecta `Godot_v4.8-stable_mono_win64_console.exe` ignorando `WinGet\Links\godot.exe`)
     - `-OutputDir <string>` (padrão: `dist/`)
   - Etapas no modo completo:
     1. Verifica `.NET 10 SDK`, binário real Godot 4.8 `.NET`, templates de exportação (`%APPDATA%\Godot\export_templates\4.8.stable.mono`) e `ISCC.exe` (Inno Setup 6).
     2. Se templates de exportação não existirem: imprime orientação objetiva em `pt-BR` de onde instalar e sai com código **`2`**.
     3. Executa `dotnet build RpgForge.sln -c Release` e `dotnet test RpgForge.sln -c Release --no-build`.
     4. Exporta via `Godot_v4.8-stable_mono_win64_console.exe --headless --path src/RpgForge.Presentation --export-release "Windows Desktop (x64)" <staging>/RpgForge.exe`.
     5. Copia `assets/packs/*/pack.json` e `assets/packs/*/thumbnails/*.png` para `<staging>/assets/packs/` (suporte ao `JsonAssetCatalog` fora do `.pck`).
     6. Compacta `<OutputDir>/RPG-Forge-<Version>-win-x64-portable.zip` e grava `.sha256`.
     7. Se `-SkipInstaller` não foi passado e `ISCC.exe` foi encontrado: compila `tools/packaging/rpg-forge-setup.iss` gerando `<OutputDir>/RPG-Forge-<Version>-win-x64-setup.exe` + `.sha256`; se `ISCC.exe` estiver ausente, valida a sintaxe estrutural do `.iss` e exibe instrução clara de instalação opcional (sem falhar o pacote portável).
   - Códigos de saída:
     - `0`: `-CheckOnly` concluído com definições válidas, ou exportação/`.zip` concluídos (com ou sem instalador opcional).
     - `1`: erro de sintaxe nas definições, falha em build/testes ou falha de exportação.
     - `2`: templates de exportação Godot 4.8 `.NET` ausentes em modo completo (pré-requisito opcional ausente no ambiente local).
3. **`tools/packaging/rpg-forge-setup.iss`** (Inno Setup 6)
   - `AppId` fixo (GUID próprio do projeto), `AppName=RPG Forge`, `AppVersion={#MyAppVersion}`, `DefaultDirName={localappdata}\Programs\RPG Forge`.
   - `PrivilegesRequired=lowest` (instalação por usuário, sem exigir UAC/Admin).
   - `ArchitecturesAllowed=x64compatible`, `ArchitecturesInstallIn64BitMode=x64compatible`.
   - Idioma `BrazilianPortuguese` (`compiler:Languages\BrazilianPortuguese.isl`).
   - Atalho obrigatório no Menu Iniciar, tarefa opcional para atalho na Área de Trabalho e desinstalador limpo.

---

## 2. Contrato Dual-Mode de Resolução de Assets

| Modo | `JsonAssetCatalog` (`pack.json`) | `SceneAssetLoader` (`.glb` e thumbnails) |
|---|---|---|
| Desenvolvimento (Godot editor / CLI) | `ProjectSettings.GlobalizePath("res://assets/packs")` | `res://assets/packs/<packId>/<rel>` (com fallback em disco) |
| Standalone Windows exportado | `<ExeDir>/assets/packs` (copiado por `package-windows.ps1`) | `res://assets/packs/<packId>/<rel>` dentro de `.pck` (com fallback em `<ExeDir>/assets/packs`) |

> Nenhum código exclusivo de Windows (`P/Invoke`, Registro, Win32 APIs) entra em `Domain`, `Application`, `Infrastructure` ou `Presentation` — mantendo portabilidade para Linux/macOS na Onda 2.
