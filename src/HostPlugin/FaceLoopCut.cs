using System;
using System.Collections.Generic;
using System.Linq;
using PEPlugin.Pmx;
using PEPlugin.SDX;

namespace PmxEditorMcp
{
    public static class FaceLoopCut
    {
        private const int Sides = 4;

        /// <summary>
        /// 切れたら真を返し、足した頂点と面の数と書き換えた元の面の数を渡す。帯として扱えなければ
        /// モデルを変えずに偽を返し、拒否の内容を渡す。
        /// </summary>
        public static bool TryCut(
            IPXPmx model,
            IList<KeyValuePair<IPXMaterial, IPXFace>> picked,
            IList<float> ratios,
            out int changed,
            out int addedVertices,
            out int addedFaces,
            out string message)
        {
            if (model == null)
            {
                throw new ArgumentNullException(nameof(model));
            }

            if (picked == null)
            {
                throw new ArgumentNullException(nameof(picked));
            }

            if (ratios == null)
            {
                throw new ArgumentNullException(nameof(ratios));
            }

            changed = 0;
            addedVertices = 0;
            addedFaces = 0;
            Dictionary<IPXVertex, int> numbers =
                new Dictionary<IPXVertex, int>(ReferenceComparer<IPXVertex>.Instance);
            for (int at = 0; at < model.Vertex.Count; at++)
            {
                numbers[model.Vertex[at]] = at;
            }

            List<Unit> units;
            List<Quad> quads;
            List<Band> bands;
            if (!TryUnits(picked, numbers, out units, out message)
                || !TryPair(units, model, out quads, out message)
                || !TryBands(quads, out bands, out message))
            {
                return false;
            }

            foreach (Band band in bands)
            {
                Orient(band);
            }

            if (!TryOutsideCorners(model, picked, bands, numbers, out message))
            {
                return false;
            }

            Dictionary<long, Cut> cuts = new Dictionary<long, Cut>();
            int first = model.Vertex.Count;
            foreach (Band band in bands)
            {
                foreach (Crossing crossing in band.Crossings)
                {
                    long key = Key(crossing.Near, crossing.Far);
                    if (cuts.ContainsKey(key))
                    {
                        continue;
                    }

                    IPXVertex near = model.Vertex[crossing.Near];
                    IPXVertex far = model.Vertex[crossing.Far];
                    List<int> points = new List<int> { crossing.Near };
                    foreach (float ratio in ratios)
                    {
                        model.Vertex.Add(Between(near, far, ratio));
                        points.Add(model.Vertex.Count - 1);
                    }

                    points.Add(crossing.Far);
                    cuts.Add(key, new Cut(crossing.Near, ratios, points));
                }
            }

            Spread(model, cuts);
            Dictionary<IPXFace, List<int[]>> pieces =
                new Dictionary<IPXFace, List<int[]>>(ReferenceComparer<IPXFace>.Instance);
            foreach (Band band in bands)
            {
                foreach (Step step in band.Steps)
                {
                    Slice(step, band, cuts, ratios.Count, pieces);
                }
            }

            foreach (IPXMaterial material in model.Material)
            {
                foreach (IPXFace face in material.Faces)
                {
                    if (pieces.ContainsKey(face))
                    {
                        continue;
                    }

                    List<int[]> split = Split(Corners(face, numbers), cuts);
                    if (split.Count > 1)
                    {
                        pieces.Add(face, split);
                    }
                }
            }

            addedFaces = Place(model, pieces);
            changed = pieces.Count;
            addedVertices = model.Vertex.Count - first;
            message = null;

            return true;
        }

        private sealed class Unit
        {
            public int[] Corners { get; set; }

            public List<IPXFace> Members { get; } = new List<IPXFace>();

            public List<int[]> Windings { get; } = new List<int[]>();

            public int First { get; set; }

            public List<int> Neighbors { get; } = new List<int>();

            public int Mate { get; set; } = -1;
        }

        private sealed class Quad
        {
            public int[] Corners { get; set; }

            public Unit Left { get; set; }

            public Unit Right { get; set; }

            public int[] Neighbor { get; } = { -1, -1, -1, -1 };
        }

