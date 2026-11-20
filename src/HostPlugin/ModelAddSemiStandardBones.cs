using System;
using System.Collections.Generic;
using System.Linq;
using PEPlugin;
using PEPlugin.Pmx;
using PEPlugin.SDX;

namespace PmxEditorMcp
{
    public static class ModelAddSemiStandardBones
    {
        public const string ToolName = "model_add_semi_standard_bones";

        public const string ItemsName = "items";

        public const string ExcludeMaterialIndicesName = "excludeMaterialIndices";

        public const string AddToFramesName = "addToFrames";

        public const string AddedName = "added";

        public const string SkippedName = "skipped";

        public const string ChangedVerticesName = "changedVertices";

        public const string UpperBody2 = "upperBody2";

        public const string Waist = "waist";

        public const string Groove = "groove";

        public const string LegIkParent = "legIkParent";

        public const string LegD = "legD";

        public const string ArmTwist = "armTwist";

        public const string WristTwist = "wristTwist";

        public const string ShoulderP = "shoulderP";

        public const string Thumb0 = "thumb0";

        public const string Dummy = "dummy";

        public const string Master = "master";

        public const string ViewCenter = "viewCenter";

        private const string Exists = "exists";

        private const string MissingBase = "missingBase";

        private const string NoSide = "none";

        private const string CenterTip = "センター先";

        private const string CenterFrameName = "センター";

        private const float DominantShare = 0.97f;

