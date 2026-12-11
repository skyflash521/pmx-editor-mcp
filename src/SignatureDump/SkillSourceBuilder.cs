using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace PmxEditorMcp.SignatureDump
{
    /// <summary>
    /// スキルの置き場の中身を、ブリッジへ組み込むC#の本文にする。置き場の直下のフォルダ1つを
    /// スキル1つとし、その下のファイルを、中身を変えずにすべて組み込む。置き場が無ければ、
    /// スキルは0個とする。
    /// </summary>
    public static class SkillSourceBuilder
    {
        public const string EntryFileName = "SKILL.md";

        public static string Build(string skillsDirectory)
        {
            if (skillsDirectory == null)
            {
                throw new ArgumentNullException(nameof(skillsDirectory));
            }

            string root = Path.GetFullPath(skillsDirectory);
            bool exists = Directory.Exists(root);
            string[] skills = exists ? Directory.GetDirectories(root) : new string[0];
            string stray = (exists ? Directory.GetFiles(root) : new string[0]).FirstOrDefault();
            if (stray != null)
            {
                throw new InvalidDataException("スキルのフォルダに入っていないファイルが在る: " + stray);
            }

            StringBuilder text = new StringBuilder();
            text.AppendLine("namespace PmxEditorMcp.Bridge");
            text.AppendLine("{");
            text.AppendLine("    internal static class GeneratedSkills");
            text.AppendLine("    {");
            text.AppendLine("        internal static readonly BridgeSkillFile[] Files =");
            text.AppendLine("        {");

            foreach (string skill in Sorted(skills))
            {
                if (!File.Exists(Path.Combine(skill, EntryFileName)))
                {
                    throw new InvalidDataException(EntryFileName + " の無いスキルのフォルダが在る: " + skill);
                }

                foreach (string file in Sorted(
                    Directory.GetFiles(skill, "*", SearchOption.AllDirectories)))
                {
                    text.Append("            new BridgeSkillFile(")
                        .Append(CSharpText.Quote(Path.GetFileName(skill)))
                        .Append(", ")
                        .Append(CSharpText.Quote(file.Substring(skill.Length + 1).Replace('\\', '/')))
                        .Append(", ")
                        .Append(CSharpText.Quote(Convert.ToBase64String(File.ReadAllBytes(file))))
                        .AppendLine("),");
                }
            }

            text.AppendLine("        };");
            text.AppendLine("    }");
            text.AppendLine("}");

            return text.ToString();
        }

        private static IEnumerable<string> Sorted(IEnumerable<string> paths)
        {
            return paths.OrderBy(path => path, StringComparer.Ordinal);
        }
    }
}
