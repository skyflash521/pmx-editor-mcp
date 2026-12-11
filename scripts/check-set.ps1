# 常設の検査の定義。
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$PSNativeCommandUseErrorActionPreference = $false

. (Join-Path $PSScriptRoot 'editor-dir.ps1')
. (Join-Path $PSScriptRoot 'stub-shared.ps1')
. (Join-Path $PSScriptRoot 'checks.ps1')

Set-Location (Split-Path -Parent $PSScriptRoot)

$editorDir = if ($env:PMX_EDITOR_MCP_WITHOUT_EDITOR) { $null } else { Get-EditorDirectory }
$dump = 'src/SignatureDump/bin/Debug/net48/PmxEditorMcp.SignatureDump.exe'
$hostDll = 'src/HostPlugin/bin/Debug/net48/PmxEditorMcp.dll'
$observed = 'catalog/observed'
$authored = 'catalog/authored'
$ledger = "$observed/capability-ledger.json"
$outOfScope = "$observed/ledger-out-of-scope.json"
$frozenExclusions = "$observed/frozen-exclusions.json"
$roles = "$authored/type-roles.json"
$names = "$authored/property-names.json"
$assignments = "$authored/common-assignments.json"
$toolMap = "$authored/tool-map.json"
$toolSchemas = "$authored/tool-schemas.json"
$sampleValues = "$authored/sample-values.json"
$discoveryTasks = "$authored/discovery-tasks.json"
$contract = "$authored/common-contract.json"
$acceptance = "$authored/acceptance-scenarios.json"
$uncoveredTools = "$authored/uncovered-tools.json"

$acceptanceStub = 'scripts/acceptance-stub-cases.json'
$acceptanceStubForms = 'scripts/acceptance-stub-forms.json'
$e2eStub = 'scripts/e2e-stub-cases.json'
$e2eStubForms = 'scripts/e2e-stub-forms.json'

<#
    どの項目も期待どおりにした通しの実行を指す綴り。どの照合もこの綴りで通しを走らせる。
#>
$wholeForm = '通し'

$work = Get-CheckWorkDirectory
$baseline = Join-Path $work 'excluded-baseline'
$excluded = Join-Path $work 'excluded-signatures'

function Invoke-AcceptanceRunner {
    <#
        .SYNOPSIS
        応答を作る相手と操作役の代わりを立てて受入の実行器を通しで走らせ、終了コードと書き出した
        ものを返す。Broken を与えると、その種類の期待だけが満たされない応答を返させる。At はそれを返すツールの呼び出しの
        番号で、file と imageAsText はこの番号を見ず、どの呼び出しにも効く。
    #>
    param([string]$Cases, [string]$Broken, [int]$At)

    $said = node scripts/acceptance.mjs --cases $Cases `
        --setup scripts/acceptance-setup-stub.ps1 `
        --control scripts/acceptance-stub-control.ps1 `
        --setup-arg -Cases --setup-arg $Cases `
        --setup-arg -Broken --setup-arg $Broken `
        --setup-arg -At --setup-arg $At
    $code = $LASTEXITCODE
    $global:LASTEXITCODE = 0

    [pscustomobject]@{ Code = $code; Said = ($said -join "`n") }
}