        private sealed class Crossing
        {
            public int Near { get; set; }

            public int Far { get; set; }
        }

        private sealed class Step
        {
            public Quad Quad { get; set; }

            public int Entry { get; set; }

            public int Index { get; set; }
        }

        private sealed class Band
        {
            public List<Step> Steps { get; } = new List<Step>();

            public List<Crossing> Crossings { get; } = new List<Crossing>();

            public bool Ring { get; set; }
        }

        private sealed class Cut
        {
            public Cut(int near, IList<float> ratios, IList<int> points)
            {
                Near = near;
                Ratios = ratios;
                Points = points;
            }

            public int Near { get; }

            public IList<float> Ratios { get; }

            public IList<int> Points { get; }
        }

        private static bool TryUnits(
            IList<KeyValuePair<IPXMaterial, IPXFace>> picked,
            IDictionary<IPXVertex, int> numbers,
            out List<Unit> units,
            out string message)
        {
            units = new List<Unit>();
            message = null;
            Dictionary<string, Unit> found = new Dictionary<string, Unit>(StringComparer.Ordinal);
            for (int at = 0; at < picked.Count; at++)
            {
                int[] corners = Corners(picked[at].Value, numbers);
                if (corners.Any(c => c < 0)
                    || corners[0] == corners[1]
                    || corners[1] == corners[2]
                    || corners[0] == corners[2])
                {
                    message = Unpaired();

                    return false;
                }

                string key = string.Join(",", corners.OrderBy(c => c));
                Unit unit;
                if (!found.TryGetValue(key, out unit))
                {
                    unit = new Unit { Corners = corners, First = at };
                    found.Add(key, unit);
                    units.Add(unit);
                }

                unit.Members.Add(picked[at].Value);
                unit.Windings.Add(corners);
            }

            Dictionary<long, List<int>> edges = new Dictionary<long, List<int>>();
            for (int at = 0; at < units.Count; at++)
            {
                for (int side = 0; side < 3; side++)
                {
                    long key = Key(units[at].Corners[side], units[at].Corners[(side + 1) % 3]);
                    List<int> held;
                    if (!edges.TryGetValue(key, out held))
                    {
                        held = new List<int>();
                        edges.Add(key, held);
                    }

                    held.Add(at);
                }
            }

            foreach (List<int> sharing in edges.Values)
            {
                foreach (int one in sharing)
                {
                    foreach (int other in sharing.Where(other => other != one))
                    {
                        if (!units[one].Neighbors.Contains(other))
                        {
                            units[one].Neighbors.Add(other);
                        }
                    }
                }
            }

            return true;
        }

        private static bool TryPair(
            List<Unit> units, IPXPmx model, out List<Quad> quads, out string message)
        {
            quads = new List<Quad>();
            message = Unpaired();
            Queue<int> forced = new Queue<int>();
            for (int at = 0; at < units.Count; at++)
            {
                int open = Open(units, at);
                if (open == 0)
                {
                    return false;
                }

                if (open == 1)
                {
                    forced.Enqueue(at);
                }
            }

            while (forced.Count > 0)
            {
                int at = forced.Dequeue();
                if (units[at].Mate >= 0)
                {
                    continue;
                }

                int partner = units[at].Neighbors.Where(n => units[n].Mate < 0).DefaultIfEmpty(-1).First();
                if (partner < 0)
                {
                    return false;
                }

                Join(units, at, partner);
                foreach (int touched in units[at].Neighbors.Concat(units[partner].Neighbors))
                {
                    if (units[touched].Mate >= 0)
                    {
                        continue;
                    }

                    int open = Open(units, touched);
                    if (open == 0)
                    {
                        return false;
                    }

                    if (open == 1)
                    {
                        forced.Enqueue(touched);
                    }
                }
            }

            for (int at = 0; at < units.Count; at++)
            {
                if (units[at].Mate < 0 && !TryCircle(units, at, model))
                {
                    return false;
                }
            }

            foreach (Unit unit in units.Where(u => u.First < units[u.Mate].First))
            {
                quads.Add(Squared(unit, units[unit.Mate]));
            }

            message = null;

            return true;
        }

