using System;
using System.Collections.Generic;
using System.Linq;
using ModelContextProtocol.Extensions.Skills;

namespace PmxEditorMcp.Bridge
{
    // Skills 拡張のAPIは実験的と印されている。
#pragma warning disable MCPEXP005
    internal static class BridgeSkills
    {
        internal static IReadOnlyList<McpServerSkillPackage> Create(IEnumerable<BridgeSkillFile> files)
        {
            return files
                .GroupBy(file => file.Skill, StringComparer.Ordinal)
                .Select(skill => McpServerSkillPackage.Create(skill.Select(file => new McpServerSkillFile
                {
                    Path = file.Path,
                    Content = Convert.FromBase64String(file.Base64),
                })))
                .ToList();
        }
    }
#pragma warning restore MCPEXP005
}
