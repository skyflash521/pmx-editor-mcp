using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using PEPlugin;
using PEPlugin.Pmx;

namespace PmxEditorMcp
{
    /// <summary>
    /// 要素の種類1つ。<c>kind</c> が取る値ごとに、並びの在りかと、要素の作り方と複製の仕方を持つ。
    /// 並びを持つ相手は、PMXが直に並べる種類ではPMXそのもの、そうでなければ親の要素である。
    /// </summary>
    public sealed class ElementKind
    {
        private readonly Func<object, IList<object>> _items;

        private readonly Func<object, int> _count;

        private readonly Action<object, IList<object>> _replace;

        private readonly Func<object, object> _create;

        private readonly Func<object, object> _clone;

        internal ElementKind(
            string name,
            ElementKind owner,
            Func<object, IList<object>> items,
            Action<object, IList<object>> replace,
            Func<object, object> create,
            Func<object, object> clone,
            Func<object, int> count = null)
        {
            Name = name;
            Owner = owner;
            _items = items;
            _count = count ?? (held => items(held).Count);
            _replace = replace;
            _create = create;
            _clone = clone;
        }

        /// <summary><c>kind</c> が取る値。</summary>
        public string Name { get; }

        /// <summary>並びを持つ親の種類。PMXが直に並べる種類では null。</summary>
        public ElementKind Owner { get; }

        /// <summary>その相手が並べている要素。並びそのものではなく写しを返す。</summary>
        public IList<object> Items(object owner)
        {
            if (owner == null)
            {
                throw new ArgumentNullException(nameof(owner));
            }

            return _items(owner);
        }

        /// <summary>その相手が並べている要素の数。</summary>
        public int Count(object owner)
        {
            if (owner == null)
            {
                throw new ArgumentNullException(nameof(owner));
            }

            return _count(owner);
        }

        public void Replace(object owner, IList<object> items)
        {
            if (owner == null)
            {
                throw new ArgumentNullException(nameof(owner));
            }

            if (items == null)
            {
                throw new ArgumentNullException(nameof(items));
            }

            _replace(owner, items);
        }

        /// <summary>
        /// この種類の要素を1つ作る。ほかの要素を指して初めて意味を持つ種類では null を返す。指す先の
        /// 無い要素は、モデルへ書き戻すときに落ちる。
        /// </summary>
        public object Create(object builder, object owner)
        {
            if (builder == null)
            {
                throw new ArgumentNullException(nameof(builder));
            }

            return _create == null ? null : _create(builder);
        }

        public object CloneOf(object item)
        {
            if (item == null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            return _clone(item);
        }
    }

    /// <summary>
    /// 組み立てたツールが <c>kind</c> で受け取る要素の種類の表。名前から種類を引き、知らない名前は
    /// 受け取れる名前を並べて拒否する。
    /// </summary>
    public static class ElementKinds
    {
        public const string KindName = "kind";

        public const string Vertex = "vertex";

        public const string Face = "face";

        public const string Material = "material";

        public const string Bone = "bone";

        public const string IkLink = "ikLink";

        public const string Morph = "morph";

        public const string MorphOffset = "morphOffset";

        public const string Node = "node";

        public const string NodeItem = "nodeItem";

        public const string Body = "body";

        public const string Joint = "joint";

        public const string SoftBody = "softBody";

        public const string SoftBodyAnchor = "softBodyAnchor";

        private static readonly IList<ElementKind> Table = Build();

        /// <summary>受け取れる種類の名前。スキーマが並べる順。</summary>
        public static IList<string> Names
        {
            get
            {
                return new ReadOnlyCollection<string>(Table.Select(k => k.Name).ToList());
            }
        }

        /// <summary>名前から種類を引く。知らない名前なら偽で、拒否の説明を渡す。</summary>
        public static bool TryResolve(object given, out ElementKind kind, out string message)
        {
            kind = null;
            message = null;
            string name = given as string;
            if (name != null)
            {
                kind = Table.FirstOrDefault(k => string.Equals(k.Name, name, StringComparison.Ordinal));
            }

            if (kind != null)
            {
                return true;
            }

            message = KindName + " は次のどれかでなければならない: "
                + string.Join("・", Names.ToArray());

            return false;
        }

