using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace PmxEditorMcp.SignatureDump
{
    /// <summary>ハンドルを返す行1件。</summary>
    public sealed class HandleSource
    {
        public HandleSource(
            string tool, string signatureKey, string type, string declaringType, bool method)
        {
            PropertyRecord.RequireText(tool, nameof(tool));
            PropertyRecord.RequireText(signatureKey, nameof(signatureKey));
            PropertyRecord.RequireText(type, nameof(type));
            PropertyRecord.RequireText(declaringType, nameof(declaringType));
            Tool = tool;
            SignatureKey = signatureKey;
            Type = type;
            DeclaringType = declaringType;
            Method = method;
        }

        public string Tool { get; }

        public string SignatureKey { get; }

        /// <summary>返すハンドルの型。</summary>
        public string Type { get; }

        /// <summary>受け手の型。</summary>
        public string DeclaringType { get; }

        /// <summary>メソッドの行か。偽ならプロパティかフィールドの値を読む行。</summary>
        public bool Method { get; }
    }

    /// <summary>要素を足すツール1本が handles に受け取る型。</summary>
    public sealed class HandleTarget
    {
        public HandleTarget(string addTool, IList<string> types, IList<string> leaves)
        {
            PropertyRecord.RequireText(addTool, nameof(addTool));
            if (types == null)
            {
                throw new ArgumentNullException(nameof(types));
            }

            if (leaves == null)
            {
                throw new ArgumentNullException(nameof(leaves));
            }

            AddTool = addTool;
            Types = new ReadOnlyCollection<string>(new List<string>(types));
            Leaves = new ReadOnlyCollection<string>(new List<string>(leaves));
        }

        public string AddTool { get; }

        /// <summary>
        /// リストが並べる型と、それを抽象として並べる具象の型と、実体の型の写しを作るツールを持つ基底の型。
        /// リストが並べる型を先頭に置く。
        /// </summary>
        public IList<string> Types { get; }

        /// <summary>実体になる型。具象の型を持たない型ではその型自身。</summary>
        public IList<string> Leaves { get; }
    }

    /// <summary>
    /// 要素を足すツールの handles へ渡せる、どのリストにも入っていない新しい要素のハンドルを、どのツールが
    /// 返すかを決める。そのツールが索引語へ並べる要素の種類の語も決める。
    /// </summary>
    public static class HandleMakerRule
    {
        private const string MorphOffsetType = "PEPlugin.Pmx.IPXMorphOffset";

        private const string KindMatchedSentence = "handles には足す先のモーフの種類に合うオフセットのハンドルを渡す。";

        private const string SameKindSentence = "handles には足す先のリストが並べる種類のハンドルだけを渡す。";

        /// <summary>
        /// 足す元になるツールの名前から、そのツールが返すハンドルの型へ。足す元になるのは、メソッドの
        /// 行で、既にある実体を返す行(<paramref name="existing"/> の行キー)でなく、受け手がその型を
        /// 並べる所有リストを持つ行でもないものである。<paramref name="owners"/> は型の名前から、
        /// その型を並べる所有リストを持つ型へ、<paramref name="bases"/> は型の名前から、それが継承する
        /// 型へ引く表である。
        /// </summary>
        public static IDictionary<string, string> Sources(
            IEnumerable<HandleSource> issuing,
            ISet<string> existing,
            IDictionary<string, ICollection<string>> owners,
            IDictionary<string, ICollection<string>> bases)
        {
            if (issuing == null)
            {
                throw new ArgumentNullException(nameof(issuing));
            }

            if (existing == null)
            {
                throw new ArgumentNullException(nameof(existing));
            }

            if (owners == null)
            {
                throw new ArgumentNullException(nameof(owners));
            }

            if (bases == null)
            {
                throw new ArgumentNullException(nameof(bases));
            }

            Dictionary<string, string> sources = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (HandleSource source in issuing)
            {
                if (!source.Method
                    || existing.Contains(source.SignatureKey)
                    || OwnsTheList(source, owners, bases))
                {
                    continue;
                }

                string known;
                if (sources.TryGetValue(source.Tool, out known)
                    && !string.Equals(known, source.Type, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        "1つのツールの行が違う型のハンドルを返す: " + source.Tool + "(" + known + " と "
                            + source.Type + ")");
                }

                sources[source.Tool] = source.Type;
            }

            return sources;
        }

        /// <summary>
        /// 足すツールの名前から、受け取る型のどれかのハンドルを返す足す元のツールの名前へ。名前は昇順に
        /// 並べる。実体になる型のどれかが項目名を持つ足すツールでは、実体になる型のすべてが項目名を持ち、
        /// それぞれにその型のハンドルを返す足す元が要る。どれも項目名を持たない足すツールは、足す元を
        /// 持たない。食い違えば <see cref="InvalidOperationException"/>。足す元を持たない足すツールは
        /// 結果に入れない。
        /// </summary>
        public static IDictionary<string, IList<string>> Makers(
            IDictionary<string, string> sources,
            IEnumerable<HandleTarget> targets,
            IDictionary<string, TypeRoleRecord> byType)
        {
            if (sources == null)
            {
                throw new ArgumentNullException(nameof(sources));
            }

            if (targets == null)
            {
                throw new ArgumentNullException(nameof(targets));
            }

            if (byType == null)
            {
                throw new ArgumentNullException(nameof(byType));
            }

            Dictionary<string, IList<string>> makers =
                new Dictionary<string, IList<string>>(StringComparer.Ordinal);
            foreach (HandleTarget target in targets.OrderBy(t => t.AddTool, StringComparer.Ordinal))
            {
                ISet<string> types = new HashSet<string>(target.Types, StringComparer.Ordinal);
                string[] tools = sources.Where(s => types.Contains(s.Value))
                    .Select(s => s.Key)
                    .OrderBy(t => t, StringComparer.Ordinal)
                    .ToArray();
                string[] named = target.Leaves.Where(l => Named(l, byType)).ToArray();
                if (named.Length == 0)
                {
                    if (tools.Length != 0)
                    {
                        throw new InvalidOperationException(
                            "足す元を持つのに、受け取る型が項目名を持たない: " + target.AddTool);
                    }

                    continue;
                }

                foreach (string leaf in target.Leaves.OrderBy(l => l, StringComparer.Ordinal))
                {
                    if (!Named(leaf, byType))
                    {
                        throw new InvalidOperationException(
                            "受け取る型が項目名を持たない: " + target.AddTool + "(" + leaf + ")");
                    }

                    if (!sources.Values.Contains(leaf, StringComparer.Ordinal))
                    {
                        throw new InvalidOperationException(
                            "受け取る型のハンドルを返す足す元が無い: " + target.AddTool + "(" + leaf + ")");
                    }
                }

                makers.Add(target.AddTool, new ReadOnlyCollection<string>(tools));
            }

            return makers;
        }

        /// <summary>
        /// 足すツールの名前から、渡すハンドルの種類を案内する1文へ。受け取る型がモーフオフセットで、
        /// 足す元を案内するツールと、受け取る型に基底の型を含むツールが当たる。
        /// </summary>
        public static IDictionary<string, string> KindMatched(
            IEnumerable<HandleTarget> targets, IDictionary<string, IList<string>> makers)
        {
            if (targets == null)
            {
                throw new ArgumentNullException(nameof(targets));
            }

            if (makers == null)
            {
                throw new ArgumentNullException(nameof(makers));
            }

            Dictionary<string, string> notes = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (HandleTarget target in targets.Where(t => makers.ContainsKey(t.AddTool)))
            {
                if (string.Equals(target.Types[0], MorphOffsetType, StringComparison.Ordinal))
                {
                    notes.Add(target.AddTool, KindMatchedSentence);
                }
                else if (target.Types.Skip(1).Except(target.Leaves, StringComparer.Ordinal).Any())
                {
                    notes.Add(target.AddTool, SameKindSentence);
                }
            }

            return notes;
        }

        /// <summary>
        /// どれかの足すツールの足す元になるツールの名前から、そのツールが返すハンドルの要素の種類の
        /// 索引語へ。その型が項目名を持たなければ <see cref="InvalidOperationException"/>。
        /// </summary>
        public static IDictionary<string, IndexTerm> Terms(
            IDictionary<string, string> sources,
            IDictionary<string, IList<string>> makers,
            IDictionary<string, TypeRoleRecord> byType)
        {
            if (sources == null)
            {
                throw new ArgumentNullException(nameof(sources));
            }

            if (makers == null)
            {
                throw new ArgumentNullException(nameof(makers));
            }

            if (byType == null)
            {
                throw new ArgumentNullException(nameof(byType));
            }

            Dictionary<string, IndexTerm> terms =
                new Dictionary<string, IndexTerm>(StringComparer.Ordinal);
            foreach (string tool in makers.Values.SelectMany(t => t)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(t => t, StringComparer.Ordinal))
            {
                string type = sources[tool];
                if (!Named(type, byType))
                {
                    throw new InvalidOperationException(
                        "索引語に載せる型が項目名を持たない: " + tool + "(" + type + ")");
                }

                TypeRoleRecord role = byType[type];
                terms.Add(tool, new IndexTerm(role.ElementNoun, role.JapaneseName));
            }

            return terms;
        }

        private static bool Named(string type, IDictionary<string, TypeRoleRecord> byType)
        {
            TypeRoleRecord role;

            return byType.TryGetValue(type, out role) && role.JapaneseName.Length != 0;
        }

        private static bool OwnsTheList(
            HandleSource source,
            IDictionary<string, ICollection<string>> owners,
            IDictionary<string, ICollection<string>> bases)
        {
            ICollection<string> owning;
            if (!owners.TryGetValue(source.Type, out owning))
            {
                return false;
            }

            ICollection<string> inherited;

            return owning.Contains(source.DeclaringType)
                || (bases.TryGetValue(source.DeclaringType, out inherited)
                    && inherited.Any(owning.Contains));
        }
    }
}
