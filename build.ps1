param(
    [switch]$DebugBuild,
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$source = Join-Path $root 'src'
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $root 'dist'
}
$output = Join-Path $OutputDirectory 'PUBG Optimizer.exe'
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
}
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'Compilador C# do .NET Framework não encontrado.'
}

New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$debugOption = if ($DebugBuild) { '/debug+' } else { '/debug-' }
$optimizeOption = if ($DebugBuild) { '/optimize-' } else { '/optimize+' }

& $compiler /nologo /target:winexe /platform:anycpu $debugOption $optimizeOption `
    "/win32manifest:$source\app.manifest" `
    "/out:$output" `
    /reference:System.dll `
    /reference:System.Core.dll `
    /reference:System.Drawing.dll `
    /reference:System.Windows.Forms.dll `
    /reference:System.ServiceProcess.dll `
    /reference:System.Web.Extensions.dll `
    "$source\*.cs"

if ($LASTEXITCODE -ne 0) { throw "Compilação falhou com o código $LASTEXITCODE." }
Write-Host "Aplicativo criado em: $output"