        private static int Open(List<Unit> units, int at)
        {
            return units[at].Neighbors.Count(n => units[n].Mate < 0);
        }

        private static void Join(List<Unit> units, int one, int other)
        {
            units[one].Mate = other;
            units[other].Mate = one;
        }

        private static bool TryCircle(List<Unit> units, int start, IPXPmx model)
        {
            List<int> circle = new List<int> { start };
            int previous = -1;
            int current = start;
            while (true)
            {
                List<int> open = units[current].Neighbors.Where(n => units[n].Mate < 0).ToList();
                if (open.Count != 2)
                {
                    return false;
                }

                int next = open[0] == previous ? open[1] : open[0];
                if (next == start)
                {
                    break;
                }

                if (circle.Contains(next))
                {
                    return false;
                }

                circle.Add(next);
                previous = current;
                current = next;
            }

            if (circle.Count % 2 != 0)
            {
                return false;
            }

            double even = 0d;
            double odd = 0d;
            for (int at = 0; at < circle.Count; at++)
            {
                double length = Diagonal(units[circle[at]], units[circle[(at + 1) % circle.Count]], model);
                if (at % 2 == 0)
                {
                    even += length;
                }
                else
                {
                    odd += length;
                }
            }

            int lowest = Enumerable.Range(0, circle.Count).OrderBy(at => units[circle[at]].First).First();
            int after = circle[(lowest + 1) % circle.Count];
            int before = circle[(lowest + circle.Count - 1) % circle.Count];
            bool forward = units[after].First < units[before].First;
            bool takeEven = even != odd ? even > odd : (lowest % 2 == 0) == forward;
            if (!Lined(Pairs(units, circle, takeEven)) && Lined(Pairs(units, circle, !takeEven)))
            {
                takeEven = !takeEven;
            }

            for (int at = takeEven ? 0 : 1; at < circle.Count; at += 2)
            {
                Join(units, circle[at], circle[(at + 1) % circle.Count]);
            }

            return true;
        }

        private static List<Quad> Pairs(List<Unit> units, List<int> circle, bool even)
        {
            List<Quad> made = new List<Quad>();
            for (int at = even ? 0 : 1; at < circle.Count; at += 2)
            {
                made.Add(Squared(units[circle[at]], units[circle[(at + 1) % circle.Count]]));
            }

            return made;
        }

        private static bool Lined(List<Quad> quads)
        {
            Dictionary<long, List<KeyValuePair<int, int>>> edges =
                new Dictionary<long, List<KeyValuePair<int, int>>>();
            for (int at = 0; at < quads.Count; at++)
            {
                for (int side = 0; side < Sides; side++)
                {
                    long key = EdgeKey(quads[at], side);
                    List<KeyValuePair<int, int>> held;
                    if (!edges.TryGetValue(key, out held))
                    {
                        held = new List<KeyValuePair<int, int>>();
                        edges.Add(key, held);
                    }

                    held.Add(new KeyValuePair<int, int>(at, side));
                }
            }

            bool[,] shared = new bool[quads.Count, Sides];
            foreach (List<KeyValuePair<int, int>> sharing in edges.Values)
            {
                if (sharing.Count > 2)
                {
                    return false;
                }

                if (sharing.Count == 2)
                {
                    shared[sharing[0].Key, sharing[0].Value] = true;
                    shared[sharing[1].Key, sharing[1].Value] = true;
                }
            }

            for (int at = 0; at < quads.Count; at++)
            {
                int[] sides = Enumerable.Range(0, Sides).Where(side => shared[at, side]).ToArray();
                if (sides.Length != 2 || sides[1] - sides[0] != 2)
                {
                    return false;
                }
            }

            return true;
        }

        private static double Diagonal(Unit one, Unit other, IPXPmx model)
        {
            int[] shared = one.Corners.Where(other.Corners.Contains).ToArray();
            V3 from = model.Vertex[shared[0]].Position;
            V3 to = model.Vertex[shared[1]].Position;
            double x = to.X - from.X;
            double y = to.Y - from.Y;
            double z = to.Z - from.Z;

            return Math.Sqrt((x * x) + (y * y) + (z * z));
        }