        /// <summary>その種類の並びを持つ相手を、PMXから集める。親を持たない種類ではPMX自身。</summary>
        public static IList<object> Owners(object pmx, ElementKind kind)
        {
            if (pmx == null)
            {
                throw new ArgumentNullException(nameof(pmx));
            }

            if (kind == null)
            {
                throw new ArgumentNullException(nameof(kind));
            }

            if (kind.Owner == null)
            {
                return new object[] { pmx };
            }

            List<object> owners = new List<object>();
            foreach (object holder in Owners(pmx, kind.Owner))
            {
                owners.AddRange(kind.Owner.Items(holder));
            }

            return owners;
        }

        private static IList<ElementKind> Build()
        {
            ElementKind material = Rooted(
                Material,
                pmx => ((IPXPmx)pmx).Material,
                builder => builder.Material());
            ElementKind bone = Rooted(
                Bone,
                pmx => ((IPXPmx)pmx).Bone,
                builder => builder.Bone());
            ElementKind morph = Rooted(
                Morph,
                pmx => ((IPXPmx)pmx).Morph,
                builder => builder.Morph());
            ElementKind node = new ElementKind(
                Node,
                null,
                pmx => ReferenceCleanup.Nodes(pmx).Cast<object>().ToList(),
                PutNodes,
                builder => ((IPXPmxBuilder)builder).Node(),
                Copy);
            ElementKind softBody = Rooted(
                SoftBody,
                pmx => ((IPXPmx)pmx).SoftBody,
                builder => builder.SoftBody());

            return new ReadOnlyCollection<ElementKind>(new List<ElementKind>
            {
                Rooted(Vertex, pmx => ((IPXPmx)pmx).Vertex, builder => builder.Vertex()),
                Owned(Face, material, owner => ((IPXMaterial)owner).Faces),
                material,
                bone,
                Owned(IkLink, bone, owner => ((IPXBone)owner).IK.Links),
                morph,
                Owned(MorphOffset, morph, owner => ((IPXMorph)owner).Offsets),
                node,
                Owned(NodeItem, node, owner => ((IPXNode)owner).Items),
                Rooted(Body, pmx => ((IPXPmx)pmx).Body, builder => builder.Body()),
                Rooted(Joint, pmx => ((IPXPmx)pmx).Joint, builder => builder.Joint()),
                softBody,
                Owned(SoftBodyAnchor, softBody, owner => ((IPXSoftBody)owner).Anchors),
            });
        }

        private static ElementKind Rooted<T>(
            string name, Func<object, IList<T>> list, Func<IPXPmxBuilder, T> create)
        {
            return new ElementKind(
                name,
                null,
                Taken(list),
                Put(list),
                builder => create((IPXPmxBuilder)builder),
                Copy,
                pmx => list(pmx).Count);
        }

        private static ElementKind Owned<T>(
            string name, ElementKind owner, Func<object, IList<T>> list)
        {
            return new ElementKind(name, owner, Taken(list), Put(list), null, Copy, held => list(held).Count);
        }

        private static Func<object, IList<object>> Taken<T>(Func<object, IList<T>> list)
        {
            return owner => list(owner).Cast<object>().ToList();
        }

        private static Action<object, IList<object>> Put<T>(Func<object, IList<T>> list)
        {
            return (owner, items) =>
            {
                IList<T> held = list(owner);
                held.Clear();
                foreach (object item in items)
                {
                    held.Add((T)item);
                }
            };
        }

