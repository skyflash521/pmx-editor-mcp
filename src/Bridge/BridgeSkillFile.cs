namespace PmxEditorMcp.Bridge
{
    internal sealed class BridgeSkillFile
    {
        internal BridgeSkillFile(string skill, string path, string base64)
        {
            Skill = skill;
            Path = path;
            Base64 = base64;
        }

        internal string Skill { get; }

        /// <summary>スキルのフォルダからの相対の道。区切りは /。</summary>
        internal string Path { get; }

        internal string Base64 { get; }
    }
}