        private static Quad Squared(Unit left, Unit right)
        {
            int own = left.Corners.Single(c => !right.Corners.Contains(c));
            int theirs = right.Corners.Single(c => !left.Corners.Contains(c));
            int at = Array.IndexOf(left.Corners, own);

            return new Quad
            {
                Corners = new[]
                {
                    left.Corners[(at + 2) % 3],
                    own,
                    left.Corners[(at + 1) % 3],
                    theirs,
                },
                Left = left,
                Right = right,
            };
        }

        private static bool TryBands(List<Quad> quads, out List<Band> bands, out string message)
        {
            bands = new List<Band>();
            message = null;
            Dictionary<long, List<KeyValuePair<int, int>>> edges =
                new Dictionary<long, List<KeyValuePair<int, int>>>();
            for (int at = 0; at < quads.Count; at++)
            {
                for (int side = 0; side < Sides; side++)
                {
                    long key = EdgeKey(quads[at], side);
                    List<KeyValuePair<int, int>> held;
                    if (!edges.TryGetValue(key, out held))
                    {
                        held = new List<KeyValuePair<int, int>>();
                        edges.Add(key, held);
                    }

                    held.Add(new KeyValuePair<int, int>(at, side));
                }
            }

            foreach (List<KeyValuePair<int, int>> sharing in edges.Values)
            {
                if (sharing.Count > 2)
                {
                    message = "3枚以上の四角が1本の辺を共有しているので、帯として扱えない。";

                    return false;
                }

                if (sharing.Count == 2)
                {
                    quads[sharing[0].Key].Neighbor[sharing[0].Value] = sharing[1].Key;
                    quads[sharing[1].Key].Neighbor[sharing[1].Value] = sharing[0].Key;
                }
            }

            foreach (Quad quad in quads)
            {
                int[] sides = Enumerable.Range(0, Sides).Where(s => quad.Neighbor[s] >= 0).ToArray();
                if (sides.Length == 0)
                {
                    message = "隣の四角を持たない四角があり、帯を横切る辺が決まらない。";

                    return false;
                }

                if (sides.Length > 2 || (sides.Length == 2 && sides[1] - sides[0] != 2))
                {
                    message = "四角が辺を共有して一列に連なっていないので、帯として扱えない。";

                    return false;
                }
            }

            bool[] taken = new bool[quads.Count];
            for (int at = 0; at < quads.Count; at++)
            {
                if (taken[at])
                {
                    continue;
                }

                int start = at;
                int entry = -1;
                int[] seen = Walk(quads, at).ToArray();
                int end = seen.Where(q => quads[q].Neighbor.Count(n => n >= 0) == 1).DefaultIfEmpty(-1).First();
                Band band = new Band { Ring = end < 0 };
                if (end >= 0)
                {
                    start = end;
                    entry = (Array.FindIndex(quads[end].Neighbor, n => n >= 0) + 2) % Sides;
                }
                else
                {
                    start = seen.Min();
                    entry = Array.FindIndex(quads[start].Neighbor, n => n >= 0);
                }

                int current = start;
                while (true)
                {
                    taken[current] = true;
                    band.Steps.Add(new Step { Quad = quads[current], Entry = entry, Index = band.Steps.Count });
                    int exit = (entry + 2) % Sides;
                    int next = quads[current].Neighbor[exit];
                    if (next < 0 || next == start)
                    {
                        break;
                    }

                    long key = EdgeKey(quads[current], exit);
                    entry = Enumerable.Range(0, Sides).Single(s => EdgeKey(quads[next], s) == key);
                    current = next;
                }

                if (band.Steps.Count != seen.Length)
                {
                    message = "四角が辺を共有して一列に連なっていないので、帯として扱えない。";

                    return false;
                }

                bands.Add(band);
            }

            return true;
        }

        private static IEnumerable<int> Walk(List<Quad> quads, int start)
        {
            HashSet<int> seen = new HashSet<int> { start };
            Stack<int> left = new Stack<int>();
            left.Push(start);
            while (left.Count > 0)
            {
                int at = left.Pop();
                foreach (int next in quads[at].Neighbor.Where(n => n >= 0 && seen.Add(n)))
                {
                    left.Push(next);
                }
            }

            return seen;
        }

