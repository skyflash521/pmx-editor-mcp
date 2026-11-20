using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PEPlugin.Pmx;
using Vec = PmxEditorMcp.SurfaceGeometry.Vec;

namespace PmxEditorMcp
{
    public static class ModelFindUnpairedMirrorVertices
    {
        public const string ToolName = "model_find_unpaired_mirror_vertices";

        public const string CountName = "count";

        public const string InexactCountName = "inexactCount";

        public const string VerticesName = "vertices";

        public const string VertexName = "vertex";

        public const string GapName = "gap";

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

            List<string> known = new List<string>(ModelFindVertexBounds.VertexPointing)
            {
                ModelFindVertexBounds.MaterialIndicesName,
                ModelEditVertices.AxisName,
                ModelFindExposedVertices.OffsetName,
                ModelFindExposedVertices.LimitName,
            };
            methods.Add(ToolName, edit.Read(known, Run));
        }

        private static ComposedEditResult Run(McpMethodContext context, object pmx)
        {
            IPXPmx model = (IPXPmx)pmx;
            string axis;
            string code;
            string message;
            if (!ComposedInput.TryChoice(
                    context, ModelEditVertices.AxisName, ModelEditVertices.Axes, out axis, out code, out message))
            {
                return ComposedEditResult.Refuse(code, message);
            }

            IEnumerable<int> chosen;
            if (!ModelFindVertexBounds.TryChosen(context, model, out chosen, out code, out message))
            {
                return ComposedEditResult.Refuse(code, message);
            }

            int offset = 0;
            int limit = int.MaxValue;
            if (!ComposedInput.TryNumber(context, ModelFindExposedVertices.OffsetName, 0, ref offset, out message)
                || !ComposedInput.TryNumber(context, ModelFindExposedVertices.LimitName, 1, ref limit, out message))
            {
                return ComposedEditResult.Refuse(ToolEnvelope.InvalidArgument, message);
            }

            int along = MirrorPartners.AxisIndex(axis);
            int[] pointed = new SortedSet<int>(chosen).ToArray();
            IDictionary<int, int> partners = MirrorPartners.OfVertices(model, along, pointed);
            int[] lonely = pointed.Where(at => !partners.ContainsKey(at)).ToArray();
            Vec[] spots = ModelCompareShape.Positions(model);
            double[] gaps = SurfaceGeometry.NearestDistances(
                spots, lonely.Select(at => MirrorPartners.Flip(spots[at], along)).ToList());
            List<Unpaired> unpaired = lonely
                .Select((at, order) => new Unpaired(at, (float)gaps[order]))
                .OrderByDescending(one => one.Gap)
                .ThenBy(one => one.Vertex)
                .ToList();
            int inexact = InexactCount(model, partners, axis);
            object[] rows = unpaired.Select(Row).ToArray();
            Page<object> page;
            if (!Paging.TryTake(
                    rows,
                    offset,
                    limit,
                    ResponseSize.ValueChars(context.BudgetChars),
                    taken => ResponseSize.Serializer.Serialize(Valued(unpaired, inexact, offset, taken)).Length,
                    out page))
            {
                return ComposedEditResult.Refuse(
                    ToolEnvelope.ResponseTooLarge, "値の枠に1件も収まらない。");
            }

            return ComposedEditResult.Complete(Valued(unpaired, inexact, offset, page.Items), page.Warnings);
        }

        private static int InexactCount(IPXPmx model, IDictionary<int, int> partners, string axis)
        {
            HashSet<string> spots = new HashSet<string>(
                model.Vertex.Select(vertex => Spot(vertex.Position)), StringComparer.Ordinal);

            return partners.Count(pair => pair.Key != pair.Value
                && !spots.Contains(Spot(MirrorPartners.Across(model.Vertex[pair.Key].Position, axis))));
        }

        private static string Spot(PEPlugin.SDX.V3 given)
        {
            return string.Join(
                "/",
                given.X.ToString("R", CultureInfo.InvariantCulture),
                given.Y.ToString("R", CultureInfo.InvariantCulture),
                given.Z.ToString("R", CultureInfo.InvariantCulture));
        }

        private static IDictionary<string, object> Valued(
            List<Unpaired> unpaired, int inexact, int offset, IList<object> taken)
        {
            Dictionary<string, object> value = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                { CountName, unpaired.Count },
                { InexactCountName, inexact },
                { VerticesName, taken.ToArray() },
            };
            int next = Math.Min(offset, unpaired.Count) + taken.Count;
            if (next < unpaired.Count)
            {
                value.Add(NextOffsetName, next);
            }

            return value;
        }

        private static object Row(Unpaired unpaired)
        {
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                { VertexName, unpaired.Vertex },
                { GapName, unpaired.Gap },
            };
        }

        private sealed class Unpaired
        {
            public Unpaired(int vertex, float gap)
            {
                Vertex = vertex;
                Gap = gap;
            }

            public int Vertex { get; }

            public float Gap { get; }
        }
    }
}
