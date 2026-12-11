using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Client;
using ModelContextProtocol.Extensions.Skills;
using ModelContextProtocol.Protocol;
using Xunit;

namespace PmxEditorMcp.Bridge.Tests
{
#pragma warning disable MCPEXP005
    public sealed class BridgeSkillsTests : IClassFixture<SharedBridge>
    {
        private static readonly TimeSpan TestWait = TimeSpan.FromSeconds(60);

        private readonly SharedBridge _shared;

        public BridgeSkillsTests(SharedBridge shared)
        {
            _shared = shared;
        }

        [Fact]
        public void TheBridgeDeclaresTheSkillsExtensionOnTheRevisionThatClientsRequire()
        {
            Assert.Equal("2026-07-28", _shared.Client.NegotiatedProtocolVersion);
            Assert.True(_shared.Client.ServerCapabilities.SupportsSkills());
        }

        [Fact]
        public async Task EverySkillInTheRepositoryIsListedUnderTheNameOfItsDirectory()
        {
            using CancellationTokenSource limit = new CancellationTokenSource(TestWait);

            string[] expected = SkillDirectories()
                .Select(skill => "skill://" + Path.GetFileName(skill) + "/SKILL.md")
                .OrderBy(uri => uri, StringComparer.Ordinal)
                .ToArray();

            IEnumerable<Skill> listed =
                await _shared.Client.ListSkillsAsync(cancellationToken: limit.Token);

            Assert.Equal(expected, listed.Select(skill => skill.Uri).OrderBy(uri => uri, StringComparer.Ordinal));
        }

        [Fact]
        public async Task EveryFileOfTheSkillsIsReadAsItIsInTheRepository()
        {
            using CancellationTokenSource limit = new CancellationTokenSource(TestWait);
            string root = SkillsDirectory();

            foreach (string file in SkillDirectories().SelectMany(
                skill => Directory.GetFiles(skill, "*", SearchOption.AllDirectories)))
            {
                string uri = "skill://" + string.Join(
                    "/",
                    Path.GetRelativePath(root, file).Split('\\').Select(Uri.EscapeDataString));

                ReadResourceResult read =
                    await _shared.Client.ReadResourceAsync(uri, cancellationToken: limit.Token);

                Assert.Equal(File.ReadAllBytes(file), BytesOf(Assert.Single(read.Contents)));
            }
        }

        [Fact]
        public void TheFilesOfEachSkillBecomeOnePackage()
        {
            string entry = Convert.ToBase64String(
                Encoding.UTF8.GetBytes("---\nname: one\ndescription: 題材。\n---\n\n本文\n"));

            McpServerSkillPackage package = Assert.Single(BridgeSkills.Create(new[]
            {
                new BridgeSkillFile("one", "SKILL.md", entry),
                new BridgeSkillFile("one", "references/more.md", "YQ=="),
            }));

            Assert.Equal("skill://one/SKILL.md", package.Skill.ProtocolSkill.Uri);
            Assert.Equal(2, package.Resources.Count());
        }

        private static string[] SkillDirectories()
        {
            string root = SkillsDirectory();

            return Directory.Exists(root) ? Directory.GetDirectories(root) : Array.Empty<string>();
        }

        private static byte[] BytesOf(ResourceContents contents)
        {
            return contents is TextResourceContents text
                ? Encoding.UTF8.GetBytes(text.Text)
                : Assert.IsType<BlobResourceContents>(contents).DecodedData.ToArray();
        }

        private static string SkillsDirectory()
        {
            for (DirectoryInfo at = new DirectoryInfo(AppContext.BaseDirectory); at != null; at = at.Parent)
            {
                if (File.Exists(Path.Combine(at.FullName, "PmxEditorMcp.sln")))
                {
                    return Path.Combine(at.FullName, "skills");
                }
            }

            throw new DirectoryNotFoundException("リポジトリの直下が見つからない。");
        }
    }
#pragma warning restore MCPEXP005
}