        private static void Orient(Band band)
        {
            int count = band.Ring ? band.Steps.Count : band.Steps.Count + 1;
            int[][] ends = new int[count][];
            for (int at = 0; at < band.Steps.Count; at++)
            {
                Step step = band.Steps[at];
                ends[at] = new[] { Corner(step, 0), Corner(step, 1) };
            }

            if (!band.Ring)
            {
                Step last = band.Steps[band.Steps.Count - 1];
                ends[count - 1] = new[] { Corner(last, 3), Corner(last, 2) };
            }

            int lowest = ends.SelectMany(e => e).Min();
            int start = Array.FindIndex(ends, e => e.Contains(lowest));
            int[] near = new int[count];
            near[start] = lowest;
            int onward = band.Ring ? count - 1 : count - 1 - start;
            for (int moved = 0; moved < onward; moved++)
            {
                int from = (start + moved) % count;
                Step step = band.Steps[from];
                near[(from + 1) % count] = near[from] == Corner(step, 0) ? Corner(step, 3) : Corner(step, 2);
            }

            for (int at = band.Ring ? 0 : start; at > 0; at--)
            {
                Step step = band.Steps[at - 1];
                near[at - 1] = near[at] == Corner(step, 3) ? Corner(step, 0) : Corner(step, 1);
            }

            for (int at = 0; at < count; at++)
            {
                band.Crossings.Add(new Crossing
                {
                    Near = near[at],
                    Far = ends[at][0] == near[at] ? ends[at][1] : ends[at][0],
                });
            }
        }

        private static int Corner(Step step, int from)
        {
            return step.Quad.Corners[(step.Entry + from) % Sides];
        }

        private static void Slice(
            Step step,
            Band band,
            IDictionary<long, Cut> cuts,
            int lines,
            IDictionary<IPXFace, List<int[]>> pieces)
        {
            Crossing entry = band.Crossings[step.Index];
            Crossing exit = band.Crossings[(step.Index + 1) % band.Crossings.Count];
            IList<int> inward = cuts[Key(entry.Near, entry.Far)].Points;
            IList<int> outward = cuts[Key(exit.Near, exit.Far)].Points;
            int[][] left = new int[lines + 1][];
            int[][] right = new int[lines + 1][];
            for (int strip = 0; strip <= lines; strip++)
            {
                int[] mapped = new int[Sides];
                for (int at = 0; at < Sides; at++)
                {
                    int corner = step.Quad.Corners[at];
                    int from = (at - step.Entry + Sides) % Sides;
                    bool onEntry = from < 2;
                    Crossing crossing = onEntry ? entry : exit;
                    IList<int> points = onEntry ? inward : outward;
                    mapped[at] = points[corner == crossing.Near ? strip : strip + 1];
                }

                left[strip] = new[] { mapped[0], mapped[1], mapped[2] };
                right[strip] = new[] { mapped[2], mapped[3], mapped[0] };
            }

            Assign(step.Quad.Left, new[] { step.Quad.Corners[0], step.Quad.Corners[1], step.Quad.Corners[2] }, left, pieces);
            Assign(step.Quad.Right, new[] { step.Quad.Corners[2], step.Quad.Corners[3], step.Quad.Corners[0] }, right, pieces);
        }

        private static void Assign(
            Unit unit, int[] reference, int[][] cut, IDictionary<IPXFace, List<int[]>> pieces)
        {
            for (int at = 0; at < unit.Members.Count; at++)
            {
                int[] winding = unit.Windings[at];
                int first = Array.IndexOf(winding, reference[0]);
                bool turned = winding[(first + 1) % 3] != reference[1];
                pieces[unit.Members[at]] = cut
                    .Select(t => turned ? new[] { t[0], t[2], t[1] } : t)
                    .ToList();
            }
        }

