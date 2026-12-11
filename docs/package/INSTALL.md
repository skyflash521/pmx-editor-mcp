# pmx-editor-mcp インストール指示書

PMXエディタをMCP経由で操作できるようにする。

## 実行できるか

この手順では、Windows上でコマンドを実行し、次のすべてを行える必要がある。

- 実行中のプロセスの列挙・終了・起動
- レジストリの読み取り
- 名前付きパイプの列挙
- `%LOCALAPPDATA%` と、PMXエディタの導入フォルダの `_plugin\User` への書き込み

一つでも行えないときは、次のとおりにする。

- コマンドは実行できないが、ファイルには書き込めるとき: [導入する](#導入する)の各手順を行うスクリプトを
  配布物と同じ場所に作成し、エンドユーザーには実行だけを依頼する。スクリプトには、手順ごとの合否と、
  その判定に使った値をファイルへ出力させる。
- どちらもできないとき: この文書をエンドユーザーへ渡して導入を依頼し、結果を受け取る。

どちらの場合も、合否の判定と次に行う手順の決定はエージェントが行う。エンドユーザーの自己申告だけで、
確認を済ませたことにしない。

## はじめに決めること

次の3つを着手前に決める。そのためのエンドユーザーへの質問は、一度にまとめる。

| 決めること | 決め方 |
|---|---|
| PMXエディタの導入フォルダ | 起動中のエディタの実行ファイルがあるフォルダ。起動していなければ[エディタの実行ファイル](#エディタの実行ファイル)をディスクから探し、1件だけ見つかれば、それでよいかをエンドユーザーに確認する。0件か2件以上のとき、またはコマンドを実行できないときは、エンドユーザーに尋ねる |
| 登録先のMCPクライアント | 導入を行うエージェント自身が動いているクライアント。エンドユーザーが別のクライアントを指定したときは、それにする。登録先を特定できないときと、登録先に、コマンドで起動するMCPサーバーを登録できないときだけ、エンドユーザーに尋ねる |
| PMXエディタを終了してよいか | エンドユーザーに確認する。終了は[関連プロセスを終了する](#関連プロセスを終了する)で行う |

## 前提

| 項目 | 確認すること |
|---|---|
| x64 の Windows | OSが64ビットである |
| .NET Framework 4.8 以上 | レジストリ `HKLM\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full` の `Version` が `4.8` 以上である(文字列でなくバージョン番号として比較する) |
| PMXエディタ(x64版) 0.2.7.3 以上 | 導入フォルダ直下の[エディタの実行ファイル](#エディタの実行ファイル)が1つだけで、そのファイルバージョンが `0.2.7.3` 以上である。導入フォルダの `Lib\PEPlugin\PEPlugin.dll` のファイルバージョンが `0.0.8.9` 以上である(どちらも文字列でなくバージョン番号として比較する) |
| 書き込み権限 | `_plugin\User` が `C:\Program Files` の下にあるなら、管理者権限で実行する |

### エディタの実行ファイル

`PmxEditor.exe` か `PmxEditor_*.exe` のうち、x64 のもの(PEヘッダの `Machine` が `0x8664`)。

## 推奨

満たさなくても導入を続け、満たさないことをエンドユーザーに伝える。

| 項目 | 確認すること |
|---|---|
| Claude Code CLI 2.1.331 以上 | 登録先が Claude Code CLI のとき、`claude --version` の示すバージョンが `2.1.331` 以上である(文字列でなくバージョン番号として比較する) |

## 配置先

| 対象 | 配置先 |
|---|---|
| 配布物5点(`INSTALL.md`・`LICENSE.txt`・`PmxEditorMcp.Bridge.exe`・`PmxEditorMcp.dll`・`ThirdPartyNotices.txt`) | `%LOCALAPPDATA%\pmx-editor-mcp`。以下「導入先」と呼ぶ |
| ホスト | PMXエディタの導入フォルダの `_plugin\User\PmxEditorMcp.dll` |

導入先・`_plugin\User`・クライアントの設定ファイルのフォルダが無ければ、作成する。

## 導入する

次の順に行う。更新は[更新する](#更新する)から始める。

1. [関連プロセスを終了する](#関連プロセスを終了する)
2. [配布物を導入先へコピーする](#配布物を導入先へコピーする)
3. [ホストを配置する](#ホストを配置する)
4. [登録する](#登録する)
5. [エディタを起動する](#エディタを起動する)
6. [疎通を確認する](#疎通を確認する)

2 か 3 からやり直すときは、先に[関連プロセスを終了する](#関連プロセスを終了する)。4 の登録で起動した
Bridge がファイルを使用している。

## 関連プロセスを終了する

次の順に終了させる。

1. 登録済みのMCPクライアントを終了させる。登録があると、クライアントが Bridge を起動する。
   クライアントより先に Bridge を終了させると、再び起動されることがある。
2. 残っている `PmxEditorMcp.Bridge` のプロセスを終了させる。
3. [エディタを終了する](#エディタを終了する)。

クライアントを終了できないとき(そのクライアントの上でエージェントが動いているときを含む)は、
1 の代わりに、[登録する](#登録する)と同じ方法で登録を削除する。導入・更新では、続く手順の
[登録する](#登録する)で登録し直す。

確認: 次のプロセスがどれも残っていない。

- `PmxEditorMcp.Bridge`
- [対象のエディタ](#エディタを終了する)
- 1 で終了させたクライアント

残っているあいだは1秒おきに確認し直す。30秒たっても残っていれば、保存の確認が画面に出ていないかを
エンドユーザーに確認する。

## エディタを終了する

対象は、決めた導入フォルダの[エディタの実行ファイル](#エディタの実行ファイル)から起動したプロセスに限る。
別の導入フォルダのエディタも同じ名前で動くので、実行ファイルのパスを確認せずに終了させると、無関係な
エディタまで閉じてしまう。

PMXエディタには編集用とビュー用のウィンドウがあり、すべて閉じないとプロセスが終了しない。
`Process.CloseMainWindow` などでメインウィンドウだけを閉じると、プロセスは終了しないのに成功が返る。
戻り値で終了を判断しない。プラグインの終了処理が行われなくなるので、**強制終了もしない**。

対象のプロセスのトップレベルウィンドウを**すべて**列挙し、それぞれへ `WM_CLOSE` を送る。

終了したかどうかは、プロセスの一覧を取得し直して判定する。一度取得した一覧は、プロセスが終了しても
件数が減らない。

パスを文字列のまま比較しない。ジャンクション・シンボリックリンク・8.3形式の短い名前を経由すると、
同じファイルでも表記が変わる。ファイルを開いたハンドルから最終パスを取得して比較する。

```powershell
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

if (-not ("Win.Native" -as [type])) {
    Add-Type -Namespace Win -Name Native -UsingNamespace System.Text -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool PostMessage(
    IntPtr window, uint message, IntPtr wparam, IntPtr lparam);

[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
private static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr security,
    uint disposition, uint flags, IntPtr template);
[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
private static extern uint GetFinalPathNameByHandleW(IntPtr file, StringBuilder path, uint length,
    uint flags);
[DllImport("kernel32.dll", SetLastError = true)]
private static extern bool CloseHandle(IntPtr handle);

public static string FinalPath(string path) {
    IntPtr handle = CreateFileW(path, 0, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero);
    if (handle == new IntPtr(-1)) { return null; }
    try {
        StringBuilder buffer = new StringBuilder(32768);
        uint written = GetFinalPathNameByHandleW(handle, buffer, (uint)buffer.Capacity, 0);
        if (written == 0 || written >= buffer.Capacity) { return null; }
        return buffer.ToString();
    } finally { CloseHandle(handle); }
}
'@
}

# 決めた導入フォルダを設定する。
$editorDirectory = "C:\path\to\PmxEditor"

function Test-EditorExecutable {
    param([string]$Path)

    $name = [System.IO.Path]::GetFileName($Path)
    if ($name -notlike "PmxEditor.exe" -and $name -notlike "PmxEditor_*.exe") { return $false }

    $stream = [System.IO.File]::OpenRead($Path)
    try {
        $reader = New-Object System.IO.BinaryReader($stream)
        if ($stream.Length -lt 0x40) { return $false }
        $stream.Position = 0x3C
        $header = [long]$reader.ReadInt32()
        if ($header -lt 0 -or $header + 6 -gt $stream.Length) { return $false }
        $stream.Position = $header
        ($reader.ReadUInt32() -eq 0x00004550) -and ($reader.ReadUInt16() -eq 0x8664)
    } finally { $stream.Dispose() }
}

$executables = @(Get-ChildItem -LiteralPath $editorDirectory -File |
    Where-Object { Test-EditorExecutable -Path $_.FullName })
if ($executables.Count -ne 1) {
    throw "導入フォルダのエディタの実行ファイルを1つに特定できない: $editorDirectory"
}

$target = [Win.Native]::FinalPath($executables[0].FullName)
if ($null -eq $target) {
    throw "導入フォルダのエディタの実行ファイルを開けない: $editorDirectory"
}

function Get-TargetEditor {
    param([string]$FinalPath)

    @(Get-Process -Name PmxEditor, PmxEditor_* -ErrorAction Ignore | Where-Object {
        $actual = $null
        try { $actual = $_.Path } catch { }
        if ($null -eq $actual) { return $false }

        $resolved = [Win.Native]::FinalPath($actual)
        $null -ne $resolved -and [string]::Equals(
            $resolved, $FinalPath, [System.StringComparison]::OrdinalIgnoreCase)
    })
}

foreach ($editor in (Get-TargetEditor -FinalPath $target)) {
    $root = [System.Windows.Automation.AutomationElement]::RootElement
    $condition = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $editor.Id)
    foreach ($window in $root.FindAll(
        [System.Windows.Automation.TreeScope]::Children, $condition)) {
        [void][Win.Native]::PostMessage([IntPtr]$window.Current.NativeWindowHandle, 0x0010,
            [IntPtr]::Zero, [IntPtr]::Zero)
    }

    [void]$editor.WaitForExit(30000)
}
```

`WM_CLOSE` を送るのは1回だけにし、あとは終了を待つ。確認ダイアログの表示中に送り直すと、ダイアログが
キャンセルされて再び表示されるので、いつまでも終了しない。

待っても終了しなければ、送り直さずに画面を確認する。確認ダイアログが出ていたら、エージェントは
**操作せず**、エンドユーザーに対応を依頼する。保存するかどうかはエンドユーザーが決める。画面を確認
できないときも、エンドユーザーに依頼する。ダイアログが閉じてもプロセスが残っているなら、上のコードを
そのまま再実行する。

確認: `Get-TargetEditor -FinalPath $target` が0件を返す。

## 配布物を導入先へコピーする

展開したフォルダから導入先へ5点ともコピーし、コピーした全ファイルのブロック属性を解除する。
この5点のほかは上書きしない。

確認: 導入先に5点がそろっており、すべてのハッシュが展開したフォルダのファイルと一致する。ファイル
バージョンの一致では判断しない。バージョンを持つのは `.exe` と `.dll` だけで、コピーが途中で失敗して
いても一致することがある。

## ホストを配置する

導入先の `PmxEditorMcp.dll` を `_plugin\User` へコピーし、ブロック属性を解除する。

確認: `_plugin\User\PmxEditorMcp.dll` のハッシュが、導入先の `PmxEditorMcp.dll` と一致する。

## 登録する

登録先は、コマンドで起動するMCPサーバー(stdio)に対応したMCPクライアントとする。[推奨](#推奨)を
確認してから、次の内容を登録する。

| 項目 | 値 |
|---|---|
| サーバー名 | `pmx-editor-mcp` |
| コマンド | 導入先の `PmxEditorMcp.Bridge.exe` |
| 引数・環境変数 | 無し。空の値を書かず、項目ごと省く |

コマンドの値は、環境変数を展開した絶対パスにする。

設定ファイルを直接書き換えるときは、どのクライアントでも、バックアップを取り、ほかの項目を残す。

`pmx-editor-mcp` という名前の登録が既にあるときは、削除してから登録し直す。登録を上書きできない
クライアントがある。

| クライアント | 登録方法 |
|---|---|
| Claude Code CLI | MCPサーバーを登録するコマンド。**ユーザースコープ**で登録する |
| Codex CLI | MCPサーバーを登録するコマンド。`%USERPROFILE%\.codex\config.toml` に書き込まれる |
| Claude デスクトップ | `%APPDATA%\Claude\claude_desktop_config.json` の `mcpServers` に追加する。JSONとして読み書きし、BOM無しのUTF-8で保存する |
| そのほか | そのクライアントの登録方法 |

確認: クライアントが表示する登録内容で、名前とコマンドが上の値と一致する。

## エディタを起動する

PMXエディタを起動する。

確認: [待受](#待受)が1つある。0個なら2秒おきに数え直す。40秒たっても0個なら、エディタの画面に
ダイアログが出ていないかを確認し、出ていれば閉じてから数え直す(画面を確認できないときはエンドユーザーに
依頼する)。それでも0個なら[うまくいかないとき](#うまくいかないとき)へ、2つ以上なら
[エディタが複数のとき](#エディタが複数のとき)へ進む。

## 待受

ホストは、`\\.\pipe\pmx-editor-mcp-<エディタのプロセスID>` という名前のパイプで待ち受ける。
待受の数を調べるには、`\\.\pipe\` をディレクトリとして列挙し、この形式の名前だけを数える。大文字と
小文字を区別し、プロセスIDの部分は0で始まらない数字列とする。ディレクトリとして列挙できない環境では、
ファイルを列挙するAPIを使う。

## Bridge

Bridge のプロセスは、登録したMCPクライアントが起動する。同じクライアントを複数開けばその数だけ増え、
1つしか開いていなくても複数動くことがある。ツールの呼び出しを一度も受けていない Bridge はエディタへ接続
しないので、動いている Bridge の数と[待受](#待受)の数は一致しない。

対象のエディタは[待受](#待受)と `select_editor` で決まり、Bridge の数には左右されない。
`select_editor` で選んだ接続先は、その Bridge のプロセスだけに有効である。
[関連プロセスを終了する](#関連プロセスを終了する)ときは、見つかった `PmxEditorMcp.Bridge` のプロセスをすべて
終了させる。

## 疎通を確認する

登録したクライアントから `pmx-editor-mcp` の `ping` ツールを呼び出す。登録は、そのクライアントを
再起動すると有効になる。

| クライアント | 呼び出し方 |
|---|---|
| Claude Code CLI・Codex CLI | エージェントが、そのCLIを新しいプロセスで非対話モードで起動して呼び出す |
| Claude デスクトップ・そのほかの常駐するクライアント | エンドユーザーに依頼する。通知領域のアイコンからアプリを終了して起動し直し、`ping` を呼び出して、応答を知らせてもらう |

確認: 応答が `pong` を含み、`BRIDGE_` で始まらない。`BRIDGE_` で始まるときは、次のとおり対処する。

| コード | 対処 |
|---|---|
| `BRIDGE_NO_EDITOR` | 本文が「接続先に選んだPMXエディタ」で始まるなら[エディタが複数のとき](#エディタが複数のとき)、そうでなければ[エディタを起動する](#エディタを起動する)へ進む |
| `BRIDGE_NO_HOST` | [うまくいかないとき](#うまくいかないとき)へ進む |
| `BRIDGE_MULTIPLE_HOSTS` | [エディタが複数のとき](#エディタが複数のとき)へ進む |
| そのほかの `BRIDGE_` | [関連プロセスを終了する](#関連プロセスを終了する)から[疎通を確認する](#疎通を確認する)までを順にやり直す。同じコードが返るなら、そのコードと応答の本文をエンドユーザーに報告する |

## エディタが複数のとき

ほかのエディタは閉じない。`list_editors` を呼び出し、返ったプロセスIDとウィンドウのタイトルから対象の
エディタを特定して、そのプロセスIDを `select_editor` の `processId` に渡す。特定できないときは
エンドユーザーに確認する。`select_editor` は、`ping` を呼び出すのと同じクライアントのプロセスで、
`ping` より前に呼び出す。選んだエディタが終了しても、Bridge は
ほかのエディタへ接続しない。

確認: `select_editor` の応答が `BRIDGE_` で始まらず、続けて呼び出した `ping` の応答が
[疎通を確認する](#疎通を確認する)の条件を満たす。

## 更新する

取得元は、次の2つと、その応答に含まれる `github.com` のURLに限る。ほかのURLからは取得しない。

| 対象 | URL |
|---|---|
| リポジトリ | https://github.com/skyflash521/pmx-editor-mcp |
| 最新のリリースを返すAPI | https://api.github.com/repos/skyflash521/pmx-editor-mcp/releases/latest |

次の順に行う。

1. 最新のリリースを返すAPIを呼び出し、`tag_name` から先頭の `v` を除いた番号を、
   [導入済みのバージョン](#導入済みのバージョンを確認する)とバージョン番号として比較する。新しくなければ、
   導入済みのものが最新であることをエンドユーザーに伝えて終了する。
2. 同じ応答の `assets` から、名前が `pmx-editor-mcp-<番号>.zip` のものを選ぶ。その
   `browser_download_url` から、新しく作成した空のフォルダへダウンロードする。
3. ダウンロードしたzipのSHA-256が、そのアセットの `digest` の `sha256:` に続く値と一致することを
   確認する。一致しないときと `digest` が無いときは、展開せずにエンドユーザーに報告する。
4. 新しく作成した別の空のフォルダへ展開する。
5. 展開した `INSTALL.md` を開き、そこに書かれた「導入する」の手順に従う。この文書の手順は使わない。
   手順の中の「展開したフォルダ」は、4 のフォルダである。

確認: 展開した `INSTALL.md` の「疎通を確認する」の条件を満たし、
[導入済みのバージョン](#導入済みのバージョンを確認する)が 1 の番号と一致する。

## アンインストールする

1. [関連プロセスを終了する](#関連プロセスを終了する)
2. 登録を削除する。[登録する](#登録する)と同じ方法で行う。Claude デスクトップでは、`mcpServers` から
   `pmx-editor-mcp` の項目を削除する。
3. `_plugin\User\PmxEditorMcp.dll` と `%LOCALAPPDATA%\pmx-editor-mcp` を削除する。
4. クライアントを再起動する。登録を削除しただけでは、実行中のクライアントにツールが残る。

確認: `_plugin\User\PmxEditorMcp.dll` と `%LOCALAPPDATA%\pmx-editor-mcp` が無い。クライアントの登録の
一覧に `pmx-editor-mcp` が無く、再起動したクライアントに `pmx-editor-mcp` のツールが無い。

## うまくいかないとき

### 待受が0個、または待受があるのに `BRIDGE_NO_HOST` が返る

待受が0個のときは、エディタのプラグインメニュー「PMX Editor MCP」を開き、停止していれば開始を選ぶ。
メニューに項目が無ければ、`_plugin\User\PmxEditorMcp.dll` があるかを確認する。無ければ
[ホストを配置する](#ホストを配置する)からやり直し、あればブロック属性を解除してエディタを再起動する。

待受があるのに `BRIDGE_NO_HOST` が返るときは、`_plugin\User\PmxEditorMcp.dll` のハッシュが導入先の
`PmxEditorMcp.dll` と一致するかを確認する。一致しなければ[ホストを配置する](#ホストを配置する)から
やり直す。一致するなら[エディタを終了](#エディタを終了する)して、起動し直す。

### ツールが表示されない

クライアントに `pmx-editor-mcp` が登録されており、そのコマンドが導入先の `PmxEditorMcp.Bridge.exe` を
指しているかを確認する。登録が無いか、コマンドが違うなら[登録し直す](#登録する)。正しければ、
クライアントを完全に終了して起動し直す。

### ファイルを上書き・削除できない

[関連プロセスを終了する](#関連プロセスを終了する)。`_plugin\User` が `C:\Program Files` の下にあるなら、管理者権限で実行し
直す。

### 導入済みのバージョンを確認する

`%LOCALAPPDATA%\pmx-editor-mcp\PmxEditorMcp.Bridge.exe` のファイルバージョンを確認する。
