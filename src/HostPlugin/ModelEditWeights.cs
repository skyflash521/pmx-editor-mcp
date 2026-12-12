using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PEPlugin.Pmx;
using PEPlugin.SDX;

namespace PmxEditorMcp
{
    public static class ModelEditWeights
    {
        public const string ToolName = "model_edit_weights";

        public const string Average = "average";

        public const string Smooth = "smooth";

        public const string FromNearestBonePosition = "fromNearestBonePosition";

        public const string FromNearestBoneAxis = "fromNearestBoneAxis";

        public const string FromMirror = "fromMirror";

        public const string Normalize = "normalize";

        public const string RepairMissingBone = "repairMissingBone";

        public const string ReplaceBone = "replaceBone";

        public const string SplitTowardTip = "splitTowardTip";

        public const string FromSurface = "fromSurface";

        public const string SmoothSpatial = "smoothSpatial";

        public const string AverageNear = "averageNear";

        public const string RampToward = "rampToward";

        public const string BlendAlongChain = "blendAlongChain";

        public const string BlendAcrossChains = "blendAcrossChains";

        public const string ClosedName = "closed";

        public const string CurveName = "curve";

        public const string TargetIndicesName = "targetIndices";

        public const string ChainsName = "chains";

        public const string FromBoneName = "fromBone";

        public const string ToBoneName = "toBone";

        public const string StrengthName = "strength";

        public const string RatioName = "ratio";

        public const string AxisName = "axis";

        public const string ProjectionName = "projection";

        public const string SurfacePmxHandleName = "surfacePmxHandle";

        public const string ProjectionNearest = "nearest";

        public const string ProjectionRay = "ray";

        public const string ExcludeBonesName = "excludeBones";

        public const string MaxBonesName = "maxBones";

        public const string MinWeightName = "minWeight";

        public const string FalloffName = "falloff";

        public const string FalloffNearName = "near";

        public const string FalloffFadeName = "fade";

        public const string SourceSmoothRadiusName = "sourceSmoothRadius";

        public const string FalloffSmoothRadiusName = "falloffSmoothRadius";

        public const string RadiusName = "radius";

        public const string IterationsName = "iterations";

        public const string ThresholdName = "threshold";

        private const int DefaultMaxBones = 4;

        public const string ChangedName = "changed";

        public const string UnpairedName = "unpaired";

        /// <summary>受け取れる操作。スキーマが並べる順。</summary>
        public static IList<string> Operations
        {
            get
            {
                return new[]
                {
                    Average,
                    Smooth,
                    FromNearestBonePosition,
                    FromNearestBoneAxis,
                    FromMirror,
                    Normalize,
                    RepairMissingBone,
                    ReplaceBone,
                    SplitTowardTip,
                    FromSurface,
                    SmoothSpatial,
                    AverageNear,
                    RampToward,
                    BlendAlongChain,
                    BlendAcrossChains,
                };
            }
        }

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

            List<string> known = new List<string>
            {
                ComposedOperation.OperationName,
                TargetNames.Element.Indices,
                TargetNames.Element.Range,
                TargetNames.Element.Ranges,
                TargetNames.Element.All,
                TargetNames.Element.Selected,
                ModelFindVertexBounds.MaterialIndicesName,
                StrengthName,
                RatioName,
                ModelPlaceElements.RampName,
                AxisName,
                FromBoneName,
                ToBoneName,
                ModelFindSurfaceDistances.SurfaceMaterialIndicesName,
                SurfacePmxHandleName,
                ProjectionName,
                ExcludeBonesName,
                MaxBonesName,
                MinWeightName,
                FalloffName,
                SourceSmoothRadiusName,
                FalloffSmoothRadiusName,
                RadiusName,
                IterationsName,
                ThresholdName,
                TargetIndicesName,
                ChainsName,
                ClosedName,
                CurveName,
            };
            methods.Add(ToolName, edit.Method(known, Run));
        }

        private static ComposedEditResult Run(McpMethodContext context, object pmx)
        {
            IPXPmx model = (IPXPmx)pmx;
            string operation;
            string code;
            string message;
            IList<int> chosen;
            if (!ComposedOperation.TryTake(
                    context, Operations, out operation, out code, out message)
                || !ModelFindVertexBounds.TryVertices(
                    context.Params,
                    model,
                    context.Screen.Pick(ElementKinds.Vertex, model.Vertex.Count),
                    out chosen,
                    out code,
                    out message))
            {
                return ComposedEditResult.Refuse(code, message);
            }

            float strength;
            string axis;
            if (!ComposedInput.TryFloat(
                    context,
                    StrengthName,
                    operation,
                    new[] { Smooth },
                    0f,
                    1f,
                    out strength,
                    out code,
                    out message)
                || !ComposedInput.TryChoice(
                    context,
                    AxisName,
                    operation,
                    new[] { FromMirror },
                    ModelEditVertices.Axes,
                    out axis,
                    out code,
                    out message))
            {
                return ComposedEditResult.Refuse(code, message);
            }

            IList<int> fromBones;
            IList<int> toBones;
            Func<V3, float> share;
            if (!ComposedInput.TryIndices(
                    context,
                    FromBoneName,
                    operation,
                    new[] { ReplaceBone },
                    model.Bone.Count,
                    out fromBones,
                    out code,
                    out message)
                || !ComposedInput.TryIndices(
                    context,
                    ToBoneName,
                    operation,
                    new[] { ReplaceBone },
                    model.Bone.Count,
                    out toBones,
                    out code,
                    out message)
                || !TryBones(operation, fromBones, toBones, out code, out message)
                || !TryShare(context, operation, out share, out code, out message))
            {
                return ComposedEditResult.Refuse(code, message);
            }

            int? maxBones;
            if (!TryMaxBones(context, operation, out maxBones, out code, out message))
            {
                return ComposedEditResult.Refuse(code, message);
            }

            float radius;
            int iterations;
            float threshold;
            if (!TrySpatial(context, operation, out radius, out iterations, out threshold, out code, out message))
            {
                return ComposedEditResult.Refuse(code, message);
            }

            IList<int> targets;
            if (!ComposedInput.TryIndices(
                    context,
                    TargetIndicesName,
                    operation,
                    new[] { RampToward },
                    model.Vertex.Count,
                    out targets,
                    out code,
                    out message))
            {
                return ComposedEditResult.Refuse(code, message);
            }

            SurfaceInput surface;
            IList<IList<IPXBone>> chains;
            bool closed;
            bool smooth;
            if (!TrySurface(context, model, operation, maxBones, out surface, out code, out message)
                || !TryChains(context, model, operation, out chains, out code, out message)
                || !TryAcross(context, operation, out closed, out smooth, out code, out message))
            {
                return ComposedEditResult.Refuse(code, message);
            }

            IList<IPXVertex> picked = chosen.Select(at => model.Vertex[at]).ToList();
            IDictionary<IPXBone, IPXBone> moves = new Dictionary<IPXBone, IPXBone>(ReferenceComparer<IPXBone>.Instance);
            if (string.Equals(operation, ReplaceBone, StringComparison.Ordinal))
            {
                for (int at = 0; at < fromBones.Count; at++)
                {
                    moves.Add(model.Bone[fromBones[at]], model.Bone[toBones[at]]);
                }

                picked = Holding(picked, moves).Where(vertex => share(vertex.Position) > 0f).ToList();
                string crowded = maxBones.HasValue ? null : Crowded(model, picked, moves, share);
                if (crowded != null)
                {
                    return ComposedEditResult.Refuse(ToolEnvelope.NotApplicable, crowded);
                }

                if (picked.Count == 0)
                {
                    return ComposedEditResult.CompleteUntouched(
                        new Dictionary<string, object>(StringComparer.Ordinal) { { ChangedName, 0 } });
                }
            }

            IList<KeyValuePair<IPXVertex, IList<KeyValuePair<IPXBone, float>>>> ramp = null;
            if (string.Equals(operation, RampToward, StringComparison.Ordinal))
            {
                ramp = RampPlan(picked, targets.Select(at => model.Vertex[at]).ToList(), radius);
                picked = ramp.Select(one => one.Key).ToList();
            }

            IList<IList<KeyValuePair<IPXBone, float>>> before =
                picked.Select(VertexWeights.All).ToList();
            IList<V3[]> sdefBefore = picked.Select(Sdef).ToList();
            int unpaired = 0;
            switch (operation)
            {
                case Average:
                    Aim(picked, Averaged(picked));
                    break;

                case Smooth:
                    Smoothed(model, picked, strength);
                    break;

                case FromNearestBonePosition:
                    Nearest(model, picked, false);
                    break;

                case FromNearestBoneAxis:
                    Nearest(model, picked, true);
                    break;

                case FromMirror:
                    unpaired = Mirrored(model, chosen, axis);
                    break;

                case ReplaceBone:
                    Replaced(model, picked, moves, share, maxBones);
                    break;

                case SplitTowardTip:
                    Split(picked);
                    break;

                case FromSurface:
                    Surfaced(picked, surface);
                    break;

                case SmoothSpatial:
                    SmoothedInSpace(picked, radius, iterations);
                    break;

                case AverageNear:
                    foreach (IList<IPXVertex> group in VertexClusters.Near(picked, threshold))
                    {
                        Aim(group, Averaged(group));
                    }

                    break;

                case RampToward:
                    foreach (KeyValuePair<IPXVertex, IList<KeyValuePair<IPXBone, float>>> one in ramp)
                    {
                        VertexWeights.Write(one.Key, one.Value);
                    }

                    break;

                case BlendAlongChain:
                    BlendedAlong(picked, chains);
                    break;

                case BlendAcrossChains:
                    BlendedAcross(picked, chains, closed, smooth);
                    break;

                default:
                    break;
            }

            ReferenceCleanup.RepairWeights(model, picked);
            foreach (IPXVertex vertex in picked)
            {
                VertexWeights.Write(
                    vertex, VertexWeights.Settled(VertexWeights.Read(vertex)));
                if (vertex.SDEF
                    && (vertex.Bone1 == null
                        || vertex.Bone2 == null
                        || vertex.Bone3 != null
                        || vertex.Bone4 != null))
                {
                    vertex.SDEF = false;
                }
            }

            int changed = 0;
            for (int at = 0; at < picked.Count; at++)
            {
                changed += VertexWeights.Same(picked[at], before[at])
                    && SameSdef(picked[at], sdefBefore[at]) ? 0 : 1;
            }

            Dictionary<string, object> value = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                { ChangedName, changed },
            };
            if (string.Equals(operation, FromMirror, StringComparison.Ordinal))
            {
                value.Add(UnpairedName, unpaired);
            }

