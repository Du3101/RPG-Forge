param(
    [string]$Version = "0.3.0-mvp",
    [switch]$CheckOnly,
    [switch]$SkipInstaller,
    [string]$GodotExe = "",
    [string]$OutputDir = "dist"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$RepoRoot = Resolve-Path (Join-Path $PSScriptRoot "..\..")
$PresetPath = Join-Path $RepoRoot "src\RpgForge.Presentation\export_presets.cfg"
$IssPath = Join-Path $PSScriptRoot "rpg-forge-setup.iss"
$SolutionPath = Join-Path $RepoRoot "RpgForge.sln"
$PresentationDir = Join-Path $RepoRoot "src\RpgForge.Presentation"
$ResolvedOutputDir = if ([System.IO.Path]::IsPathRooted($OutputDir)) { $OutputDir } else { Join-Path $RepoRoot $OutputDir }
$StagingDir = Join-Path $ResolvedOutputDir "staging"

function Find-RealGodotConsole {
    param([string]$Override)

    if (-not [string]::IsNullOrWhiteSpace($Override)) {
        if ($Override -match "WinGet\\Links\\godot\.exe$") {
            Write-Host "ERRO: Nao use o atalho WinGet\Links\godot.exe (falha ao carregar assemblies .NET). Informe o binario real Godot_v4.8-stable_mono_win64_console.exe." -ForegroundColor Red
            return $null
        }
        if (Test-Path $Override) { return (Resolve-Path $Override).Path }
        return $null
    }

    $wingetPkgs = Join-Path $env:LOCALAPPDATA "Microsoft\WinGet\Packages"
    if (Test-Path $wingetPkgs) {
        $found = Get-ChildItem -Path $wingetPkgs -Recurse -Filter "Godot_v4.8*_mono_win64_console.exe" -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($null -ne $found) { return $found.FullName }
    }

    return $null
}

function Find-InnoSetupCompiler {
    $cmd = Get-Command "ISCC.exe" -ErrorAction SilentlyContinue
    if ($null -ne $cmd) { return $cmd.Source }

    $candidates = @(
        (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"),
        (Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe"),
        (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe")
    )
    foreach ($c in $candidates) {
        if (-not [string]::IsNullOrWhiteSpace($c) -and (Test-Path $c)) { return $c }
    }

    return $null
}

function Test-DefinitionsValid {
    $ok = $true

    if (-not (Test-Path $PresetPath)) {
        Write-Host "ERRO: Preset ausente: $PresetPath" -ForegroundColor Red
        $ok = $false
    }
    else {
        $presetText = Get-Content -Path $PresetPath -Raw
        foreach ($required in @('name="Windows Desktop (x64)"', 'platform="Windows Desktop"', 'binary_format/architecture="x86_64"', 'dotnet/embed_build_outputs=true', 'include_filter=')) {
            if ($presetText -notlike "*$required*") {
                Write-Host "ERRO: Configuracao obrigatoria ausente em export_presets.cfg: $required" -ForegroundColor Red
                $ok = $false
            }
        }
    }

    if (-not (Test-Path $IssPath)) {
        Write-Host "ERRO: Definicao Inno Setup ausente: $IssPath" -ForegroundColor Red
        $ok = $false
    }
    else {
        $issText = Get-Content -Path $IssPath -Raw
        foreach ($required in @('[Setup]', 'PrivilegesRequired=lowest', 'ArchitecturesAllowed=x64compatible', 'BrazilianPortuguese', '[Files]', '[Icons]')) {
            if ($issText -notlike "*$required*") {
                Write-Host "ERRO: Secao/opcao obrigatoria ausente em rpg-forge-setup.iss: $required" -ForegroundColor Red
                $ok = $false
            }
        }
    }

    return $ok
}

function Write-Sha256File {
    param([string]$FilePath)
    $hash = (Get-FileHash -Path $FilePath -Algorithm SHA256).Hash.ToLowerInvariant()
    $name = [System.IO.Path]::GetFileName($FilePath)
    $shaPath = "$FilePath.sha256"
    Set-Content -Path $shaPath -Value "$hash  $name" -Encoding Ascii
    Write-Host "  SHA-256: $shaPath"
}

Write-Host "=== RPG Forge - Pipeline de Empacotamento Windows x64 ($Version) ===" -ForegroundColor Cyan

if (-not (Test-DefinitionsValid)) {
    exit 1
}
Write-Host "[OK] Definicoes validadas: export_presets.cfg e rpg-forge-setup.iss" -ForegroundColor Green

# Detect prerequisites
$dotnetVersion = $null
$dotnetCmd = Get-Command "dotnet" -ErrorAction SilentlyContinue
if ($null -ne $dotnetCmd) {
    $dotnetVersion = (& dotnet --version).Trim()
}
Write-Host "  .NET SDK        : $(if ($dotnetVersion) { $dotnetVersion } else { 'AUSENTE' })"

$resolvedGodot = Find-RealGodotConsole -Override $GodotExe
Write-Host "  Godot 4.8 .NET  : $(if ($resolvedGodot) { $resolvedGodot } else { 'AUSENTE' })"

$templatesDir = Join-Path $env:APPDATA "Godot\export_templates\4.8.stable.mono"
$hasTemplates = Test-Path $templatesDir
Write-Host "  Export Templates: $(if ($hasTemplates) { $templatesDir } else { 'AUSENTE' })"

$isccExe = Find-InnoSetupCompiler
Write-Host "  Inno Setup 6    : $(if ($isccExe) { $isccExe } else { 'AUSENTE (opcional)' })"

if ($CheckOnly) {
    if (-not $hasTemplates) {
        Write-Host ""
        Write-Host "Aviso: Templates de exportacao Godot 4.8 .NET ainda nao estao instalados em:" -ForegroundColor Yellow
        Write-Host "  $templatesDir"
        Write-Host "Para habilitar a geracao completa do pacote .zip portavel, instale os templates oficiais 4.8.stable.mono via Godot Editor (Editor > Gerenciar Modelos de Exportacao)."
    }
    if (-not $isccExe) {
        Write-Host "Aviso: Inno Setup 6 (ISCC.exe) nao encontrado. Instale-o opcionalmente para gerar o instalador .exe por usuario." -ForegroundColor Yellow
    }
    Write-Host ""
    Write-Host "Verificacao concluida com sucesso (-CheckOnly)." -ForegroundColor Green
    exit 0
}

if (-not $dotnetVersion -or -not $resolvedGodot) {
    Write-Host "ERRO: .NET 10 SDK e o binario real Godot_v4.8-stable_mono_win64_console.exe sao obrigatorios." -ForegroundColor Red
    exit 1
}

if (-not $hasTemplates) {
    Write-Host ""
    Write-Host "Pre-requisito ausente: Templates de exportacao Godot 4.8.stable.mono nao encontrados em:" -ForegroundColor Yellow
    Write-Host "  $templatesDir"
    Write-Host "Instale-os via Godot Editor (Editor > Gerenciar Modelos de Exportacao > Baixar e Instalar) e execute este script novamente."
    exit 2
}

Write-Host "[1/5] Compilando solucao em modo Release..." -ForegroundColor Cyan
& dotnet build $SolutionPath -c Release --nologo
if ($LASTEXITCODE -ne 0) { exit 1 }

Write-Host "[2/5] Executando testes automatizados em modo Release..." -ForegroundColor Cyan
& dotnet test $SolutionPath -c Release --no-build --nologo
if ($LASTEXITCODE -ne 0) { exit 1 }

Write-Host "[3/5] Exportando build autocontida Windows x64..." -ForegroundColor Cyan
if (Test-Path $StagingDir) {
    Remove-Item -Path $StagingDir -Recurse -Force
}
New-Item -ItemType Directory -Path $StagingDir -Force | Out-Null

$exeTarget = Join-Path $StagingDir "RpgForge.exe"
$pckTarget = Join-Path $StagingDir "RpgForge.pck"
& $resolvedGodot --headless --path $PresentationDir --export-release "Windows Desktop (x64)" $exeTarget
if ($LASTEXITCODE -ne 0 -or -not (Test-Path $exeTarget) -or -not (Test-Path $pckTarget)) {
    Write-Host "ERRO: Falha na exportacao Godot Release." -ForegroundColor Red
    exit 1
}

$publishedDll = Get-ChildItem -Path $StagingDir -Recurse -Filter "RpgForge.Presentation.dll" -ErrorAction SilentlyContinue | Select-Object -First 1
$pckSize = (Get-Item -Path $pckTarget).Length
if ($null -eq $publishedDll -and $pckSize -lt 20MB) {
    Write-Host "ERRO: Assemblies .NET nao encontrados (nem soltos nem embutidos em RpgForge.pck: $pckSize bytes). Verifique src/RpgForge.Presentation/RpgForge.Presentation.sln." -ForegroundColor Red
    exit 1
}

Write-Host "[4/5] Copiando manifestos pack.json e thumbnails para execucao dual-mode..." -ForegroundColor Cyan
$srcPacks = Join-Path $PresentationDir "assets\packs"
$dstPacks = Join-Path $StagingDir "assets\packs"
New-Item -ItemType Directory -Path $dstPacks -Force | Out-Null
Get-ChildItem -Path $srcPacks -Directory | ForEach-Object {
    $packDst = Join-Path $dstPacks $_.Name
    New-Item -ItemType Directory -Path $packDst -Force | Out-Null
    $manifest = Join-Path $_.FullName "pack.json"
    if (Test-Path $manifest) {
        Copy-Item -Path $manifest -Destination (Join-Path $packDst "pack.json") -Force
    }
    $thumbsDir = Join-Path $_.FullName "thumbnails"
    if (Test-Path $thumbsDir) {
        Copy-Item -Path $thumbsDir -Destination (Join-Path $packDst "thumbnails") -Recurse -Force
    }
}

Write-Host "[5/5] Compactando pacote portavel .zip..." -ForegroundColor Cyan
$zipPath = Join-Path $ResolvedOutputDir "RPG-Forge-$Version-win-x64-portable.zip"
$zipped = $false
for ($attempt = 1; $attempt -le 6; $attempt++) {
    try {
        if (Test-Path $zipPath) { Remove-Item -Path $zipPath -Force }
        Compress-Archive -Path (Join-Path $StagingDir "*") -DestinationPath $zipPath -CompressionLevel Optimal
        $zipped = $true
        break
    }
    catch {
        if ($attempt -eq 6) { throw }
        Write-Host "  Aguardando liberacao de arquivo (antivirus/SO) - tentativa $attempt/6..." -ForegroundColor Yellow
        Start-Sleep -Seconds 2
    }
}
if (-not $zipped) { exit 1 }
Write-Host "  Pacote portavel: $zipPath" -ForegroundColor Green
Write-Sha256File -FilePath $zipPath

if (-not $SkipInstaller) {
    if ($null -ne $isccExe) {
        Write-Host "Gerando instalador Windows (Inno Setup 6)..." -ForegroundColor Cyan
        & $isccExe "/DMyAppVersion=$Version" "/DStagingDir=$StagingDir" "/DOutputDir=$ResolvedOutputDir" $IssPath
        if ($LASTEXITCODE -ne 0) {
            Write-Host "ERRO: Falha ao compilar o instalador Inno Setup." -ForegroundColor Red
            exit 1
        }
        $setupPath = Join-Path $ResolvedOutputDir "RPG-Forge-$Version-win-x64-setup.exe"
        if (Test-Path $setupPath) {
            Write-Host "  Instalador: $setupPath" -ForegroundColor Green
            Write-Sha256File -FilePath $setupPath
        }
    }
    else {
        Write-Host "Aviso: Inno Setup 6 (ISCC.exe) ausente - pacote portavel .zip concluido sem erro. Para gerar o instalador .exe, instale Inno Setup 6 e execute novamente." -ForegroundColor Yellow
    }
}

Write-Host "Empacotamento concluido com sucesso!" -ForegroundColor Green
exit 0