function Get-FreeStubPipe {
    <#
        .SYNOPSIS
        いま誰も待ち受けていない名前の番号を選ぶ。確認クライアントは番号でしか相手を指せない。
    #>
    foreach ($try in 1..20) {
        $pipe = Get-Random -Minimum 900000 -Maximum 999999
        $opened = @([System.IO.Directory]::GetFileSystemEntries("\\.\pipe\") |
            ForEach-Object { Split-Path -Leaf $_ })
        if ($opened -notcontains ("pmx-editor-mcp-" + $pipe)) { return $pipe }
    }

    throw "空いている待受の名前を選べない。"
}

function Invoke-CheckClient {
    <#
        .SYNOPSIS
        応答を作る待受の代わりを立てて確認クライアントを走らせ、終了コードと書き出したものを返す。
        Broken を与えると、その項目だけが契約と異なる応答を返させる。
    #>
    param([string]$Broken)

    $pipe = Get-FreeStubPipe
    $given = @('scripts/e2e-check-stub-host.mjs', '--pipe', "$pipe")
    if ($Broken) { $given += @('--broken', $Broken) }

    $told = Join-Path ([System.IO.Path]::GetTempPath()) ("pmx-editor-mcp-stub-" + $pipe + ".log")
    $fell = [System.IO.Path]::GetTempFileName()
    $stub = Start-Process -FilePath 'node' -PassThru -WindowStyle Hidden `
        -RedirectStandardError $told -ArgumentList $given
    try {
        Wait-StubPipe -Name ("pmx-editor-mcp-" + $pipe) -Stub $stub -Said $told
        $env:PMX_EDITOR_MCP_FELL_PATH = $fell
        $said = node scripts/e2e-check.mjs $pipe 2>&1
        $code = $LASTEXITCODE
        $global:LASTEXITCODE = 0
        $numbers = @(Get-FellNumbers -Path $fell)
    } finally {
        Remove-Item Env:PMX_EDITOR_MCP_FELL_PATH -ErrorAction Ignore
        Stop-Process -Id $stub.Id -Force -ErrorAction SilentlyContinue
        Remove-Item $told, $fell -Force -ErrorAction SilentlyContinue
    }

    [pscustomobject]@{ Code = $code; Said = (@($said) -join "`n"); Fell = $numbers }
}

function Get-CheckClientForms {
    <#
        .SYNOPSIS
        確認クライアントが見る応答の項目と、その項目が契約と異なるときに咎めるはずの項目の番号。
        前半は応答の中身を見る層、後半はその手前で行そのものを見る層。
    #>
    [ordered]@{
        'handshake.error' = 0
        'handshake.result' = 1
        'handshake.protocol' = 2
        'handshake.hostVersion' = 3
        'handshake.budgetChars' = 4
        'handshake.session' = 5
        'ping.error' = 6
        'ping.value' = 7
        'wire.oversize' = 8
        'wire.utf8' = 9
        'wire.bom' = 10
        'wire.cr' = 11
        'wire.json' = 12
        'wire.object' = 13
        'wire.jsonrpc' = 14
        'wire.id.missing' = 15
        'wire.id.other' = 16
        'wire.both' = 17
        'wire.unidentified' = 18
        'wire.error.shape' = 19
        'wire.error.code' = 20
        'wire.error.message' = 21
    }
}

function Test-CheckClient {
    <#
        .SYNOPSIS
        確認クライアントが、返った応答を契約と突き合わせて合否を出すことを確かめる。通しでは契約
        どおりの応答で合格することを、形を指したときはその項目だけが契約と異なる応答で当の項目を咎めて
        落ちることを見る。
    #>
    param([string]$Form)

    if ($Form -eq $wholeForm) {
        $ran = Invoke-CheckClient -Broken ''
        if ($ran.Code -ne 0) { throw "契約どおりの応答で走らせて合格しない: $($ran.Said)" }

        return
    }

    $forms = Get-CheckClientForms
    if (-not $forms.Contains($Form)) { throw "知らない形: $Form" }

    $ran = Invoke-CheckClient -Broken $Form
    if ($ran.Code -eq 0) { throw "$Form が契約と異なっても不合格にならない: $($ran.Said)" }

    if ($ran.Fell -notcontains $forms[$Form]) {
        throw "$Form が契約と異なるのに $($forms[$Form]) 番の項目を咎めていない: $($ran.Said)"
    }
}

function Invoke-McpCheckClient {
    <#
        .SYNOPSIS
        応答を作るMCPサーバーの代わりを相手にMCPの確認クライアントを走らせ、終了コードと書き出した
        ものを返す。Broken を与えると、その種類の、契約に無い行を応答より前の標準出力へ混ぜさせる。
    #>
    param([string]$Broken)

    $given = @('scripts/mcp-check.mjs', 'node', 'scripts/mcp-check-stub-server.mjs')
    if ($Broken) { $given += @('--broken', $Broken) }

    $said = node @given 2>&1
    $code = $LASTEXITCODE
    $global:LASTEXITCODE = 0

    [pscustomobject]@{ Code = $code; Said = (@($said) -join "`n") }
}

function Get-McpCheckClientForms {
    <#
        .SYNOPSIS
        MCPの確認クライアントが咎めるはずの、標準出力へ混ぜる契約に無い行の種類。
    #>
    @('stdout.nonjson', 'stdout.blank')
}

function Test-McpCheckClient {
    <#
        .SYNOPSIS
        MCPの確認クライアントが、サーバーの応答を契約と突き合わせて合否を出すことを確かめる。通しでは
        契約どおりの応答で合格することを、形を指したときはその種類の行を標準出力へ混ぜた実行が落ちることを見る。
    #>
    param([string]$Form)

    if ($Form -eq $wholeForm) {
        $ran = Invoke-McpCheckClient -Broken ''
        if ($ran.Code -ne 0) { throw "契約どおりの応答で走らせて合格しない: $($ran.Said)" }

        return
    }

    if ((Get-McpCheckClientForms) -notcontains $Form) { throw "知らない形: $Form" }

    $ran = Invoke-McpCheckClient -Broken $Form
    if ($ran.Code -eq 0) { throw "$Form が契約と異なっても不合格にならない: $($ran.Said)" }
}

function Invoke-LiveHostRunner {
    <#
        .SYNOPSIS
        エディタと待受と確認クライアントの代わりを立てて実機動作確認を走らせ、終了コードと
        書き出したものを返す。Broken を与えると、その観測だけが期待と異なるようにする。
    #>
    param([string]$Broken)

    $spoken = [System.Environment]::GetEnvironmentVariable($LiveHostStubBrokenName)
    [System.Environment]::SetEnvironmentVariable($LiveHostStubBrokenName, $Broken)
    $fell = [System.IO.Path]::GetTempFileName()
    $ran = [System.IO.Path]::GetTempFileName()
    try {
        $env:PMX_EDITOR_MCP_FELL_PATH = $fell
        $env:PMX_EDITOR_MCP_RAN_PATH = $ran
        $said = pwsh -NoProfile -File scripts/live-host.ps1 `
            -Control scripts/live-host-stub-control.ps1 `
            -Client scripts/live-host-stub-client.mjs `
            -Deploy scripts/live-host-stub-deploy.ps1 2>&1
        $code = $LASTEXITCODE
        $global:LASTEXITCODE = 0
        $numbers = @(Get-FellNumbers -Path $fell)
        $walked = @(Get-FellNumbers -Path $ran)
    } finally {
        Remove-Item Env:PMX_EDITOR_MCP_FELL_PATH, Env:PMX_EDITOR_MCP_RAN_PATH -ErrorAction Ignore
        Remove-Item $fell, $ran -Force -ErrorAction SilentlyContinue
        [System.Environment]::SetEnvironmentVariable($LiveHostStubBrokenName, $spoken)
    }

    [pscustomobject]@{ Code = $code; Said = (@($said) -join "`n"); Fell = $numbers; Ran = $walked }
}

function Get-LiveHostRunnerForms {
    <#
        .SYNOPSIS
        実機動作確認が突き合わせる観測の種類と、その観測が期待と異なるときに落ちるはずの件の番号。
    #>
    [ordered]@{
        'client.code' = 1
        'client.holdCode' = 4
        'acl' = 2
        'log.started' = 0
        'log.renewal' = 3
    }
}

function Test-LiveHostRunner {
    <#
        .SYNOPSIS
        実機動作確認が、観測したものを期待と突き合わせて合否を出すことを確かめる。通しでは期待
        どおりの観測で全件が合格し、形が覆う件と走った件が揃うことを、形を指したときは
        その観測だけが期待と異なる実行で当の件が落ちることを見る。
    #>
    param([string]$Form)

    $forms = Get-LiveHostRunnerForms
    if ($Form -eq $wholeForm) {
        $ran = Invoke-LiveHostRunner -Broken ''
        if ($ran.Code -ne 0) { throw "期待どおりの観測で走らせて合格しない: $($ran.Said)" }

        $uncovered = @(Compare-Object -ReferenceObject @($forms.Values) `
            -DifferenceObject @($ran.Ran)).Count
        if ($uncovered -ne 0) {
            throw "形が覆う件と、走った件が揃っていない: $($ran.Said)"
        }

        return
    }

    if (-not $forms.Contains($Form)) { throw "知らない形: $Form" }

    $ran = Invoke-LiveHostRunner -Broken $Form
    if ($ran.Code -eq 0) { throw "$Form が期待と異なっても不合格にならない: $($ran.Said)" }

    if ($ran.Fell -notcontains $forms[$Form]) {
        throw "$Form が期待と異なるのに $($forms[$Form]) 番の件が落ちていない: $($ran.Said)"
    }
}

function Invoke-LiveClientRunner {
    <#
        .SYNOPSIS
        呼び出しの記録を作るクライアントと操作役の代わりを立てて参照クライアントの実機動作確認を
        走らせ、終了コードと書き出したものを返す。Broken を与えると、その項目だけが期待と異なるようにする。
    #>
    param([string]$Broken)

    $client = 'node scripts/live-client-stub.mjs'
    if ($Broken) { $client += ' --broken ' + $Broken }

    $fell = [System.IO.Path]::GetTempFileName()
    $ran = [System.IO.Path]::GetTempFileName()
    try {
        $env:PMX_EDITOR_MCP_FELL_PATH = $fell
        $env:PMX_EDITOR_MCP_RAN_PATH = $ran
        $said = node scripts/live-client.mjs `
            --control scripts/live-stub-control.ps1 `
            --setup scripts/live-client-stub-setup.ps1 `
            --client $client 2>&1
        $code = $LASTEXITCODE
        $global:LASTEXITCODE = 0
        $numbers = @(Get-FellNumbers -Path $fell)
        $walked = @(Get-FellNumbers -Path $ran)
    } finally {
        Remove-Item Env:PMX_EDITOR_MCP_FELL_PATH, Env:PMX_EDITOR_MCP_RAN_PATH -ErrorAction Ignore
        Remove-Item $fell, $ran -Force -ErrorAction SilentlyContinue
    }

    [pscustomobject]@{ Code = $code; Said = (@($said) -join "`n"); Fell = $numbers; Ran = $walked }
}

function Get-LiveClientRunnerForms {
    <#
        .SYNOPSIS
        参照クライアントの実機動作確認が突き合わせる記録の項目と、その項目が期待と異なるときに落ちるはずの
        観点の番号。
    #>
    [ordered]@{
        'call' = 0
        'arguments' = 0
        'result' = 1
        'refused' = 2
        'image.missing' = 3
        'image.extra' = 4
        'unreached' = 5
        'isError' = 6
        'ended' = 7
    }
}

function Test-LiveClientRunner {
    <#
        .SYNOPSIS
        参照クライアントの実機動作確認が、呼び出しの記録を期待と突き合わせて合否を出すことを
        確かめる。通しでは期待どおりの記録で合格し、定義の件数だけ歩くことを、形を指したときは
        その項目だけが期待と異なる実行が当の咎めで落ちることを見る。
    #>
    param([string]$Form)

    if ($Form -eq $wholeForm) {
        $ran = Invoke-LiveClientRunner -Broken ''
        if ($ran.Code -ne 0) { throw "期待どおりの記録で走らせて合格しない: $($ran.Said)" }

        $counted = [int](node -e "import('./scripts/live-client-cases.mjs').then(m => console.log(m.CASES.length))")
        if ($ran.Ran.Count -ne $counted) {
            throw "定義の $counted 件のうち $($ran.Ran.Count) 件しか歩いていない: $($ran.Said)"
        }

        return
    }

    $forms = Get-LiveClientRunnerForms
    if (-not $forms.Contains($Form)) { throw "知らない形: $Form" }

    $ran = Invoke-LiveClientRunner -Broken $Form
    if ($ran.Code -eq 0) { throw "$Form が期待と異なっても不合格にならない: $($ran.Said)" }

    if ($ran.Fell -notcontains $forms[$Form]) {
        throw "$Form が期待と異なるのに $($forms[$Form]) 番の観点が落ちていない: $($ran.Said)"
    }
}

function Get-AcceptanceExpectationForms {
    <#
        .SYNOPSIS
        期待の形ごとに、それが初めて現れるツールの呼び出しの番を返す。接続先の知らせだけは、
        名乗る形と移った形を別の形と見る。
    #>
    param($Defined)

    $forms = [ordered]@{}
    $at = 0
    foreach ($step in ($Defined.scenarios.steps | Where-Object { $_.kind -eq 'tool' })) {
        $at++
        foreach ($form in (Get-ExpectationForms -Expect $step.expect)) {
            if (-not $forms.Contains($form)) { $forms[$form] = $at }
        }
    }

    $forms
}

function Get-FormsBeyondCases {
    <#
        .SYNOPSIS
        生成の入力が名指しする、期待の形からは導けない形と、その扱い。
    #>
    param([string]$Path)

    $named = [ordered]@{}
    $held = Get-Content $Path -Raw -Encoding UTF8 | ConvertFrom-Json
    foreach ($form in $held.PSObject.Properties) { $named[$form.Name] = $form.Value }

    $named
}

function Get-ExpectationForms {
    <#
        .SYNOPSIS
        その段の期待が立てている形を並べる。1つの期待が2つの形を立てることがある。
    #>
    param($Expect)

    foreach ($name in $Expect.PSObject.Properties.Name) {
        switch ($name) {
            'notice' {
                if ($Expect.notice.PSObject.Properties.Name -contains 'editor') { 'notice' }
                else { 'notice.changed' }
            }
            'image' {
                if ($null -ne $Expect.image.PSObject.Properties['capturedAs']) { 'image' }
                if ($null -ne $Expect.image.PSObject.Properties['differsFrom']) {
                    'image.differsFrom'
                }
            }
            'values' {
                if (@($Expect.values | Where-Object {
                        $null -ne $_.PSObject.Properties['equals'] })) { 'values' }
                if (@($Expect.values | Where-Object {
                        $null -ne $_.PSObject.Properties['absent'] })) { 'values.absent' }
                if (@($Expect.values | Where-Object {
                        $null -ne $_.PSObject.Properties['present'] })) { 'values.present' }
            }
            default { $name }
        }
    }
}

function Get-AcceptanceOperations {
    <#
        .SYNOPSIS
        定義が求めるエディタとホストの操作を、要求される順に並べる。
    #>
    param($Defined)

    $live = 0
    foreach ($step in ($Defined.scenarios.steps | Where-Object { $_.kind -eq 'control' })) {
        if ($step.action -eq 'closeAll') {
            'editors'
            for ($at = 0; $at -lt $live; $at++) { 'close' }
            $live = 0
            continue
        }

        $asked = $step.action
        if ($step.PSObject.Properties.Name -contains 'view') { $asked += ':' + $step.view }
        $asked

        if ($step.action -eq 'launch') { $live++ }
        if ($step.action -eq 'close') { $live-- }
    }

    'editors'
    for ($at = 0; $at -lt $live; $at++) { 'close' }
}

function Assert-NoEditorLeft {
    param([string]$Editors, [string]$What)

    $left = @((Get-Content $Editors -Raw -Encoding UTF8 | ConvertFrom-Json).Live)
    if ($left.Count -ne 0) {
        throw "${What}のあと、起動したエディタが閉じられずに残っている: $($left -join '・')"
    }
}

$StubPipeLimitSeconds = 10

function Wait-StubPipe {
    <#
        .SYNOPSIS
        待受の代わりが名前付きパイプを開くまで待つ。
    #>
    param([string]$Name, $Stub, [string]$Said)

    $until = (Get-Date).AddSeconds($StubPipeLimitSeconds)
    while ((Get-Date) -lt $until) {
        $opened = @([System.IO.Directory]::GetFileSystemEntries("\\.\pipe\") |
            ForEach-Object { Split-Path -Leaf $_ })
        if ($opened -contains $Name) { return }
        if ($Stub.HasExited) {
            $told = if (Test-Path $Said) { (Get-Content $Said -Raw -Encoding UTF8).Trim() } else { '' }
            throw ("待受の代わりが開く前に終わった: $Name " + $told)
        }

        Start-Sleep -Milliseconds 50
    }

    throw "待受の代わりが $StubPipeLimitSeconds 秒以内にパイプを開かない: $Name"
}

function Invoke-E2eRunner {
    <#
        .SYNOPSIS
        応答を作る相手と操作役の代わりを立てて自動E2E検査の実行器を走らせ、終了コードと
        書き出したものを返す。Broken を与えると、その種類の期待だけが満たされない応答を返させる。At はそれを返す検査の
        番号で、names・unresolved・disabled はこの番号を見ず、ツールの一覧と中継の状態の応答に効く。
    #>
    param([string]$Cases, [string]$Broken, [int]$At)

    $tag = [guid]::NewGuid().ToString('N')
    $defined = Get-Content $Cases -Raw -Encoding UTF8 | ConvertFrom-Json
    $named = @($defined.cases | ForEach-Object { $_.tool } | Sort-Object -Unique)
    $schemas = Join-Path ([System.IO.Path]::GetTempPath()) ("pmx-editor-mcp-schemas-$tag.json")
    [pscustomobject]@{
        tools = @($named | ForEach-Object { [pscustomobject]@{ tool = $_ } })
    } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $schemas -Encoding UTF8

    $fell = Join-Path ([System.IO.Path]::GetTempPath()) ("pmx-editor-mcp-fell-$tag.txt")
    $ran = Join-Path ([System.IO.Path]::GetTempPath()) ("pmx-editor-mcp-ran-$tag.txt")
    try {
        $env:PMX_EDITOR_MCP_FELL_PATH = $fell
        $env:PMX_EDITOR_MCP_RAN_PATH = $ran
        $said = node scripts/e2e-tools.mjs 0 $Cases `
            --control scripts/e2e-stub-control.ps1 `
            --compare scripts/e2e-stub-compare.ps1 `
            --schemas $schemas `
            --setup scripts/e2e-setup-stub.ps1 `
            --setup-arg -Cases --setup-arg $Cases `
            --setup-arg -Broken --setup-arg $Broken `
            --setup-arg -At --setup-arg $At
        $code = $LASTEXITCODE
        $global:LASTEXITCODE = 0
        $numbers = @(Get-FellNumbers -Path $fell)
        $walked = @(Get-FellNumbers -Path $ran)
    } finally {
        Remove-Item Env:PMX_EDITOR_MCP_FELL_PATH, Env:PMX_EDITOR_MCP_RAN_PATH -ErrorAction Ignore
        Remove-Item $schemas, $fell, $ran -Force -ErrorAction SilentlyContinue
    }

    [pscustomobject]@{ Code = $code; Said = ($said -join "`n"); Fell = $numbers; Ran = $walked }
}

function Get-E2eExpectationForms {
    <#
        .SYNOPSIS
        結末の形ごとに、それが初めて現れる検査の番を返す。ビューの画像は、名乗るビューごとに別の形と
        見る。書き込んだ置き場を確かめる段は、結末の名前を持たない。
    #>
    param($Defined)

    $forms = [ordered]@{}
    $at = -1
    foreach ($one in $Defined.cases) {
        $at++
        $form = $one.expect
        if ($form -eq 'viewImage') { $form = 'viewImage.' + $one.view }
        if (-not $forms.Contains($form)) { $forms[$form] = $at }

        if ($form -eq 'called' -and -not $forms.Contains('called.prompt')) {
            $forms['called.prompt'] = $at
        }

        $writes = $one.PSObject.Properties.Name -contains 'writes'
        if ($writes -and -not $forms.Contains('file')) { $forms['file'] = $at }
    }

    $forms
}

function Test-E2eRunner {
    <#
        .SYNOPSIS
        自動E2E検査の実行器が、返った応答を期待と突き合わせて合否を出すことを確かめる。期待
        どおりの応答を与えた通しの実行は全件を合格で終え、そのうえで、期待の種類ごとに、その期待だけが
        満たされない実行が不合格になる。
    #>
    param([string]$Cases, [string]$Form)

    $defined = Get-Content $Cases -Raw -Encoding UTF8 | ConvertFrom-Json

    if ($Form -eq $wholeForm) {
        $ran = Invoke-E2eRunner -Cases $Cases -Broken '' -At -1
        if ($ran.Code -ne 0) {
            throw "期待どおりの応答で通して走らせて合格しない: $($ran.Said)"
        }

        $counted = @($defined.cases).Count
        if ($ran.Ran.Count -ne $counted) {
            throw "定義の $counted 件のうち $($ran.Ran.Count) 件しか走らせていない: $($ran.Said)"
        }

        return
    }

    $beyond = Get-FormsBeyondCases -Path $e2eStubForms
    if ($beyond.Contains($Form) -and $beyond[$Form] -eq 'wholeRun') {
        $ran = Invoke-E2eRunner -Cases $Cases -Broken $Form -At -1
        if ($ran.Code -ne 1) { throw "$Form の期待が満たされなくても不合格にならない: $($ran.Said)" }

        return
    }

    if ($beyond.Contains($Form) -and $beyond[$Form] -eq 'bridgeError') {
        $ran = Invoke-E2eRunner -Cases $Cases -Broken $Form -At 0
        if ($ran.Code -ne 1) {
            throw "ブリッジ自身の誤りを返しても不合格にならない: $($ran.Said)"
        }

        return
    }

    $forms = Get-E2eExpectationForms -Defined $defined
    if (-not $forms.Contains($Form)) { throw "知らない形: $Form" }

    $at = $forms[$Form]
    $broken = $Form
    if ($broken -like 'viewImage.*') { $broken = 'viewImage' }
    if ($broken -eq 'called.prompt') { $broken = 'prompt' }
    $ran = Invoke-E2eRunner -Cases $Cases -Broken $broken -At $at
    if ($ran.Code -ne 1) { throw "$Form の期待が満たされなくても不合格にならない: $($ran.Said)" }

    if ($ran.Fell -notcontains $at) {
        throw "$Form の期待が満たされないのに $at 番の検査が落ちていない: $($ran.Said)"
    }
}

function Test-AcceptanceRunner {
    <#
        .SYNOPSIS
        受入の実行器が、定義どおりに段をこなし、返った結果を期待と突き合わせて合否を出すことを
        確かめる。期待どおりの応答を与えた通しの実行は、全シナリオを合格で終え、定義に並ぶツールの
        呼び出し・エディタとホストの操作・サーバーの起動し直しを1件残らずこなさなければならない。
        数えるのはいずれも応答を作った側と操作役の代わりで、実行器の自己申告ではない。そのうえで、
        期待の種類ごとに、その期待だけが満たされない実行が不合格になることを見る。
    #>
    param([string]$Cases, [string]$Progress, [string]$Operations, [string]$Editors,
        [string]$Form)

    $defined = Get-Content $Cases -Raw | ConvertFrom-Json

    if ($Form -eq $wholeForm) {
        $calls = @($defined.scenarios.steps | Where-Object { $_.kind -eq 'tool' }).Count
        $restarts = @($defined.scenarios.steps | Where-Object { $_.kind -eq 'server' }).Count
        $asked = @(Get-AcceptanceOperations -Defined $defined)

        $written = Join-Path $env:TEMP 'pmx-editor-mcp-acceptance-written.txt'
        $kept = Join-Path $env:TEMP 'pmx-editor-mcp-acceptance-kept.txt'
        $original = '元の中身'
        Set-Content -LiteralPath $kept -Value $original -Encoding UTF8 -NoNewline

        $ran = Invoke-AcceptanceRunner -Cases $Cases -Broken '' -At 0
        if ($ran.Code -ne 0) {
            throw "期待どおりの応答で通して走らせて合格しない: $($ran.Said)"
        }

        $traces = @($written)
        foreach ($file in @($written, $kept)) {
            foreach ($suffix in @('.pmx-editor-mcp-original', '.pmx-editor-mcp-absent', '.pmx-editor-mcp-written')) {
                $traces += $file + $suffix
            }
        }
        $left = @($traces | Where-Object { Test-Path -LiteralPath $_ })
        if ($left) { throw "書き換えたファイルを後始末で戻していない: $($left -join '・')" }
        if ((Get-Content -LiteralPath $kept -Raw -Encoding UTF8) -ne $original) {
            throw "書き換える前にあったファイルの中身を後始末で戻していない: $kept"
        }

        $held = Get-Content $Progress -Raw | ConvertFrom-Json
        if ($held.calls -ne $calls) {
            throw "定義に並ぶ $calls 件の呼び出しのうち $($held.calls) 件しか呼んでいない。"
        }

        if ($held.starts -ne ($restarts + 1)) {
            throw ("サーバーを起動した回数が " + ($restarts + 1) + " ではない: $($held.starts)")
        }

        $done = @(Get-Content $Operations -Encoding UTF8)
        if (($done -join '/') -ne ($asked -join '/')) {
            throw "要求した操作が定義と違う。定義: $($asked -join '/') / 実際: $($done -join '/')"
        }

        Assert-NoEditorLeft -Editors $Editors -What '期待どおりの応答で通した実行'

        return
    }

    $beyond = Get-FormsBeyondCases -Path $acceptanceStubForms
    if ($beyond.Contains($Form) -and $beyond[$Form] -eq 'broken') {
        $ran = Invoke-AcceptanceRunner -Cases $Cases -Broken $Form -At 0
        if ($ran.Code -ne 1) { throw "$Form の期待が満たされなくても不合格にならない: $($ran.Said)" }

        Assert-NoEditorLeft -Editors $Editors -What "$Form の期待が満たされない実行"

        return
    }

    if ($beyond.Contains($Form) -and $beyond[$Form] -eq 'definition') {
        $spoiled = [System.IO.Path]::GetTempFileName()
        try {
            $defined.scenarios[-1].steps = $null
            $defined | ConvertTo-Json -Depth 100 |
                Set-Content -Path $spoiled -Encoding UTF8 -NoNewline

            $ran = Invoke-AcceptanceRunner -Cases $spoiled -Broken '' -At 0
            if ($ran.Code -ne 3) {
                throw "段の並びが壊れていても実行不能で終わらない: $($ran.Code) $($ran.Said)"
            }

            Assert-NoEditorLeft -Editors $Editors -What '段の並びが壊れた定義での実行'
        } finally {
            Remove-Item $spoiled -ErrorAction SilentlyContinue
        }

        return
    }

    $forms = Get-AcceptanceExpectationForms -Defined $defined
    if (-not $forms.Contains($Form)) { throw "知らない形: $Form" }

    $at = $forms[$Form]
    $ran = Invoke-AcceptanceRunner -Cases $Cases -Broken $Form -At $at
    if ($ran.Code -ne 1) {
        throw "$at 件目の呼び出しで $Form の期待が満たされなくても不合格にならない: $($ran.Said)"
    }

    Assert-NoEditorLeft -Editors $Editors -What "$Form の期待が満たされない実行"
}

function Assert-DerivedForms {
    <#
        .SYNOPSIS
        導出元から立つはずの形と、検査になった形が同じ集合であることを見る。片側だけに在る名前が
        1つでもあれば落ちる。
    #>
    param([string]$What, [string[]]$Named, [string[]]$Forms)

    $apart = @(Compare-Object -ReferenceObject @($Named | Select-Object -Unique) `
        -DifferenceObject @($Forms | Select-Object -Unique))
    if ($apart.Count -ne 0) {
        throw ("$What の立つはずの形と検査の形が食い違う: " +
            (($apart | ForEach-Object { $_.SideIndicator + $_.InputObject }) -join ' / '))
    }
}

function Get-StandingForms {
    <#
        .SYNOPSIS
        題材の中身から、立つはずの形を並べる。形を導く側とは別にここへ述べる。
    #>
    param($Defined, [string]$Beyond, [switch]$Acceptance)

    $wholeForm
    (Get-FormsBeyondCases -Path $Beyond).Keys

    if (-not $Acceptance) {
        foreach ($one in $Defined.cases) {
            if ($one.expect -eq 'viewImage') { 'viewImage.' + $one.view } else { $one.expect }
            if ($one.expect -eq 'called') { 'called.prompt' }
            if ($one.PSObject.Properties.Name -contains 'writes') { 'file' }
        }

        return
    }

    foreach ($step in ($Defined.scenarios.steps | Where-Object { $_.kind -eq 'tool' })) {
        foreach ($named in $step.expect.PSObject.Properties.Name) {
            switch ($named) {
                'values' {
                    foreach ($held in @('equals', 'absent', 'present')) {
                        if (@($step.expect.values |
                            Where-Object { $null -ne $_.PSObject.Properties[$held] })) {
                            if ($held -eq 'equals') { 'values' } else { 'values.' + $held }
                        }
                    }
                }
                'image' {
                    if ($null -ne $step.expect.image.PSObject.Properties['capturedAs']) { 'image' }
                    if ($null -ne $step.expect.image.PSObject.Properties['differsFrom']) {
                        'image.differsFrom'
                    }
                }
                'notice' {
                    if ($step.expect.notice.PSObject.Properties.Name -contains 'editor') { 'notice' }
                    else { 'notice.changed' }
                }
                default { $named }
            }
        }
    }
}

function Test-FormDerivation {
    <#
        .SYNOPSIS
        形を導いている3つの導出元それぞれについて、題材の中身から立つはずの形と、検査になった形が
        同じ集合であることを見る。突き合わせる相手は検査の一覧そのもので、導出を組み直したもので
        はない。
    #>
    param($Checks)

    $defined = Get-Content $e2eStub -Raw -Encoding UTF8 | ConvertFrom-Json
    Assert-DerivedForms -What 'E2Eのケース定義' -Forms @(& $Checks['E2Eの実行器の照合'].Forms) `
        -Named @(Get-StandingForms -Defined $defined -Beyond $e2eStubForms)

    $defined = Get-Content $acceptanceStub -Raw -Encoding UTF8 | ConvertFrom-Json
    Assert-DerivedForms -What '受入のケース定義' -Forms @(& $Checks['受入の実行器の照合'].Forms) `
        -Named @(Get-StandingForms -Defined $defined -Beyond $acceptanceStubForms -Acceptance)

    $tables = Get-PackageTables
    Assert-DerivedForms -What '配布パッケージの表' -Forms @(& $Checks['配布パッケージの生成'].Forms) `
        -Named (@($wholeForm, 'バージョンの食い違い') +
            @($tables.forbidden | ForEach-Object { '再配布できない物.' + $_ }) +
            @($tables.copies | ForEach-Object { '写しの書き換え.' + $_ }) +
            @($tables.contents | ForEach-Object { '内容物の欠落.' + $_ }))
}

$packageTables = $null
$packageVersion = $null

function Get-PackageTables {
    <#
        .SYNOPSIS
        内容物を確かめる側が突き合わせる表。正しくない内容物の種類はここから導く。正本は確かめる側が持つ。
    #>
    if ($null -eq $script:packageTables) {
        $script:packageTables = & 'scripts/package-contents.ps1' -List | ConvertFrom-Json
    }

    $script:packageTables
}

function Get-PackageSpoils {
    <#
        .SYNOPSIS
        正しくない内容物の種類と、写しをその状態にする手順。欠落は内容物1つにつき1つ作る。
    #>
    param([string]$Copy)

    $tables = Get-PackageTables
    $spoils = [ordered]@{
        'バージョンの食い違い' = @{ Spoil = { }; Code = 'PACKAGE_VERSION' }
    }

    foreach ($named in $tables.forbidden) {
        $spoils['再配布できない物.' + $named] = @{
            Spoil = { Copy-Item (Join-Path $Copy 'LICENSE.txt') (Join-Path $Copy $named) }.GetNewClosure()
            Code = 'PACKAGE_FORBIDDEN'
        }
    }

    foreach ($named in $tables.copies) {
        $spoils['写しの書き換え.' + $named] = @{
            Spoil = { Add-Content -Path (Join-Path $Copy $named) -Value 'x' }.GetNewClosure()
            Code = 'PACKAGE_COPY'
        }
    }

    foreach ($named in $tables.contents) {
        $spoils['内容物の欠落.' + $named] = @{
            Spoil = { Remove-Item (Join-Path $Copy $named) -Force }.GetNewClosure()
            Code = 'PACKAGE_CONTENTS'
        }
    }

    $spoils
}

function Test-PackageContents {
    <#
        .SYNOPSIS
        内容物を確かめる側が、内容物が正しくないときに落ちることを見る。通しでは組み立てたものが通り、
        組み立てる側がバージョンを綴りで持っていないことを見る。形を指したときは、その形に当たる理由で
        落ちることを見る。
    #>
    param([string]$Form)

    if ($Form -eq $wholeForm) {
        foreach ($left in @(Get-ChildItem -LiteralPath 'dist' -Directory -Filter 'pmx-editor-mcp-check-contents-*' -ErrorAction Ignore)) {
            if ($left.Name -match '^pmx-editor-mcp-check-contents-(\d+)-' -and
                -not (Get-Process -Id ([int]$Matches[1]) -ErrorAction Ignore)) {
                Remove-Item -LiteralPath $left.FullName -Recurse -Force
            }
        }
        $said = @(pwsh -NoProfile -File scripts/package.ps1)
        if ($LASTEXITCODE -ne 0) { throw "配布パッケージを組み立てられない。" }
        $script:packageVersion = [System.IO.Path]::GetFileNameWithoutExtension($said[-1]).
            Substring('pmx-editor-mcp-'.Length)
        $version = $script:packageVersion

        $literal = @(Get-ChildItem scripts/package*.ps1 |
            Select-String -Pattern $version -SimpleMatch)
        if ($literal.Count -ne 0) {
            throw ("組み立てる側がバージョンを綴りで持っている: " +
                (($literal | ForEach-Object { $_.Path + ':' + $_.LineNumber }) -join '・'))
        }

        return
    }

    if ($null -eq $script:packageVersion) {
        . scripts/version.ps1
        $script:packageVersion = Get-Version
    }
    $version = $script:packageVersion
    $staged = Join-Path 'dist' "pmx-editor-mcp-$version"

    # 正しくない内容物を作る手順は LICENSE.txt・INSTALL.md の末尾へ書き足すので、この2つをハードリンクにすると
    # 配布物の原本まで書き換わる。ハードリンクは同じボリュームの中でしか張れず、張れないファイルシステムもある。
    $copy = Join-Path 'dist' ('pmx-editor-mcp-check-contents-' + $PID + '-' + [guid]::NewGuid().ToString('N'))
    $rewritten = @((Get-PackageTables).copies)
    New-Item -ItemType Directory -Path $copy | Out-Null
    try {
        foreach ($file in Get-ChildItem -LiteralPath $staged -File) {
            $placed = Join-Path $copy $file.Name
            if ($rewritten -contains $file.Name) {
                Copy-Item -LiteralPath $file.FullName -Destination $placed
            } else {
                try {
                    New-Item -ItemType HardLink -Path $placed -Target $file.FullName | Out-Null
                } catch {
                    Copy-Item -LiteralPath $file.FullName -Destination $placed
                }
            }
        }

        $spoils = Get-PackageSpoils -Copy $copy
        if (-not $spoils.Contains($Form)) { throw "知らない形: $Form" }

        & $spoils[$Form].Spoil
        $asked = if ($Form -eq 'バージョンの食い違い') { '9.9.9' } else { $version }

        $said = ''
        try {
            & scripts/package-contents.ps1 -Staged $copy -Version $asked | Out-Null
        } catch {
            $said = [string]$_
        }

        if (-not $said) { throw "$Form を入れても落ちない。" }
        if (-not $said.StartsWith($spoils[$Form].Code)) {
            throw "$Form を入れて落ちたのは $($spoils[$Form].Code) ではない: $said"
        }
    } finally {
        Remove-Item -Path $copy -Recurse -Force -ErrorAction Ignore
    }
}

function Get-ChangelogSample {
    @('# 変更履歴', '', '## 0.0.2 - 2026-09-29', '', '### 追加', '- 足した', '',
        '## 0.0.1 - 2026-09-01', '', '初回リリース。')
}

function Get-ChangelogSpoils {
    [ordered]@{
        '題の欠落' = @{ Spoil = { param($l) $l | Select-Object -Skip 1 }; Code = 'CHANGELOG_TITLE' }
        '見出しの形' = @{ Spoil = { param($l) $l -replace '^## 0\.0\.2 - .*$', '## v0.0.2' }; Code = 'CHANGELOG_HEADING' }
        '並び' = @{ Spoil = { param($l) $l -replace '^## 0\.0\.1 ', '## 0.0.3 ' }; Code = 'CHANGELOG_ORDER' }
        '知らない区分' = @{ Spoil = { param($l) $l -replace '^### 追加$', '### 改善' }; Code = 'CHANGELOG_CATEGORY' }
        '空の区分' = @{ Spoil = { param($l) $l | Where-Object { $_ -ne '- 足した' } }; Code = 'CHANGELOG_EMPTY' }
        '空の節' = @{ Spoil = { param($l) $l | Where-Object { $_ -ne '初回リリース。' } }; Code = 'CHANGELOG_EMPTY' }
        '節の外の本文' = @{ Spoil = { param($l) @($l[0], '', '前置き') + @($l | Select-Object -Skip 1) }; Code = 'CHANGELOG_STRAY' }
        'バージョンの食い違い' = @{ Spoil = { param($l) $l }; Code = 'CHANGELOG_VERSION' }
    }
}

function Test-Changelog {
    param([string]$Form)

    $sample = Join-Path ([System.IO.Path]::GetTempPath()) ('changelog-' + [guid]::NewGuid().ToString('N') + '.md')
    try {
        if ($Form -eq $wholeForm) {
            Set-Content -Path $sample -Value (Get-ChangelogSample) -Encoding UTF8
            $notes = (& scripts/changelog.ps1 -Path $sample -Version '0.0.2' -Notes) -join "`n"
            if ($notes -ne "### 追加`n- 足した") { throw "先頭の節の本文を返さない: $notes" }

            if (Test-Path CHANGELOG.md) {
                . scripts/version.ps1
                & scripts/changelog.ps1 -Path CHANGELOG.md -Version (Get-Version) | Out-Null
            } elseif (@(git tag --list 'v*').Count -ne 0) {
                throw "リリースのタグが在るのに CHANGELOG.md が無い。"
            } else {
                git cat-file -e HEAD:CHANGELOG.md 2>$null
                $committed = $LASTEXITCODE -eq 0
                $global:LASTEXITCODE = 0
                if ($committed) { throw "コミット済みの CHANGELOG.md が作業ツリーに無い。" }
            }

            return
        }

        $spoils = Get-ChangelogSpoils
        if (-not $spoils.Contains($Form)) { throw "知らない形: $Form" }

        Set-Content -Path $sample -Value @(& $spoils[$Form].Spoil (Get-ChangelogSample)) -Encoding UTF8
        $asked = if ($Form -eq 'バージョンの食い違い') { '9.9.9' } else { '0.0.2' }

        $said = ''
        try {
            & scripts/changelog.ps1 -Path $sample -Version $asked | Out-Null
        } catch {
            $said = [string]$_
        }

        if (-not $said) { throw "$Form を入れても落ちない。" }
        if (-not $said.StartsWith($spoils[$Form].Code)) {
            throw "$Form を入れて落ちたのは $($spoils[$Form].Code) ではない: $said"
        }
    } finally {
        Remove-Item -Path $sample -Force -ErrorAction Ignore
    }
}

function Get-CheckLimits {
    param([string[]]$Lines, [string]$Source)

    $limits = @{}
    $name = $null
    foreach ($line in $Lines) {
        if ($line -match '^\$checks\[(.+?)\] = New-Check') {
            if ($null -ne $name) { throw "$Source の $name の上限を読めない。" }
            $name = $Matches[1]
        } elseif ($null -ne $name -and $line -match '^\s*-LimitSeconds (\S+)') {
            $limits[$name] = $Matches[1]
            $name = $null
        }
    }
    if ($null -ne $name) { throw "$Source の $name の上限を読めない。" }

    $limits
}

function Test-CheckLimits {
    $bases = @('HEAD')
    $released = git merge-base HEAD origin/main 2>$null
    if ($LASTEXITCODE -eq 0 -and $released) { $bases += $released }
    $global:LASTEXITCODE = 0

    $moved = @()
    foreach ($file in @('scripts/check-set.ps1', 'scripts/live-checks.ps1')) {
        $after = Get-CheckLimits -Lines (Get-Content -LiteralPath $file -Encoding UTF8) -Source $file
        foreach ($base in $bases) {
            $committed = @(git show "${base}:$file" 2>$null)
            if ($LASTEXITCODE -ne 0) {
                $global:LASTEXITCODE = 0
                continue
            }

            $before = Get-CheckLimits -Lines $committed -Source "${base}:$file"
            foreach ($name in $before.Keys) {
                if ($after.Contains($name) -and $after[$name] -ne $before[$name]) {
                    $moved += "${base}:$file の $name`: $($before[$name]) → $($after[$name])"
                }
            }
        }
    }

    if ($moved) { throw ("コミット済みの検査の上限が変わっている: " + ($moved -join '・')) }
}

$build = 'ビルド'
$derivation = '除外一覧の導出'

$msbuildBundle = 'MSBuild'
$exclusionBundle = '除外一覧'

$pathlessGroups = @('全件のみ')

$checks = [ordered]@{}
$checks[$build] = New-Check `
    -Groups $pathlessGroups `
    -LimitSeconds 20 `
    -Needs $noArtifact `
    -Stage 1 `
    -Produces $buildOutput `
    -Run @('dotnet', 'build', 'PmxEditorMcp.sln',
        '--no-incremental')
$checks['スクリプト構文'] = New-Check `
    -Groups @('スクリプト') `
    -LimitSeconds 5 `
    -Needs $noArtifact `
    -WithoutEditor `
    -Body {
        $files = @(Get-ChildItem scripts/*.mjs | ForEach-Object { $_.FullName })
        $said = node --experimental-vm-modules --no-warnings scripts/syntax-check.mjs @files 2>&1
        if ($LASTEXITCODE -ne 0) { throw (@($said) -join "`n") }
    }
$checks['スクリプト構文(PowerShell)'] = New-Check `
    -Groups @('スクリプト') `
    -LimitSeconds 3 `
    -Needs $noArtifact `
    -WithoutEditor `
    -Body {
        $bad = @()
        foreach ($file in Get-ChildItem scripts/*.ps1) {
            $errors = $null
            [void][System.Management.Automation.Language.Parser]::ParseFile(
                $file.FullName, [ref]$null, [ref]$errors)
            if ($errors) { $bad += ($file.Name + ': ' + ($errors.Message -join '; ')) }
        }
        if ($bad) { throw ($bad -join "`n") }
    }
$checks['文書のリンク'] = New-Check `
    -Groups @('ドキュメント', '定義', 'スクリプト') `
    -LimitSeconds 3 `
    -Needs $noArtifact `
    -WithoutEditor `
    -Run @('node', 'scripts/link-check.mjs')
$checks[$derivation] = New-Check `
    -Groups @('定義') `
    -LimitSeconds 3 `
    -Needs $buildOutput `
    -Bundle $exclusionBundle `
    -Produces $exclusionList `
    -Run @($dump, 'excluded', $editorDir, $ledger, $frozenExclusions, $baseline, $excluded)
$checks['summaryコメントの位置'] = New-Check `
    -Groups @('コード') `
    -LimitSeconds 3 `
    -Needs $noArtifact `
    -WithoutEditor `
    -Run @('node', 'scripts/summary-placement.mjs')
$checks['実行時リフレクション'] = New-Check `
    -Groups @('コード') `
    -LimitSeconds 3 `
    -Needs $buildOutput `
    -Run @($dump, 'reflection-free', $editorDir, $hostDll)
$checks['整形'] = New-Check `
    -Groups @('コード') `
    -LimitSeconds 53 `
    -Needs $buildOutput `
    -Stage 3 `
    -Bundle $msbuildBundle `
    -Run @('dotnet', 'format', 'PmxEditorMcp.sln', '--verify-no-changes', '--no-restore')
$checks['テスト'] = New-Check `
    -Groups @('定義', 'コード') `
    -LimitSeconds 62 `
    -Needs $buildOutput `
    -Stage 3 `
    -Run @('dotnet', 'test', 'PmxEditorMcp.WithEditor.slnf', '--no-build')
$checks['テスト(SDK不要)'] = New-Check `
    -Groups @('定義', 'コード') `
    -LimitSeconds 30 `
    -Needs $noArtifact `
    -Stage 4 `
    -Bundle $msbuildBundle `
    -WithoutEditor `
    -Run @('dotnet', 'test', 'tests/SignatureDump.Tests/PmxEditorMcp.SignatureDump.Tests.csproj')
$checks['台帳とSDKの照合'] = New-Check `
    -Groups @('定義') `
    -LimitSeconds 3 `
    -Needs $exclusionList `
    -Bundle $exclusionBundle `
    -Run @($dump, 'ledger-coverage', $editorDir, $ledger, $excluded, $outOfScope)
$checks['日本語名の照合'] = New-Check `
    -Groups @('定義') `
    -LimitSeconds 3 `
    -Needs $exclusionList `
    -Bundle $exclusionBundle `
    -Run @($dump, 'property-names', $editorDir, $ledger, $excluded, $names)
$checks['型役割の照合'] = New-Check `
    -Groups @('定義') `
    -LimitSeconds 3 `
    -Needs $exclusionList `
    -Bundle $exclusionBundle `
    -Run @($dump, 'type-roles', $editorDir, $ledger, $excluded, $roles)
$checks['共通契約割当の照合'] = New-Check `
    -Groups @('定義') `
    -LimitSeconds 3 `
    -Needs $exclusionList `
    -Bundle $exclusionBundle `
    -Run @($dump, 'common-assignments', $editorDir, $ledger, $excluded, $roles, $assignments)
$checks['値の表現の照合'] = New-Check `
    -Groups @('定義') `
    -LimitSeconds 3 `
    -Needs $exclusionList `
    -Bundle $exclusionBundle `
    -Run @($dump, 'value-shapes', $editorDir, $ledger, $excluded, $contract)
$checks['危険操作の照合'] = New-Check `
    -Groups @('定義') `
    -LimitSeconds 3 `
    -Needs $exclusionList `
    -Bundle $exclusionBundle `
    -Run @($dump, 'dangerous-operations', $editorDir, $ledger, $excluded)
$checks['能力対応表の照合'] = New-Check `
    -Groups @('定義') `
    -LimitSeconds 3 `
    -Needs $exclusionList `
    -Bundle $exclusionBundle `
    -Run @($dump, 'tool-map', $editorDir, $ledger, $excluded, $roles, $assignments, $toolMap)
$checks['提供対象の網羅'] = New-Check `
    -Groups @('定義') `
    -LimitSeconds 3 `
    -Needs $exclusionList `
    -Bundle $exclusionBundle `
    -Run @($dump, 'map-coverage', $editorDir, $ledger, $excluded, $roles, $toolMap)
$checks['スキーマ定義の照合'] = New-Check `
    -Groups @('定義') `
    -LimitSeconds 3 `
    -Needs $buildOutput `
    -Run @($dump, 'tool-schemas', $contract, $toolMap, $toolSchemas)
$checks['ツールの説明文の照合'] = New-Check `
    -Groups @('定義') `
    -LimitSeconds 3 `
    -Needs $buildOutput `
    -Run @($dump, 'tool-descriptions', $editorDir, $ledger, $contract, $roles, $names,
        $assignments, $toolMap, $toolSchemas)
$checks['サンプル値の照合'] = New-Check `
    -Groups @('定義') `
    -LimitSeconds 3 `
    -Needs $buildOutput `
    -Run @($dump, 'sample-values', $editorDir, $contract, $sampleValues)
$checks['発見可能性の照合'] = New-Check `
    -Groups @('定義') `
    -LimitSeconds 3 `
    -Needs $buildOutput `
    -Run @($dump, 'discovery', $editorDir, $ledger, $contract, $roles, $names,
        $assignments, $toolMap, $discoveryTasks, $toolSchemas)
$checks['スキーマ対応の照合'] = New-Check `
    -Groups @('定義') `
    -LimitSeconds 3 `
    -Needs $buildOutput `
    -Run @($dump, 'schema-correspondence', $editorDir, $ledger, $roles, $assignments,
        $toolMap, $toolSchemas)
$checks['ツールの検査の網羅'] = New-Check `
    -Groups @('定義') `
    -LimitSeconds 5 `
    -Needs $buildOutput `
    -Run @($dump, 'tool-coverage', $editorDir, $ledger, $contract, $roles, $names,
        $assignments, $toolMap, $toolSchemas, $sampleValues, $acceptance, $uncoveredTools)
$checks['規則適合検査'] = New-Check `
    -Groups @('定義') `
    -LimitSeconds 3 `
    -Needs $buildOutput `
    -Run @($dump, 'tool-mapping', $editorDir, $ledger, $contract, $roles, $assignments,
        $toolMap, $toolSchemas)
$checks['受入シナリオの照合'] = New-Check `
    -Groups @('定義') `
    -LimitSeconds 5 `
    -Needs $buildOutput `
    -Run @($dump, 'acceptance-cases', $editorDir, $ledger, $contract, $roles, $names,
        $assignments, $toolMap, $toolSchemas, $acceptance, $acceptanceStub)
$checks['ブリッジの単独起動'] = New-Check `
    -Groups @('ブリッジ配布') `
    -LimitSeconds 17 `
    -Needs $buildOutput `
    -Stage 3 `
    -Bundle $msbuildBundle `
    -Run @('pwsh', '-NoProfile', '-File', 'scripts/bridge-standalone.ps1')
$checks['形の導出の照合'] = New-Check `
    -Groups @('定義', 'スクリプト') `
    -LimitSeconds 3 `
    -Needs $noArtifact `
    -WithoutEditor `
    -Body { Test-FormDerivation -Checks $checks }
$checks['配布パッケージの生成'] = New-Check `
    -Groups @('ブリッジ配布') `
    -LimitSeconds 21 `
    -Needs $noArtifact `
    -Stage 3 `
    -Bundle $msbuildBundle `
    -FormsInOrder `
    -Forms { @($wholeForm) + @((Get-PackageSpoils -Copy '').Keys) } `
    -Body { param([string]$Form)

        Test-PackageContents -Form $Form
    }
$checks['変更履歴'] = New-Check `
    -Groups @('ドキュメント', 'スクリプト') `
    -LimitSeconds 3 `
    -Needs $noArtifact `
    -WithoutEditor `
    -FormsInOrder `
    -Forms { @($wholeForm) + @((Get-ChangelogSpoils).Keys) } `
    -Body { param([string]$Form)

        Test-Changelog -Form $Form
    }
$checks['検査の上限'] = New-Check `
    -Groups @('スクリプト') `
    -LimitSeconds 3 `
    -Needs $noArtifact `
    -WithoutEditor `
    -Body { Test-CheckLimits }
$checks['E2Eの実行器の照合'] = New-Check `
    -Groups @('スクリプト') `
    -LimitSeconds 63 `
    -Needs $noArtifact `
    -WithoutEditor `
    -Forms {
        $defined = Get-Content $e2eStub -Raw -Encoding UTF8 | ConvertFrom-Json

        @($wholeForm) + @((Get-E2eExpectationForms -Defined $defined).Keys) +
            @((Get-FormsBeyondCases -Path $e2eStubForms).Keys)
    } `
    -Body { param([string]$Form)

        Test-E2eRunner -Cases $e2eStub -Form $Form
    }
$checks['検査の集計の照合'] = New-Check `
    -Groups @('スクリプト') `
    -LimitSeconds 5 `
    -Needs $noArtifact `
    -WithoutEditor `
    -FormsInOrder `
    -Forms { @(node scripts/checks-stub-run.mjs --list) } `
    -FormArgument '--forms' `
    -ResultsArgument '--results' `
    -Run @('node', 'scripts/checks-stub-run.mjs')
$checks['確認クライアントの照合'] = New-Check `
    -Groups @('スクリプト') `
    -LimitSeconds 32 `
    -Needs $noArtifact `
    -WithoutEditor `
    -Forms { @($wholeForm) + @((Get-CheckClientForms).Keys) } `
    -Body { param([string]$Form)

        Test-CheckClient -Form $Form
    }
$checks['MCPの確認クライアントの照合'] = New-Check `
    -Groups @('スクリプト') `
    -LimitSeconds 10 `
    -Needs $noArtifact `
    -WithoutEditor `
    -Forms { @($wholeForm) + @(Get-McpCheckClientForms) } `
    -Body { param([string]$Form)

        Test-McpCheckClient -Form $Form
    }
$checks['実機動作確認の実行器の照合'] = New-Check `
    -Groups @('スクリプト') `
    -LimitSeconds 37 `
    -Needs $noArtifact `
    -WithoutEditor `
    -Forms { @($wholeForm) + @((Get-LiveHostRunnerForms).Keys) } `
    -Body { param([string]$Form)

        Test-LiveHostRunner -Form $Form
    }
$checks['参照クライアントの実行器の照合'] = New-Check `
    -Groups @('スクリプト') `
    -LimitSeconds 46 `
    -Needs $noArtifact `
    -WithoutEditor `
    -Forms { @($wholeForm) + @((Get-LiveClientRunnerForms).Keys) } `
    -Body { param([string]$Form)

        Test-LiveClientRunner -Form $Form
    }
$checks['受入の実行器の照合'] = New-Check `
    -Groups @('スクリプト') `
    -LimitSeconds 120 `
    -Needs $noArtifact `
    -WithoutEditor `
    -Forms {
        $defined = Get-Content $acceptanceStub -Raw | ConvertFrom-Json

        @($wholeForm) + @((Get-AcceptanceExpectationForms -Defined $defined).Keys) +
            @((Get-FormsBeyondCases -Path $acceptanceStubForms).Keys)
    } `
    -Body { param([string]$Form)

        $temp = [System.IO.Path]::GetTempPath()
        Test-AcceptanceRunner -Cases $acceptanceStub `
            -Progress (Join-Path $temp $StubProgressStateName) `
            -Operations (Join-Path $temp $StubOperationLogName) `
            -Editors (Join-Path $temp $StubLaunchStateName) `
            -Form $Form
    }

$groupPaths = [ordered]@{
    'ドキュメント' = @('*.md')
    '定義' = @('catalog/*', 'src/SignatureDump/*', 'scripts/acceptance-stub-cases.json',
        'scripts/e2e-stub-cases.json', 'scripts/e2e-setups.mjs', 'scripts/e2e-setups.test.mjs',
        'scripts/e2e-rows.mjs', 'scripts/e2e-rows.test.mjs')
    'コード' = @('src/*', 'tests/*', 'skills/*')
    'スクリプト' = @('scripts/*')
    'ブリッジ配布' = @('src/Bridge/*', 'src/HostPlugin/*', 'src/SignatureDump/*',
        'scripts/package*', 'scripts/bridge-standalone.ps1', 'docs/package/*', 'skills/*',
        'catalog/observed/licenses/*')
}

$ungrouped = @('scripts/check-set.ps1')