            if (string.Equals(operation, ReplaceBone, StringComparison.Ordinal))
            {
                HashSet<IPXVertex> moved = new HashSet<IPXVertex>(picked);

                return ComposedEditResult.CompleteRewritingVertices(
                    value,
                    new[] { ScreenRefresh.WeightKind },
                    chosen.Where(at => moved.Contains(model.Vertex[at])).Distinct().ToList());
            }

            return ComposedEditResult.CompleteRewriting(value, new[] { ScreenRefresh.WeightKind });
        }

        private static V3[] Sdef(IPXVertex vertex)
        {
            return vertex.SDEF
                ? new[]
                {
                    Vectors.Copied(vertex.SDEF_C),
                    Vectors.Copied(vertex.SDEF_R0),
                    Vectors.Copied(vertex.SDEF_R1),
                }
                : null;
        }

        private static bool SameSdef(IPXVertex vertex, V3[] held)
        {
            V3[] now = Sdef(vertex);
            if (now == null || held == null)
            {
                return now == held;
            }

            return Enumerable.Range(0, now.Length).All(at => Vectors.Same(now[at], held[at]));
        }

        private static bool TrySpatial(
            McpMethodContext context,
            string operation,
            out float radius,
            out int iterations,
            out float threshold,
            out string code,
            out string message)
        {
            iterations = 0;
            threshold = 0f;
            if (!ComposedInput.TryFloat(
                    context,
                    RadiusName,
                    operation,
                    new[] { SmoothSpatial, RampToward },
                    0f,
                    ComposedInput.NoCeiling,
                    out radius,
                    out code,
                    out message)
                || !ComposedInput.TryCount(
                    context,
                    IterationsName,
                    operation,
                    new[] { SmoothSpatial },
                    1,
                    out iterations,
                    out code,
                    out message)
                || !ComposedInput.TryFloat(
                    context,
                    ThresholdName,
                    operation,
                    new[] { AverageNear },
                    0f,
                    ComposedInput.NoCeiling,
                    out threshold,
                    out code,
                    out message))
            {
                return false;
            }

            if ((string.Equals(operation, SmoothSpatial, StringComparison.Ordinal)
                    || string.Equals(operation, RampToward, StringComparison.Ordinal))
                && !(radius > 0f))
            {
                code = ToolEnvelope.InvalidArgument;
                message = RadiusName + " は 0 より大きくなければならない。";

                return false;
            }

            return true;
        }

        private sealed class SurfaceInput
        {
            public SurfaceGeometry.SurfaceTree Tree { get; set; }

            public bool Ray { get; set; }

            public ISet<IPXBone> Excluded { get; set; }

            public Func<IPXBone, IPXBone> Bone { get; set; }

            public int MaxBones { get; set; }

            public float MinWeight { get; set; }

            public bool Fades { get; set; }

            public double Near { get; set; }

            public double Fade { get; set; }

            public float SourceSmooth { get; set; }

            public float FalloffSmooth { get; set; }
        }

        private sealed class Plan
        {
            public IPXVertex Vertex { get; set; }

            public SdefSource Sdef { get; set; }

            public double Fade { get; set; }

            public IList<KeyValuePair<IPXBone, float>> Copied { get; set; }
        }

        private sealed class SdefSource
        {
            public IPXBone Bone1 { get; set; }

            public IPXBone Bone2 { get; set; }

            public V3 C { get; set; }

            public V3 R0 { get; set; }

            public V3 R1 { get; set; }
        }

        private static bool TrySurface(
            McpMethodContext context,
            IPXPmx model,
            string operation,
            int? maxBones,
            out SurfaceInput input,
            out string code,
            out string message)
        {
            input = null;
            code = null;
            message = null;
            string[] names =
            {
                ModelFindSurfaceDistances.SurfaceMaterialIndicesName,
                SurfacePmxHandleName,
                ProjectionName,
                ExcludeBonesName,
                MinWeightName,
                FalloffName,
                SourceSmoothRadiusName,
                FalloffSmoothRadiusName,
            };
            if (!string.Equals(operation, FromSurface, StringComparison.Ordinal))
            {
                string stray = names.FirstOrDefault(name => context.Params.ContainsKey(name));
                if (stray == null)
                {
                    return true;
                }

                code = ToolEnvelope.InvalidArgument;
                message = stray + " を渡せるのは " + FromSurface + " のときだけである。";

                return false;
            }

            List<int> materials;
            string projection = ProjectionNearest;
            float minWeight = 0f;
            float sourceSmooth = 0f;
            float falloffSmooth = 0f;
            ISet<IPXBone> excluded = new HashSet<IPXBone>(ReferenceComparer<IPXBone>.Instance);
            input = new SurfaceInput();
            IPXPmx surfaced;
            if (!TrySurfaceModel(context, model, out surfaced, out code, out message)
                || !ModelFindSurfaceDistances.TryMaterials(
                    context,
                    surfaced,
                    ModelFindSurfaceDistances.SurfaceMaterialIndicesName,
                    out materials,
                    out code,
                    out message))
            {
                input = null;

                return false;
            }

            if ((context.Params.ContainsKey(ProjectionName)
                    && !ComposedInput.TryChoice(
                        context,
                        ProjectionName,
                        operation,
                        new[] { FromSurface },
                        new[] { ProjectionNearest, ProjectionRay },
                        out projection,
                        out code,
                        out message))
                || (context.Params.ContainsKey(MinWeightName)
                    && !ComposedInput.TryFloat(
                        context,
                        MinWeightName,
                        operation,
                        new[] { FromSurface },
                        0f,
                        ComposedInput.NoCeiling,
                        out minWeight,
                        out code,
                        out message))
                || !TrySmoothRadius(context, operation, SourceSmoothRadiusName, out sourceSmooth, out code, out message)
                || !TrySmoothRadius(context, operation, FalloffSmoothRadiusName, out falloffSmooth, out code, out message)
                || !TryExcluded(context, model, excluded, out code, out message)
                || !TryFalloff(context, input, out message))
            {
                code = code ?? ToolEnvelope.InvalidArgument;
                input = null;

                return false;
            }

            code = null;
            message = null;
            input.Bone = bone => bone;
            if (!ReferenceEquals(surfaced, model))
            {
                Func<IPXBone, IPXBone> named = NamedHere(model);
                IPXBone unmatched = Weighing(surfaced, materials).FirstOrDefault(bone => named(bone) == null);
                if (unmatched != null)
                {
                    code = ToolEnvelope.NotApplicable;
                    message = SurfacePmxHandleName + " のモデルのボーン「" + unmatched.Name
                        + "」とその祖先のどれとも同じ名前のボーンがこのモデルに無い。";
                    input = null;

                    return false;
                }

                input.Bone = named;
            }

            input.Tree = SurfaceGeometry.SurfaceTree.Of(surfaced, materials);
            if (input.Tree == null)
            {
                code = ToolEnvelope.NotApplicable;
                message = ModelFindSurfaceDistances.SurfaceMaterialIndicesName
                    + " の材質に面積のある面が1つも無い。";
                input = null;

                return false;
            }

            input.Ray = string.Equals(projection, ProjectionRay, StringComparison.Ordinal);
            input.Excluded = excluded;
            input.MaxBones = maxBones ?? DefaultMaxBones;
            input.MinWeight = minWeight;
            input.SourceSmooth = sourceSmooth;
            input.FalloffSmooth = falloffSmooth;

            return true;
        }

        private static bool TrySurfaceModel(
            McpMethodContext context,
            IPXPmx model,
            out IPXPmx surfaced,
            out string code,
            out string message)
        {
            surfaced = model;
            code = null;
            message = null;
            object given;
            if (!context.Params.TryGetValue(SurfacePmxHandleName, out given))
            {
                return true;
            }

            long id;
            if (given == null || !ValueInput.TryInteger(given, out id))
            {
                code = ToolEnvelope.InvalidArgument;
                message = SurfacePmxHandleName + " は整数でなければならない。";

                return false;
            }

            object held;
            if (id < int.MinValue || id > int.MaxValue
                || !context.Handles.TryGet((int)id, out held)
                || !(held is IPXPmx))
            {
                code = ToolEnvelope.InvalidHandle;
                message = SurfacePmxHandleName + " が指すハンドルがモデルを持っていない: " + id;

                return false;
            }

            if (ReferenceEquals(held, model))
            {
                code = ToolEnvelope.InvalidArgument;
                message = SurfacePmxHandleName + " に編集するモデルそのものは渡せない。同じモデルの面を使うなら省く。";

                return false;
            }

            surfaced = (IPXPmx)held;

            return true;
        }

        private static Func<IPXBone, IPXBone> NamedHere(IPXPmx model)
        {
            Dictionary<string, IPXBone> byName = new Dictionary<string, IPXBone>(StringComparer.Ordinal);
            foreach (IPXBone bone in model.Bone)
            {
                if (bone.Name != null && !byName.ContainsKey(bone.Name))
                {
                    byName.Add(bone.Name, bone);
                }
            }

            Dictionary<IPXBone, IPXBone> found =
                new Dictionary<IPXBone, IPXBone>(ReferenceComparer<IPXBone>.Instance);

            return bone =>
            {
                if (bone == null)
                {
                    return null;
                }

                IPXBone here;
                if (found.TryGetValue(bone, out here))
                {
                    return here;
                }

                here = null;
                HashSet<IPXBone> passed = new HashSet<IPXBone>(ReferenceComparer<IPXBone>.Instance);
                for (IPXBone up = bone; here == null && up != null && passed.Add(up); up = up.Parent)
                {
                    if (up.Name != null)
                    {
                        byName.TryGetValue(up.Name, out here);
                    }
                }

                found.Add(bone, here);

                return here;
            };
        }

        private static IList<IPXBone> Weighing(IPXPmx model, IEnumerable<int> materials)
        {
            HashSet<IPXBone> seen = new HashSet<IPXBone>(ReferenceComparer<IPXBone>.Instance);
            List<IPXBone> bones = new List<IPXBone>();
            foreach (int material in materials.Distinct())
            {
                foreach (IPXFace face in model.Material[material].Faces)
                {
                    foreach (IPXVertex corner in ViewSelection.Corners(face).Where(corner => corner != null))
                    {
                        foreach (KeyValuePair<IPXBone, float> share in VertexWeights.Read(corner))
                        {
                            if (share.Value > 0f && seen.Add(share.Key))
                            {
                                bones.Add(share.Key);
                            }
                        }
                    }
                }
            }

            return bones;
        }

        private static bool TrySmoothRadius(
            McpMethodContext context,
            string operation,
            string name,
            out float radius,
            out string code,
            out string message)
        {
            radius = 0f;
            code = null;
            message = null;
            if (!context.Params.ContainsKey(name))
            {
                return true;
            }

            if (!ComposedInput.TryFloat(
                    context,
                    name,
                    operation,
                    new[] { FromSurface },
                    0f,
                    ComposedInput.NoCeiling,
                    out radius,
                    out code,
                    out message))
            {
                return false;
            }

            if (radius > 0f)
            {
                return true;
            }

            radius = 0f;
            code = ToolEnvelope.InvalidArgument;
            message = name + " は 0 より大きくなければならない。";

            return false;
        }

        private static bool TryMaxBones(
            McpMethodContext context,
            string operation,
            out int? maxBones,
            out string code,
            out string message)
        {
            maxBones = null;
            code = null;
            message = null;
            int given;
            if (!context.Params.ContainsKey(MaxBonesName))
            {
                return true;
            }

            if (!ComposedInput.TryCount(
                    context,
                    MaxBonesName,
                    operation,
                    new[] { ReplaceBone, FromSurface },
                    1,
                    out given,
                    out code,
                    out message))
            {
                return false;
            }

            if (given <= VertexWeights.Slots)
            {
                maxBones = given;

                return true;
            }

            code = ToolEnvelope.InvalidArgument;
            message = MaxBonesName + " は 1 以上 "
                + VertexWeights.Slots.ToString(CultureInfo.InvariantCulture) + " 以下でなければならない。";

            return false;
        }

        private static bool TryExcluded(
            McpMethodContext context,
            IPXPmx model,
            ISet<IPXBone> excluded,
            out string code,
            out string message)
        {
            code = null;
            message = null;
            object given;
            if (!context.Params.TryGetValue(ExcludeBonesName, out given))
            {
                return true;
            }

            List<int> taken;
            if (!PositionInput.TryMany(
                given,
                ExcludeBonesName,
                ExcludeBonesName + " はボーンの位置を並べた並びでなければならない。",
                model.Bone.Count,
                true,
                out taken,
                out code,
                out message))
            {
                return false;
            }

            HashSet<IPXBone> roots = new HashSet<IPXBone>(
                taken.Select(at => model.Bone[at]), ReferenceComparer<IPXBone>.Instance);

            foreach (IPXBone bone in model.Bone)
            {
                IPXBone up = bone;
                for (int steps = 0; up != null && steps <= model.Bone.Count; steps++)
                {
                    if (roots.Contains(up))
                    {
                        excluded.Add(bone);
                        break;
                    }

                    up = up.Parent;
                }
            }

            return true;
        }

        private static bool TryFalloff(McpMethodContext context, SurfaceInput input, out string message)
        {
            message = null;
            object given;
            if (!context.Params.TryGetValue(FalloffName, out given))
            {
                return true;
            }

            IDictionary<string, object> members = given as IDictionary<string, object>;
            object near;
            object fade;
            float nearRead;
            float fadeRead;
            if (members == null
                || members.Keys.Any(name => name != FalloffNearName && name != FalloffFadeName)
                || !members.TryGetValue(FalloffNearName, out near)
                || !members.TryGetValue(FalloffFadeName, out fade)
                || !ValueInput.TrySingle(near, out nearRead)
                || !ValueInput.TrySingle(fade, out fadeRead)
                || !(nearRead >= 0f)
                || !(fadeRead >= 0f)
                || float.IsInfinity(nearRead)
                || float.IsInfinity(fadeRead))
            {
                message = FalloffName + " は " + FalloffNearName + " と " + FalloffFadeName
                    + " の両方を0以上の有限の数で持つ組でなければならない。";

                return false;
            }

            input.Fades = true;
            input.Near = nearRead;
            input.Fade = fadeRead;

            return true;
        }

        private static void Surfaced(IEnumerable<IPXVertex> picked, SurfaceInput input)
        {
            List<Plan> plans = new List<Plan>();
            foreach (IPXVertex vertex in picked)
            {
                Plan plan = Planned(vertex, input);
                if (plan != null)
                {
                    plans.Add(plan);
                }
            }

            if (input.SourceSmooth > 0f)
            {
                SmoothedCopies(plans, input);
            }

            if (input.FalloffSmooth > 0f && input.Fades)
            {
                SmoothedFades(plans, input.FalloffSmooth);
            }

            foreach (Plan plan in plans)
            {
                Applied(plan);
            }
        }

        private static Plan Planned(IPXVertex vertex, SurfaceInput input)
        {
            if (!Vectors.Finite(vertex.Position))
            {
                return null;
            }

            SurfaceGeometry.Vec at = SurfaceGeometry.Vec.Of(vertex.Position);
            SurfaceGeometry.Hit hit = Landing(input, at, vertex.Normal);
            if (hit == null || hit.Corners == null)
            {
                return null;
            }

            return new Plan
            {
                Vertex = vertex,
                Sdef = Sdefed(hit, input.Bone),
                Fade = Faded(input, (hit.Point - at).Length),
                Copied = Copied(hit, input),
            };
        }

        private static void Applied(Plan plan)
        {
            IPXVertex vertex = plan.Vertex;
            double fade = plan.Fade;
            IList<KeyValuePair<IPXBone, float>> copied = plan.Copied;
            if (fade >= 1d || copied.Count == 0)
            {
                return;
            }

            if (fade == 0d && TrySdef(vertex, plan.Sdef, copied))
            {
                return;
            }

            vertex.SDEF = false;
            VertexWeights.Write(
                vertex,
                fade == 0d
                    ? copied
                    : VertexWeights.Settled(
                        Weighted(copied, (float)(1d - fade))
                            .Concat(Weighted(VertexWeights.Read(vertex), (float)fade))));
        }

        private static void SmoothedCopies(IList<Plan> plans, SurfaceInput input)
        {
            IList<Plan> held = plans.Where(plan => plan.Copied.Count > 0).ToList();
            IList<int>[] near;
            double[][] pull;
            Gaussian(held.Select(plan => plan.Vertex).ToList(), input.SourceSmooth, out near, out pull);
            IList<KeyValuePair<IPXBone, float>>[] next = held.Select(plan => plan.Copied).ToArray();
            for (int at = 0; at < held.Count; at++)
            {
                if (near[at].Count == 0)
                {
                    continue;
                }

                List<KeyValuePair<IPXBone, float>> mixed =
                    new List<KeyValuePair<IPXBone, float>>(held[at].Copied);
                for (int slot = 0; slot < near[at].Count; slot++)
                {
                    mixed.AddRange(Weighted(held[near[at][slot]].Copied, (float)pull[at][slot]));
                }

                next[at] = Limited(mixed, input);
            }

            for (int at = 0; at < held.Count; at++)
            {
                held[at].Copied = next[at];
            }
        }

        private static void SmoothedFades(IList<Plan> plans, float radius)
        {
            IList<int>[] near;
            double[][] pull;
            Gaussian(plans.Select(plan => plan.Vertex).ToList(), radius, out near, out pull);
            double[] next = plans.Select(plan => plan.Fade).ToArray();
            for (int at = 0; at < plans.Count; at++)
            {
                double sum = plans[at].Fade;
                double whole = 1d;
                for (int slot = 0; slot < near[at].Count; slot++)
                {
                    sum += pull[at][slot] * plans[near[at][slot]].Fade;
                    whole += pull[at][slot];
                }

                next[at] = sum / whole;
            }

            for (int at = 0; at < plans.Count; at++)
            {
                plans[at].Fade = next[at];
            }
        }

        private static SurfaceGeometry.Hit Landing(SurfaceInput input, SurfaceGeometry.Vec at, V3 normal)
        {
            if (input.Ray && Vectors.Finite(normal))
            {
                SurfaceGeometry.Vec along = SurfaceGeometry.Vec.Of(normal);
                double length = along.Length;
                if (length > 0d && !double.IsInfinity(length))
                {
                    along = along * (1d / length);
                    SurfaceGeometry.Hit front = input.Tree.Cast(at, along);
                    SurfaceGeometry.Hit back = input.Tree.Cast(at, along * -1d);
                    if (front != null && (back == null || front.Signed <= back.Signed))
                    {
                        return front;
                    }

                    if (back != null)
                    {
                        return back;
                    }
                }
            }

            return input.Tree.Nearest(at, double.PositiveInfinity);
        }

        private static double Faded(SurfaceInput input, double apart)
        {
            if (!input.Fades || apart <= input.Near)
            {
                return 0d;
            }

            if (input.Fade <= 0d || apart >= input.Near + input.Fade)
            {
                return 1d;
            }

            double t = (apart - input.Near) / input.Fade;

            return t * t * (3d - (2d * t));
        }

        private static IList<KeyValuePair<IPXBone, float>> Copied(SurfaceGeometry.Hit hit, SurfaceInput input)
        {
            List<KeyValuePair<IPXBone, float>> mixed = new List<KeyValuePair<IPXBone, float>>();
            for (int corner = 0; corner < hit.Corners.Length; corner++)
            {
                double by = hit.Barycentric[corner];
                if (!(by > 0d))
                {
                    continue;
                }

                foreach (KeyValuePair<IPXBone, float> share in VertexWeights.Read(hit.Corners[corner]))
                {
                    IPXBone here = input.Bone(share.Key);
                    if (share.Value > 0f && !input.Excluded.Contains(here))
                    {
                        mixed.Add(new KeyValuePair<IPXBone, float>(here, (float)(share.Value * by)));
                    }
                }
            }

            return Limited(mixed, input);
        }

        private static IList<KeyValuePair<IPXBone, float>> Limited(
            IEnumerable<KeyValuePair<IPXBone, float>> mixed, SurfaceInput input)
        {
            IList<KeyValuePair<IPXBone, float>> settled = Capped(mixed, input.MaxBones);

            return VertexWeights.Settled(
                settled.Where((share, at) => at == 0 || share.Value >= input.MinWeight).ToList());
        }

        private static IList<KeyValuePair<IPXBone, float>> Capped(
            IEnumerable<KeyValuePair<IPXBone, float>> shares, int maxBones)
        {
            return VertexWeights.Settled(VertexWeights.Settled(shares).Take(maxBones).ToList());
        }

        private static SdefSource Sdefed(SurfaceGeometry.Hit hit, Func<IPXBone, IPXBone> here)
        {
            IPXVertex first = hit.Corners[0];
            if (!hit.Corners.All(corner => corner.SDEF
                    && corner.Bone1 != null
                    && corner.Bone2 != null
                    && ReferenceEquals(corner.Bone1, first.Bone1)
                    && ReferenceEquals(corner.Bone2, first.Bone2))
                || ReferenceEquals(here(first.Bone1), here(first.Bone2)))
            {
                return null;
            }

            double[] by = hit.Barycentric;

            return new SdefSource
            {
                Bone1 = here(first.Bone1),
                Bone2 = here(first.Bone2),
                C = Blended(hit.Corners, by, corner => corner.SDEF_C),
                R0 = Blended(hit.Corners, by, corner => corner.SDEF_R0),
                R1 = Blended(hit.Corners, by, corner => corner.SDEF_R1),
            };
        }

        private static bool TrySdef(
            IPXVertex vertex, SdefSource source, IList<KeyValuePair<IPXBone, float>> copied)
        {
            if (source == null
                || copied.Count != 2
                || !copied.Any(share => ReferenceEquals(share.Key, source.Bone1))
                || !copied.Any(share => ReferenceEquals(share.Key, source.Bone2)))
            {
                return false;
            }

            vertex.SDEF = true;
            vertex.Bone1 = source.Bone1;
            vertex.Bone2 = source.Bone2;
            vertex.Bone3 = null;
            vertex.Bone4 = null;
            vertex.Weight1 = copied.First(share => ReferenceEquals(share.Key, source.Bone1)).Value;
            vertex.Weight2 = copied.First(share => ReferenceEquals(share.Key, source.Bone2)).Value;
            vertex.Weight3 = 0f;
            vertex.Weight4 = 0f;
            vertex.SDEF_C = source.C;
            vertex.SDEF_R0 = source.R0;
            vertex.SDEF_R1 = source.R1;

            return true;
        }

        private static V3 Blended(IPXVertex[] corners, double[] by, Func<IPXVertex, V3> member)
        {
            double x = 0d;
            double y = 0d;
            double z = 0d;
            for (int at = 0; at < corners.Length; at++)
            {
                V3 held = member(corners[at]);
                x += held.X * by[at];
                y += held.Y * by[at];
                z += held.Z * by[at];
            }

            return new V3((float)x, (float)y, (float)z);
        }

        private static bool TryBones(
            string operation,
            IList<int> fromBones,
            IList<int> toBones,
            out string code,
            out string message)
        {
            code = null;
            message = null;
            if (!string.Equals(operation, ReplaceBone, StringComparison.Ordinal))
            {
                return true;
            }

            code = ToolEnvelope.InvalidArgument;
            if (fromBones.Count == 0 || fromBones.Count != toBones.Count)
            {
                message = FromBoneName + " と " + ToBoneName + " は同じ長さの、空でない並びでなければならない。";

                return false;
            }

            if (fromBones.Distinct().Count() != fromBones.Count)
            {
                message = FromBoneName + " に同じボーンを2度並べられない。";

                return false;
            }

            if (Enumerable.Range(0, fromBones.Count).Any(at => fromBones[at] == toBones[at]))
            {
                message = FromBoneName + " と " + ToBoneName + " の同じ順番は別のボーンを指さなければならない。";

                return false;
            }

            code = null;

            return true;
        }

        private static IList<IPXVertex> Holding(IEnumerable<IPXVertex> picked, IDictionary<IPXBone, IPXBone> moves)
        {
            return picked
                .Where(vertex => VertexWeights.Read(vertex)
                    .Any(share => share.Value > 0f && moves.ContainsKey(share.Key)))
                .ToList();
        }

        private static void Replaced(
            IPXPmx model,
            IEnumerable<IPXVertex> held,
            IDictionary<IPXBone, IPXBone> moves,
            Func<V3, float> shareOf,
            int? maxBones)
        {
            ISet<object> bones = ReferenceCleanup.Held(model.Bone.Cast<object>());
            IPXBone fallback = model.Bone.Count == 0 ? null : model.Bone[0];
            foreach (IPXVertex vertex in held)
            {
                float part = shareOf(vertex.Position);
                if (part <= 0f)
                {
                    continue;
                }

                if (part >= 1f
                    && vertex.SDEF
                    && VertexWeights.All(vertex).Skip(2).All(one => one.Key == null || !(one.Value > 0f))
                    && (!maxBones.HasValue
                        || VertexWeights.Read(vertex).Count(one => one.Value > 0f) <= maxBones.Value))
                {
                    ReplacedInSlots(vertex, moves);
                    continue;
                }

                List<KeyValuePair<IPXBone, float>> shares = new List<KeyValuePair<IPXBone, float>>();
                foreach (KeyValuePair<IPXBone, float> one in VertexWeights.Read(vertex))
                {
                    IPXBone to;
                    if (!moves.TryGetValue(one.Key, out to))
                    {
                        shares.Add(one);
                        continue;
                    }

                    shares.Add(new KeyValuePair<IPXBone, float>(to, one.Value * part));
                    if (part < 1f)
                    {
                        shares.Add(new KeyValuePair<IPXBone, float>(one.Key, one.Value * (1f - part)));
                    }
                }

                List<KeyValuePair<IPXBone, float>> landed = shares
                    .Select(one => new KeyValuePair<IPXBone, float>(
                        ReferenceCleanup.LandingBone(one.Key, bones, fallback), one.Value))
                    .Where(one => one.Key != null)
                    .ToList();
                IList<KeyValuePair<IPXBone, float>> kept = Capped(landed, maxBones ?? VertexWeights.Slots);
                if (!vertex.SDEF || kept.Count != 2)
                {
                    VertexWeights.Write(vertex, kept);
                    continue;
                }

                IPXBone[] heirs = { vertex.Bone1, vertex.Bone2 };
                if (part >= 1f)
                {
                    heirs = heirs.Select(bone => Moved(bone, moves)).ToArray();
                }

                VertexWeights.WriteInOrder(
                    vertex,
                    InSdefSlots(
                        kept
                            .OrderBy(one => landed.FindIndex(first => ReferenceEquals(first.Key, one.Key)))
                            .ToList(),
                        heirs,
                        bone => ReferenceCleanup.LandingBone(bone, bones, fallback)));
            }
        }

        private static IList<KeyValuePair<IPXBone, float>> InSdefSlots(
            IList<KeyValuePair<IPXBone, float>> kept, IPXBone[] heirs, Func<IPXBone, IPXBone> landing)
        {
            KeyValuePair<IPXBone, float>[] placed = new KeyValuePair<IPXBone, float>[heirs.Length];
            bool[] filled = new bool[heirs.Length];
            List<KeyValuePair<IPXBone, float>> rest = kept.ToList();
            IPXBone[] landed = heirs.Select(landing).ToArray();
            foreach (bool direct in new[] { true, false })
            {
                for (int at = 0; at < heirs.Length; at++)
                {
                    if (filled[at] || ReferenceEquals(landed[at], heirs[at]) != direct)
                    {
                        continue;
                    }

                    int found = rest.FindIndex(one => ReferenceEquals(one.Key, landed[at]));
                    if (found < 0)
                    {
                        continue;
                    }

                    placed[at] = rest[found];
                    filled[at] = true;
                    rest.RemoveAt(found);
                }
            }

            foreach (KeyValuePair<IPXBone, float> one in rest)
            {
                int at = Array.IndexOf(filled, false);
                placed[at] = one;
                filled[at] = true;
            }

            return placed;
        }

        /// <summary>一部だけを移すと持つボーンが枠の数を超える頂点があれば、それを述べた文を返す。</summary>
        private static string Crowded(
            IPXPmx model, IEnumerable<IPXVertex> held, IDictionary<IPXBone, IPXBone> moves, Func<V3, float> shareOf)
        {
            foreach (IPXVertex vertex in held)
            {
                if (shareOf(vertex.Position) >= 1f)
                {
                    continue;
                }

                HashSet<IPXBone> bones = new HashSet<IPXBone>(ReferenceComparer<IPXBone>.Instance);
                foreach (IPXBone bone in VertexWeights.Read(vertex).Where(one => one.Value > 0f).Select(one => one.Key))
                {
                    bones.Add(bone);
                    IPXBone to;
                    if (moves.TryGetValue(bone, out to))
                    {
                        bones.Add(to);
                    }
                }

                if (bones.Count > VertexWeights.Slots)
                {
                    return "頂点 " + model.Vertex.IndexOf(vertex) + " は " + FromBoneName + " を残したまま "
                        + ToBoneName + " を足すと持つボーンが " + VertexWeights.Slots + " 本を超えるので、何も変えない。"
                        + MaxBonesName + " を渡すと、重い順にその本数だけ残して移す。";
                }
            }

            return null;
        }

        private static bool TryShare(
            McpMethodContext context,
            string operation,
            out Func<V3, float> share,
            out string code,
            out string message)
        {
            share = spot => 1f;
            float ratio = 1f;
            if (context.Params.ContainsKey(RatioName)
                && !ComposedInput.TryFloat(
                    context, RatioName, operation, new[] { ReplaceBone }, 0f, 1f, out ratio, out code, out message))
            {
                return false;
            }

            code = null;
            message = null;
            if (!context.Params.ContainsKey(ModelPlaceElements.RampName))
            {
                float only = ratio;
                share = spot => only;

                return true;
            }

            if (!string.Equals(operation, ReplaceBone, StringComparison.Ordinal))
            {
                code = ToolEnvelope.InvalidArgument;
                message = ModelPlaceElements.RampName + " を渡せるのは " + ReplaceBone + " のときだけである。";

                return false;
            }

            Func<V3, float> ramp;
            if (!ModelPlaceElements.TryRamp(context, out ramp, out code, out message))
            {
                return false;
            }

            float scaled = ratio;
            share = spot => scaled * ramp(spot);

            return true;
        }

        private static void Split(IEnumerable<IPXVertex> picked)
        {
            foreach (IPXVertex vertex in picked)
            {
                IList<KeyValuePair<IPXBone, float>> shares = VertexWeights.Read(vertex);
                if (shares.All(share => ReferenceEquals(Toward(vertex, share.Key), share.Key)))
                {
                    continue;
                }

                if (!vertex.SDEF)
                {
                    VertexWeights.Write(
                        vertex,
                        VertexWeights.Settled(shares.Select(share =>
                            new KeyValuePair<IPXBone, float>(Toward(vertex, share.Key), share.Value))));
                    continue;
                }

                IPXBone first = Toward(vertex, vertex.Bone1);
                IPXBone second = Toward(vertex, vertex.Bone2);
                vertex.Bone1 = first;
                vertex.Bone2 = second;
                if (first == null || !ReferenceEquals(first, second))
                {
                    continue;
                }

                vertex.Weight1 += vertex.Weight2;
                vertex.Bone2 = null;
                vertex.Weight2 = 0f;
                vertex.SDEF = false;
            }
        }

        private static IPXBone Toward(IPXVertex vertex, IPXBone bone)
        {
            if (bone == null || bone.ToBone == null || !ReferenceEquals(bone.ToBone.Parent, bone))
            {
                return bone;
            }

            IPXBone child = bone.ToBone;

            return Vectors.DistanceToSegment(vertex.Position, child.Position, Tip(child))
                < Vectors.DistanceToSegment(vertex.Position, bone.Position, child.Position)
                ? child
                : bone;
        }

        private static void ReplacedInSlots(IPXVertex vertex, IDictionary<IPXBone, IPXBone> moves)
        {
            vertex.Bone1 = Moved(vertex.Bone1, moves);
            vertex.Bone2 = Moved(vertex.Bone2, moves);
            if (vertex.Bone1 == null || !ReferenceEquals(vertex.Bone1, vertex.Bone2))
            {
                return;
            }

            vertex.Weight1 += vertex.Weight2;
            vertex.Bone2 = null;
            vertex.Weight2 = 0f;
            vertex.SDEF = false;
        }

        private static IPXBone Moved(IPXBone bone, IDictionary<IPXBone, IPXBone> moves)
        {
            IPXBone to;

            return bone != null && moves.TryGetValue(bone, out to) ? to : bone;
        }

        private static IList<KeyValuePair<IPXBone, float>> Averaged(IList<IPXVertex> picked)
        {
            return VertexWeights.Settled(picked.SelectMany(VertexWeights.Read));
        }

        private static void Aim(
            IEnumerable<IPXVertex> picked, IList<KeyValuePair<IPXBone, float>> shares)
        {
            foreach (IPXVertex vertex in picked)
            {
                VertexWeights.Write(vertex, shares.ToList());
            }
        }

        private static void Smoothed(IPXPmx model, IList<IPXVertex> picked, float strength)
        {
            IDictionary<IPXVertex, ISet<IPXVertex>> around = Around(model);
            Dictionary<IPXVertex, IList<KeyValuePair<IPXBone, float>>> made =
                new Dictionary<IPXVertex, IList<KeyValuePair<IPXBone, float>>>(
                    ReferenceComparer<IPXVertex>.Instance);
            foreach (IPXVertex vertex in picked)
            {
                ISet<IPXVertex> neighbours;
                if (!around.TryGetValue(vertex, out neighbours) || neighbours.Count == 0)
                {
                    continue;
                }

                IList<KeyValuePair<IPXBone, float>> theirs =
                    VertexWeights.Settled(neighbours.SelectMany(VertexWeights.Read));
                made[vertex] = VertexWeights.Settled(
                    Weighted(VertexWeights.Read(vertex), 1f - strength)
                        .Concat(Weighted(theirs, strength)));
            }

            foreach (KeyValuePair<IPXVertex, IList<KeyValuePair<IPXBone, float>>> made1 in made)
            {
                VertexWeights.Write(made1.Key, made1.Value);
            }
        }

        private static void Gaussian(
            IList<IPXVertex> picked, float radius, out IList<int>[] near, out double[][] pull)
        {
            near = SurfaceGeometry.Within(
                picked.Select(vertex => SurfaceGeometry.Vec.Of(vertex.Position)).ToList(), radius);
            double variance = radius / 2d * (radius / 2d);
            pull = new double[picked.Count][];
            for (int at = 0; at < picked.Count; at++)
            {
                SurfaceGeometry.Vec here = SurfaceGeometry.Vec.Of(picked[at].Position);
                pull[at] = near[at]
                    .Select(other =>
                    {
                        double apart = (SurfaceGeometry.Vec.Of(picked[other].Position) - here).Length;

                        return Math.Exp(-apart * apart / (2d * variance));
                    })
                    .ToArray();
            }
        }

        private static void SmoothedInSpace(IList<IPXVertex> picked, float radius, int iterations)
        {
            IList<int>[] near;
            double[][] pull;
            Gaussian(picked, radius, out near, out pull);
            IList<KeyValuePair<IPXBone, float>>[] current =
                picked.Select(VertexWeights.Read).ToArray();
            for (int round = 0; round < iterations; round++)
            {
                IList<KeyValuePair<IPXBone, float>>[] next = current.ToArray();
                for (int at = 0; at < picked.Count; at++)
                {
                    if (near[at].Count == 0)
                    {
                        continue;
                    }

                    List<KeyValuePair<IPXBone, float>> mixed =
                        new List<KeyValuePair<IPXBone, float>>(current[at]);
                    for (int slot = 0; slot < near[at].Count; slot++)
                    {
                        mixed.AddRange(Weighted(current[near[at][slot]], (float)pull[at][slot]));
                    }

                    next[at] = VertexWeights.Settled(mixed);
                }

                current = next;
            }

            for (int at = 0; at < picked.Count; at++)
            {
                if (near[at].Count > 0)
                {
                    VertexWeights.Write(picked[at], current[at]);
                }
            }
        }

        private static IList<KeyValuePair<IPXVertex, IList<KeyValuePair<IPXBone, float>>>> RampPlan(
            IList<IPXVertex> picked, IList<IPXVertex> targets, float radius)
        {
            IList<SurfaceGeometry.Vec> goals = targets
                .Where(target => Vectors.Finite(target.Position))
                .Select(target => SurfaceGeometry.Vec.Of(target.Position))
                .ToList();
            IList<KeyValuePair<IPXBone, float>>[] reached = targets
                .Where(target => Vectors.Finite(target.Position))
                .Select(VertexWeights.Read)
                .ToArray();
            List<KeyValuePair<IPXVertex, IList<KeyValuePair<IPXBone, float>>>> made =
                new List<KeyValuePair<IPXVertex, IList<KeyValuePair<IPXBone, float>>>>();
            foreach (IPXVertex vertex in picked)
            {
                if (!Vectors.Finite(vertex.Position))
                {
                    continue;
                }

                SurfaceGeometry.Vec here = SurfaceGeometry.Vec.Of(vertex.Position);
                int nearest = -1;
                double best = double.PositiveInfinity;
                for (int goal = 0; goal < goals.Count; goal++)
                {
                    double apart = (goals[goal] - here).Length;
                    if (apart < best)
                    {
                        best = apart;
                        nearest = goal;
                    }
                }

                double ratio = nearest < 0 ? 0d : 1d - (best / radius);
                if (!(ratio > 0d))
                {
                    continue;
                }

                made.Add(new KeyValuePair<IPXVertex, IList<KeyValuePair<IPXBone, float>>>(
                    vertex,
                    VertexWeights.Settled(
                        Weighted(VertexWeights.Read(vertex), (float)(1d - ratio))
                            .Concat(Weighted(reached[nearest], (float)ratio)))));
            }

            return made;
        }

        private static bool TryChains(
            McpMethodContext context,
            IPXPmx model,
            string operation,
            out IList<IList<IPXBone>> chains,
            out string code,
            out string message)
        {
            chains = null;
            code = null;
            message = null;
            object given;
            bool pointed = context.Params.TryGetValue(ChainsName, out given);
            if (!string.Equals(operation, BlendAlongChain, StringComparison.Ordinal)
                && !string.Equals(operation, BlendAcrossChains, StringComparison.Ordinal))
            {
                if (!pointed)
                {
                    return true;
                }

                code = ToolEnvelope.InvalidArgument;
                message = ChainsName + " を渡せるのは " + BlendAlongChain + "・" + BlendAcrossChains
                    + " のときだけである。";

                return false;
            }

            string shape = ChainsName + " は、ボーンの位置を根元から先端の順に並べた並びを1つ以上並べた並びでなければならない。";
            object[] items = given as object[];
            if (items == null || items.Length == 0)
            {
                code = ToolEnvelope.InvalidArgument;
                message = shape;

                return false;
            }

            List<IList<IPXBone>> taken = new List<IList<IPXBone>>();
            foreach (object item in items)
            {
                List<int> positions;
                if (!PositionInput.TryMany(
                    item, ChainsName, shape, model.Bone.Count, false, out positions, out code, out message))
                {
                    return false;
                }

                taken.Add(positions.Select(at => model.Bone[at]).ToList());
            }

            chains = taken;

            return true;
        }

        private static void BlendedAlong(IEnumerable<IPXVertex> picked, IList<IList<IPXBone>> chains)
        {
            IList<ChainPath> paths = chains.Select(ChainPath.Of).Where(path => path != null).ToList();
            foreach (IPXVertex vertex in picked)
            {
                if (!Vectors.Finite(vertex.Position))
                {
                    continue;
                }

                ChainPath nearest = null;
                double best = double.PositiveInfinity;
                double along = 0d;
                foreach (ChainPath path in paths)
                {
                    double apart;
                    double travelled;
                    path.Project(vertex.Position, out apart, out travelled);
                    if (apart < best)
                    {
                        best = apart;
                        along = travelled;
                        nearest = path;
                    }
                }

                if (nearest == null)
                {
                    continue;
                }

                vertex.SDEF = false;
                VertexWeights.Write(vertex, VertexWeights.Settled(nearest.Shares(along)));
            }
        }

        private static bool TryAcross(
            McpMethodContext context,
            string operation,
            out bool closed,
            out bool smooth,
            out string code,
            out string message)
        {
            closed = false;
            smooth = false;
            code = ToolEnvelope.InvalidArgument;
            message = null;
            object closedGiven;
            object curveGiven;
            bool closedPointed = context.Params.TryGetValue(ClosedName, out closedGiven);
            bool curvePointed = context.Params.TryGetValue(CurveName, out curveGiven);
            if (!string.Equals(operation, BlendAcrossChains, StringComparison.Ordinal))
            {
                if (closedPointed || curvePointed)
                {
                    message = (closedPointed ? ClosedName : CurveName) + " を渡せるのは " + BlendAcrossChains
                        + " のときだけである。";

                    return false;
                }

                code = null;

                return true;
            }

            if (closedGiven != null && !(closedGiven is bool))
            {
                message = ClosedName + " は真か偽でなければならない。";

                return false;
            }

            string curve = curveGiven == null ? ModelPlaceElements.LinearCurve : curveGiven as string;
            if (!string.Equals(curve, ModelPlaceElements.LinearCurve, StringComparison.Ordinal)
                && !string.Equals(curve, ModelPlaceElements.SmoothCurve, StringComparison.Ordinal))
            {
                message = CurveName + " は " + ModelPlaceElements.LinearCurve + "・"
                    + ModelPlaceElements.SmoothCurve + " のどちらかでなければならない。";

                return false;
            }

            closed = closedGiven != null && (bool)closedGiven;
            smooth = string.Equals(curve, ModelPlaceElements.SmoothCurve, StringComparison.Ordinal);
            code = null;

            return true;
        }

        private static void BlendedAcross(
            IEnumerable<IPXVertex> picked, IList<IList<IPXBone>> chains, bool closed, bool smooth)
        {
            IList<ChainPath> paths = chains.Select(ChainPath.Of).ToList();
            foreach (IPXVertex vertex in picked)
            {
                if (!Vectors.Finite(vertex.Position))
                {
                    continue;
                }

                double[] apart = new double[paths.Count];
                double[] along = new double[paths.Count];
                double[][] nearest = new double[paths.Count][];
                int chosen = -1;
                for (int at = 0; at < paths.Count; at++)
                {
                    apart[at] = double.PositiveInfinity;
                    if (paths[at] == null)
                    {
                        continue;
                    }

                    paths[at].Project(vertex.Position, out apart[at], out along[at], out nearest[at]);
                    if (chosen < 0 || apart[at] < apart[chosen])
                    {
                        chosen = at;
                    }
                }

                if (chosen < 0)
                {
                    continue;
                }

                int partner = -1;
                foreach (int side in new[] { chosen - 1, chosen + 1 })
                {
                    int at = closed ? (side + paths.Count) % paths.Count : side;
                    if (at >= 0 && at < paths.Count && at != chosen && paths[at] != null
                        && (partner < 0 || apart[at] < apart[partner]))
                    {
                        partner = at;
                    }
                }

                double share = partner < 0 ? 0d : Across(vertex.Position, nearest[chosen], nearest[partner]);
                share = smooth ? (3d * share * share) - (2d * share * share * share) : share;
                IEnumerable<KeyValuePair<IPXBone, float>> shares =
                    Weighted(paths[chosen].Shares(along[chosen]), (float)(1d - share));
                if (share > 0d)
                {
                    shares = shares.Concat(Weighted(paths[partner].Shares(along[partner]), (float)share));
                }

                vertex.SDEF = false;
                VertexWeights.Write(vertex, VertexWeights.Settled(shares));
            }
        }

        /// <summary>
        /// 点を、最も近いチェーンの最寄り点から相手の最寄り点への線分へ射影した位置の割合を、0 から 1 に
        /// 収めた値。2つの最寄り点が同じ点なら 0。
        /// </summary>
        private static double Across(V3 point, double[] from, double[] to)
        {
            double[] toward = { to[0] - from[0], to[1] - from[1], to[2] - from[2] };
            double square = (toward[0] * toward[0]) + (toward[1] * toward[1]) + (toward[2] * toward[2]);
            if (!(square > 0d))
            {
                return 0d;
            }

            double ratio = ((((double)point.X - from[0]) * toward[0])
                + (((double)point.Y - from[1]) * toward[1])
                + (((double)point.Z - from[2]) * toward[2])) / square;

            return ratio < 0d ? 0d : (ratio > 1d ? 1d : ratio);
        }

        private sealed class ChainPath
        {
            private ChainPath(IList<IPXBone> bones, V3[] points, double[] starts, double[] lengths)
            {
                Bones = bones;
                Points = points;
                Starts = starts;
                Lengths = lengths;
            }

            private IList<IPXBone> Bones { get; }

            private V3[] Points { get; }

            private double[] Starts { get; }

            private double[] Lengths { get; }

            /// <summary>折れ線の点に有限でない座標があれば null を返す。</summary>
            public static ChainPath Of(IList<IPXBone> bones)
            {
                V3[] points = bones.Select(bone => bone.Position)
                    .Concat(new[] { Tip(bones[bones.Count - 1]) })
                    .ToArray();
                if (!points.All(Vectors.Finite))
                {
                    return null;
                }

                double[] lengths = Enumerable.Range(0, bones.Count)
                    .Select(at => Length(points[at], points[at + 1]))
                    .ToArray();
                double[] starts = new double[bones.Count];
                for (int at = 1; at < bones.Count; at++)
                {
                    starts[at] = starts[at - 1] + lengths[at - 1];
                }

                return new ChainPath(bones, points, starts, lengths);
            }

            /// <summary>
            /// 点から折れ線までの最短の距離と、最も近い点の根元からの道のり。距離が等しければ根元に近い区間を採る。
            /// </summary>
            public void Project(V3 point, out double apart, out double travelled)
            {
                double[] nearest;
                Project(point, out apart, out travelled, out nearest);
            }

            /// <summary><paramref name="nearest"/> は折れ線の上の最も近い点。</summary>
            public void Project(V3 point, out double apart, out double travelled, out double[] nearest)
            {
                apart = double.PositiveInfinity;
                travelled = 0d;
                nearest = null;
                for (int at = 0; at < Bones.Count; at++)
                {
                    V3 from = Points[at];
                    V3 to = Points[at + 1];
                    double alongX = (double)to.X - from.X;
                    double alongY = (double)to.Y - from.Y;
                    double alongZ = (double)to.Z - from.Z;
                    double awayX = (double)point.X - from.X;
                    double awayY = (double)point.Y - from.Y;
                    double awayZ = (double)point.Z - from.Z;
                    double square = (alongX * alongX) + (alongY * alongY) + (alongZ * alongZ);
                    double ratio = square > 0d
                        ? ((awayX * alongX) + (awayY * alongY) + (awayZ * alongZ)) / square
                        : 0d;
                    ratio = ratio < 0d ? 0d : (ratio > 1d ? 1d : ratio);
                    double offX = awayX - (alongX * ratio);
                    double offY = awayY - (alongY * ratio);
                    double offZ = awayZ - (alongZ * ratio);
                    double distance = Math.Sqrt((offX * offX) + (offY * offY) + (offZ * offZ));
                    if (distance < apart)
                    {
                        apart = distance;
                        travelled = Starts[at] + (Lengths[at] * ratio);
                        nearest = new[]
                        {
                            from.X + (alongX * ratio),
                            from.Y + (alongY * ratio),
                            from.Z + (alongZ * ratio),
                        };
                    }
                }
            }

            public IList<KeyValuePair<IPXBone, float>> Shares(double travelled)
            {
                int last = Bones.Count - 1;
                double[] middles = Enumerable.Range(0, Bones.Count)
                    .Select(at => Starts[at] + (Lengths[at] / 2d))
                    .ToArray();
                if (!(travelled > middles[0]))
                {
                    return Whole(Bones[0]);
                }

                if (!(travelled < middles[last]))
                {
                    return Whole(Bones[last]);
                }

                int lower = 0;
                while (!(travelled < middles[lower + 1]))
                {
                    lower++;
                }

                double first = (middles[lower + 1] - travelled) / (middles[lower + 1] - middles[lower]);

                return new List<KeyValuePair<IPXBone, float>>
                {
                    new KeyValuePair<IPXBone, float>(Bones[lower], (float)first),
                    new KeyValuePair<IPXBone, float>(Bones[lower + 1], (float)(1d - first)),
                };
            }

            private static double Length(V3 from, V3 to)
            {
                double x = (double)to.X - from.X;
                double y = (double)to.Y - from.Y;
                double z = (double)to.Z - from.Z;

                return Math.Sqrt((x * x) + (y * y) + (z * z));
            }

            private static IList<KeyValuePair<IPXBone, float>> Whole(IPXBone bone)
            {
                return new List<KeyValuePair<IPXBone, float>> { new KeyValuePair<IPXBone, float>(bone, 1f) };
            }
        }

        private static IEnumerable<KeyValuePair<IPXBone, float>> Weighted(
            IEnumerable<KeyValuePair<IPXBone, float>> shares, float by)
        {
            return shares.Select(
                share => new KeyValuePair<IPXBone, float>(share.Key, share.Value * by));
        }

        /// <summary>同じ面に載っている頂点の表。自分自身は入らない。</summary>
        private static IDictionary<IPXVertex, ISet<IPXVertex>> Around(IPXPmx model)
        {
            Dictionary<IPXVertex, ISet<IPXVertex>> around =
                new Dictionary<IPXVertex, ISet<IPXVertex>>(ReferenceComparer<IPXVertex>.Instance);
            foreach (IPXMaterial material in model.Material)
            {
                foreach (IPXFace face in material.Faces)
                {
                    IPXVertex[] corners =
                        { face.Vertex1, face.Vertex2, face.Vertex3 };
                    foreach (IPXVertex corner in corners.Where(held => held != null))
                    {
                        foreach (IPXVertex other in corners.Where(held => held != null))
                        {
                            if (!ReferenceEquals(corner, other))
                            {
                                Met(around, corner).Add(other);
                            }
                        }
                    }
                }
            }

            return around;
        }

        private static ISet<IPXVertex> Met(
            IDictionary<IPXVertex, ISet<IPXVertex>> around, IPXVertex corner)
        {
            ISet<IPXVertex> held;
            if (!around.TryGetValue(corner, out held))
            {
                held = new HashSet<IPXVertex>(ReferenceComparer<IPXVertex>.Instance);
                around[corner] = held;
            }

            return held;
        }

        private static void Nearest(IPXPmx model, IList<IPXVertex> picked, bool alongTheBone)
        {
            if (model.Bone.Count == 0)
            {
                return;
            }

            IList<IPXBone> bones = model.Bone;
            NearestBones table = bones.All(bone => Vectors.Finite(bone.Position)
                    && (!alongTheBone || Vectors.Finite(Tip(bone))))
                ? (alongTheBone ? NearestBones.BySegment(bones, Tip) : NearestBones.ByPosition(bones))
                : null;
            foreach (IPXVertex vertex in picked)
            {
                IPXBone closest = table != null && Vectors.Finite(vertex.Position)
                    ? table.Closest(vertex.Position)
                    : Scanned(bones, vertex, alongTheBone);
                VertexWeights.Write(
                    vertex, new[] { new KeyValuePair<IPXBone, float>(closest, 1f) });
            }
        }

        /// <summary>全ボーンを順に比べて最も近いものを選ぶ。距離が等しければ先のものを残す。</summary>
        private static IPXBone Scanned(IList<IPXBone> bones, IPXVertex vertex, bool alongTheBone)
        {
            IPXBone closest = null;
            float best = 0f;
            foreach (IPXBone bone in bones)
            {
                float apart = alongTheBone
                    ? Vectors.DistanceToSegment(vertex.Position, bone.Position, Tip(bone))
                    : Vectors.Distance(vertex.Position, bone.Position);
                if (closest != null && apart >= best)
                {
                    continue;
                }

                closest = bone;
                best = apart;
            }

            return closest;
        }

        /// <summary>そのボーンの表示先の点。表示先を持たないボーンでは根元と同じ点になる。</summary>
        private static V3 Tip(IPXBone bone)
        {
            return bone.ToBone != null
                ? bone.ToBone.Position
                : Vectors.Add(bone.Position, bone.ToOffset);
        }

        /// <summary>鏡像の相手から写し、相手を持たない頂点の数を返す。</summary>
        private static int Mirrored(IPXPmx model, IList<int> chosen, string axis)
        {
            int[] pointed = chosen.Distinct().ToArray();
            IDictionary<int, int> partners =
                MirrorPartners.OfVertices(model, MirrorPartners.AxisIndex(axis), pointed);
            List<KeyValuePair<IPXVertex, IPXVertex>> pairs =
                new List<KeyValuePair<IPXVertex, IPXVertex>>();
            foreach (KeyValuePair<int, int> partner in partners)
            {
                if (partner.Key != partner.Value)
                {
                    pairs.Add(new KeyValuePair<IPXVertex, IPXVertex>(
                        model.Vertex[partner.Key], (IPXVertex)model.Vertex[partner.Value].Clone()));
                }
            }

            foreach (KeyValuePair<IPXVertex, IPXVertex> pair in pairs)
            {
                IPXVertex vertex = pair.Key;
                IPXVertex twin = pair.Value;
                vertex.SDEF = false;
                VertexWeights.Write(
                    vertex,
                    VertexWeights.Read(twin)
                        .Select(share => new KeyValuePair<IPXBone, float>(
                            MirrorPartners.OfBone(model, share.Key) ?? share.Key, share.Value))
                        .ToList());
                vertex.SDEF = twin.SDEF;
                VertexWeights.MirrorSdef(vertex, twin, point => MirrorPartners.Across(point, axis));
            }

            return pointed.Count(at => !partners.ContainsKey(at));
        }
    }
}
