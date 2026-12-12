using System;
using System.Collections.Generic;
using System.Linq;
using PEPlugin;
using PEPlugin.Pmx;
using PEPlugin.SDX;

namespace PmxEditorMcp
{
    public static class ModelAddAutoLuminousMorphs
    {
        public const string ToolName = "model_add_auto_luminous_morphs";

        public const string NamesName = "names";

        public const string AddedName = "added";

        public const string SkippedName = "skipped";

        private const int OtherPanel = 4;

        public static IList<string> Names
        {
            get
            {
                return new[]
                {
                    "LightUp", "LightOff", "LightBlink", "LightBS", "LightUpE", "LightDuty", "LightMin", "LClockUp",
                    "LClockDown",
                };
            }
        }

        /// <summary><paramref name="builder"/> は新しい要素を作る相手を返す。</summary>
        public static void AddTo(McpMethodTable methods, ComposedEdit edit, Func<object> builder)
        {
            if (methods == null)
            {
                throw new ArgumentNullException(nameof(methods));
            }

            if (edit == null)
            {
                throw new ArgumentNullException(nameof(edit));
            }

            if (builder == null)
            {
                throw new ArgumentNullException(nameof(builder));
            }

            methods.Add(
                ToolName,
                edit.Method(
                    new[] { NamesName },
                    (context, pmx) => Run(context, (IPXPmx)pmx, (IPXPmxBuilder)builder())));
        }

        private static ComposedEditResult Run(McpMethodContext context, IPXPmx model, IPXPmxBuilder builder)
        {
            IList<string> wanted;
            string message;
            if (!TryNames(context, out wanted, out message))
            {
                return ComposedEditResult.Refuse(ToolEnvelope.InvalidArgument, message);
            }

            if (model.Vertex.Count == 0)
            {
                return ComposedEditResult.Refuse(
                    ToolEnvelope.NotApplicable, "頂点の無いモデルへはモーフを足せない。");
            }

            HashSet<string> held = new HashSet<string>(
                model.Morph.Select(morph => morph.Name), StringComparer.Ordinal);
            List<int> added = new List<int>();
            List<string> skipped = new List<string>();
            foreach (string name in Names.Where(name => wanted.Contains(name, StringComparer.Ordinal)))
            {
                if (held.Contains(name))
                {
                    skipped.Add(name);
                    continue;
                }

                IPXMorph morph = builder.Morph();
                morph.Kind = MorphKind.Vertex;
                morph.Name = name;
                morph.Panel = OtherPanel;
                morph.Offsets.Add(builder.VertexMorphOffset(model.Vertex[0], new V3(0f, 0f, 0f)));
                model.Morph.Add(morph);
                model.ExpressionNode.Items.Add(builder.MorphNodeItem(morph));
                added.Add(model.Morph.Count - 1);
            }

            Dictionary<string, object> value = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                { AddedName, added.ToArray() },
                { SkippedName, skipped.ToArray() },
            };

            return added.Count == 0
                ? ComposedEditResult.CompleteUntouched(value)
                : ComposedEditResult.Complete(value);
        }

        private static bool TryNames(McpMethodContext context, out IList<string> wanted, out string message)
        {
            wanted = Names;
            message = null;
            object given;
            if (!context.Params.TryGetValue(NamesName, out given))
            {
                return true;
            }

            message = NamesName + " は次の名前を重ねずに1つ以上並べたものでなければならない: "
                + string.Join("・", Names.ToArray());
            object[] listed = given as object[];
            if (listed == null || listed.Length == 0
                || listed.Any(name => !Names.Contains(name as string, StringComparer.Ordinal)))
            {
                return false;
            }

            List<string> taken = listed.Cast<string>().ToList();
            if (taken.Distinct(StringComparer.Ordinal).Count() != taken.Count)
            {
                return false;
            }

            wanted = taken;
            message = null;

            return true;
        }
    }
}
