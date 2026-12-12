# 検査が起動したまま残ったエディタを閉じる。相手はこの導入ディレクトリのものだけで、閉じられなくても
# 終了コードは0にする。受入の実行器が書き換えたまま戻せずに終わったテスト用エディタのファイルも、書き換えたままの
# ものに限って元の中身へ戻し、戻せないものがあれば終了コードを1にする。
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false

[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new()

$control = Join-Path $PSScriptRoot 'host-control.ps1'
foreach ($editor in @(& $control -Action editors)) {
    try {
        & $control -Action close -ProcessId $editor | Out-Null
    } catch {
        Write-Host ('残ったエディタを閉じられない(' + $editor + '): ' + $_)
    }
}

$restored = $true
$testEditor = $env:PMX_EDITOR_MCP_TEST_EDITOR_DIR
if ($testEditor) {
    node (Join-Path $PSScriptRoot 'overwrite-restore.mjs') $testEditor
    $restored = $LASTEXITCODE -eq 0
    $global:LASTEXITCODE = 0
}

exit ($restored ? 0 : 1)