        /// <summary>
        /// 先頭の2つはRoot枠と表情枠で、取り除くことも動かすこともできない。
        /// その2つが先頭に居ない並びは <see cref="ArgumentException"/> で拒否する。
        /// </summary>
        private static void PutNodes(object owner, IList<object> items)
        {
            IPXPmx model = (IPXPmx)owner;
            object[] ahead = { model.RootNode, model.ExpressionNode };
            for (int at = 0; at < ahead.Length; at++)
            {
                if (items.Count <= at || !ReferenceEquals(items[at], ahead[at]))
                {
                    throw new ArgumentException(
                        "先頭の" + ahead.Length
                            + "件はRoot枠と表情枠で、取り除くことも動かすこともできない。",
                        nameof(items));
                }
            }

            IList<IPXNode> held = model.Node;
            IList<IPXNode> ordinary = SdkList.Without(held, ahead);
            List<IPXNode> system = held.Where(node => !ordinary.Contains(node)).ToList();
            held.Clear();
            foreach (IPXNode node in system)
            {
                held.Add(node);
            }

            for (int at = ahead.Length; at < items.Count; at++)
            {
                held.Add((IPXNode)items[at]);
            }
        }

        private static object Copy(object item)
        {
            return ((ICloneable)item).Clone();
        }
    }

    /// <summary>
    /// <c>kind</c> と親の指定を読み、その種類の並びを持つ相手を解く。親を持たない種類ではPMX自身
    /// ひとつが相手で、親の指定は受け取らない。
    /// </summary>
    public static class ElementScope
    {
        public static IList<string> Names
        {
            get
            {
                return new ReadOnlyCollection<string>(new List<string>
                {
                    ElementKinds.KindName,
                    TargetNames.Parent.Indices,
                    TargetNames.Parent.Range,
                    TargetNames.Parent.All,
                });
            }
        }

        /// <summary>
        /// 解いた相手を渡す。<paramref name="kind"/> が親を持つ種類のときだけ、親の指定を読む。
        /// 解けなければ偽で、拒否の内容を渡す。
        /// </summary>
        public static bool TryTake(
            McpMethodContext context,
            object pmx,
            out ElementKind kind,
            out IList<object> owners,
            out string code,
            out string message)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (pmx == null)
            {
                throw new ArgumentNullException(nameof(pmx));
            }

            kind = null;
            owners = null;
            code = ToolEnvelope.InvalidArgument;
            object given;
            context.Params.TryGetValue(ElementKinds.KindName, out given);
            if (!ElementKinds.TryResolve(given, out kind, out message))
            {
                return false;
            }

            if (context.Params.ContainsKey(TargetNames.Parent.Handles))
            {
                message = TargetNames.Parent.Handles + " は受け取らない。親は位置で指す。";

                return false;
            }

            TargetRequest request;
            if (!TargetInput.TryTake(
                context.Params, TargetNames.Parent, false, out request, out code, out message))
            {
                return false;
            }

            IList<object> all = ElementKinds.Owners(pmx, kind);
            if (TargetInput.Numbers(context.Params, TargetNames.Element))
            {
                if (!TryNumberedKind(kind.Name, request, out message))
                {
                    code = ToolEnvelope.InvalidArgument;

                    return false;
                }

                owners = all;

                return true;
            }

            if (kind.Owner == null)
            {
                if (TargetSelection.Points(request))
                {
                    code = ToolEnvelope.InvalidArgument;
                    message = kind.Name + " はPMXが直に並べる種類なので、親の指定を受け取らない。";

                    return false;
                }

                owners = all;

                return true;
            }

            ResolvedTargets resolved;
            if (!TargetSelection.TryResolve(
                request,
                TargetForm.Indices | TargetForm.Range | TargetForm.All,
                all.Count,
                id => false,
                out resolved,
                out code,
                out message,
                TargetNames.Parent))
            {
                return false;
            }

            owners = resolved.Indices.Select(at => all[at]).ToList();

            return true;
        }

