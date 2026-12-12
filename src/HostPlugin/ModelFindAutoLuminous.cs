using System;
using System.Collections.Generic;
using System.Linq;
using PEPlugin.Pmx;

namespace PmxEditorMcp
{
    public static class ModelFindAutoLuminous
    {
        public const string ToolName = "model_find_auto_luminous";

        public const string OffsetName = "offset";

        public const string LimitName = "limit";

        public const string VertexCountName = "vertexCount";

        public const string VertexRunsName = "vertexRuns";

        public const string TotalName = "total";

        public const string NextOffsetName = "nextOffset";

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

            methods.Add(ToolName, edit.Read(new[] { OffsetName, LimitName }, Run));
        }

        private static ComposedEditResult Run(McpMethodContext context, object pmx)
        {
            IPXPmx model = (IPXPmx)pmx;
            int offset = 0;
            int limit = int.MaxValue;
            string message;
            if (!ComposedInput.TryNumber(context, OffsetName, 0, ref offset, out message)
                || !ComposedInput.TryNumber(context, LimitName, 1, ref limit, out message))
            {
                return ComposedEditResult.Refuse(ToolEnvelope.InvalidArgument, message);
            }

            int[] luminous = Enumerable.Range(0, model.Vertex.Count)
                .Where(at => AutoLuminousCode.IsLuminous(model.Vertex[at]))
                .ToArray();
            object[] runs = PositionRuns.Joined(luminous).ToArray();
            Page<object> page;
            if (!Paging.TryTake(
                    runs,
                    offset,
                    limit,
                    ResponseSize.ValueChars(context.BudgetChars),
                    taken => ResponseSize.Serializer
                        .Serialize(Valued(luminous.Length, runs.Length, offset, taken))
                        .Length,
                    out page))
            {
                return ComposedEditResult.Refuse(
                    ToolEnvelope.ResponseTooLarge, "値の枠に1件も収まらない。");
            }

            return ComposedEditResult.Complete(
                Valued(luminous.Length, runs.Length, offset, page.Items), page.Warnings);
        }

        private static IDictionary<string, object> Valued(
            int vertexCount, int total, int offset, IList<object> taken)
        {
            Dictionary<string, object> value = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                { VertexCountName, vertexCount },
                { VertexRunsName, taken.ToArray() },
                { TotalName, total },
            };
            int next = Math.Min(offset, total) + taken.Count;
            if (next < total)
            {
                value.Add(NextOffsetName, next);
            }

            return value;
        }
    }
}
