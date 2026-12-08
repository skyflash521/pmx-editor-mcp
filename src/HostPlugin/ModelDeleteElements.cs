using System;
using System.Collections.Generic;
using System.Linq;

namespace PmxEditorMcp
{
    public static class ModelDeleteElements
    {
        public const string ToolName = "model_delete_elements";

        public const string RemovedName = "removed";

        public const string FollowingName = "following";

        public const string KindName = "kind";

        public const string RepairedName = "repaired";

        public static void AddTo(McpMethodTable methods, ComposedEdit edit)
        {
            if (methods == null)
            {
                throw new ArgumentNullException(nameof(methods));
            }

            if (edit == null)
            {
                throw new ArgumentNullException(nameof(edit));
            }

            List<string> known = new List<string>(ElementScope.Names)
            {
                TargetNames.Element.Indices,
                TargetNames.Element.Range,
                TargetNames.Element.Ranges,
                TargetNames.Element.All,
                TargetNames.Element.Selected,
                TargetNames.Element.Numbered,
                TargetNames.Element.NumberedRanges,
                ReferenceCleanup.RelatedName,
            };
            methods.Add(ToolName, edit.Method(known, Run));
        }

        private static ComposedEditResult Run(McpMethodContext context, object pmx)
        {
            ElementKind kind;
            IList<object> owners;
            string code;
            string message;
            object given;
            RelatedHandling handling;
            context.Params.TryGetValue(ReferenceCleanup.RelatedName, out given);
            if (!ElementScope.TryTake(context, pmx, out kind, out owners, out code, out message))
            {
                return ComposedEditResult.Refuse(code, message);
            }

            if (!ReferenceCleanup.TryResolve(given, out handling, out message))
            {
                return ComposedEditResult.Refuse(ToolEnvelope.InvalidArgument, message);
            }

            IList<IList<int>> pointed;
            if (!ElementScope.TryPositions(context, pmx, kind, owners, out pointed, out code, out message))
            {
                return ComposedEditResult.Refuse(code, message);
            }

            Dictionary<object, IList<int>> chosen = new Dictionary<object, IList<int>>();
            List<object> going = new List<object>();
            for (int each = 0; each < owners.Count; each++)
            {
                object owner = owners[each];
                IList<int> positions = pointed[each];
                chosen.Add(owner, positions);
                IList<object> items = kind.Items(owner);
                going.AddRange(positions.Select(at => items[at]));
            }

            IDictionary<string, int> start = Sizes(pmx);
            IDictionary<string, IList<object>> following = handling == RelatedHandling.Cascade
                ? ReferenceCleanup.Following(pmx, kind, going)
                : new Dictionary<string, IList<object>>(StringComparer.Ordinal);
            foreach (KeyValuePair<object, IList<int>> pair in chosen)
            {
                Drop(kind, pair.Key, pair.Value);
            }

            foreach (KeyValuePair<string, IList<object>> dragged in following)
            {
                Drag(pmx, dragged.Key, dragged.Value);
            }

            int repaired = 0;
            if (handling != RelatedHandling.Keep)
            {
                IDictionary<string, int> swept = Sizes(pmx);
                repaired = ReferenceCleanup.Sweep(pmx)
                    - Sizes(pmx).Sum(after => swept[after.Key] - after.Value);
            }

            Dictionary<string, int> dropped = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, int> after in Sizes(pmx))
            {
                int lost = start[after.Key] - after.Value
                    - (string.Equals(after.Key, kind.Name, StringComparison.Ordinal) ? going.Count : 0);
                if (lost > 0)
                {
                    dropped.Add(after.Key, lost);
                }
            }

            return ComposedEditResult.Complete(
                new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    { RemovedName, going.Count },
                    { FollowingName, Counted(dropped) },
                    { RepairedName, repaired },
                });
        }

        private static void Drop(ElementKind kind, object owner, IList<int> positions)
        {
            IList<object> items = kind.Items(owner);
            HashSet<int> dropped = new HashSet<int>(positions);
            kind.Replace(owner, items.Where((item, at) => !dropped.Contains(at)).ToList());
        }

        private static void Drag(object pmx, string name, IList<object> going)
        {
            ElementKind kind;
            string message;
            if (!ElementKinds.TryResolve(name, out kind, out message))
            {
                throw new InvalidOperationException(message);
            }

            HashSet<object> dropped = new HashSet<object>(going, ReferenceComparer<object>.Instance);
            foreach (object owner in ElementKinds.Owners(pmx, kind))
            {
                IList<object> items = kind.Items(owner);
                kind.Replace(owner, items.Where(item => !dropped.Contains(item)).ToList());
            }
        }

        private static IDictionary<string, int> Sizes(object pmx)
        {
            Dictionary<string, int> sizes = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string name in ElementKinds.Names)
            {
                ElementKind kind;
                string message;
                if (!ElementKinds.TryResolve(name, out kind, out message))
                {
                    throw new InvalidOperationException(message);
                }

                sizes.Add(name, ElementKinds.Owners(pmx, kind).Sum(owner => kind.Count(owner)));
            }

            return sizes;
        }

        private static object[] Counted(IDictionary<string, int> dropped)
        {
            return ElementKinds.Names
                .Where(dropped.ContainsKey)
                .Select(name => (object)new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    { KindName, name },
                    { RemovedName, dropped[name] },
                })
                .ToArray();
        }
    }
}
