# ブリッジが、共有ランタイムを解決できない環境で単独で動くことを確かめる。
# 解決できない環境をこの検査自身が作り、その環境が本当に成立していることを、ビルドが作った
# フレームワーク依存の実行ファイルがそこで起動に失敗することで確かめる。ビルドを済ませてから走らせる。
[CmdletBinding()]
param(
    # 発行と試しに使う置き場。省略すると一時領域へ作る。
    [string]$Root
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$PSNativeCommandUseErrorActionPreference = $false

# PEのヘッダが名乗る機械の種別。x64のもの。
$AmdMachine = 0x8664

# .NETのホストが、要る共有ランタイムを見つけられずに終わるときの終了コード。
$FrameworkMissingCode = -2147450749

$ours = -not $Root
if ($ours) {
    $Root = Join-Path ([System.IO.Path]::GetTempPath()) ("pmx-editor-mcp-standalone-" + [guid]::NewGuid().ToString("N"))
}

$contained = Join-Path $Root "contained"
$alone = Join-Path $Root "alone"
$absent = Join-Path $Root "absent"

function Get-MachineKind {
    <#
        .SYNOPSIS
        実行ファイルのPEヘッダが名乗る機械の種別。どのランタイム識別子で発行したかは、成果物の
        側からはこれで分かる。
    #>
    param([string]$Path)

    $bytes = [System.IO.File]::ReadAllBytes($Path)
    $at = [System.BitConverter]::ToInt32($bytes, 0x3C)

    [System.BitConverter]::ToUInt16($bytes, $at + 4)
}

function Invoke-WithoutSharedRuntime {
    <#
        .SYNOPSIS
        共有ランタイムを解決できない環境で起動し、書き出したものと終了コードを返す。空の置き場を
        ランタイムの在り処として指し、`dotnet` を引ける場所を通り道から外す。
    #>
    param([string]$FilePath, [string[]]$Arguments)

    # .NETのホストは、自分の機械の種別の名前を持つ変数を DOTNET_ROOT より先に見る。
    $archRoots = @('DOTNET_ROOT_X64', 'DOTNET_ROOT_X86', 'DOTNET_ROOT(x86)', 'DOTNET_ROOT_ARM64')
    $previousArchRoots = @{}
    foreach ($named in $archRoots) {
        $previousArchRoots[$named] = [System.Environment]::GetEnvironmentVariable($named)
    }
    $previousRoot = $env:DOTNET_ROOT
    $previousPath = $env:PATH
    try {
        foreach ($named in $archRoots) { Remove-Item -LiteralPath "Env:$named" -ErrorAction Ignore }
        $env:DOTNET_ROOT = $absent

        $env:PATH = Split-Path -Parent (Get-Command node).Source

        $diagnostics = Join-Path $Root ("diagnostics-" + [guid]::NewGuid().ToString("N") + ".txt")
        $said = & $FilePath @Arguments 2>$diagnostics
        $code = $LASTEXITCODE
        $noise = if (Test-Path $diagnostics) { Get-Content $diagnostics -Raw } else { "" }

        [pscustomobject]@{
            Code = $code
            Said = ($said -join "`n")
            Noise = $noise
        }
    } finally {
        $env:DOTNET_ROOT = $previousRoot
        $env:PATH = $previousPath
        foreach ($named in $archRoots) {
            if ($null -eq $previousArchRoots[$named]) {
                Remove-Item -LiteralPath "Env:$named" -ErrorAction Ignore
            } else {
                Set-Item -LiteralPath "Env:$named" -Value $previousArchRoots[$named]
            }
        }
    }
}

try {
    foreach ($each in @($contained, $alone, $absent)) {
        New-Item -ItemType Directory -Force -Path $each | Out-Null
    }

    $publish = Join-Path $PSScriptRoot "publish-bridge.ps1"
    & $publish -Destination $contained -SelfContained $true | Out-Null

    $exe = Join-Path $contained "PmxEditorMcp.Bridge.exe"
    if (-not (Test-Path $exe)) { throw "発行した実行ファイルが無い: $exe" }

    $machine = Get-MachineKind -Path $exe
    if ($machine -ne $AmdMachine) {
        throw ("発行した実行ファイルの機械の種別が x64 ではない: 0x" + $machine.ToString("X"))
    }

    # 共有ランタイムを解決できない環境が成立していることを、フレームワーク依存版で確かめる。
    $dependent = Join-Path (Split-Path -Parent $PSScriptRoot) "src/Bridge/bin/Debug/net10.0/PmxEditorMcp.Bridge.exe"
    if (-not (Test-Path $dependent)) { throw "ビルドが作ったフレームワーク依存の実行ファイルが無い: $dependent" }
    $broken = Invoke-WithoutSharedRuntime -FilePath $dependent -Arguments @()
    if ($broken.Code -ne $FrameworkMissingCode) {
        throw ("共有ランタイムを解決できない環境になっていない(終了コード $($broken.Code)): " +
            "$($broken.Said)$($broken.Noise)")
    }

    Copy-Item -Path $exe -Destination $alone -Force
    $standalone = Join-Path $alone "PmxEditorMcp.Bridge.exe"

    $ran = Invoke-WithoutSharedRuntime `
        -FilePath (Get-Command node).Source `
        -Arguments @((Join-Path $PSScriptRoot "mcp-check.mjs"), $standalone)
    if ($ran.Code -ne 0) {
        throw ("共有ランタイムを解決できない環境で単独起動して応答しない: " +
            "$($ran.Said)$($ran.Noise)")
    }

    Write-Host ("単独で起動して応答した: " + ($ran.Said -split "`n")[-1])
} finally {
    if ($ours) { Remove-Item -Path $Root -Recurse -Force -ErrorAction Ignore }
}
