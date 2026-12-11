# pmx-editor-mcp

PMXエディタをMCP経由で操作可能にするプラグイン。

## 導入手順

1. 配布用のzipをダウンロードして展開する。

   リポジトリのページの右側にある「Releases」を開く。

   ![リポジトリのページのReleases](docs/images/github-repository-sidebar.png)

   リリースの「Assets」から `pmx-editor-mcp-<バージョン>.zip` をダウンロードし、任意の場所へ展開する。

   ![リリースのAssetsにあるzip](docs/images/github-release-assets.png)

2. AIエージェントに、展開したフォルダの `INSTALL.md` を読ませてインストールさせる。

## 更新手順

pmx-editor-mcp を登録したMCPクライアントのAIエージェントに、pmx-editor-mcp のアップデートを指示する。

## 開発環境

実体は2つのプロセスに分かれる。

| プロセス | 役割 |
|---|---|
| ホスト | エディタへ読み込ませるプラグイン。エディタのプロセス内に常駐して待ち受ける |
| ブリッジ | MCPクライアントからの要求を受け、ホストへ中継する外部プロセス |

置き場は次のとおり。

| 対象 | 置き場 |
|---|---|
| 製品の要求 | [docs/conventions/requirements.md](docs/conventions/requirements.md) |
| 規約 | [docs/conventions/](docs/conventions/) |
| 検査と生成が読むデータ | [catalog/](catalog/) |
| 変更履歴 | [CHANGELOG.md](CHANGELOG.md) |

### 必要なもの

| 項目 | 条件 |
|---|---|
| .NET SDK | 10 以上。net48 の参照アセンブリは `Microsoft.NETFramework.ReferenceAssemblies` で解決するので Developer Pack は要らない |
| Node.js | 22以上。検査の実行に用いる |
| PowerShell | `pwsh` 7.6以上。Windows標準の `powershell.exe` は別物で、スクリプトはこれでは動かない |
| Claude Code | 2.1.331 以上の `claude` コマンド。参照クライアントの実機動作確認が `claude -p` を `--effort` 付きで起動する |
| lychee | 文書のリンク検査に用いる。`winget install lycheeverse.lychee` |
| OS | Windows x64。表示言語は日本語 |
| PMXエディタ | 各自が導入したx64版の配布物で、0.2.7.3 以上(同梱の `PEPlugin.dll` は 0.0.8.9 以上)。操作の対象は導入フォルダ直下の x64 の `PmxEditor.exe` か `PmxEditor_*.exe` |
| セッション | ログオンした対話的なデスクトップ。実機に触る検査はエディタの画面を操作する |

### 構築手順

1. リポジトリを取得する。
2. PMXエディタ配布物を用意する。置き場所は任意でよい。
3. リポジトリ直下に `local.props` を作り、配布物の場所を定義する。Git管理外で、ホストのビルドは
   この定義が無いと明示エラーで止まる。ビルドの配置先も操作役スクリプトの起動先もここを読む。

   ```xml
   <Project>
     <PropertyGroup>
       <PmxEditorDir>C:\path\to\PmxEditor</PmxEditorDir>
     </PropertyGroup>
   </Project>
   ```

   定義は1つだけにし、条件付きにしない。操作役スクリプトはMSBuildの評価を再現せず拒否する。
4. ビルドが通ることを確認する。

   ```
   dotnet build PmxEditorMcp.sln
   ```

### 動かす

ホストをエディタの導入物へ配置する。配置先は起動中のエディタがロックしているので、動いている
エディタはこのスクリプトが先に閉じる。

```
pwsh -File scripts/deploy-host.ps1
```

ブリッジをMCPサーバーとして登録する。登録は一度だけで、以後エディタを起動し直しても登録し直さない。
パスは引用符で囲む。

```
pwsh -File scripts/publish-bridge.ps1 -Destination <発行先>
claude mcp add -s user pmx-editor-mcp -- "<発行先の PmxEditorMcp.Bridge.exe の絶対パス>"
```

登録の解除は `claude mcp remove pmx-editor-mcp`。

Claude Code のセッションの中では、ホストの配置とエディタの起動は `local.props` の導入先を
そのまま使わず、`%LOCALAPPDATA%\pmx-editor-mcp-dev-editors\<セッション>` へ複製した導入先で行う。最後に使ってから7日以上たち、そこからエディタが動いていない複製は、
次に複製を作るときに消す。

エディタの起動・終了、ホストの停止・開始、画面への操作は[操作役のスクリプト](scripts/host-control.ps1)が
行うので、画面を人手で操作する必要はない。受け付ける操作はそのスクリプトの冒頭が並べる。

## リポジトリ構成

| パス | 中身 |
|---|---|
| `src/HostPlugin/` | ホスト |
| `src/Bridge/` | ブリッジ |
| `skills/` | ブリッジがMCPの Skills 拡張で提供するスキル。ビルドでブリッジへ組み込む |
| `src/SignatureDump/` | SDKの公開APIを列挙し、台帳と機械可読の定義群をそれへ突き合わせる実行器。検査からだけ走らせる |
| `tests/` | xUnit。UIスレッドとエディタ実機に依存する部分は、実機に触る検査が担保する |
| `docs/` | 規約と仕様書 |
| `scripts/` | 検証の実行器と、それが使う補助。用途と使い方は各スクリプト冒頭のコメント |
| `PmxEditorMcp.sln` | ソリューション。リポジトリ直下のこの1本にすべてのプロジェクトを集約する |

この表は置き場の分類までを載せる。何があるかは `git ls-files` で分かる。

## 検証

変更を確定させる前に通す検査の走らせ方は[検証手順](docs/conventions/verification.md)が定める。

CI(GitHub Actions)が走らせるのは、[check-set.ps1](scripts/check-set.ps1) が `-WithoutEditor` の印を
付けた検査だけである。