        public static IList<string> Items
        {
            get
            {
                return new[]
                {
                    UpperBody2, Waist, Groove, LegIkParent, LegD, ArmTwist, WristTwist,
                    ShoulderP, Thumb0, Dummy, Master, ViewCenter,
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

            List<string> known = new List<string>
            {
                ItemsName,
                ExcludeMaterialIndicesName,
                AddToFramesName,
            };
            methods.Add(
                ToolName,
                edit.Method(known, (context, pmx) => Run(context, (IPXPmx)pmx, (IPXPmxBuilder)builder())));
        }

        private static ComposedEditResult Run(McpMethodContext context, IPXPmx model, IPXPmxBuilder builder)
        {
            IList<string> wanted;
            IList<int> excluded;
            bool frames;
            string code;
            string message;
            if (!TryItems(context, out wanted, out message))
            {
                return ComposedEditResult.Refuse(ToolEnvelope.InvalidArgument, message);
            }

            if (!TryExcluded(context, model, out excluded, out code, out message))
            {
                return ComposedEditResult.Refuse(code, message);
            }

            if (!TryFrames(context, out frames, out message))
            {
                return ComposedEditResult.Refuse(ToolEnvelope.InvalidArgument, message);
            }

            IDictionary<IPXVertex, Deformation> before = model.Vertex.ToDictionary(
                vertex => vertex, vertex => new Deformation(vertex), ReferenceComparer<IPXVertex>.Instance);
            Work work = new Work(model, builder, frames, Editable(model, excluded));
            foreach (string item in Items.Where(item => wanted.Contains(item, StringComparer.Ordinal)))
            {
                Add(work, item);
            }

            int[] added = work.Made
                .Select(bone => model.Bone.IndexOf(bone))
                .OrderBy(at => at)
                .ToArray();
            int changed = model.Vertex.Count(vertex => !before[vertex].Same(new Deformation(vertex)));
            Dictionary<string, object> value = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                { AddedName, added.Cast<object>().ToArray() },
                { SkippedName, work.Skipped.Cast<object>().ToArray() },
                { ChangedVerticesName, changed },
            };

            return ComposedEditResult.Complete(value);
        }

        private static bool TryItems(McpMethodContext context, out IList<string> wanted, out string message)
        {
            wanted = null;
            message = ItemsName + " は次の種類を重ねずに1つ以上並べたものでなければならない: "
                + string.Join("・", Items.ToArray());
            object given;
            context.Params.TryGetValue(ItemsName, out given);
            object[] listed = given as object[];
            if (listed == null || listed.Length == 0
                || listed.Any(item => !Items.Contains(item as string, StringComparer.Ordinal)))
            {
                return false;
            }

            List<string> names = listed.Cast<string>().ToList();
            if (names.Distinct(StringComparer.Ordinal).Count() != names.Count)
            {
                return false;
            }

            wanted = names;
            message = null;

            return true;
        }

        private static bool TryExcluded(
            McpMethodContext context,
            IPXPmx model,
            out IList<int> excluded,
            out string code,
            out string message)
        {
            excluded = new int[0];
            code = null;
            message = null;
            object given;
            if (!context.Params.TryGetValue(ExcludeMaterialIndicesName, out given))
            {
                return true;
            }

            List<int> taken;
            if (!PositionInput.TryMany(
                    given,
                    ExcludeMaterialIndicesName,
                    ExcludeMaterialIndicesName + " は材質の位置の並びである。",
                    model.Material.Count,
                    true,
                    out taken,
                    out code,
                    out message))
            {
                return false;
            }

            excluded = taken;

            return true;
        }

        private static bool TryFrames(McpMethodContext context, out bool frames, out string message)
        {
            frames = true;
            message = null;
            object given;
            if (!context.Params.TryGetValue(AddToFramesName, out given))
            {
                return true;
            }

            if (!(given is bool))
            {
                message = AddToFramesName + " は真偽でなければならない。";

                return false;
            }

            frames = (bool)given;

            return true;
        }

        private static IList<IPXVertex> Editable(IPXPmx model, IList<int> excluded)
        {
            HashSet<IPXVertex> kept = new HashSet<IPXVertex>(ReferenceComparer<IPXVertex>.Instance);
            foreach (int at in excluded)
            {
                foreach (IPXFace face in model.Material[at].Faces)
                {
                    kept.Add(face.Vertex1);
                    kept.Add(face.Vertex2);
                    kept.Add(face.Vertex3);
                }
            }

            return model.Vertex.Where(vertex => !kept.Contains(vertex)).ToList();
        }

        private static void Add(Work work, string item)
        {
            switch (item)
            {
                case UpperBody2:
                    AddUpperBody2(work);
                    break;

                case Waist:
                    AddWaist(work);
                    break;

                case Groove:
                    AddGroove(work);
                    break;

                case Master:
                    AddMaster(work);
                    break;

                case ViewCenter:
                    AddViewCenter(work);
                    break;

                default:
                    foreach (bool right in new[] { true, false })
                    {
                        AddSided(work, item, right);
                    }

                    break;
            }
        }

        private static void AddSided(Work work, string item, bool right)
        {
            string side = right ? "右" : "左";
            string tail = right ? "_R" : "_L";
            string sideName = right ? "right" : "left";
            switch (item)
            {
                case LegIkParent:
                    AddLegIkParent(work, side, tail, sideName);
                    break;

                case LegD:
                    AddLegD(work, side, tail, sideName);
                    break;

                case ArmTwist:
                    AddTwist(work, item, sideName, side + "腕捩", "arm twist" + tail, side + "腕", side + "ひじ");
                    break;

                case WristTwist:
                    AddTwist(work, item, sideName, side + "手捩", "wrist twist" + tail, side + "ひじ", side + "手首");
                    break;

                case ShoulderP:
                    AddShoulderP(work, side, tail, sideName);
                    break;

                case Thumb0:
                    AddThumb0(work, side, tail, sideName, right);
                    break;

                default:
                    AddDummy(work, side, tail, sideName, right);
                    break;
            }
        }

        private static void AddUpperBody2(Work work)
        {
            if (!work.Ready(UpperBody2, NoSide, new[] { "上半身2" }, new[] { "上半身", "首" }))
            {
                return;
            }

            IPXBone upper = work.Find("上半身");
            IPXBone neck = work.Find("首");
            IPXBone made = work.Bone("上半身2", "upper body2", Lerp(upper.Position, neck.Position, 0.35f), upper, false);
            made.Level = upper.Level;
            made.ToOffset = Scale(Minus(neck.Position, made.Position), 0.8f);
            float height = made.Position.Y;
            List<IPXVertex> dominated = new List<IPXVertex>();
            foreach (IPXVertex vertex in work.Vertices)
            {
                if (Dominated(vertex, upper))
                {
                    dominated.Add(vertex);
                }
                else if (vertex.Position.Y > height)
                {
                    Replace(vertex, upper, made);
                }
            }

            foreach (IPXVertex vertex in dominated)
            {
                float rise = vertex.Position.Y - height;
                float forward = vertex.Position.Z - made.Position.Z;
                if (forward > 0f)
                {
                    rise += forward / 2f;
                }

                float ratio = rise / (neck.Position.Y - height);
                if (ratio < -0.35f)
                {
                    Pair(vertex, upper, 1f, made);
                }
                else if (ratio > 0.35f)
                {
                    Pair(vertex, made, 1f, neck);
                }
                else
                {
                    Pair(vertex, made, (int)(100f * (ratio + 0.35f) / 0.7f) / 100f, upper);
                }
            }

            foreach (IPXBody body in work.Model.Body)
            {
                if (ReferenceEquals(body.Bone, upper) && body.Position.Y >= height)
                {
                    body.Bone = made;
                }
            }

            work.Adopt(upper, made, null);
            work.After(upper, made);
            upper.ToBone = made;
            work.FrameAfter(upper, made);
        }

        private static void AddWaist(Work work)
        {
            if (!work.Ready(
                    Waist,
                    NoSide,
                    new[] { "腰", "腰キャンセル右", "腰キャンセル左" },
                    new[] { "下半身", "右足", "左足" }))
            {
                return;
            }

            IPXBone lower = work.Find("下半身");
            IPXBone above = lower.Parent;
            if (above == null)
            {
                work.Skip(Waist, NoSide, MissingBase, new[] { "下半身の親" });

                return;
            }

            float lowerY = lower.Position.Y;
            V3 spot = new V3(0f, Lerp(lowerY, work.Find("右足").Position.Y, 0.6f), lowerY * 0.02f);
            IPXBone waist = work.Bone("腰", "waist", spot, above, false);
            waist.Level = above.Level;
            waist.ToOffset = Scale(Minus(lower.Position, waist.Position), 0.8f);
            work.Adopt(above, waist, CenterTip);
            work.After(above, waist);
            work.FrameAfterOrCenter(above, waist);
            foreach (string side in new[] { "右", "左" })
            {
                IPXBone leg = work.Find(side + "足");
                IPXBone cancel = work.Bone("腰キャンセル" + side, string.Empty, leg.Position, leg.Parent, false);
                cancel.Visible = false;
                Appended(cancel, waist, -1f);
                leg.Parent = cancel;
                work.Before(leg, cancel);
            }
        }

        private static void AddGroove(Work work)
        {
            if (!work.Ready(Groove, NoSide, new[] { "グルーブ" }, new[] { "センター" }))
            {
                return;
            }

            IPXBone center = work.Find("センター");
            V3 spot = new V3(center.Position.X, center.Position.Y + 0.2f, center.Position.Z);
            IPXBone groove = work.Bone("グルーブ", "groove", spot, center, true);
            groove.ToOffset = new V3(0f, 1.4f, 0f);
            work.Adopt(center, groove, CenterTip);
            work.After(center, groove);
            work.FrameAfterOrCenter(center, groove);
        }

        private static void AddLegIkParent(Work work, string side, string tail, string sideName)
        {
            string name = side + "足IK親";
            string ikName = side + "足ＩＫ";
            if (!work.Ready(LegIkParent, sideName, new[] { name }, new[] { ikName }))
            {
                return;
            }

            IPXBone ik = work.Find(ikName);
            IPXBone made = work.Bone(
                name, "leg IKP" + tail, new V3(ik.Position.X, 0f, ik.Position.Z), ik.Parent, true);
            made.ToBone = ik;
            ik.Parent = made;
            work.Before(ik, made);
            work.FrameBefore(ik, made);
        }

        private static void AddLegD(Work work, string side, string tail, string sideName)
        {
            string toeName = side + "足先EX";
            if (!work.Ready(
                    LegD,
                    sideName,
                    new[] { side + "足D", side + "ひざD", side + "足首D", toeName },
                    new[] { side + "足", side + "ひざ", side + "足首", side + "つま先ＩＫ" }))
            {
                return;
            }

            IPXBone leg = work.Find(side + "足");
            IPXBone knee = work.Find(side + "ひざ");
            IPXBone ankle = work.Find(side + "足首");
            IPXBone toeIk = work.Find(side + "つま先ＩＫ");
            IPXBone legD = Follower(leg);
            IPXBone kneeD = Follower(knee);
            IPXBone ankleD = Follower(ankle);
            kneeD.Parent = legD;
            ankleD.Parent = kneeD;
            IPXBone toe = work.Bone(
                toeName, "toe2" + tail, Lerp(ankle.Position, toeIk.Position, 2f / 3f), ankleD, false);
            toe.ToOffset = new V3(0f, 0f, -1f);
            toe.Level = ankleD.Level;
            foreach (IPXBone made in new[] { legD, kneeD, ankleD })
            {
                work.Model.Bone.Add(made);
                work.Made.Add(made);
            }

            work.Model.Bone.Remove(toe);
            work.Model.Bone.Add(toe);
            float reach = toe.Position.Z - ankle.Position.Z;
            foreach (IPXVertex vertex in work.Vertices)
            {
                if (Dominated(vertex, ankle))
                {
                    float share = ((vertex.Position.Z - ankle.Position.Z) / reach - 0.75f) / 0.5f;
                    Pair(vertex, toe, float.IsNaN(share) ? 0f : Math.Min(1f, Math.Max(0f, share)), ankle, true);
                }

                Replace(vertex, leg, legD);
                Replace(vertex, knee, kneeD);
                Replace(vertex, ankle, ankleD);
            }

            foreach (IPXBody body in work.Model.Body)
            {
                body.Bone = Moved(body.Bone, leg, legD);
                body.Bone = Moved(body.Bone, knee, kneeD);
                body.Bone = Moved(body.Bone, ankle, ankleD);
            }

            work.FrameAfter(ankle, toe);
        }

        private static void AddTwist(
            Work work, string item, string sideName, string name, string nameE, string upperName, string lowerName)
        {
            string[] names = { name, name + "1", name + "2", name + "3" };
            if (!work.Ready(item, sideName, names, new[] { upperName, lowerName }))
            {
                return;
            }

            IPXBone upper = work.Find(upperName);
            IPXBone lower = work.Find(lowerName);
            V3 from = upper.Position;
            V3 to = lower.Position;
            V3 spot = Lerp(from, to, 0.6f);
            V3 axis = Normalized(Minus(to, from));
            float low = Dot(Minus(from, spot), axis) * 0.8f;
            float high = Dot(Minus(to, spot), axis) * 0.8f;
            IPXBone twist = work.Bone(name, nameE, spot, upper, false);
            twist.FixAxis = axis;
            twist.IsFixAxis = true;
            List<IPXVertex> dominated = new List<IPXVertex>();
            foreach (IPXVertex vertex in work.Vertices)
            {
                float along = Dot(Minus(vertex.Position, spot), axis);
                if (Dominated(vertex, upper))
                {
                    dominated.Add(vertex);
                    low = Math.Min(low, along);
                    high = Math.Max(high, along);
                }
                else if (Holds(vertex, lower) && along > 0f)
                {
                    Replace(vertex, upper, twist);
                }
            }

            IPXBone[] chain = new IPXBone[5];
            chain[0] = upper;
            chain[4] = twist;
            for (int at = 1; at < 4; at++)
            {
                IPXBone split = work.Bone(
                    names[at], string.Empty, Add(spot, Scale(axis, Lerp(low, high, at / 4f))), upper, false);
                split.Visible = false;
                Appended(split, twist, at / 4f);
                chain[at] = split;
            }

            foreach (IPXVertex vertex in dominated)
            {
                float step = (Dot(Minus(vertex.Position, spot), axis) - low) / (high - low) * 4f;
                int at = (int)step;
                IPXBone first = lower;
                IPXBone second = upper;
                if (at >= 0 && at < chain.Length)
                {
                    second = chain[at];
                    if (at + 1 < chain.Length)
                    {
                        first = chain[at + 1];
                    }
                }

                Pair(vertex, first, ((int)(100f * step) % 100) / 100f, second);
            }

            IPXBone previous = upper;
            foreach (IPXBone made in new[] { twist, chain[1], chain[2], chain[3] })
            {
                work.After(previous, made);
                previous = made;
            }

            lower.Parent = twist;
            work.FrameAfter(upper, twist);
        }

        private static void AddShoulderP(Work work, string side, string tail, string sideName)
        {
            string name = side + "肩P";
            string cancelName = side + "肩C";
            string shoulderName = side + "肩";
            string armName = side + "腕";
            if (!work.Ready(ShoulderP, sideName, new[] { name, cancelName }, new[] { shoulderName, armName }))
            {
                return;
            }

            IPXBone shoulder = work.Find(shoulderName);
            IPXBone arm = work.Find(armName);
            IPXBone made = work.Bone(name, "shoulderP" + tail, shoulder.Position, shoulder.Parent, false);
            IPXBone cancel = work.Bone(cancelName, string.Empty, arm.Position, shoulder, false);
            cancel.Visible = false;
            Appended(cancel, made, -1f);
            shoulder.Parent = made;
            arm.Parent = cancel;
            work.Before(shoulder, made);
            work.After(shoulder, cancel);
            work.FrameBefore(shoulder, made);
        }

        private static void AddThumb0(Work work, string side, string tail, string sideName, bool right)
        {
            string name = side + "親指０";
            string wristName = side + "手首";
            string thumbName = side + "親指１";
            if (!work.Ready(Thumb0, sideName, new[] { name }, new[] { wristName, thumbName }))
            {
                return;
            }

            IPXBone wrist = work.Find(wristName);
            IPXBone thumb = work.Find(thumbName);
            V3 spot = Lerp(wrist.Position, thumb.Position, 2f / 3f);
            IPXBone made = work.Bone(name, "thumb0" + tail, spot, wrist, false);
            made.ToBone = thumb;
            thumb.Parent = made;
            work.Before(thumb, made);
            float reach = Length(Minus(thumb.Position, spot)) * 1.4f;
            V3 across = Normalized(right ? new V3(1f, -1f, 0f) : new V3(-1f, -1f, 0f));
            V3 middle = Scale(Add(spot, thumb.Position), 0.5f);
            foreach (IPXVertex vertex in work.Vertices)
            {
                if (!Holds(vertex, wrist) && !Holds(vertex, thumb))
                {
                    continue;
                }

                V3 offset = Minus(vertex.Position, middle);
                float distance = Length(Minus(offset, Scale(across, Dot(offset, across)))) / reach;
                if (!(distance < 1f))
                {
                    continue;
                }

                float share = Math.Min(1f, Math.Max(0f, (1f - distance) * 1.3f));
                if (Dominated(vertex, wrist))
                {
                    Pair(vertex, made, share, wrist, true);
                }
                else if (Dominated(vertex, thumb))
                {
                    Pair(vertex, made, share, thumb, true);
                }
                else
                {
                    Raise(vertex, wrist, made, share);
                }
            }

            work.FrameBefore(thumb, made);
        }

        private static void AddDummy(Work work, string side, string tail, string sideName, bool right)
        {
            string name = side + "ダミー";
            string wristName = side + "手首";
            string middleName = side + "中指１";
            if (!work.Ready(Dummy, sideName, new[] { name }, new[] { wristName, middleName }))
            {
                return;
            }

            IPXBone wrist = work.Find(wristName);
            V3 from = wrist.Position;
            V3 finger = work.Find(middleName).Position;
            V3 level = new V3(finger.X, finger.Y, from.Z);
            V3 along = Normalized(Minus(level, from));
            V3 aside = right ? new V3(-along.Y, along.X, 0f) : new V3(along.Y, -along.X, 0f);
            V3 middle = Scale(Add(from, level), 0.5f);
            IPXBone made = work.Bone(name, "dummy" + tail, Add(middle, Scale(aside, 0.25f)), wrist, true);
            made.ToOffset = Scale(aside, 1.2f);
            work.After(wrist, made);
            work.FrameAfter(wrist, made);
        }

        private static void AddMaster(Work work)
        {
            if (!work.Ready(Master, NoSide, new[] { "全ての親" }, new string[0]))
            {
                return;
            }

            if (work.Model.Bone.Count == 0)
            {
                work.Skip(Master, NoSide, MissingBase, new string[0]);

                return;
            }

            IPXBone first = work.Model.Bone[0];
            IPXBone made = ModelEditBones.Root(work.Model, work.Builder);
            if (made == null)
            {
                work.Skip(Master, NoSide, MissingBase, new string[0]);

                return;
            }

            made.NameE = "master";
            Plain(made);
            made.IsRotation = true;
            made.IsTranslation = true;
            work.Made.Add(made);
            work.Retarget(first, made);
            made.ToBone = first;
            if (work.Frames)
            {
                work.CenterFirst(first);
            }

            work.Root(made);
        }

        private static void AddViewCenter(Work work)
        {
            if (!work.Ready(ViewCenter, NoSide, new[] { "操作中心" }, new string[0]))
            {
                return;
            }

            if (work.Model.Bone.Count == 0)
            {
                work.Skip(ViewCenter, NoSide, MissingBase, new string[0]);

                return;
            }

            IPXBone first = work.Model.Bone[0];
            IPXBone made = work.Bone("操作中心", "view cnt", new V3(0f, 0f, 0f), null, true);
            work.Retarget(first, made);
            work.Model.Bone.Remove(made);
            work.Model.Bone.Insert(0, made);
            if (work.Frames)
            {
                work.CenterFirst(first);
                work.Root(made);
            }
        }

        private static IPXBone Follower(IPXBone source)
        {
            IPXBone made = (IPXBone)((ICloneable)source).Clone();
            Appended(made, source, 1f);
            made.Controllable = false;
            made.Visible = false;
            made.ToBone = null;
            made.ToOffset = new V3(0f, 0f, 0f);
            made.Level += 1;
            made.Name += "D";
            made.NameE += "D";

            return made;
        }

        private static void Plain(IPXBone bone)
        {
            bone.IsIK = false;
            bone.IsAppendRotation = false;
            bone.IsAppendTranslation = false;
            bone.IsAppendLocal = false;
            bone.IsFixAxis = false;
            bone.IsLocalFrame = false;
            bone.IsAfterPhysics = false;
            bone.IsExternal = false;
            bone.Visible = true;
            bone.Controllable = true;
        }

        private static void Appended(IPXBone bone, IPXBone parent, float ratio)
        {
            bone.IsAppendRotation = true;
            bone.AppendParent = parent;
            bone.AppendRatio = ratio;
        }

        private static IPXBone Moved(IPXBone held, IPXBone from, IPXBone to)
        {
            return ReferenceEquals(held, from) ? to : held;
        }

        private static bool Dominated(IPXVertex vertex, IPXBone bone)
        {
            float own = 0f;
            float total = 0f;
            for (int at = 0; at < 4; at++)
            {
                IPXBone held = BoneAt(vertex, at);
                if (held == null)
                {
                    continue;
                }

                float weight = WeightAt(vertex, at);
                total += weight;
                if (ReferenceEquals(held, bone))
                {
                    own += weight;
                }
            }

            return own / total > DominantShare;
        }

        private static bool Holds(IPXVertex vertex, IPXBone bone)
        {
            return Enumerable.Range(0, 4).Any(at => ReferenceEquals(BoneAt(vertex, at), bone));
        }

        private static void Replace(IPXVertex vertex, IPXBone from, IPXBone to)
        {
            vertex.Bone1 = Moved(vertex.Bone1, from, to);
            vertex.Bone2 = Moved(vertex.Bone2, from, to);
            vertex.Bone3 = Moved(vertex.Bone3, from, to);
            vertex.Bone4 = Moved(vertex.Bone4, from, to);
        }

        private static void Pair(IPXVertex vertex, IPXBone first, float share, IPXBone second)
        {
            Pair(vertex, first, share, second, false);
        }

        private static void Pair(IPXVertex vertex, IPXBone first, float share, IPXBone second, bool keepsDeform)
        {
            vertex.Bone1 = first;
            vertex.Bone2 = second;
            vertex.Bone3 = null;
            vertex.Bone4 = null;
            vertex.Weight1 = share;
            vertex.Weight2 = 1f - share;
            vertex.Weight3 = 0f;
            vertex.Weight4 = 0f;
            if (!keepsDeform)
            {
                vertex.SDEF = false;
                vertex.QDEF = false;
            }
        }

        private static void Raise(IPXVertex vertex, IPXBone from, IPXBone to, float share)
        {
            int found = Enumerable.Range(0, 4).FirstOrDefault(at => ReferenceEquals(BoneAt(vertex, at), from));
            if (!ReferenceEquals(BoneAt(vertex, found), from))
            {
                return;
            }

            SetBoneAt(vertex, found, to);
            if (WeightAt(vertex, found) >= share)
            {
                return;
            }

            SetWeightAt(vertex, found, share);
            float rest = Enumerable.Range(0, 4).Where(at => at != found).Sum(at => WeightAt(vertex, at));
            if (rest <= 0f)
            {
                return;
            }

            foreach (int at in Enumerable.Range(0, 4).Where(at => at != found))
            {
                SetWeightAt(vertex, at, WeightAt(vertex, at) * (1f - share) / rest);
            }
        }

        private static IPXBone BoneAt(IPXVertex vertex, int at)
        {
            switch (at)
            {
                case 0:
                    return vertex.Bone1;
                case 1:
                    return vertex.Bone2;
                case 2:
                    return vertex.Bone3;
                default:
                    return vertex.Bone4;
            }
        }

        private static void SetBoneAt(IPXVertex vertex, int at, IPXBone bone)
        {
            switch (at)
            {
                case 0:
                    vertex.Bone1 = bone;
                    break;
                case 1:
                    vertex.Bone2 = bone;
                    break;
                case 2:
                    vertex.Bone3 = bone;
                    break;
                default:
                    vertex.Bone4 = bone;
                    break;
            }
        }

        private static float WeightAt(IPXVertex vertex, int at)
        {
            switch (at)
            {
                case 0:
                    return vertex.Weight1;
                case 1:
                    return vertex.Weight2;
                case 2:
                    return vertex.Weight3;
                default:
                    return vertex.Weight4;
            }
        }

        private static void SetWeightAt(IPXVertex vertex, int at, float weight)
        {
            switch (at)
            {
                case 0:
                    vertex.Weight1 = weight;
                    break;
                case 1:
                    vertex.Weight2 = weight;
                    break;
                case 2:
                    vertex.Weight3 = weight;
                    break;
                default:
                    vertex.Weight4 = weight;
                    break;
            }
        }

        private static float Lerp(float from, float to, float by)
        {
            return from + (by * (to - from));
        }

        private static V3 Lerp(V3 from, V3 to, float by)
        {
            return new V3(Lerp(from.X, to.X, by), Lerp(from.Y, to.Y, by), Lerp(from.Z, to.Z, by));
        }

        private static V3 Add(V3 left, V3 right)
        {
            return new V3(left.X + right.X, left.Y + right.Y, left.Z + right.Z);
        }

        private static V3 Minus(V3 left, V3 right)
        {
            return new V3(left.X - right.X, left.Y - right.Y, left.Z - right.Z);
        }

        private static V3 Scale(V3 given, float by)
        {
            return new V3(given.X * by, given.Y * by, given.Z * by);
        }

        private static float Dot(V3 left, V3 right)
        {
            return (left.X * right.X) + (left.Y * right.Y) + (left.Z * right.Z);
        }

        private static float Length(V3 given)
        {
            return (float)Math.Sqrt(Dot(given, given));
        }

        private static V3 Normalized(V3 given)
        {
            float length = Length(given);

            return length == 0f ? given : Scale(given, 1f / length);
        }

        private sealed class Deformation
        {
            private readonly Dictionary<IPXBone, float> _shares =
                new Dictionary<IPXBone, float>(ReferenceComparer<IPXBone>.Instance);

            private readonly bool _sdef;

            private readonly bool _qdef;

            public Deformation(IPXVertex vertex)
            {
                for (int at = 0; at < 4; at++)
                {
                    IPXBone held = BoneAt(vertex, at);
                    float weight = WeightAt(vertex, at);
                    if (held == null || weight == 0f)
                    {
                        continue;
                    }

                    float sum;
                    _shares.TryGetValue(held, out sum);
                    _shares[held] = sum + weight;
                }

                _sdef = vertex.SDEF;
                _qdef = vertex.QDEF;
            }

            public bool Same(Deformation other)
            {
                float share;

                return _sdef == other._sdef && _qdef == other._qdef && _shares.Count == other._shares.Count
                    && _shares.All(pair => other._shares.TryGetValue(pair.Key, out share) && share == pair.Value);
            }
        }

        private sealed class Work
        {
            public Work(IPXPmx model, IPXPmxBuilder builder, bool frames, IList<IPXVertex> vertices)
            {
                Model = model;
                Builder = builder;
                Frames = frames;
                Vertices = vertices;
            }

            public IPXPmx Model { get; }

            public IPXPmxBuilder Builder { get; }

            public bool Frames { get; }

            public IList<IPXVertex> Vertices { get; }

            public IList<IPXBone> Made { get; } = new List<IPXBone>();

            public IList<IDictionary<string, object>> Skipped { get; } = new List<IDictionary<string, object>>();

            public IPXBone Find(string name)
            {
                return Model.Bone.FirstOrDefault(bone => string.Equals(bone.Name, name, StringComparison.Ordinal));
            }

            /// <summary>偽を返すときは、その理由を <see cref="Skipped"/> へ残す。</summary>
            public bool Ready(string item, string side, IList<string> made, IList<string> bases)
            {
                if (made.Any(name => Find(name) != null))
                {
                    Skip(item, side, Exists, new string[0]);

                    return false;
                }

                string[] missing = bases.Where(name => Find(name) == null).ToArray();
                if (missing.Length > 0)
                {
                    Skip(item, side, MissingBase, missing);

                    return false;
                }

                return true;
            }

            public void Skip(string item, string side, string reason, IList<string> missing)
            {
                Skipped.Add(new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    { "item", item },
                    { "side", side },
                    { "reason", reason },
                    { "missing", missing.Cast<object>().ToArray() },
                });
            }

            /// <summary>作ったボーンは並びの末尾へ置き、<see cref="Made"/> に加える。</summary>
            public IPXBone Bone(string name, string nameE, V3 position, IPXBone parent, bool moves)
            {
                IPXBone made = Builder.Bone();
                made.Name = name;
                made.NameE = nameE;
                made.Position = new V3(position.X, position.Y, position.Z);
                made.Parent = parent;
                Plain(made);
                made.IsRotation = true;
                made.IsTranslation = moves;
                Model.Bone.Add(made);
                Made.Add(made);

                return made;
            }

            public void After(IPXBone anchor, IPXBone made)
            {
                Model.Bone.Remove(made);
                Model.Bone.Insert(Model.Bone.IndexOf(anchor) + 1, made);
            }

            public void Before(IPXBone anchor, IPXBone made)
            {
                Model.Bone.Remove(made);
                Model.Bone.Insert(Model.Bone.IndexOf(anchor), made);
            }

            public void Adopt(IPXBone parent, IPXBone made, string kept)
            {
                foreach (IPXBone bone in Model.Bone)
                {
                    if (!ReferenceEquals(bone, made) && ReferenceEquals(bone.Parent, parent)
                        && !string.Equals(bone.Name, kept, StringComparison.Ordinal))
                    {
                        bone.Parent = made;
                    }
                }
            }

            public void Retarget(IPXBone from, IPXBone to)
            {
                foreach (IPXBone bone in Model.Bone)
                {
                    if (!ReferenceEquals(bone, to) && ReferenceEquals(bone.ToBone, from))
                    {
                        bone.ToBone = to;
                    }
                }
            }

            public bool FrameAfter(IPXBone anchor, IPXBone made)
            {
                return Frames && Framed(anchor, made, 1);
            }

            public bool FrameBefore(IPXBone anchor, IPXBone made)
            {
                return Frames && Framed(anchor, made, 0);
            }

            public void FrameAfterOrCenter(IPXBone anchor, IPXBone made)
            {
                if (Frames && !Framed(anchor, made, 1))
                {
                    Center().Items.Add(Builder.BoneNodeItem(made));
                }
            }

            public void CenterFirst(IPXBone bone)
            {
                if (!Ordinary().Any(node => node.Items.Any(item => Points(item, bone))))
                {
                    Center().Items.Insert(0, Builder.BoneNodeItem(bone));
                }
            }

            public void Root(IPXBone bone)
            {
                Model.RootNode.Items.Clear();
                Model.RootNode.Items.Add(Builder.BoneNodeItem(bone));
            }

            private bool Framed(IPXBone anchor, IPXBone made, int shift)
            {
                foreach (IPXNode node in Ordinary())
                {
                    for (int at = 0; at < node.Items.Count; at++)
                    {
                        if (Points(node.Items[at], anchor))
                        {
                            node.Items.Insert(at + shift, Builder.BoneNodeItem(made));

                            return true;
                        }
                    }
                }

                return false;
            }

            private IList<IPXNode> Ordinary()
            {
                return SdkList.Without(Model.Node, Model.RootNode, Model.ExpressionNode);
            }

            private IPXNode Center()
            {
                IPXNode found = Ordinary().FirstOrDefault(
                    node => string.Equals(node.Name, CenterFrameName, StringComparison.Ordinal));
                if (found != null)
                {
                    return found;
                }

                IPXNode made = Builder.Node();
                made.Name = CenterFrameName;
                made.NameE = "center";
                int at = Model.Node.TakeWhile(
                    node => ReferenceEquals(node, Model.RootNode) || ReferenceEquals(node, Model.ExpressionNode))
                    .Count();
                Model.Node.Insert(at, made);

                return made;
            }

            private static bool Points(IPXNodeItem item, IPXBone bone)
            {
                return item.IsBone && ReferenceEquals(item.BoneItem.Bone, bone);
            }
        }
    }
}
