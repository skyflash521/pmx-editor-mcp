using System;
using System.Collections.Generic;
using System.Linq;
using PEPlugin.Pmx;
using PEPlugin.SDX;
using BonePose = PmxEditorMcp.VertexPose.BonePose;
using Quat = PmxEditorMcp.VertexPose.Quat;
using Vec = PmxEditorMcp.VertexPose.Vec;

namespace PmxEditorMcp
{
    internal static class MorphedPositions
    {
        public const string MorphsName = "morphs";

        public const string IndexName = "index";

        public const string ValueName = "value";

        private static readonly string[] MorphMembers = { IndexName, ValueName };

        /// <summary>morphs を読む。省かれていれば values は null。モーフの位置ごとに与えた値を返す。</summary>
        public static bool TryRead(
            McpMethodContext context,
            IPXPmx model,
            out IDictionary<int, float> values,
            out string code,
            out string message)
        {
            values = null;
            code = null;
            message = null;
            object held;
            if (!context.Params.TryGetValue(MorphsName, out held))
            {
                return true;
            }

            code = ToolEnvelope.InvalidArgument;
            message = MorphsName + " は、index と value を持つモーフを1つ以上並べた並びでなければならない。";
            object[] items = held as object[];
            if (items == null || items.Length == 0)
            {
                return false;
            }

            Dictionary<int, float> read = new Dictionary<int, float>();
            foreach (object item in items)
            {
                IDictionary<string, object> morph = item as IDictionary<string, object>;
                if (morph == null || morph.Keys.Any(k => !MorphMembers.Contains(k, StringComparer.Ordinal)))
                {
                    code = ToolEnvelope.InvalidArgument;
                    message = MorphsName + " の要素は " + string.Join("・", MorphMembers) + " だけを持つ。";

                    return false;
                }

                object given;
                morph.TryGetValue(IndexName, out given);
                string name = MorphsName + "[]." + IndexName;
                int index;
                if (!PositionInput.TryOne(
                        given, name, name + " はモーフの位置でなければならない。", model.Morph.Count,
                        out index, out code, out message))
                {
                    return false;
                }

                float value;
                morph.TryGetValue(ValueName, out given);
                if (given == null || !ValueInput.TrySingle(given, out value))
                {
                    code = ToolEnvelope.InvalidArgument;
                    message = MorphsName + "[]." + ValueName + " は有限の数でなければならない。";

                    return false;
                }

                if (read.ContainsKey(index))
                {
                    code = ToolEnvelope.InvalidArgument;
                    message = MorphsName + " に同じモーフを2度並べられない: " + index;

                    return false;
                }

                read.Add(index, value);
            }

            values = read;
            code = null;
            message = null;

            return true;
        }

        public static bool TryPositions(
            IPXPmx model,
            IEnumerable<int> chosen,
            IDictionary<int, float> values,
            out IDictionary<int, V3> positions,
            out string message)
        {
            positions = new Dictionary<int, V3>();
            message = null;
            float[] weights = Weights(model, values);
            Dictionary<IPXVertex, Vec> offsets = new Dictionary<IPXVertex, Vec>();
            Dictionary<IPXBone, KeyValuePair<Quat, Vec>> moved = new Dictionary<IPXBone, KeyValuePair<Quat, Vec>>();
            for (int at = 0; at < weights.Length; at++)
            {
                IPXMorph morph = model.Morph[at];
                if (morph.IsGroup)
                {
                    foreach (IPXGroupMorphOffset child in morph.Offsets.OfType<IPXGroupMorphOffset>())
                    {
                        Gather(child.Morph, weights[at] * child.Ratio, offsets, moved);
                    }
                }
                else
                {
                    Gather(morph, weights[at], offsets, moved);
                }
            }

            Dictionary<IPXBone, BonePose> poses = null;
            if (moved.Count > 0)
            {
                Dictionary<int, KeyValuePair<Quat, Vec>> given = new Dictionary<int, KeyValuePair<Quat, Vec>>();
                for (int at = 0; at < model.Bone.Count; at++)
                {
                    KeyValuePair<Quat, Vec> one;
                    if (moved.TryGetValue(model.Bone[at], out one))
                    {
                        given.Add(at, one);
                    }
                }

                BonePoseSolver solver = new BonePoseSolver(model, given);
                poses = new Dictionary<IPXBone, BonePose>();
                foreach (int at in chosen)
                {
                    foreach (IPXBone bone in VertexPose.Used(model.Vertex[at]))
                    {
                        BonePose pose;
                        if (poses.ContainsKey(bone))
                        {
                            continue;
                        }

                        if (!solver.TryPose(bone, out pose, out message))
                        {
                            return false;
                        }

                        if (pose == null)
                        {
                            message = "頂点 " + at + " が参照するボーンがモデルのボーンの並びに無い。";

                            return false;
                        }

                        poses.Add(bone, pose);
                    }
                }
            }

            foreach (int at in chosen)
            {
                IPXVertex vertex = model.Vertex[at];
                Vec offset;
                Vec rest = Vec.Of(vertex.Position);
                if (offsets.TryGetValue(vertex, out offset))
                {
                    rest = rest + offset;
                }

                Vec position = rest;
                Vec normal;
                if (poses != null && !VertexPose.TrySkin(vertex, rest, bone => poses[bone], out position, out normal))
                {
                    position = rest;
                }

                positions[at] = position.ToV3();
            }

            return true;
        }