        private static List<int[]> Split(int[] face, IDictionary<long, Cut> cuts)
        {
            for (int side = 0; side < 3; side++)
            {
                int from = face[side];
                int to = face[(side + 1) % 3];
                int across = face[(side + 2) % 3];
                Cut cut;
                if (from < 0 || to < 0 || !cuts.TryGetValue(Key(from, to), out cut))
                {
                    continue;
                }

                List<int> chain = cut.Points.ToList();
                if (cut.Near != from)
                {
                    chain.Reverse();
                }

                List<int[]> made = new List<int[]>();
                for (int at = 0; at + 1 < chain.Count; at++)
                {
                    made.AddRange(Split(new[] { chain[at], chain[at + 1], across }, cuts));
                }

                return made;
            }

            return new List<int[]> { face };
        }

        private static int Place(IPXPmx model, IDictionary<IPXFace, List<int[]>> pieces)
        {
            int added = 0;
            foreach (IPXMaterial material in model.Material)
            {
                if (!material.Faces.Any(pieces.ContainsKey))
                {
                    continue;
                }

                List<IPXFace> rebuilt = new List<IPXFace>();
                foreach (IPXFace face in material.Faces)
                {
                    rebuilt.Add(face);
                    List<int[]> split;
                    if (!pieces.TryGetValue(face, out split))
                    {
                        continue;
                    }

                    for (int at = 1; at < split.Count; at++)
                    {
                        IPXFace made = (IPXFace)face.Clone();
                        Write(model, made, split[at]);
                        rebuilt.Add(made);
                        added++;
                    }

                    Write(model, face, split[0]);
                }

                material.Faces.Clear();
                foreach (IPXFace face in rebuilt)
                {
                    material.Faces.Add(face);
                }
            }

            return added;
        }

        private static void Write(IPXPmx model, IPXFace face, int[] corners)
        {
            face.Vertex1 = model.Vertex[corners[0]];
            face.Vertex2 = model.Vertex[corners[1]];
            face.Vertex3 = model.Vertex[corners[2]];
        }

        private static IPXVertex Between(IPXVertex near, IPXVertex far, float ratio)
        {
            IPXVertex made = (IPXVertex)near.Clone();
            float stay = 1f - ratio;
            made.Position = Mixed(near.Position, far.Position, ratio);
            V3 normal = Mixed(near.Normal, far.Normal, ratio);
            float length = (float)Math.Sqrt(
                (normal.X * normal.X) + (normal.Y * normal.Y) + (normal.Z * normal.Z));
            made.Normal = length > 0f
                ? new V3(normal.X / length, normal.Y / length, normal.Z / length)
                : new V3(near.Normal.X, near.Normal.Y, near.Normal.Z);
            made.UV = new V2(
                (near.UV.X * stay) + (far.UV.X * ratio), (near.UV.Y * stay) + (far.UV.Y * ratio));
            made.UVA1 = Mixed(near.UVA1, far.UVA1, ratio);
            made.UVA2 = Mixed(near.UVA2, far.UVA2, ratio);
            made.UVA3 = Mixed(near.UVA3, far.UVA3, ratio);
            made.UVA4 = Mixed(near.UVA4, far.UVA4, ratio);
            made.EdgeScale = (near.EdgeScale * stay) + (far.EdgeScale * ratio);
            Weigh(made, near, far, ratio);

            return made;
        }

        private static void Weigh(IPXVertex made, IPXVertex near, IPXVertex far, float ratio)
        {
            float stay = 1f - ratio;
            if (near.SDEF && far.SDEF && SameTwo(near, far))
            {
                IPXBone one = near.Bone1;
                IPXBone other = near.Bone2;
                float weightOne = (Share(near, one) * stay) + (Share(far, one) * ratio);
                float weightOther = (Share(near, other) * stay) + (Share(far, other) * ratio);
                float whole = weightOne + weightOther;
                made.SDEF = true;
                made.QDEF = false;
                made.Bone1 = one;
                made.Bone2 = other;
                made.Bone3 = null;
                made.Bone4 = null;
                made.Weight1 = whole > 0f ? weightOne / whole : 0.5f;
                made.Weight2 = whole > 0f ? weightOther / whole : 0.5f;
                made.Weight3 = 0f;
                made.Weight4 = 0f;
                made.SDEF_C = Mixed(near.SDEF_C, far.SDEF_C, ratio);
                made.SDEF_R0 = Mixed(Radius(near, one), Radius(far, one), ratio);
                made.SDEF_R1 = Mixed(Radius(near, other), Radius(far, other), ratio);

                return;
            }

            IList<KeyValuePair<IPXBone, float>> shares = VertexWeights.Settled(
                VertexWeights.Read(near)
                    .Select(s => new KeyValuePair<IPXBone, float>(s.Key, s.Value * stay))
                    .Concat(VertexWeights.Read(far)
                        .Select(s => new KeyValuePair<IPXBone, float>(s.Key, s.Value * ratio))));
            made.SDEF = false;
            made.QDEF = false;
            VertexWeights.Write(made, shares);
        }

