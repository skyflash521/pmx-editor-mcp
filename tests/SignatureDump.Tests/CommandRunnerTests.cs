using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using PmxEditorMcp.SignatureDump.Tests.Sample;
using Xunit;

namespace PmxEditorMcp.SignatureDump.Tests
{
    public sealed class CommandRunnerTests : IDisposable
    {
        // 凍結の対象になる能力の行を、実台帳からそのまま採る。凍結が前提にするのは分類と対象の欄、
        // それに分類が提供の能力の備考で、そのいずれかが違えば実物では止まる。
        private static readonly string[][] LedgerRows =
        {
            new[] { "CAP-069", "システム", "IPESystemConnector.FindRegisteredPluginsFromMenuText", "非対応", "" },
            new[] { "CAP-114", "PmxView", "IPXPmxViewConnector.BootupVmdView", "提供", "変形・モーション" },
            new[] { "CAP-269", "Cプラグイン連携", "IPXSystemControl.GetCPluginInfo", "非対応", "" },
            new[] { "CAP-304", "Cプラグイン連携", "IPXUIModel.SetAutoRelease", "非対応", "" },
            new[] { "CAP-339", "モデルデータ型", "IPXPmx", "提供", "モデル" },
            new[] { "CAP-390", "VMD/VMEビルダ", "IPEBuilder.CreateVmd", "提供", "変形・モーション" },
            new[] { "CAP-398", "VMD/VMEビルダ", "IPEBuilder.CreateVme", "提供", "変形・モーション" },
            new[] { "CAP-459", "プラグイン機構", "IPEPlugin / PEPluginClass / PEPluginOption / IPERunArgs / PECheckResult", "非対応", "" },
            new[] { "CAP-461", "ビルダ別経路", "PEStaticBuilder / IPEShortBuilder", "非対応", "" },
            new[] { "CAP-462", "プラグイン拡張点", "IPECheckerPlugin / IPEImportPlugin / IPEExportPlugin", "非対応", "" },
            new[] { "CAP-463", "PMDレガシー", "PEPlugin.Pmd.* のコネクタ・データ型と IPEBuilder のPMD/X系生成", "非対応", "" },
            new[] { "CAP-465", "Cプラグイン実装拡張点", "PXCPlugin.RegisterBase / IPXCPlugin / PXCPluginClass", "非対応", "" },
            new[] { "CAP-466", "SDX数値型", "PEPlugin.SDX.*(M・Q・V2・V3・V4)", "非対応", "" },
        };

        /// <summary>行ごとの備考。台帳の本文をそのまま使う。</summary>
        private static readonly Dictionary<string, string> LedgerRemarks =
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
            { "CAP-069", "session_find_pe_plugins が同じ検索を行う。contains の真偽は逆に渡し、menuText が空文字か null なら呼ばずに0件とする" },
            { "CAP-114", "非対応件数: 1。PMX+VMD版と引数なし版を対象。契約注記: PMDを引数に取る版はレガシーのため対象外" },
            { "CAP-269", "session_get_c_plugin_info が同じ項目を返す" },
            { "CAP-304", "引数のIPXCPlugin(実装拡張点・非対応)を取得経路から得られないため" },
            { "CAP-339", "非対応件数: 2。全公開メンバー(型単位)。契約注記: FromStream/ToStreamはファイルパス版で代替し対象外" },
            { "CAP-390", "非対応件数: 2。他のオーバーロードを提供。契約注記: PMDを引数に取る版はレガシーのため対象外" },
            { "CAP-398", "非対応件数: 1。契約注記: PMDを引数に取る版はレガシーのため対象外" },
            { "CAP-459", "プラグイン自身がホストに登録されるための実装専用API" },
            { "CAP-461", "IPXPmxBuilder等の提供経路と重複する短絡経路のため" },
            { "CAP-462", "プラグインDLL側の拡張点(MCPからの呼び出し対象ではない)" },
            { "CAP-463", "PMX系に同等機能。PMDファイル入出力はFormコネクタの能力として提供" },
            { "CAP-465", "Cプラグインを実装する側の基底クラス・エントリポイント(実装専用)" },
            { "CAP-466", "SlimDX数値型の橋渡し型。演算メンバーはモデル状態に作用せずクライアント側で完結する数値計算のため対象外。値の受け渡し方はこの台帳では定めない" },
            };

        /// <summary>題材のアセンブリが必ず持つシグネチャ。列挙が実際に走ったことを見分ける。</summary>
        private const string SampleSignature =
            "\"key\":\"PmxEditorMcp.SignatureDump.Tests.Sample.ISampleApi.GetCount()\"";

        /// <summary>先に置いた書き出し先が、失敗した実行で変わっていないことを見るための内容。</summary>
        private const string Existing = "{\"types\":[]}\n";

        private readonly string _root;

