using System;
using System.Collections.Generic;
using System.Linq;

namespace PmxEditorMcp.SignatureDump
{
    /// <summary>
    /// 位置で指す項目を、値のまま預かってモデルへ入れるときに解くツールへ、その解き方を書き添える。
    /// </summary>
    public static class HeldPositionRule
    {
        private const string CloneSuffix = ".Clone()";

        private const string ValueName = "value";

        private const string HandlesName = "handles";

        private const string ParentHandlesName = "parentHandles";

        private const string PmxHandleName = "pmxHandle";

        private const string AssignmentsName = "assignments";

        private const string ParentHandleName = "parentHandle";

        private const string CountName = "count";

        private const string Joiner = "・";

        private const string ClonedHeld =
            " は写す元のモデルでの位置を持ち、ハンドルから写したときはそのハンドルが預かる位置を引き継ぐ。"
                + "位置だけで対応付ける。";

        private const string ClonedResolved =
            "写しをモデルへ入れる呼び出しが、入れる直前の並びのその位置の要素へ解く。";

        private const string ResolvedThroughParent =
            "親をハンドルで指して加えたときは、その親をモデルへ入れる呼び出しが解く。";

        private const string AddedResolved = " の位置は、入れる直前の編集中のモデルの並びで解く";

        private const string AddedCountsEarlier = "。同じ呼び出しで先に入れた要素も数える";

        private const string AddedFrom =
            "。写しなら写す元での位置、作るときや書き換えたときに渡したならその位置を使い、"
                + "位置だけで対応付ける。範囲の外なら何も入れず index_out_of_range になる。";

        private const string AddedThroughParent =
            "親をハンドルで指したときは解かずに親へ預け、その親をモデルへ入れる呼び出しが解く。";

        private const string UpdatedInModel =
            " に整数の位置を渡すと、モデルに在る要素ではその場で解いて範囲を確かめ";

        private const string UpdatedHeld =
            "handles で指した要素では値のまま預けてその要素をモデルへ入れる呼び出しが解";

        private const string UpdatedUnderHeldParent =
            "parentHandles で指した親の下では値のまま預けてその親をモデルへ入れる呼び出しが解";

        private const string UpdatedCheckedLater = "預けた位置の範囲は、解く呼び出しで確かめる。";

        private const string UpdatedNeverResolved = "handles で指した要素では預けたままで、解く呼び出しは無い。";

        private const string IssuedResolved =
            " は作る時点のモデルで範囲を確かめたうえで位置のまま預け、"
                + "編集中のモデルへ入れる呼び出しがその並びの同じ位置で解き直す。";

        private const string IssuedInChosenModel =
            " は pmxHandle のモデル(省けば編集中のモデル)で範囲を確かめたうえで位置のまま預け、"
                + "編集中のモデルへ入れる呼び出しがその並びの同じ位置で解き直す。";

