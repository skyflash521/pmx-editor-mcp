using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace PmxEditorMcp.SignatureDump
{
    /// <summary>
    /// 説明文の材料を、能力対応表・型役割表・日本語名の正本・配布物のドキュメントXMLから集める。
    /// 説明文そのものは <see cref="ToolDescriptionRule"/> が組み立てる。
    /// </summary>
    public static class ToolDescriptionEvidence
    {
        private const string HandlesName = "handles";

        private const string CloneAction = "clone";

        /// <summary>ツールごとの材料を、ツール名の順に返す。</summary>
        public static IList<ToolDescriptionMaterial> Collect(
            ToolMap map,
            TypeRoleTable roles,
            IList<PropertyNameRecord> names,
            InventoryRecord inventory,
            IDictionary<string, string> toolNames,
            IDictionary<string, string> contractNotes,
            IDictionary<string, string> methodNotes,
            IDictionary<string, string> propertyNotes,
            ToolSchemaTable schemas,
            IDictionary<SchemaItem, string> sdkTypes = null,
            IDictionary<string, ISet<string>> unread = null)
        {
            if (map == null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            if (roles == null)
            {
                throw new ArgumentNullException(nameof(roles));
            }

            if (names == null)
            {
                throw new ArgumentNullException(nameof(names));
            }

            if (inventory == null)
            {
                throw new ArgumentNullException(nameof(inventory));
            }

            if (toolNames == null)
            {
                throw new ArgumentNullException(nameof(toolNames));
            }

            if (contractNotes == null)
            {
                throw new ArgumentNullException(nameof(contractNotes));
            }

            if (methodNotes == null)
            {
                throw new ArgumentNullException(nameof(methodNotes));
            }

            if (propertyNotes == null)
            {
                throw new ArgumentNullException(nameof(propertyNotes));
            }

            if (schemas == null)
            {
                throw new ArgumentNullException(nameof(schemas));
            }

            IDictionary<string, ToolSchema> schemasByTool = schemas.Tools
                .ToDictionary(t => t.Tool, StringComparer.Ordinal);
            IDictionary<string, SignatureRecord> signatures = inventory.Signatures
                .ToDictionary(s => s.Key, StringComparer.Ordinal);
            IDictionary<string, TypeRoleRecord> byType = roles.Types
                .ToDictionary(t => TypeDefinitionName.OfElement(t.TypeName), StringComparer.Ordinal);
            IDictionary<string, string> japanese = JapaneseNames(names, signatures, propertyNotes);
            ISet<string> listedTypes = new HashSet<string>(
                ElementPathEvidence.Resolve(inventory, roles, map.SignatureKeys)
                    .Where(p => p.Value.Kind == AccessPathKind.Element && p.Value.Listed)
                    .Select(p => p.Key),
                StringComparer.Ordinal);
            IList<Aggregated> aggregations =
                Aggregations(map, byType, toolNames, inventory, roles).ToList();
            IDictionary<string, string> heldNotes = sdkTypes == null
                ? new Dictionary<string, string>(StringComparer.Ordinal)
                : HeldPositionRule.Notes(
                    map,
                    roles,
                    inventory,
                    toolNames,
                    aggregations
                        .Where(a => string.Equals(
                            a.Tool,
                            ToolNameRule.OfRole(a.Holder, ToolVerb.Update),
                            StringComparison.Ordinal))
                        .ToDictionary(a => a.Tool, a => a.Holder, StringComparer.Ordinal),
                    schemasByTool,
                    sdkTypes);
            IList<HandleSource> issuing = Issuing(map, toolNames, signatures).ToList();
            IDictionary<string, ICollection<string>> bases = BaseTypes(inventory);
            IDictionary<string, string> sources = HandleMakerRule.Sources(
                issuing,
                new HashSet<string>(
                    roles.Issuances.Where(i => !i.Issues).Select(i => i.SignatureKey),
                    StringComparer.Ordinal),
                ListOwners(roles, signatures),
                bases);
            ISet<string> copied = new HashSet<string>(
                issuing
                    .Where(s => s.Method && string.Equals(s.Type, s.DeclaringType, StringComparison.Ordinal))
                    .Select(s => s.Type),
                StringComparer.Ordinal);
            IList<HandleTarget> targets = Targets(
                map, roles, inventory, signatures, schemasByTool, bases, copied);
            IDictionary<string, IList<string>> makers = HandleMakerRule.Makers(sources, targets, byType);
            IDictionary<string, IndexTerm> madeTerms = HandleMakerRule.Terms(sources, makers, byType);
            heldNotes = Prefixed(heldNotes, HandleMakerRule.KindMatched(targets, makers));

            List<ToolDescriptionMaterial> materials = new List<ToolDescriptionMaterial>();
            foreach (IGrouping<string, ToolMapRow> tool in map.Rows
                .Where(r => toolNames.ContainsKey(r.SignatureKey))
                .GroupBy(r => toolNames[r.SignatureKey], StringComparer.Ordinal)
                .OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                materials.Add(Material(
                    tool.Key,
                    tool.ToList(),
                    map,
                    byType,
                    japanese,
                    signatures,
                    contractNotes,
                    methodNotes,
                    propertyNotes,
                    null,
                    schemasByTool,
                    listedTypes,
                    heldNotes,
                    makers,
                    madeTerms,
                    unread));
            }

            foreach (Aggregated tool in aggregations)
            {
                materials.Add(Material(
                    tool.Tool,
                    tool.Rows,
                    map,
                    byType,
                    japanese,
                    signatures,
                    contractNotes,
                    methodNotes,
                    propertyNotes,
                    tool.Holder,
                    schemasByTool,
                    listedTypes,
                    heldNotes,
                    makers,
                    madeTerms,
                    unread));
            }

            foreach (KeyValuePair<string, TypeRoleRecord> element in ElementTools(
                map, signatures, roles, inventory).OrderBy(e => e.Key, StringComparer.Ordinal))
            {
                materials.Add(Material(
                    element.Key,
                    Owning(map, signatures, roles, element.Value),
                    map,
                    byType,
                    japanese,
                    signatures,
                    contractNotes,
                    methodNotes,
                    propertyNotes,
                    element.Value,
                    schemasByTool,
                    listedTypes,
                    heldNotes,
                    makers,
                    madeTerms,
                    unread));
            }

            materials.Sort(
                (first, second) => StringComparer.Ordinal.Compare(first.Tool, second.Tool));

            return new ReadOnlyCollection<ToolDescriptionMaterial>(materials);
        }

        /// <summary>ツールごとの追記の頭へ、そのツールの前置きを置いたもの。</summary>
        private static IDictionary<string, string> Prefixed(
            IDictionary<string, string> notes, IDictionary<string, string> heads)
        {
            Dictionary<string, string> joined = new Dictionary<string, string>(notes, StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> head in heads)
            {
                string note;
                joined[head.Key] = head.Value + (joined.TryGetValue(head.Key, out note) ? note : string.Empty);
            }

            return joined;
        }

        /// <summary>ツールを持ち、ハンドルを返す行。</summary>
        private static IEnumerable<HandleSource> Issuing(
            ToolMap map,
            IDictionary<string, string> toolNames,
            IDictionary<string, SignatureRecord> signatures)
        {
            foreach (ToolMapRow row in map.Rows.Where(r => toolNames.ContainsKey(r.SignatureKey)))
            {
                SignatureRecord signature = Signature(row.SignatureKey, signatures);
                if (HandleIssuanceEvidence.Issues(row, signature))
                {
                    yield return new HandleSource(
                        toolNames[row.SignatureKey],
                        row.SignatureKey,
                        TypeDefinitionName.OfElement(HandleIssuanceEvidence.Issued(signature)),
                        TypeDefinitionName.OfElement(signature.DeclaringType),
                        signature.MemberKind == MemberKind.Method);
                }
            }
        }

        /// <summary>型の名前から、その型を並べる所有リストを持つ型へ。</summary>
        private static IDictionary<string, ICollection<string>> ListOwners(
            TypeRoleTable roles, IDictionary<string, SignatureRecord> signatures)
        {
            Dictionary<string, ICollection<string>> owners =
                new Dictionary<string, ICollection<string>>(StringComparer.Ordinal);
            foreach (string key in roles.Collections.Where(c => c.Owns).Select(c => c.SignatureKey))
            {
                SignatureRecord signature = Signature(key, signatures);
                string element = TypeDefinitionName.OfElement(ValueTypeName.Contained(signature.ValueType));
                ICollection<string> owning;
                if (!owners.TryGetValue(element, out owning))
                {
                    owning = new HashSet<string>(StringComparer.Ordinal);
                    owners.Add(element, owning);
                }

                owning.Add(TypeDefinitionName.OfElement(signature.DeclaringType));
            }

            return owners;
        }

        /// <summary>型の名前から、それが継承する型へ。</summary>
        private static IDictionary<string, ICollection<string>> BaseTypes(InventoryRecord inventory)
        {
            Dictionary<string, ICollection<string>> bases =
                new Dictionary<string, ICollection<string>>(StringComparer.Ordinal);
            foreach (TypeRecord type in inventory.Types.Concat(inventory.ReferencedTypes))
            {
                bases[TypeDefinitionName.Of(type.Name)] = new HashSet<string>(
                    type.BaseTypes.Select(TypeDefinitionName.Of), StringComparer.Ordinal);
            }

            return bases;
        }

        /// <summary>
        /// handles を受け取る、要素を足すツールごとの受け取る型。<paramref name="bases"/> は型の名前から
        /// それが継承する型へ引く表、<paramref name="copied"/> は写しを作るツールを持つ型である。
        /// </summary>
        private static IList<HandleTarget> Targets(
            ToolMap map,
            TypeRoleTable roles,
            InventoryRecord inventory,
            IDictionary<string, SignatureRecord> signatures,
            IDictionary<string, ToolSchema> schemasByTool,
            IDictionary<string, ICollection<string>> bases,
            ISet<string> copied)
        {
            IDictionary<string, IList<string>> concrete = ElementCollectionEvidence.ConcreteTypes(
                inventory,
                roles.Types.ToDictionary(
                    t => TypeDefinitionName.OfElement(t.TypeName),
                    t => t.Role,
                    StringComparer.Ordinal));
            List<HandleTarget> targets = new List<HandleTarget>();
            foreach (TypeRoleRecord element in ElementToolRule.Elements(map, signatures, roles).Values)
            {
                string tool = ToolNameRule.OfRole(element, ToolVerb.Add);
                ToolSchema schema;
                if (!schemasByTool.TryGetValue(tool, out schema)
                    || !schema.Branches.SelectMany(b => b.Inputs).SelectMany(i => i.WithNested).Any(
                        i => !i.Injected && string.Equals(i.Name, HandlesName, StringComparison.Ordinal)))
                {
                    continue;
                }

                string type = TypeDefinitionName.OfElement(element.TypeName);
                IList<string> branches;
                IList<string> leaves = concrete.TryGetValue(type, out branches) && branches.Count != 0
                    ? branches
                    : new[] { type };
                IEnumerable<string> copiedBases = leaves
                    .Where(bases.ContainsKey)
                    .SelectMany(l => bases[l])
                    .Where(copied.Contains);
                targets.Add(new HandleTarget(
                    tool,
                    new[] { type }.Concat(leaves).Concat(copiedBases)
                        .Distinct(StringComparer.Ordinal)
                        .ToList(),
                    leaves));
            }

            return targets;
        }

        /// <summary>
        /// 項目を集める取得と更新のツールごとの行。名指しの側から集める。埋め込み先がイベントの
        /// 分岐やほかのツールであるものはここには入らない。
        /// </summary>
        private static IEnumerable<Aggregated> Aggregations(
            ToolMap map,
            IDictionary<string, TypeRoleRecord> byType,
            IDictionary<string, string> toolNames,
            InventoryRecord inventory,
            TypeRoleTable roles)
        {
            IDictionary<string, IList<string>> concrete = ElementCollectionEvidence.ConcreteTypes(
                inventory,
                roles.Types.ToDictionary(
                    t => TypeDefinitionName.OfElement(t.TypeName),
                    t => t.Role,
                    StringComparer.Ordinal));
            HashSet<string> dispatched = new HashSet<string>(
                toolNames.Values, StringComparer.Ordinal);
            Dictionary<string, TypeRoleRecord> holders =
                new Dictionary<string, TypeRoleRecord>(StringComparer.Ordinal);
            List<KeyValuePair<string, ToolMapRow>> named =
                new List<KeyValuePair<string, ToolMapRow>>();
            foreach (ToolMapRow row in map.Rows.Where(r => r.EmbeddedIn != null))
            {
                string declaring = DeclaringTypeOf(row.SignatureKey);
                TypeRoleRecord owner;
                if (!byType.TryGetValue(declaring, out owner)
                    || !TypeRoleRecord.HasIndependentTool(owner.Role))
                {
                    continue;
                }

                // 抽象の型を並べるリストでは、具象の型の項目はそのリストのツールへ集まる。
                foreach (TypeRoleRecord holder in Holders(owner, declaring, byType, concrete))
                {
                    ISet<string> aggregations = AggregationToolRule.Names(new[] { holder });
                    foreach (string embedded in row.EmbeddedIn
                        .Where(e => aggregations.Contains(e) && !dispatched.Contains(e)))
                    {
                        holders[embedded] = holder;
                        named.Add(new KeyValuePair<string, ToolMapRow>(embedded, row));
                    }
                }
            }

            return named.GroupBy(e => e.Key, e => e.Value, StringComparer.Ordinal)
                .OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => new Aggregated(g.Key, holders[g.Key], g.ToList()));
        }

        /// <summary>
        /// その行の項目を集めうる型。宣言型そのものと、宣言型を具象として並べる抽象の型である。
        /// </summary>
        private static IEnumerable<TypeRoleRecord> Holders(
            TypeRoleRecord owner,
            string declaring,
            IDictionary<string, TypeRoleRecord> byType,
            IDictionary<string, IList<string>> concrete)
        {
            return new[] { owner }.Concat(concrete
                .Where(c => c.Value.Contains(declaring, StringComparer.Ordinal))
                .Select(c => c.Key)
                .Where(byType.ContainsKey)
                .Select(t => byType[t]));
        }

        /// <summary>項目を集めるツール1件の材料。</summary>
        private sealed class Aggregated
        {
            public Aggregated(string tool, TypeRoleRecord holder, IList<ToolMapRow> rows)
            {
                Tool = tool;
                Holder = holder;
                Rows = rows;
            }

            public string Tool { get; }

            /// <summary>そのツールの名前を導く型。</summary>
            public TypeRoleRecord Holder { get; }

            /// <summary>項目を持ち込む行。</summary>
            public IList<ToolMapRow> Rows { get; }
        }

        /// <summary>
        /// 所有するリストの要素が持つ、追加と削除と、在る要素をハンドルで指すツールごとの要素の型の
        /// 役割。これらのツールも行を持たず、そのリストの行が表へ載ることで現れる。
        /// </summary>
        private static IDictionary<string, TypeRoleRecord> ElementTools(
            ToolMap map,
            IDictionary<string, SignatureRecord> signatures,
            TypeRoleTable roles,
            InventoryRecord inventory)
        {
            Dictionary<string, TypeRoleRecord> tools =
                new Dictionary<string, TypeRoleRecord>(StringComparer.Ordinal);
            foreach (TypeRoleRecord element in
                ElementToolRule.Elements(map, signatures, roles).Values)
            {
                foreach (string tool in ElementToolRule.Of(element))
                {
                    tools[tool] = element;
                }
            }

            IDictionary<string, TypeRole> roleOf = roles.Types.ToDictionary(
                t => TypeDefinitionName.OfElement(t.TypeName), t => t.Role, StringComparer.Ordinal);
            foreach (TypeRoleRecord element in ElementToolRule.Holdings(
                map,
                signatures,
                roles,
                HandleIssuanceEvidence.Made(
                    map,
                    signatures,
                    ElementCollectionEvidence.ConcreteTypes(inventory, roleOf)),
                ElementPathEvidence.Issued(inventory, roles)).Values)
            {
                tools[ElementToolRule.Holding(element)] = element;
            }

            return tools;
        }

        /// <summary>その要素の型を並べる、所有するリストの行。</summary>
        private static IList<ToolMapRow> Owning(
            ToolMap map,
            IDictionary<string, SignatureRecord> signatures,
            TypeRoleTable roles,
            TypeRoleRecord element)
        {
            ISet<string> keys = new HashSet<string>(
                ElementToolRule.Elements(map, signatures, roles)
                    .Where(e => string.Equals(
                        e.Value.TypeName, element.TypeName, StringComparison.Ordinal))
                    .Select(e => e.Key),
                StringComparer.Ordinal);

            return map.Rows.Where(r => keys.Contains(r.SignatureKey))
                .OrderBy(r => r.SignatureKey, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>行キーが指すメンバーの宣言型。型役割表を引く鍵の形にそろえる。</summary>
        private static string DeclaringTypeOf(string signatureKey)
        {
            int open = signatureKey.IndexOf('(');
            string head = open < 0 ? signatureKey : signatureKey.Substring(0, open);
            int dot = head.LastIndexOf('.');

            return TypeDefinitionName.OfElement(dot < 0 ? head : head.Substring(0, dot));
        }

        private static ToolDescriptionMaterial Material(
            string tool,
            IList<ToolMapRow> rows,
            ToolMap map,
            IDictionary<string, TypeRoleRecord> byType,
            IDictionary<string, string> japanese,
            IDictionary<string, SignatureRecord> signatures,
            IDictionary<string, string> contractNotes,
            IDictionary<string, string> methodNotes,
            IDictionary<string, string> propertyNotes,
            TypeRoleRecord named,
            IDictionary<string, ToolSchema> schemasByTool,
            ISet<string> listedTypes,
            IDictionary<string, string> heldNotes,
            IDictionary<string, IList<string>> makers,
            IDictionary<string, IndexTerm> madeTerms,
            IDictionary<string, ISet<string>> unread)
        {
            SignatureRecord signature = named == null
                ? OneType(tool, rows, signatures)
                : Signature(rows[0].SignatureKey, signatures);
            TypeRoleRecord role = named ?? Role(signature.DeclaringType, byType, tool);
            string group = ToolGroups.TokenOf(role.Group);
            string qualifier = Qualifier(tool, group, role);
            string action = ActionWord(tool, group, qualifier);
            ISet<string> skipped;
            if (unread == null || !unread.TryGetValue(tool, out skipped))
            {
                skipped = new HashSet<string>(StringComparer.Ordinal);
            }

            IList<ToolMapRow> described = rows
                .Where(r => !skipped.Contains(
                    SdkShapeEvidence.MemberNameOf(Signature(r.SignatureKey, signatures).MemberName)))
                .ToList();
            IList<string> made;
            string usage = Usage(
                tool,
                schemasByTool,
                listedTypes.Contains(
                    TypeDefinitionName.OfElement(
                        named == null ? signature.DeclaringType : named.TypeName)),
                heldNotes);
            ToolSchema schema;
            if (string.Equals(action, CloneAction, StringComparison.Ordinal)
                && schemasByTool.TryGetValue(tool, out schema))
            {
                usage = (usage ?? string.Empty) + ToolUsageNoteRule.Copies(
                    schema, makers.Values.Any(m => m.Contains(tool)));
            }

            return new ToolDescriptionMaterial(
                tool,
                group,
                action,
                qualifier,
                role.ElementNoun,
                signature.DeclaringType,
                Joined(described.Select(r => Contract(r.SignatureKey, contractNotes))),
                Joined(described.Select(r => Note(
                    Signature(r.SignatureKey, signatures), methodNotes, propertyNotes))),
                usage,
                IndexTerms(tool, map, japanese, signatures, madeTerms, unread),
                makers.TryGetValue(tool, out made) ? made : null);
        }

        /// <summary>そのツールの呼び方。スキーマ正本に無いツールでは null。</summary>
        private static string Usage(
            string tool,
            IDictionary<string, ToolSchema> schemasByTool,
            bool listedUnderParents,
            IDictionary<string, string> heldNotes)
        {
            ToolSchema schema;
            string held;

            return schemasByTool.TryGetValue(tool, out schema)
                ? ToolUsageNoteRule.Compose(
                    schema,
                    listedUnderParents,
                    heldNotes.TryGetValue(tool, out held) ? held : null)
                : null;
        }

        /// <summary>そのシグネチャの契約注記。持たなければ null。</summary>
        private static string Contract(string signatureKey, IDictionary<string, string> notes)
        {
            string note;

            return notes.TryGetValue(signatureKey, out note) ? note : null;
        }

        // 出所修飾は要素名詞を後置したもの。単数形と複数形のどちらでも後置になりうる。
        private static string Qualifier(string tool, string group, TypeRoleRecord role)
        {
            foreach (string noun in new[] { role.ElementNounPlural, role.ElementNoun })
            {
                if (noun != null && tool.EndsWith("_" + noun, StringComparison.Ordinal)
                    && tool.Length > group.Length + noun.Length + 2)
                {
                    return noun;
                }
            }

            return null;
        }

        private static string ActionWord(string tool, string group, string qualifier)
        {
            string word = tool.Substring(group.Length + 1);
            return qualifier == null
                ? word
                : word.Substring(0, word.Length - qualifier.Length - 1);
        }

        /// <summary>そのツールの行が指す1つの宣言型。違う型の行が混じっていれば止める。</summary>
        private static SignatureRecord OneType(
            string tool, IList<ToolMapRow> rows, IDictionary<string, SignatureRecord> signatures)
        {
            SignatureRecord first = Signature(rows[0].SignatureKey, signatures);
            foreach (ToolMapRow row in rows)
            {
                SignatureRecord signature = Signature(row.SignatureKey, signatures);
                if (!string.Equals(signature.DeclaringType, first.DeclaringType, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        "1つのツールの行が違う宣言型を指している: " + tool + "("
                            + first.DeclaringType + " と " + signature.DeclaringType + ")");
                }
            }

            return first;
        }

        // 索引語は、そのツールが返すハンドルの要素の種類と、そのツールへ埋め込まれた項目の名前と日本語名。
        private static IList<IndexTerm> IndexTerms(
            string tool,
            ToolMap map,
            IDictionary<string, string> japanese,
            IDictionary<string, SignatureRecord> signatures,
            IDictionary<string, IndexTerm> madeTerms,
            IDictionary<string, ISet<string>> unread)
        {
            ISet<string> skipped;
            if (unread == null || !unread.TryGetValue(tool, out skipped))
            {
                skipped = new HashSet<string>(StringComparer.Ordinal);
            }

            List<IndexTerm> terms = new List<IndexTerm>();
            IndexTerm made;
            if (madeTerms.TryGetValue(tool, out made))
            {
                terms.Add(made);
            }

            foreach (ToolMapRow row in map.Rows
                .Where(r => r.EmbeddedIn != null && r.EmbeddedIn.Contains(tool, StringComparer.Ordinal))
                .OrderBy(r => r.SignatureKey, StringComparer.Ordinal))
            {
                SignatureRecord signature = Signature(row.SignatureKey, signatures);
                if (skipped.Contains(SdkShapeEvidence.MemberNameOf(signature.MemberName)))
                {
                    continue;
                }

                string name;
                if (!japanese.TryGetValue(row.SignatureKey, out name))
                {
                    throw new InvalidOperationException(
                        "埋め込んだ項目の日本語名が無い: " + row.SignatureKey);
                }

                terms.Add(new IndexTerm(
                    SdkShapeEvidence.MemberNameOf(signature.MemberName), name));
            }

            return terms;
        }

        private static string Note(
            SignatureRecord signature,
            IDictionary<string, string> methodNotes,
            IDictionary<string, string> propertyNotes)
        {
            string note;
            if (signature.MemberKind == MemberKind.Method)
            {
                return methodNotes.TryGetValue(DocumentNoteReader.MemberName(signature), out note)
                    ? note
                    : null;
            }

            if (signature.MemberKind != MemberKind.Property
                && signature.MemberKind != MemberKind.Field)
            {
                return null;
            }

            return propertyNotes.TryGetValue(
                DocumentNoteReader.MemberName(signature.DeclaringType, signature.MemberName), out note)
                ? note
                : null;
        }

        /// <summary>
        /// 値を持つメンバーの行キーごとの日本語名。名前を付けた項目は正本から採り、ほかは
        /// 記載から採る。
        /// </summary>
        private static IDictionary<string, string> JapaneseNames(
            IList<PropertyNameRecord> names,
            IDictionary<string, SignatureRecord> signatures,
            IDictionary<string, string> propertyNotes)
        {
            IDictionary<string, string> authored = names.ToDictionary(
                n => n.DeclaringType + "|" + n.MemberName, n => n.JapaneseName, StringComparer.Ordinal);
            Dictionary<string, string> japanese = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (SignatureRecord signature in signatures.Values
                .Where(s => s.MemberKind == MemberKind.Property
                    || s.MemberKind == MemberKind.Field))
            {
                string name;
                if (!authored.TryGetValue(
                        signature.DeclaringType + "|" + signature.MemberName, out name)
                    && !propertyNotes.TryGetValue(
                        DocumentNoteReader.MemberName(
                            signature.DeclaringType, signature.MemberName),
                        out name))
                {
                    continue;
                }

                japanese[signature.Key] = name;
            }

            return japanese;
        }

        private static string Joined(IEnumerable<string> notes)
        {
            string[] kept = notes.Where(n => n != null && n.Trim().Length != 0)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(n => n, StringComparer.Ordinal)
                .ToArray();
            return kept.Length == 0 ? null : string.Join("。", kept);
        }

        private static SignatureRecord Signature(
            string key, IDictionary<string, SignatureRecord> signatures)
        {
            SignatureRecord signature;
            if (!signatures.TryGetValue(key, out signature))
            {
                throw new InvalidOperationException("配布物に無いシグネチャを指している: " + key);
            }

            return signature;
        }

        private static TypeRoleRecord Role(
            string typeName, IDictionary<string, TypeRoleRecord> byType, string tool)
        {
            TypeRoleRecord role;
            if (!byType.TryGetValue(TypeDefinitionName.OfElement(typeName), out role))
            {
                throw new InvalidOperationException(
                    "型役割表に無い型のツールがある: " + tool + "(" + typeName + ")");
            }

            if (string.IsNullOrEmpty(role.ElementNoun))
            {
                throw new InvalidOperationException(
                    "要素名詞を持たない型のツールがある: " + tool + "(" + typeName + ")");
            }

            if (role.Group == CapabilityOwner.None)
            {
                throw new InvalidOperationException(
                    "担当群を持たない型のツールがある: " + tool + "(" + typeName + ")");
            }

            return role;
        }
    }
}