        public CommandRunnerTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "pmx-editor-mcp-command-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(_root, true);
            }
            catch (IOException)
            {
                // 取り除けなくてもテストの結果は変わらない。一時ディレクトリなので放置してよい。
            }
        }

        // 導入ディレクトリの形をまねた一時ディレクトリを作り、対象アセンブリの位置へこの
        // テストアセンブリ自身を置く。実物のSDKを持ち込まずに、入口から書き出しまでを通せる。
        private string CreateEditorDirectory()
        {
            string editorDirectory = Path.Combine(_root, "editor");
            string assemblyPath = SdkAssemblyLocator.GetAssemblyPath(editorDirectory);
            Directory.CreateDirectory(Path.GetDirectoryName(assemblyPath));
            if (!File.Exists(assemblyPath))
            {
                File.Copy(new Uri(typeof(ISampleApi).Assembly.CodeBase).LocalPath, assemblyPath);
            }

            return editorDirectory;
        }

        private static string FrozenPath([CallerFilePath] string here = null)
        {
            return Path.Combine(
                Path.GetDirectoryName(here), "..", "..", "catalog", "observed", "frozen-exclusions.json");
        }

        private string CreateLedger()
        {
            string path = Path.Combine(_root, "ledger.json");
            LedgerJsonBuilder builder = new LedgerJsonBuilder();
            foreach (string[] row in LedgerRows)
            {
                builder.Add(row[0], row[1], row[2], row[3], row[4], LedgerRemarks[row[0]]);
            }

            File.WriteAllText(path, builder.ToString());
            return path;
        }

        [Fact]
        public void MissingSubcommandEndsWithInvalidArguments()
        {
            StringWriter error = new StringWriter();

            int code = CommandRunner.Run(new string[0], new StringWriter(), error);

            Assert.Equal(ExitCodes.InvalidArguments, code);
            Assert.False(string.IsNullOrWhiteSpace(error.ToString()));
        }

        [Fact]
        public void SubcommandNamesAreACallerContract()
        {
            Assert.Equal("signatures", CommandRunner.SignaturesCommand);
            Assert.Equal("excluded-baseline", CommandRunner.ExcludedBaselineCommand);
            Assert.Equal("excluded-signatures", CommandRunner.ExcludedSignaturesCommand);
            Assert.Equal("excluded", CommandRunner.ExcludedCommand);
            Assert.Equal("ledger-coverage", CommandRunner.LedgerCoverageCommand);
            Assert.Equal("property-names", CommandRunner.PropertyNamesCommand);
            Assert.Equal("type-roles", CommandRunner.TypeRolesCommand);
            Assert.Equal("common-assignments", CommandRunner.CommonAssignmentsCommand);
            Assert.Equal("value-shapes", CommandRunner.ValueShapesCommand);
            Assert.Equal("dangerous-operations", CommandRunner.DangerousOperationsCommand);
            Assert.Equal("tool-map", CommandRunner.ToolMapCommand);
            Assert.Equal("tool-schemas", CommandRunner.ToolSchemasCommand);
            Assert.Equal("tool-descriptions", CommandRunner.ToolDescriptionsCommand);
            Assert.Equal("sample-values", CommandRunner.SampleValuesCommand);
            Assert.Equal("schema-correspondence", CommandRunner.SchemaCorrespondenceCommand);
            Assert.Equal("tool-mapping", CommandRunner.ToolMappingCommand);
        }

        [Fact]
        public void CoverageSubcommandRunsLedgerAndCanonicalCollation()
        {
            string ledgerPath = Path.Combine(_root, "ledger.json");
            File.WriteAllText(
                ledgerPath,
                new LedgerJsonBuilder().ToString());
            string excludedPath = Path.Combine(_root, "excluded-signatures.json");
            File.WriteAllText(excludedPath, "{\"signatures\":[]}");
            string outOfScopePath = Path.Combine(_root, "out-of-scope.json");
            File.WriteAllText(outOfScopePath, "{\"types\":[],\"signatures\":[]}");

            int code = CommandRunner.Run(
                new[]
                {
                    CommandRunner.LedgerCoverageCommand,
                    CreateEditorDirectory(),
                    ledgerPath,
                    excludedPath,
                    outOfScopePath,
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.Unresolved, code);

            int missingCode = CommandRunner.Run(
                new[]
                {
                    CommandRunner.LedgerCoverageCommand,
                    Path.Combine(_root, "none"),
                    ledgerPath,
                    excludedPath,
                    outOfScopePath,
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.InputUnavailable, missingCode);
        }

        [Fact]
        public void PropertyNamesSubcommandRunsTheCollation()
        {
            string ledgerPath = Path.Combine(_root, "names-ledger.md");
            File.WriteAllText(
                ledgerPath,
                new LedgerJsonBuilder()
                    .Add("CAP-001", "標本", "* のまとめ", "非対応", string.Empty, string.Empty)
                    .ToString());
            string excludedPath = Path.Combine(_root, "names-excluded.json");
            File.WriteAllText(excludedPath, "{\"signatures\":[]}");
            string namesPath = Path.Combine(_root, "property-names.json");
            File.WriteAllText(namesPath, "{\"propertyNames\":[]}");
            string editorDirectory = CreateEditorDirectory();
            File.WriteAllText(
                SdkAssemblyLocator.GetDocumentPath(editorDirectory), "<doc><members /></doc>");

            int code = CommandRunner.Run(
                new[]
                {
                    CommandRunner.PropertyNamesCommand,
                    editorDirectory,
                    ledgerPath,
                    excludedPath,
                    namesPath,
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.Unresolved, code);

            int missingCode = CommandRunner.Run(
                new[]
                {
                    CommandRunner.PropertyNamesCommand,
                    Path.Combine(_root, "none"),
                    ledgerPath,
                    excludedPath,
                    namesPath,
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.InputUnavailable, missingCode);
        }

        [Fact]
        public void TypeRolesSubcommandRunsTheCollation()
        {
            string ledgerPath = Path.Combine(_root, "roles-ledger.md");
            File.WriteAllText(
                ledgerPath,
                new LedgerJsonBuilder().ToString());
            string excludedPath = Path.Combine(_root, "roles-excluded.json");
            File.WriteAllText(excludedPath, "{\"signatures\":[]}");
            string rolesPath = Path.Combine(_root, "type-roles.json");
            File.WriteAllText(rolesPath, "{\"types\":[],\"issuances\":[],\"collections\":[]}");
            string editorDirectory = CreateEditorDirectory();

            int code = CommandRunner.Run(
                new[]
                {
                    CommandRunner.TypeRolesCommand,
                    editorDirectory,
                    ledgerPath,
                    excludedPath,
                    rolesPath,
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.Unresolved, code);

            int missingCode = CommandRunner.Run(
                new[]
                {
                    CommandRunner.TypeRolesCommand,
                    Path.Combine(_root, "none"),
                    ledgerPath,
                    excludedPath,
                    rolesPath,
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.InputUnavailable, missingCode);
        }

        [Fact]
        public void CommonAssignmentsSubcommandRunsTheCollation()
        {
            string ledgerPath = Path.Combine(_root, "assign-ledger.md");
            File.WriteAllText(
                ledgerPath,
                new LedgerJsonBuilder().ToString());
            string excludedPath = Path.Combine(_root, "assign-excluded.json");
            File.WriteAllText(excludedPath, "{\"signatures\":[]}");
            string rolesPath = Path.Combine(_root, "assign-roles.json");
            File.WriteAllText(rolesPath, "{\"types\":[],\"issuances\":[],\"collections\":[]}");
            string assignmentsPath = Path.Combine(_root, "assignments.json");
            File.WriteAllText(
                assignmentsPath,
                "{\"assignments\":[{\"signatureKey\":\"N.A.Absent()\""
                    + ",\"assignment\":\"tool\",\"target\":\"t\""
                    + ",\"basis\":\"根拠。\"}]}");
            string editorDirectory = CreateEditorDirectory();

            int code = CommandRunner.Run(
                new[]
                {
                    CommandRunner.CommonAssignmentsCommand,
                    editorDirectory,
                    ledgerPath,
                    excludedPath,
                    rolesPath,
                    assignmentsPath,
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.Unresolved, code);

            int missingCode = CommandRunner.Run(
                new[]
                {
                    CommandRunner.CommonAssignmentsCommand,
                    Path.Combine(_root, "none"),
                    ledgerPath,
                    excludedPath,
                    rolesPath,
                    assignmentsPath,
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.InputUnavailable, missingCode);
        }

        [Fact]
        public void ValueShapesSubcommandRunsTheCollation()
        {
            string ledgerPath = Path.Combine(_root, "shapes-ledger.md");
            File.WriteAllText(
                ledgerPath,
                new LedgerJsonBuilder().ToString());
            string excludedPath = Path.Combine(_root, "shapes-excluded.json");
            File.WriteAllText(excludedPath, "{\"signatures\":[]}");
            string documentPath = Path.Combine(_root, "shapes-contract.json");
            File.WriteAllText(
                documentPath,
                new CommonContractJsonBuilder().AddType("System.Int32", "number").ToString());
            string editorDirectory = CreateEditorDirectory();

            int code = CommandRunner.Run(
                new[]
                {
                    CommandRunner.ValueShapesCommand,
                    editorDirectory,
                    ledgerPath,
                    excludedPath,
                    documentPath,
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.Unresolved, code);

            int missingCode = CommandRunner.Run(
                new[]
                {
                    CommandRunner.ValueShapesCommand,
                    Path.Combine(_root, "none"),
                    ledgerPath,
                    excludedPath,
                    documentPath,
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.InputUnavailable, missingCode);
        }

        [Fact]
        public void DangerousOperationsSubcommandRunsTheCollation()
        {
            string ledgerPath = Path.Combine(_root, "danger-ledger.md");
            File.WriteAllText(
                ledgerPath,
                new LedgerJsonBuilder()
                    .Add(
                        "CAP-001",
                        "標本",
                        "N.Absent",
                        "提供",
                        "モデル",
                        "危険操作(エディタ終了)。該当は Close()。")
                    .ToString());
            string excludedPath = Path.Combine(_root, "danger-excluded.json");
            File.WriteAllText(excludedPath, "{\"signatures\":[]}");
            string editorDirectory = CreateEditorDirectory();

            int code = CommandRunner.Run(
                new[]
                {
                    CommandRunner.DangerousOperationsCommand,
                    editorDirectory,
                    ledgerPath,
                    excludedPath,
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.Unresolved, code);

            int missingCode = CommandRunner.Run(
                new[]
                {
                    CommandRunner.DangerousOperationsCommand,
                    Path.Combine(_root, "none"),
                    ledgerPath,
                    excludedPath,
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.InputUnavailable, missingCode);
        }

        [Fact]
        public void ToolMapSubcommandRunsTheCollation()
        {
            string ledgerPath = Path.Combine(_root, "map-ledger.md");
            File.WriteAllText(
                ledgerPath,
                new LedgerJsonBuilder().Add("CAP-001", "N.Absent").ToString());
            string excludedPath = Path.Combine(_root, "map-excluded.json");
            File.WriteAllText(excludedPath, "{\"signatures\":[]}");
            string rolesPath = Path.Combine(_root, "map-roles.json");
            File.WriteAllText(
                rolesPath, "{\"types\":[],\"issuances\":[],\"collections\":[]}");
            string assignmentsPath = Path.Combine(_root, "map-assignments.json");
            File.WriteAllText(assignmentsPath, "{\"assignments\":[]}");
            string mapPath = Path.Combine(_root, "map-rows.json");
            File.WriteAllText(
                mapPath,
                "{\"rows\":[{\"signatureKey\":\"N.A.Absent()\""
                    + ",\"editKind\":\"read\""
                    + ",\"basis\":\"題材の根拠。\""
                    + ",\"eventType\":\"view.click\"}]}");
            string editorDirectory = CreateEditorDirectory();

            int code = CommandRunner.Run(
                new[]
                {
                    CommandRunner.ToolMapCommand,
                    editorDirectory,
                    ledgerPath,
                    excludedPath,
                    rolesPath,
                    assignmentsPath,
                    mapPath,
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.Unresolved, code);

            int missingCode = CommandRunner.Run(
                new[]
                {
                    CommandRunner.ToolMapCommand,
                    Path.Combine(_root, "none"),
                    ledgerPath,
                    excludedPath,
                    rolesPath,
                    assignmentsPath,
                    mapPath,
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.InputUnavailable, missingCode);
        }

        [Fact]
        public void ToolSchemasSubcommandRunsTheCollation()
        {
            string contractPath = Path.Combine(_root, "schemas-contract.json");
            File.WriteAllText(
                contractPath,
                new CommonContractJsonBuilder()
                    .AddSpelling("number", 11)
                    .AddComposedTool("session_release_handle", false, "解放する")
                    .AddComposedTool("view_poll_events", true, "取り出す")
                    .ToString());
            string mapPath = Path.Combine(_root, "schemas-map.json");
            File.WriteAllText(mapPath, "{\"rows\":[]}");
            string schemasPath = Path.Combine(_root, "schemas-tools.json");
            File.WriteAllText(
                schemasPath,
                "{\"tools\":[{\"tool\":\"view_poll_events\""
                    + ",\"branches\":[{\"branch\":\"only\",\"inputs\":[]}]"
                    + ",\"output\":{\"origin\":\"hostOutput\",\"shape\":\"number\"}}]}");

            int code = CommandRunner.Run(
                new[]
                {
                    CommandRunner.ToolSchemasCommand,
                    contractPath,
                    mapPath,
                    schemasPath,
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.Unresolved, code);

            int missingCode = CommandRunner.Run(
                new[]
                {
                    CommandRunner.ToolSchemasCommand,
                    Path.Combine(_root, "none.json"),
                    mapPath,
                    schemasPath,
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.InputUnavailable, missingCode);
        }

        [Fact]
        public void SampleValuesSubcommandRunsTheCollation()
        {
            int code = CommandRunner.Run(
                new[]
                {
                    CommandRunner.SampleValuesCommand,
                    Path.Combine(_root, "no-editor"),
                    Path.Combine(_root, "contract.md"),
                    Path.Combine(_root, "samples.json"),
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.InputUnavailable, code);

            int argumentCode = CommandRunner.Run(
                new[] { CommandRunner.SampleValuesCommand },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.InvalidArguments, argumentCode);
        }

        [Fact]
        public void ToolDescriptionsSubcommandRunsTheCollation()
        {
            int code = CommandRunner.Run(
                new[]
                {
                    CommandRunner.ToolDescriptionsCommand,
                    Path.Combine(_root, "no-editor"),
                    Path.Combine(_root, "ledger.json"),
                    Path.Combine(_root, "contract.md"),
                    Path.Combine(_root, "roles.json"),
                    Path.Combine(_root, "names.json"),
                    Path.Combine(_root, "assignments.json"),
                    Path.Combine(_root, "map.json"),
                    Path.Combine(_root, "schemas.json"),
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.InputUnavailable, code);

            int argumentCode = CommandRunner.Run(
                new[] { CommandRunner.ToolDescriptionsCommand },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.InvalidArguments, argumentCode);
        }

        [Fact]
        public void HostSourcesSubcommandStopsAtTheFirstSourceThatFails()
        {
            string structure = Path.Combine(_root, "ui-structure.json");
            File.WriteAllText(structure, "{}");
            string written = Path.Combine(_root, "ui.g.cs");
            StringWriter error = new StringWriter();

            int code = CommandRunner.Run(
                new[]
                {
                    CommandRunner.HostSourcesCommand,
                    Path.Combine(_root, "no-editor"),
                    Path.Combine(_root, "map.json"),
                    Path.Combine(_root, "ledger.json"),
                    Path.Combine(_root, "roles.json"),
                    Path.Combine(_root, "assignments.json"),
                    Path.Combine(_root, "schemas.json"),
                    Path.Combine(_root, "contract.md"),
                    structure,
                    Path.Combine(_root, "relay.g.cs"),
                    Path.Combine(_root, "tools.g.cs"),
                    written,
                },
                new StringWriter(),
                error);

            Assert.Equal(ExitCodes.InputUnavailable, code);
            Assert.Single(
                error.ToString().Split(new[] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries),
                line => line.StartsWith("対象のアセンブリが無い", StringComparison.Ordinal));
            Assert.False(File.Exists(written));

            int argumentCode = CommandRunner.Run(
                new[] { CommandRunner.HostSourcesCommand },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.InvalidArguments, argumentCode);
        }

        [Fact]
        public void ToolMappingSubcommandRunsTheCollation()
        {
            int code = CommandRunner.Run(
                new[]
                {
                    CommandRunner.ToolMappingCommand,
                    Path.Combine(_root, "no-editor"),
                    Path.Combine(_root, "ledger.json"),
                    Path.Combine(_root, "contract.md"),
                    Path.Combine(_root, "roles.json"),
                    Path.Combine(_root, "assignments.json"),
                    Path.Combine(_root, "map.json"),
                    Path.Combine(_root, "schemas.json"),
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.InputUnavailable, code);

            int argumentCode = CommandRunner.Run(
                new[] { CommandRunner.ToolMappingCommand },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.InvalidArguments, argumentCode);
        }

        [Fact]
        public void SchemaCorrespondenceSubcommandRunsTheCollation()
        {
            int code = CommandRunner.Run(
                new[]
                {
                    CommandRunner.SchemaCorrespondenceCommand,
                    Path.Combine(_root, "no-editor"),
                    Path.Combine(_root, "ledger.json"),
                    Path.Combine(_root, "roles.json"),
                    Path.Combine(_root, "assignments.json"),
                    Path.Combine(_root, "map.json"),
                    Path.Combine(_root, "schemas.json"),
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.InputUnavailable, code);

            int argumentCode = CommandRunner.Run(
                new[] { CommandRunner.SchemaCorrespondenceCommand },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.InvalidArguments, argumentCode);
        }

        [Fact]
        public void ExcludedSignaturesSubcommandRunsTheWrite()
        {
            string baselinePath = Path.Combine(_root, "excluded-baseline.json");
            File.WriteAllText(
                baselinePath,
                "{\"capabilities\":[{\"capabilityId\":\"CAP-1\",\"signatures\":[\"T.Removed()\"]}]}");
            string outputPath = Path.Combine(_root, "excluded-signatures.json");

            int code = CommandRunner.Run(
                new[] { CommandRunner.ExcludedSignaturesCommand, CreateEditorDirectory(), baselinePath, outputPath },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.Unresolved, code);

            int missingCode = CommandRunner.Run(
                new[]
                {
                    CommandRunner.ExcludedSignaturesCommand,
                    Path.Combine(_root, "none"),
                    baselinePath,
                    outputPath,
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.InputUnavailable, missingCode);
        }

        [Fact]
        public void ExcludedSubcommandDoesNotWriteTheListWhenTheBaselineCannotBeWritten()
        {
            string ledgerPath = Path.Combine(_root, "no-ledger.json");
            string frozenPath = Path.Combine(_root, "frozen.json");
            File.WriteAllText(frozenPath, "{\"capabilities\":[]}");
            string baselinePath = Path.Combine(_root, "excluded-baseline.json");
            File.WriteAllText(
                baselinePath,
                "{\"capabilities\":[{\"capabilityId\":\"CAP-1\",\"signatures\":["
                    + "\"PmxEditorMcp.SignatureDump.Tests.Sample.ISampleApi.GetCount()\"]}]}");
            string excludedPath = Path.Combine(_root, "excluded-signatures.json");
            File.WriteAllText(excludedPath, Existing);
            string editorDirectory = CreateEditorDirectory();

            int code = CommandRunner.Run(
                new[]
                {
                    CommandRunner.ExcludedCommand,
                    editorDirectory,
                    ledgerPath,
                    frozenPath,
                    baselinePath,
                    excludedPath,
                },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.InputUnavailable, code);
            Assert.Equal(Existing, File.ReadAllText(excludedPath));

            int argumentCode = CommandRunner.Run(
                new[] { CommandRunner.ExcludedCommand, Path.Combine(_root, "none"), ledgerPath, frozenPath, baselinePath },
                new StringWriter(),
                new StringWriter());

            Assert.Equal(ExitCodes.InvalidArguments, argumentCode);
        }

        [Fact]
        public void UsageShowsEverySubcommandAndItsArguments()
        {
            StringWriter error = new StringWriter();

            CommandRunner.Run(new string[0], new StringWriter(), error);
            string usage = error.ToString();

            Assert.Contains(
                CommandRunner.SignaturesCommand + " <PMXエディタ導入ディレクトリ> <書き出し先パス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.ExcludedBaselineCommand
                    + " <PMXエディタ導入ディレクトリ> <能力台帳のパス> <凍結した除外の組の正本のパス>"
                    + " <書き出し先パス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.ExcludedSignaturesCommand
                    + " <PMXエディタ導入ディレクトリ> <ベースライン正本のパス> <書き出し先パス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.ExcludedCommand
                    + " <PMXエディタ導入ディレクトリ> <能力台帳のパス> <凍結した除外の組の正本のパス>"
                    + " <ベースラインの書き出し先パス> <除外一覧の書き出し先パス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.LedgerCoverageCommand
                    + " <PMXエディタ導入ディレクトリ> <能力台帳のパス> <除外一覧のパス>"
                    + " <対象外一覧のパス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.PropertyNamesCommand
                    + " <PMXエディタ導入ディレクトリ> <能力台帳のパス> <除外一覧のパス>"
                    + " <日本語名の正本のパス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.TypeRolesCommand
                    + " <PMXエディタ導入ディレクトリ> <能力台帳のパス> <除外一覧のパス>"
                    + " <型役割表の正本のパス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.CommonAssignmentsCommand
                    + " <PMXエディタ導入ディレクトリ> <能力台帳のパス> <除外一覧のパス>"
                    + " <型役割表の正本のパス> <共通契約割当の正本のパス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.ValueShapesCommand
                    + " <PMXエディタ導入ディレクトリ> <能力台帳のパス> <除外一覧のパス>"
                    + " <共通契約の正本のパス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.DangerousOperationsCommand
                    + " <PMXエディタ導入ディレクトリ> <能力台帳のパス> <除外一覧のパス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.ToolMapCommand
                    + " <PMXエディタ導入ディレクトリ> <能力台帳のパス> <除外一覧のパス>"
                    + " <型役割表の正本のパス> <共通契約割当の正本のパス> <能力対応表の正本のパス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.MapCoverageCommand
                    + " <PMXエディタ導入ディレクトリ> <能力台帳のパス> <除外一覧のパス>"
                    + " <型役割表の正本のパス> <能力対応表の正本のパス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.ToolSchemasCommand
                    + " <共通契約の正本のパス> <能力対応表の正本のパス> <スキーマ正本のパス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.ToolDescriptionsCommand
                    + " <PMXエディタ導入ディレクトリ> <能力台帳のパス> <共通契約の正本のパス>"
                    + " <型役割表の正本のパス> <日本語名の正本のパス>"
                    + " <共通契約割当の正本のパス> <能力対応表の正本のパス>"
                    + " <スキーマ正本のパス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.DiscoveryCommand
                    + " <PMXエディタ導入ディレクトリ> <能力台帳のパス> <共通契約の正本のパス>"
                    + " <型役割表の正本のパス> <日本語名の正本のパス> <共通契約割当の正本のパス>"
                    + " <能力対応表の正本のパス> <用途の作業の正本のパス> <スキーマ正本のパス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.SampleValuesCommand
                    + " <PMXエディタ導入ディレクトリ> <共通契約の正本のパス>"
                    + " <サンプル値の正本のパス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.SchemaCorrespondenceCommand
                    + " <PMXエディタ導入ディレクトリ> <能力台帳のパス> <型役割表の正本のパス>"
                    + " <共通契約割当の正本のパス> <能力対応表の正本のパス>"
                    + " <スキーマ正本のパス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.ToolMappingCommand
                    + " <PMXエディタ導入ディレクトリ> <能力台帳のパス> <共通契約の正本のパス>"
                        + " <型役割表の正本のパス> <共通契約割当の正本のパス>"
                        + " <能力対応表の正本のパス> <スキーマ正本のパス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.HostSourcesCommand
                    + " <PMXエディタ導入ディレクトリ> <能力対応表の正本のパス> <能力台帳のパス>"
                    + " <型役割表の正本のパス> <共通契約割当の正本のパス> <スキーマ正本のパス>"
                    + " <共通契約の正本のパス> <画面の構造の台帳のパス>"
                    + " <中継の書き出し先パス> <結び付きの書き出し先パス> <画面の構造の書き出し先パス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.ToolBindingsCommand
                    + " <PMXエディタ導入ディレクトリ> <能力台帳のパス> <型役割表の正本のパス>"
                    + " <共通契約割当の正本のパス> <能力対応表の正本のパス> <スキーマ正本のパス>"
                    + " <共通契約の正本のパス> <書き出し先パス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.ToolDefinitionsCommand
                    + " <PMXエディタ導入ディレクトリ> <能力台帳のパス> <共通契約の正本のパス>"
                    + " <型役割表の正本のパス> <日本語名の正本のパス>"
                    + " <共通契約割当の正本のパス> <能力対応表の正本のパス>"
                    + " <スキーマ正本のパス> <書き出し先パス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.E2eCasesCommand
                    + " <PMXエディタ導入ディレクトリ> <能力台帳のパス> <共通契約の正本のパス>"
                    + " <型役割表の正本のパス> <日本語名の正本のパス>"
                    + " <共通契約割当の正本のパス> <能力対応表の正本のパス>"
                    + " <スキーマ正本のパス> <サンプル値の正本のパス> <書き出し先パス>",
                usage,
                StringComparison.Ordinal);
            Assert.Contains(
                CommandRunner.ReflectionFreeCommand
                    + " <PMXエディタ導入ディレクトリ> <検査するアセンブリのパス>",
                usage,
                StringComparison.Ordinal);
        }

        [Fact]
        public void ExitCodeValuesAreACallerContract()
        {
            Assert.Equal(0, ExitCodes.Success);
            Assert.Equal(2, ExitCodes.InvalidArguments);
            Assert.Equal(3, ExitCodes.InputUnavailable);
            Assert.Equal(4, ExitCodes.WriteFailed);
            Assert.Equal(5, ExitCodes.Unresolved);
        }

        [Fact]
        public void UnknownSubcommandEndsWithInvalidArguments()
        {
            // 後ろの引数は列挙として正しい形にする。
            string outputPath = Path.Combine(_root, "signatures.json");
            File.WriteAllText(outputPath, Existing);
            StringWriter error = new StringWriter();

            int code = CommandRunner.Run(
                new[] { "signature", CreateEditorDirectory(), outputPath }, new StringWriter(), error);

            Assert.Equal(ExitCodes.InvalidArguments, code);
            Assert.Contains("signature", error.ToString(), StringComparison.Ordinal);
            Assert.Equal(Existing, File.ReadAllText(outputPath));

            // 凍結として正しい形の後ろの引数でも同じ。名前を見ない作りを、どちらの引数の数でも弾く。
            StringWriter longerError = new StringWriter();

            int longer = CommandRunner.Run(
                new[] { "baseline", CreateEditorDirectory(), CreateLedger(), outputPath },
                new StringWriter(),
                longerError);

            Assert.Equal(ExitCodes.InvalidArguments, longer);
            Assert.Contains("baseline", longerError.ToString(), StringComparison.Ordinal);
            Assert.Equal(Existing, File.ReadAllText(outputPath));
        }

        [Fact]
        public void SignaturesSubcommandRunsEnumeration()
        {
            string outputPath = Path.Combine(_root, "signatures.json");
            StringWriter output = new StringWriter();
            StringWriter error = new StringWriter();

            int code = CommandRunner.Run(
                new[] { CommandRunner.SignaturesCommand, CreateEditorDirectory(), outputPath },
                output,
                error);

            Assert.Equal(ExitCodes.Success, code);
            Assert.Contains(SampleSignature, File.ReadAllText(outputPath), StringComparison.Ordinal);

            // 報告先をそのまま渡さないと、実行の要約や理由が呼び出し元へ届かない。
            Assert.False(string.IsNullOrWhiteSpace(output.ToString()));
            Assert.Equal(string.Empty, error.ToString());

            StringWriter failedError = new StringWriter();

            int failed = CommandRunner.Run(
                new[] { CommandRunner.SignaturesCommand, Path.Combine(_root, "none"), outputPath },
                new StringWriter(),
                failedError);

            Assert.Equal(ExitCodes.InputUnavailable, failed);
            Assert.False(string.IsNullOrWhiteSpace(failedError.ToString()));
        }

        [Fact]
        public void AnUnexpectedExceptionEndsWithUnresolvedAndWritesItsStackTrace()
        {
            string before = Path.Combine(_root, "before.json");
            string after = Path.Combine(_root, "after.json");
            File.WriteAllText(
                before,
                "{ \"rows\": [{ \"signatureKey\": \"T.M()\", \"editKind\": \"read\", \"basis\": \"根拠。\" }] }");
            File.WriteAllText(
                after,
                "{ \"rows\": [{ \"signatureKey\": \"T.M()\", \"editKind\": \"read\", \"basis\": \"別の根拠。\" }] }");
            StringWriter error = new StringWriter();

            int code = CommandRunner.Run(
                new[] { CommandRunner.ChangedRowsCommand, before, after },
                new RefusingWriter(),
                error);

            Assert.Equal(ExitCodes.Unresolved, code);
            Assert.Contains(RefusingWriter.Refusal, error.ToString(), StringComparison.Ordinal);
            Assert.Contains(nameof(RefusingWriter), error.ToString(), StringComparison.Ordinal);
        }

        private sealed class RefusingWriter : TextWriter
        {
            public const string Refusal = "書き出し先が受け付けない。";

            public override Encoding Encoding => Encoding.UTF8;

            public override void Write(char value)
            {
                throw new InvalidOperationException(Refusal);
            }
        }

        [Fact]
        public void ExcludedBaselineSubcommandRunsTheFreeze()
        {
            // 題材のアセンブリには台帳が指す先が無いので、突き合わせで止まるところまでを見る。
            string outputPath = Path.Combine(_root, "excluded-baseline.json");
            StringWriter error = new StringWriter();

            int code = CommandRunner.Run(
                new[] { CommandRunner.ExcludedBaselineCommand, CreateEditorDirectory(), CreateLedger(), FrozenPath(), outputPath },
                new StringWriter(),
                error);

            Assert.Equal(ExitCodes.Unresolved, code);
            Assert.Contains("指す先が無い", error.ToString(), StringComparison.Ordinal);

            // 入力を変えると結果も変わる。振り分けずに決まった終了コードを返す作りでは、
            // 導入ディレクトリを変えても同じ結果になってしまう。
            string missing = Path.Combine(_root, "none");
            StringWriter missingError = new StringWriter();

            int missingCode = CommandRunner.Run(
                new[] { CommandRunner.ExcludedBaselineCommand, missing, CreateLedger(), FrozenPath(), outputPath },
                new StringWriter(),
                missingError);

            Assert.Equal(ExitCodes.InputUnavailable, missingCode);
            Assert.Contains(missing, missingError.ToString(), StringComparison.Ordinal);
        }

        [Fact]
        public void ExecutableEntryPointRunsEnumeration()
        {
            string outputPath = Path.Combine(_root, "from-main.json");

            Launched ran = Launch(CommandRunner.SignaturesCommand, CreateEditorDirectory(), outputPath);

            Assert.Equal(ExitCodes.Success, ran.Code);
            Assert.Contains("書き出した: " + outputPath, ran.Output, StringComparison.Ordinal);
            Assert.Contains(SampleSignature, File.ReadAllText(outputPath), StringComparison.Ordinal);
        }

        [Fact]
        public void ExecutableEntryPointRunsTheFreeze()
        {
            Launched ran = Launch(
                CommandRunner.ExcludedBaselineCommand,
                CreateEditorDirectory(),
                CreateLedger(),
                FrozenPath(),
                Path.Combine(_root, "from-main-baseline.json"));

            Assert.Equal(ExitCodes.Unresolved, ran.Code);
            Assert.Contains("指す先が無い", ran.Error, StringComparison.Ordinal);
        }

        private static Launched Launch(params string[] args)
        {
            ProcessStartInfo start = new ProcessStartInfo(Executable())
            {
                Arguments = string.Join(" ", args.Select(Quoted)),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = new UTF8Encoding(false),
                StandardErrorEncoding = new UTF8Encoding(false),
            };
            using (Process process = Process.Start(start))
            {
                Task<string> error = process.StandardError.ReadToEndAsync();
                string output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();

                return new Launched(process.ExitCode, output, error.Result);
            }
        }

        private static string Executable([CallerFilePath] string here = null)
        {
            string configuration = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory).Parent.Name;

            return Path.Combine(
                Path.GetDirectoryName(here),
                "..",
                "..",
                "src",
                "SignatureDump",
                "bin",
                configuration,
                "net48",
                "PmxEditorMcp.SignatureDump.exe");
        }

        private static string Quoted(string arg)
        {
            return "\"" + arg + "\"";
        }

        private sealed class Launched
        {
            internal Launched(int code, string output, string error)
            {
                Code = code;
                Output = output;
                Error = error;
            }

            internal int Code { get; }

            internal string Output { get; }

            internal string Error { get; }
        }
    }
}