        private static bool SameTwo(IPXVertex near, IPXVertex far)
        {
            return near.Bone1 != null
                && near.Bone2 != null
                && !ReferenceEquals(near.Bone1, near.Bone2)
                && ((ReferenceEquals(near.Bone1, far.Bone1) && ReferenceEquals(near.Bone2, far.Bone2))
                    || (ReferenceEquals(near.Bone1, far.Bone2) && ReferenceEquals(near.Bone2, far.Bone1)));
        }

        private static float Share(IPXVertex vertex, IPXBone bone)
        {
            return ReferenceEquals(vertex.Bone1, bone) ? vertex.Weight1 : vertex.Weight2;
        }

        private static V3 Radius(IPXVertex vertex, IPXBone bone)
        {
            return ReferenceEquals(vertex.Bone1, bone) ? vertex.SDEF_R0 : vertex.SDEF_R1;
        }

        private static void Spread(IPXPmx model, IDictionary<long, Cut> cuts)
        {
            foreach (IPXMorph morph in model.Morph)
            {
                if (morph.IsVertex)
                {
                    Spread<IPXVertexMorphOffset, V3>(
                        morph,
                        cuts,
                        model,
                        o => o.Vertex,
                        o => o.Offset,
                        (one, other) => new V3(one.X + other.X, one.Y + other.Y, one.Z + other.Z),
                        Mixed,
                        v => v.X == 0f && v.Y == 0f && v.Z == 0f,
                        new V3(0f, 0f, 0f),
                        (o, vertex, value) =>
                        {
                            o.Vertex = vertex;
                            o.Offset = value;
                        });
                }
                else if (morph.IsUV)
                {
                    Spread<IPXUVMorphOffset, V4>(
                        morph,
                        cuts,
                        model,
                        o => o.Vertex,
                        o => o.Offset,
                        (one, other) => new V4(one.X + other.X, one.Y + other.Y, one.Z + other.Z, one.W + other.W),
                        Mixed,
                        v => v.X == 0f && v.Y == 0f && v.Z == 0f && v.W == 0f,
                        new V4(0f, 0f, 0f, 0f),
                        (o, vertex, value) =>
                        {
                            o.Vertex = vertex;
                            o.Offset = value;
                        });
                }
            }
        }

        private static void Spread<TOffset, TValue>(
            IPXMorph morph,
            IDictionary<long, Cut> cuts,
            IPXPmx model,
            Func<TOffset, IPXVertex> vertexOf,
            Func<TOffset, TValue> valueOf,
            Func<TValue, TValue, TValue> sum,
            Func<TValue, TValue, float, TValue> mix,
            Func<TValue, bool> zero,
            TValue none,
            Action<TOffset, IPXVertex, TValue> write)
            where TOffset : class, IPXMorphOffset
            where TValue : class
        {
            Dictionary<IPXVertex, KeyValuePair<TOffset, TValue>> held =
                new Dictionary<IPXVertex, KeyValuePair<TOffset, TValue>>(ReferenceComparer<IPXVertex>.Instance);
            foreach (TOffset offset in morph.Offsets.OfType<TOffset>())
            {
                IPXVertex vertex = vertexOf(offset);
                if (vertex == null)
                {
                    continue;
                }

                KeyValuePair<TOffset, TValue> known;
                held[vertex] = held.TryGetValue(vertex, out known)
                    ? new KeyValuePair<TOffset, TValue>(known.Key, sum(known.Value, valueOf(offset)))
                    : new KeyValuePair<TOffset, TValue>(offset, valueOf(offset));
            }

            if (held.Count == 0)
            {
                return;
            }

            foreach (Cut cut in cuts.Values)
            {
                IPXVertex near = model.Vertex[cut.Points[0]];
                IPXVertex far = model.Vertex[cut.Points[cut.Points.Count - 1]];
                KeyValuePair<TOffset, TValue> nearOffset;
                KeyValuePair<TOffset, TValue> farOffset;
                bool hasNear = held.TryGetValue(near, out nearOffset);
                bool hasFar = held.TryGetValue(far, out farOffset);
                if (!hasNear && !hasFar)
                {
                    continue;
                }

                TOffset sample = hasNear ? nearOffset.Key : farOffset.Key;
                for (int at = 0; at < cut.Ratios.Count; at++)
                {
                    TValue value = mix(
                        hasNear ? nearOffset.Value : none,
                        hasFar ? farOffset.Value : none,
                        cut.Ratios[at]);
                    if (zero(value))
                    {
                        continue;
                    }

                    TOffset made = (TOffset)sample.Clone();
                    write(made, model.Vertex[cut.Points[at + 1]], value);
                    morph.Offsets.Add(made);
                }
            }
        }