        public static bool TryMaterials(
            McpMethodContext context,
            IList<int> faceCounts,
            out IList<int> materials,
            out string code,
            out string message)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            materials = null;
            TargetRequest request;
            if (TargetInput.Numbers(context.Params, TargetNames.Element))
            {
                if (!TargetInput.TryTake(
                    context.Params, TargetNames.Parent, false, out request, out code, out message))
                {
                    return false;
                }

                if (!TryNumberedKind(ElementKinds.Face, request, out message))
                {
                    code = ToolEnvelope.InvalidArgument;

                    return false;
                }

                materials = Enumerable.Range(0, faceCounts.Count).ToList();

                return true;
            }

            return TargetInput.TryPositions(
                context.Params,
                TargetNames.Parent,
                faceCounts.Count,
                out materials,
                out code,
                out message);
        }

        private static string NumbersName
        {
            get { return TargetNames.Element.Numbered + "・" + TargetNames.Element.NumberedRanges; }
        }

        private static bool TryNumberedKind(
            string kind, TargetRequest parents, out string message)
        {
            message = null;
            if (!string.Equals(kind, ElementKinds.Face, StringComparison.Ordinal))
            {
                message = NumbersName + " で指せる種類ではない: " + kind
                    + "。面だけを指せる。";

                return false;
            }

            if (TargetSelection.Points(parents))
            {
                message = NumbersName
                    + " は親の指し方と一緒に渡せない。全部の材質の面を材質の順につないだ列の位置で指す。";

                return false;
            }

            return true;
        }

        /// <summary>
        /// 指した材質ごとに、その材質の面の並びの中で指した面の位置を解く。<paramref name="counts"/> は
        /// 材質ごとの面の数で、材質の並びの順に渡す。<paramref name="owners"/> は解く材質の位置。
        /// 面の通し番号で指したときは、番号を一度だけ解いて材質ごとに分ける。画面の選択で指すときは、
        /// モデル全体で数えた選択のうちその材質のものを採る。選択がほかの材質にだけあるときは、
        /// その材質からは1つも採らない。
        /// </summary>
        public static bool TryFacePositions(
            McpMethodContext context,
            IList<int> counts,
            IList<int> owners,
            out IList<IList<int>> positions,
            out string code,
            out string message,
            bool listed = false)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (counts == null)
            {
                throw new ArgumentNullException(nameof(counts));
            }

            if (owners == null)
            {
                throw new ArgumentNullException(nameof(owners));
            }

            positions = null;
            if (TargetInput.Numbers(context.Params, TargetNames.Element))
            {
                TargetRequest request;
                ResolvedTargets resolved;
                if (!TargetInput.TryTake(
                        context.Params, TargetNames.Element, false, out request, out code, out message)
                    || !TargetSelection.TryResolve(
                        request,
                        TargetForm.Numbered,
                        counts.Sum(),
                        id => false,
                        out resolved,
                        out code,
                        out message,
                        TargetNames.Element))
                {
                    return false;
                }

                IList<IList<int>> split = Split(resolved.Indices, counts, listed);
                positions = owners.Select(owner => split[owner]).ToList();

                return true;
            }

            List<IList<int>> taken = new List<IList<int>>();
            foreach (int owner in owners)
            {
                IList<int> chosen;
                if (!TryFacePositionsOf(context, counts, owner, listed, out chosen, out code, out message))
                {
                    return false;
                }

                taken.Add(chosen);
            }

            positions = taken;
            code = null;
            message = null;

