using System;
using System.IO;
using System.Text;
using Xunit;

namespace PmxEditorMcp.SignatureDump.Tests
{
    public sealed class SkillSourceRunnerTests : IDisposable
    {
        private readonly string _work =
            Path.Combine(Path.GetTempPath(), "skill-sources-" + Guid.NewGuid().ToString("N"));

        private readonly string _skills;

        private readonly string _written;

        public SkillSourceRunnerTests()
        {
            _skills = Path.Combine(_work, "skills");
            _written = Path.Combine(_work, "out", "GeneratedSkills.g.cs");
            Directory.CreateDirectory(_skills);
        }

        public void Dispose()
        {
            Directory.Delete(_work, true);
        }

        [Fact]
        public void EveryFileOfEverySkillIsWrittenWithItsPathAndBytes()
        {
            Put("b/SKILL.md", 1, 2);
            Put("a/references/more.md", 0xff);
            Put("a/SKILL.md", 3);

            Assert.Equal(ExitCodes.Success, Run(out _));

            string text = File.ReadAllText(_written, Encoding.UTF8);
            int[] places =
            {
                text.IndexOf("(\"a\", \"SKILL.md\", \"Aw==\")", StringComparison.Ordinal),
                text.IndexOf("(\"a\", \"references/more.md\", \"/w==\")", StringComparison.Ordinal),
                text.IndexOf("(\"b\", \"SKILL.md\", \"AQI=\")", StringComparison.Ordinal),
            };
            Assert.True(
                places[0] >= 0 && places[0] < places[1] && places[1] < places[2], text);
        }

        [Fact]
        public void ADirectoryWithoutTheEntryFileIsRefused()
        {
            Put("a/readme.md", 1);

            Assert.Equal(ExitCodes.InputUnavailable, Run(out string error));
            Assert.Contains("SKILL.md", error);
            Assert.False(File.Exists(_written));
        }

        [Fact]
        public void AFileOutsideTheSkillDirectoriesIsRefused()
        {
            Put("SKILL.md", 1);

            Assert.Equal(ExitCodes.InputUnavailable, Run(out _));
            Assert.False(File.Exists(_written));
        }

        [Fact]
        public void AMissingDirectoryHoldsNoSkill()
        {
            Directory.Delete(_skills);

            Assert.Equal(ExitCodes.Success, Run(out _));
            Assert.DoesNotContain("new BridgeSkillFile(", File.ReadAllText(_written, Encoding.UTF8));
        }

        private int Run(out string said)
        {
            using (StringWriter error = new StringWriter())
            {
                int code = CommandRunner.Run(
                    new[] { CommandRunner.SkillSourcesCommand, _skills, _written },
                    TextWriter.Null,
                    error);
                said = error.ToString();
                return code;
            }
        }

        private void Put(string path, params byte[] content)
        {
            string file = Path.Combine(_skills, path);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, content);
        }
    }
}