        private static V3 Mixed(V3 one, V3 other, float ratio)
        {
            float stay = 1f - ratio;

            return new V3(
                (one.X * stay) + (other.X * ratio),
                (one.Y * stay) + (other.Y * ratio),
                (one.Z * stay) + (other.Z * ratio));
        }

        private static V4 Mixed(V4 one, V4 other, float ratio)
        {
            float stay = 1f - ratio;

            return new V4(
                (one.X * stay) + (other.X * ratio),
                (one.Y * stay) + (other.Y * ratio),
                (one.Z * stay) + (other.Z * ratio),
                (one.W * stay) + (other.W * ratio));
        }

        private static bool TryOutsideCorners(
            IPXPmx model,
            IList<KeyValuePair<IPXMaterial, IPXFace>> picked,
            IList<Band> bands,
            IDictionary<IPXVertex, int> numbers,
            out string message)
        {
            message = null;
            HashSet<long> crossed = new HashSet<long>(
                bands.SelectMany(band => band.Crossings).Select(c => Key(c.Near, c.Far)));
            HashSet<IPXFace> chosen = new HashSet<IPXFace>(
                picked.Select(held => held.Value), ReferenceComparer<IPXFace>.Instance);
            for (int place = 0; place < model.Material.Count; place++)
            {
                IPXMaterial material = model.Material[place];
                for (int at = 0; at < material.Faces.Count; at++)
                {
                    IPXFace face = material.Faces[at];
                    int[] corners = Corners(face, numbers);
                    if (chosen.Contains(face) || !corners.Contains(-1))
                    {
                        continue;
                    }

                    for (int side = 0; side < 3; side++)
                    {
                        int from = corners[side];
                        int to = corners[(side + 1) % 3];
                        if (from >= 0 && to >= 0 && crossed.Contains(Key(from, to)))
                        {
                            message = "切る辺を使う、指していない面(位置 " + place + " の材質「" + material.Name
                                + "」の面 " + at + ")が、モデルに無い頂点を指している。";

                            return false;
                        }
                    }
                }
            }

            return true;
        }

        private static int[] Corners(IPXFace face, IDictionary<IPXVertex, int> numbers)
        {
            return new[] { Number(face.Vertex1, numbers), Number(face.Vertex2, numbers), Number(face.Vertex3, numbers) };
        }

        private static int Number(IPXVertex vertex, IDictionary<IPXVertex, int> numbers)
        {
            int number;

            return vertex != null && numbers.TryGetValue(vertex, out number) ? number : -1;
        }

        private static long EdgeKey(Quad quad, int side)
        {
            return Key(quad.Corners[side], quad.Corners[(side + 1) % Sides]);
        }

        private static long Key(int one, int other)
        {
            long low = Math.Min(one, other);
            long high = Math.Max(one, other);

            return (low * ((long)int.MaxValue + 1)) + high;
        }

        private static string Unpaired()
        {
            return "指した面を、辺を共有する2枚ずつの四角に組めない。";
        }
    }
}