            return true;
        }

        /// <summary>
        /// モデル全体で数えた面の通し番号を、材質ごとの面の並びの中の位置へ分ける。
        /// <paramref name="counts"/> は材質ごとの面の数で、材質の並びの順に渡す。
        /// </summary>
        public static IList<IList<int>> Split(
            IEnumerable<int> numbers, IList<int> counts, bool listed = false)
        {
            if (numbers == null)
            {
                throw new ArgumentNullException(nameof(numbers));
            }

            if (counts == null)
            {
                throw new ArgumentNullException(nameof(counts));
            }

            int[] starts = new int[counts.Count];
            for (int at = 1; at < starts.Length; at++)
            {
                starts[at] = starts[at - 1] + counts[at - 1];
            }

            List<int>[] split = counts.Select(count => new List<int>()).ToArray();
            foreach (int number in numbers)
            {
                int at = Array.BinarySearch(starts, number);
                at = at < 0 ? ~at - 1 : at;
                while (at + 1 < starts.Length && starts[at + 1] <= number)
                {
                    at++;
                }

                split[at].Add(number - starts[at]);
            }

            if (!listed)
            {
                foreach (List<int> positions in split)
                {
                    positions.Sort();
                }
            }

            return split;
        }

        private static bool TryFacePositionsOf(
            McpMethodContext context,
            IList<int> counts,
            int owner,
            bool listed,
            out IList<int> positions,
            out string code,
            out string message)
        {
            ScreenPick picked = context.Screen.PickFaces(counts, owner);
            if (TargetInput.TryPositions(
                context.Params,
                TargetNames.Element,
                counts[owner],
                out positions,
                out code,
                out message,
                picked,
                listed))
            {
                return true;
            }

            if (code == ToolEnvelope.NotApplicable && context.Screen.TakenFaces(counts).Count != 0)
            {
                positions = new int[0];
                code = null;
                message = null;

                return true;
            }

            return false;
        }

        /// <summary>
        /// 指した相手ごとに、その相手の並びの中で指した要素の位置を解く。解けなければ偽で、
        /// 拒否の内容を渡す。
        /// </summary>
        public static bool TryPositions(
            McpMethodContext context,
            object pmx,
            ElementKind kind,
            IList<object> owners,
            out IList<IList<int>> positions,
            out string code,
            out string message,
            bool listed = false)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (pmx == null)
            {
                throw new ArgumentNullException(nameof(pmx));
            }

            if (kind == null)
            {
                throw new ArgumentNullException(nameof(kind));
            }

            if (owners == null)
            {
                throw new ArgumentNullException(nameof(owners));
            }

            positions = null;
            if (kind.Owner != null && string.Equals(kind.Name, ElementKinds.Face, StringComparison.Ordinal))
            {
                IList<object> all = kind.Owner.Items(pmx);
                Dictionary<object, int> places = new Dictionary<object, int>(ReferenceComparer<object>.Instance);
                for (int at = 0; at < all.Count; at++)
                {
                    places[all[at]] = at;
                }

                ElementKind faces = kind;

                return TryFacePositions(
                    context,
                    all.Select(material => faces.Count(material)).ToList(),
                    owners.Select(owner => places[owner]).ToList(),
                    out positions,
                    out code,
                    out message,
                    listed);
            }

            List<IList<int>> taken = new List<IList<int>>();
            foreach (object owner in owners)
            {
                int count = kind.Count(owner);
                ScreenPick picked = kind.Owner == null ? context.Screen.Pick(kind.Name, count) : null;
                if (picked == null && context.Params.ContainsKey(TargetNames.Element.Selected))
                {
                    code = ToolEnvelope.InvalidArgument;
                    message = kind.Owner == null
                        ? TargetNames.Element.Selected + " で指せる種類ではない: " + kind.Name
                            + "。画面が選べるのは "
                            + string.Join("・", ScreenTargets.Kinds.ToArray()) + " である。"
                        : TargetNames.Element.Selected + " が指す位置はモデル全体で数えるが、"
                            + kind.Name + " は " + kind.Owner.Name + " ごとに数える並びである。"
                            + TargetNames.Element.Indices + "・" + TargetNames.Element.Range + "・"
                            + TargetNames.Element.Ranges + "・" + TargetNames.Element.All + " で指す。";

                    return false;
                }

                IList<int> chosen;
                if (!TargetInput.TryPositions(
                    context.Params,
                    TargetNames.Element,
                    count,
                    out chosen,
                    out code,
                    out message,
                    picked,
                    listed))
                {
                    return false;
                }

                taken.Add(chosen);
            }

            positions = taken;
            code = null;
            message = null;

            return true;
        }
    }
}