        /// <summary>
        /// ツールの名前から、書き添える文へ。書き添えないツールは持たない。
        /// <paramref name="updateTools"/> は書き換えのツールの名前から、その書き換える要素の型の役割へ。
        /// </summary>
        public static IDictionary<string, string> Notes(
            ToolMap map,
            TypeRoleTable roles,
            InventoryRecord inventory,
            IDictionary<string, string> toolNames,
            IDictionary<string, TypeRoleRecord> updateTools,
            IDictionary<string, ToolSchema> schemas,
            IDictionary<SchemaItem, string> sdkTypes)
        {
            if (map == null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            if (roles == null)
            {
                throw new ArgumentNullException(nameof(roles));
            }

            if (inventory == null)
            {
                throw new ArgumentNullException(nameof(inventory));
            }

            if (toolNames == null)
            {
                throw new ArgumentNullException(nameof(toolNames));
            }

            if (updateTools == null)
            {
                throw new ArgumentNullException(nameof(updateTools));
            }

            if (schemas == null)
            {
                throw new ArgumentNullException(nameof(schemas));
            }

            if (sdkTypes == null)
            {
                throw new ArgumentNullException(nameof(sdkTypes));
            }

            ISet<string> positioned = new HashSet<string>(
                roles.Types
                    .Where(t => t.Role == TypeRole.OperationTarget)
                    .Select(t => TypeDefinitionName.OfElement(t.TypeName)),
                StringComparer.Ordinal);
            IDictionary<string, SignatureRecord> signatures = inventory.Signatures
                .ToDictionary(s => s.Key, StringComparer.Ordinal);
            IDictionary<string, TypeRoleRecord> byType = roles.Types
                .ToDictionary(t => TypeDefinitionName.OfElement(t.TypeName), StringComparer.Ordinal);
            IDictionary<string, IList<string>> concrete = ElementCollectionEvidence.ConcreteTypes(
                inventory, byType.ToDictionary(t => t.Key, t => t.Value.Role, StringComparer.Ordinal));
            ISet<string> leaves = new HashSet<string>(
                concrete.Values.SelectMany(v => v), StringComparer.Ordinal);
            IDictionary<string, AccessPath> paths =
                ElementPathEvidence.Resolve(inventory, roles, map.SignatureKeys);
            IDictionary<string, IList<Member>> declared = Declared(
                map, signatures, new HashSet<string>(updateTools.Keys, StringComparer.Ordinal), positioned);
            Dictionary<string, TypeRoleRecord> elements = new Dictionary<string, TypeRoleRecord>(
                ElementToolRule.Elements(map, signatures, roles), StringComparer.Ordinal);
            ISet<string> throughParent = new HashSet<string>(
                elements
                    .Where(e => TakesParentHandle(Schema(schemas, ToolNameRule.OfRole(e.Value, ToolVerb.Add))))
                    .Select(e => e.Key),
                StringComparer.Ordinal);

            Func<string, Carriage> carried = type => Carried(
                type, paths, declared, concrete, leaves, byType);
            Dictionary<string, string> notes = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (KeyValuePair<string, string> named in toolNames
                .Where(n => n.Key.EndsWith(CloneSuffix, StringComparison.Ordinal)))
            {
                SignatureRecord signature;
                AccessPath path;
                if (!signatures.TryGetValue(named.Key, out signature)
                    || !paths.TryGetValue(TypeDefinitionName.OfElement(signature.DeclaringType), out path))
                {
                    continue;
                }

                Carriage held = carried(TypeDefinitionName.OfElement(signature.DeclaringType));
                if (held == null)
                {
                    continue;
                }

                string note = "写しの " + held.Text + ClonedHeld;
                if (path.Listed)
                {
                    note += ClonedResolved;
                    if (throughParent.Contains(path.RowKey))
                    {
                        note += ResolvedThroughParent;
                    }
                }

                notes[named.Value] = note;
            }

            foreach (KeyValuePair<string, TypeRoleRecord> element in elements)
            {
                string type = TypeDefinitionName.OfElement(element.Value.TypeName);
                Carriage held = carried(type);
                if (held == null)
                {
                    continue;
                }

                notes[ToolNameRule.OfRole(element.Value, ToolVerb.Add)] =
                    "ハンドルの要素が預かる " + held.Text + AddedResolved
                        + (held.Points.Contains(type) ? AddedCountsEarlier : string.Empty)
                        + AddedFrom
                        + (throughParent.Contains(element.Key) ? AddedThroughParent : string.Empty);
            }

            foreach (KeyValuePair<string, TypeRoleRecord> updating in updateTools)
            {
                ToolSchema schema = Schema(schemas, updating.Key);
                AccessPath path;
                if (schema == null
                    || !(Takes(schema, HandlesName) || Takes(schema, ParentHandlesName))
                    || !paths.TryGetValue(TypeDefinitionName.OfElement(updating.Value.TypeName), out path))
                {
                    continue;
                }

                string written = Names(schema.Branches
                    .SelectMany(b => b.Inputs)
                    .Where(i => !i.Injected
                        && i.Members != null
                        && string.Equals(i.Name, ValueName, StringComparison.Ordinal))
                    .SelectMany(i => i.Members)
                    .Where(m => Positioned(m, sdkTypes, positioned)));
                if (written == null)
                {
                    continue;
                }

                List<string> deferred = new List<string>();
                if (path.Listed && Takes(schema, HandlesName))
                {
                    deferred.Add(UpdatedHeld);
                }

                if (Takes(schema, ParentHandlesName))
                {
                    deferred.Add(UpdatedUnderHeldParent);
                }

                string note = written + UpdatedInModel;
                for (int at = 0; at < deferred.Count; at++)
                {
                    note += "、" + deferred[at] + (at == deferred.Count - 1 ? "く。" : "き");
                }

                note += deferred.Count == 0 ? "る。" : UpdatedCheckedLater;
                notes[updating.Key] = !path.Listed && Takes(schema, HandlesName)
                    ? note + UpdatedNeverResolved
                    : note;
            }

            foreach (ToolSchema schema in schemas.Values.Where(Issues))
            {
                string given = Names(schema.Branches
                    .SelectMany(b => b.Inputs)
                    .Where(i => !i.Injected && Positioned(i, sdkTypes, positioned)));
                if (given != null)
                {
                    notes[schema.Tool] = given
                        + (Takes(schema, PmxHandleName) ? IssuedInChosenModel : IssuedResolved);
                }
            }

            return notes;
        }

        /// <summary>
        /// 型ごとの、書き換えのツールが受け取る、位置で数える型を値に持つ項目。
        /// </summary>
        private static IDictionary<string, IList<Member>> Declared(
            ToolMap map,
            IDictionary<string, SignatureRecord> signatures,
            ISet<string> updateTools,
            ISet<string> positioned)
        {
            Dictionary<string, IList<Member>> declared =
                new Dictionary<string, IList<Member>>(StringComparer.Ordinal);
            foreach (ToolMapRow row in map.Rows
                .Where(r => r.EmbeddedIn != null && r.EmbeddedIn.Any(updateTools.Contains))
                .OrderBy(r => r.SignatureKey, StringComparer.Ordinal))
            {
                SignatureRecord signature;
                if (!signatures.TryGetValue(row.SignatureKey, out signature)
                    || signature.ValueType == null
                    || !positioned.Contains(TypeDefinitionName.OfElement(signature.ValueType)))
                {
                    continue;
                }

                string type = TypeDefinitionName.OfElement(signature.DeclaringType);
                IList<Member> members;
                if (!declared.TryGetValue(type, out members))
                {
                    members = new List<Member>();
                    declared.Add(type, members);
                }

                members.Add(new Member(
                    SdkShapeEvidence.MemberNameOf(signature.MemberName),
                    TypeDefinitionName.OfElement(signature.ValueType)));
            }

            return declared;
        }

        /// <summary>
        /// その型の要素が、自身と配下の要素に預けうる項目。預けうる項目が無ければ null。
        /// 配下の項目は、配下の型の要素名詞を前に置く。
        /// </summary>
        private static Carriage Carried(
            string type,
            IDictionary<string, AccessPath> paths,
            IDictionary<string, IList<Member>> declared,
            IDictionary<string, IList<string>> concrete,
            ISet<string> leaves,
            IDictionary<string, TypeRoleRecord> byType)
        {
            AccessPath path;
            if (!paths.TryGetValue(type, out path) || path.Kind != AccessPathKind.Element)
            {
                return null;
            }

            List<string> groups = new List<string>();
            HashSet<string> points = new HashSet<string>(StringComparer.Ordinal);
            IList<Member> own = With(type, declared, concrete);
            if (own.Count != 0)
            {
                groups.Add(Joined(own));
                points.UnionWith(own.Select(m => m.Points));
            }

            IList<string> steps = Steps(path);
            foreach (KeyValuePair<string, AccessPath> below in paths
                .Where(p => p.Value.Kind == AccessPathKind.Element
                    && !leaves.Contains(p.Key)
                    && Below(Steps(p.Value), steps))
                .OrderBy(p => Steps(p.Value).Count)
                .ThenBy(p => p.Key, StringComparer.Ordinal))
            {
                IList<Member> members = With(below.Key, declared, concrete);
                TypeRoleRecord role;
                if (members.Count != 0 && byType.TryGetValue(below.Key, out role))
                {
                    groups.Add(role.ElementNoun + " の " + Joined(members));
                    points.UnionWith(members.Select(m => m.Points));
                }
            }

            return groups.Count == 0 ? null : new Carriage(string.Join("、", groups), points);
        }

        /// <summary>その型と、その型を抽象として並べる具象の型が持つ項目。名前の重なりは1つにする。</summary>
        private static IList<Member> With(
            string type,
            IDictionary<string, IList<Member>> declared,
            IDictionary<string, IList<string>> concrete)
        {
            List<Member> members = new List<Member>();
            IList<string> leaves;
            IEnumerable<string> types = new[] { type }.Concat(
                concrete.TryGetValue(type, out leaves) ? leaves : new string[0]);
            foreach (string one in types)
            {
                IList<Member> own;
                if (declared.TryGetValue(one, out own))
                {
                    members.AddRange(own.Where(m => !members.Any(
                        n => string.Equals(n.Name, m.Name, StringComparison.Ordinal))));
                }
            }

            return members;
        }

        private static string Joined(IEnumerable<Member> members)
        {
            return string.Join(Joiner, members.Select(m => m.Name));
        }

        private static IList<string> Steps(AccessPath path)
        {
            List<string> steps = new List<string>(path.Parents);
            if (path.RowKey != null)
            {
                steps.Add(path.RowKey);
            }

            return steps;
        }

        private static bool Below(IList<string> steps, IList<string> above)
        {
            return steps.Count > above.Count
                && above.Select((s, at) => string.Equals(s, steps[at], StringComparison.Ordinal)).All(s => s);
        }

        private static bool Positioned(
            SchemaItem item, IDictionary<SchemaItem, string> sdkTypes, ISet<string> positioned)
        {
            string type;

            return sdkTypes.TryGetValue(item, out type)
                && positioned.Contains(TypeDefinitionName.OfElement(type));
        }

        private static string Names(IEnumerable<SchemaItem> items)
        {
            List<string> names = items.Select(i => i.Name).Distinct(StringComparer.Ordinal).ToList();

            return names.Count == 0 ? null : string.Join(Joiner, names);
        }

        private static ToolSchema Schema(IDictionary<string, ToolSchema> schemas, string tool)
        {
            ToolSchema schema;

            return schemas.TryGetValue(tool, out schema) ? schema : null;
        }

        private static bool Takes(ToolSchema schema, string name)
        {
            return schema.Branches.Any(
                b => b.Inputs.Any(
                    i => !i.Injected && string.Equals(i.Name, name, StringComparison.Ordinal)));
        }

        private static bool TakesParentHandle(ToolSchema schema)
        {
            return schema != null
                && schema.Branches.SelectMany(b => b.Inputs).Any(
                    i => !i.Injected
                        && string.Equals(i.Name, AssignmentsName, StringComparison.Ordinal)
                        && i.Element != null
                        && i.Element.Members != null
                        && i.Element.Members.Any(
                            m => string.Equals(m.Name, ParentHandleName, StringComparison.Ordinal)));
        }

        private static bool Issues(ToolSchema schema)
        {
            return Takes(schema, CountName)
                && schema.Output != null
                && schema.Output.Element != null
                && (schema.Output.Members == null || schema.Output.Members.Count == 0);
        }

        /// <summary>位置で指す項目の名前と、その項目が指す型。</summary>
        private sealed class Member
        {
            public Member(string name, string points)
            {
                Name = name;
                Points = points;
            }

            public string Name { get; }

            public string Points { get; }
        }

        /// <summary>要素が預けうる項目を並べた語と、それらが指す型。</summary>
        private sealed class Carriage
        {
            public Carriage(string text, ISet<string> points)
            {
                Text = text;
                Points = points;
            }

            public string Text { get; }

            public ISet<string> Points { get; }
        }
    }
}