        /// <summary>モーフごとの値。フリップモーフは、選んだ子のモーフの値をその倍率で置き換える。</summary>
        private static float[] Weights(IPXPmx model, IDictionary<int, float> values)
        {
            float[] weights = new float[model.Morph.Count];
            foreach (KeyValuePair<int, float> given in values)
            {
                weights[given.Key] = given.Value;
            }

            IList<IPXMorph> morphs = model.Morph;
            for (int at = 0; at < morphs.Count; at++)
            {
                float value = weights[at];
                if (morphs[at].IsFlip)
                {
                    Flip(morphs, morphs[at], value, weights);
                }

                if (!morphs[at].IsGroup)
                {
                    continue;
                }

                foreach (IPXGroupMorphOffset child in morphs[at].Offsets.OfType<IPXGroupMorphOffset>())
                {
                    if (child.Morph != null && child.Morph.IsFlip)
                    {
                        Flip(morphs, child.Morph, value * child.Ratio, weights);
                    }
                }
            }

            return weights;
        }

        private static void Flip(IList<IPXMorph> morphs, IPXMorph flip, float value, float[] weights)
        {
            int count = flip.Offsets.Count;
            if (count == 0)
            {
                return;
            }

            int picked = value <= 0f ? -1 : value >= 1f ? count - 1 : (int)((count + 1) * value) - 1;
            if (picked < 0 || picked >= count)
            {
                return;
            }

            IPXGroupMorphOffset chosen = flip.Offsets[picked] as IPXGroupMorphOffset;
            int target = chosen == null ? -1 : morphs.IndexOf(chosen.Morph);
            if (target >= 0)
            {
                weights[target] = chosen.Ratio;
            }
        }

        private static void Gather(
            IPXMorph morph,
            float value,
            IDictionary<IPXVertex, Vec> offsets,
            IDictionary<IPXBone, KeyValuePair<Quat, Vec>> moved)
        {
            if (morph == null || value == 0f)
            {
                return;
            }

            if (morph.IsVertex)
            {
                foreach (IPXVertexMorphOffset one in morph.Offsets.OfType<IPXVertexMorphOffset>())
                {
                    if (one.Vertex == null)
                    {
                        continue;
                    }

                    Vec held;
                    offsets.TryGetValue(one.Vertex, out held);
                    offsets[one.Vertex] = held + (Vec.Of(one.Offset) * value);
                }
            }
            else if (morph.IsBone)
            {
                foreach (IPXBoneMorphOffset one in morph.Offsets.OfType<IPXBoneMorphOffset>())
                {
                    if (one.Bone == null)
                    {
                        continue;
                    }

                    KeyValuePair<Quat, Vec> held;
                    if (!moved.TryGetValue(one.Bone, out held))
                    {
                        held = new KeyValuePair<Quat, Vec>(Quat.Identity, new Vec(0d, 0d, 0d));
                    }

                    Quat turn = new Quat(one.Rotation.X, one.Rotation.Y, one.Rotation.Z, one.Rotation.W);
                    moved[one.Bone] = new KeyValuePair<Quat, Vec>(
                        Quat.Multiply(held.Key, VertexPose.Slerp(Quat.Identity, turn, value)).Normalized(),
                        held.Value + (Vec.Of(one.Translation) * value));
                }
            }
        }
    }
}
