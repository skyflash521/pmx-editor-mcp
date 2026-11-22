# 受入の導入の前置のうち、実行器自身を確かめる経路。
# 実機を導入せず、応答を作って返すだけのMCPサーバーを、起動する対象として返す。
[CmdletBinding()]
param(
    # 行う前置。prepare は起動する対象を書き出す。
    [Parameter(Mandatory = $true)]
    [ValidateSet("prepare")]
    [string]$Action,

    # 応答を作る相手に読ませる定義。
    [Parameter(Mandatory = $true)]
    [string]$Cases,

    # 期待どおりにしない項目の種類。空ならすべて期待どおりにする。
    [Parameter(Mandatory = $true)]
    [AllowEmptyString()]
    [ValidateSet(
        "", "ok", "notice", "notice.changed", "body", "values", "values.absent", "values.present",
        "code", "image", "image.differsFrom", "imageAsText", "events", "file")]
    [string]$Broken,

    # 期待どおりの応答を返さないツールの呼び出しの番号。呼び出しそのものは行う。file と imageAsText はこの番号を
    # 見ず、どの呼び出しにも効く。
    [int]$At = 0
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

. (Join-Path $PSScriptRoot 'stub-shared.ps1')

$server = Join-Path $PSScriptRoot "acceptance-stub-server.mjs"
if (-not (Test-Path $server)) { throw "応答を作る相手が無い: $server" }

$temp = [System.IO.Path]::GetTempPath()
foreach ($name in @($StubLaunchStateName, $StubProgressStateName, $StubOperationLogName)) {
    Remove-Item -Path (Join-Path $temp $name) -Force -ErrorAction Ignore
}

[pscustomobject]@{
    command   = "node"
    arguments = @(
        (Resolve-Path $server).Path,
        "--cases", (Resolve-Path $Cases).Path,
        "--broken", $Broken,
        "--at", "$At",
        "--first-editor", "$FirstStubEditorId",
        "--view", ("$StubViewWidth" + "x" + "$StubViewHeight"),
        "--progress", (Join-Path $temp $StubProgressStateName))
} | ConvertTo-Json -Compress
