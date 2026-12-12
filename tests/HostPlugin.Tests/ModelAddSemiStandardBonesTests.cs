using System;
using System.Collections.Generic;
using System.Linq;
using PEPlugin.Pmx;
using PEPlugin.SDX;
using Xunit;

namespace PmxEditorMcp.Tests
{
    public sealed class ModelAddSemiStandardBonesTests : IDisposable
    {
        private const string ToolName = "model_add_semi_standard_bones";

        private const string Items = "items";

        private const string ExcludeMaterialIndices = "excludeMaterialIndices";

        private const string AddToFrames = "addToFrames";

        private const string Added = "added";

        private const string Skipped = "skipped";

        private const string ChangedVertices = "changedVertices";

        private const string InvalidArgument = "TOOL_INVALID_ARGUMENT";

        private const int Digits = 4;

        private readonly ComposedEditFixture _fixture = new ComposedEditFixture();

        public ModelAddSemiStandardBonesTests()
        {
            Standard();
        }

        public void Dispose()
        {
            _fixture.Dispose();
        }

        [Fact]
        public void UpperBody2SitsBetweenTheUpperBodyAndTheNeckAndTakesOverTheChildren()
        {
            Add("upperBody2");

            IPXBone made = Named("上半身2");
            At(made, 0f, 13.4f, 0f);
            Assert.Same(Named("上半身"), made.Parent);
            Assert.Same(made, Named("首").Parent);
            Assert.Same(made, Named("右肩").Parent);
            Assert.Same(made, Named("左肩").Parent);
            Assert.Same(made, Named("上半身").ToBone);
            Assert.Equal("upper body2", made.NameE);
            Near(new[] { 0f, 2.08f, 0f }, made.ToOffset);
            Assert.Equal(IndexOf("上半身") + 1, IndexOf("上半身2"));
        }

        [Fact]
        public void UpperBody2SplitsTheVerticesHeldByTheUpperBodyByTheirHeight()
        {
            FakeVertex below = Vertex(0f, 12f, 0f, "上半身");
            FakeVertex above = Vertex(0f, 15f, 0f, "上半身");
            FakeVertex between = Vertex(0f, 13.66f, 0f, "上半身");
            FakeVertex forward = Vertex(0f, 13.4f, 0.52f, "上半身");
            FakeVertex sharedAbove = Vertex(0f, 15f, 0f, "上半身", "首");
            FakeVertex sharedBelow = Vertex(0f, 12.5f, 0f, "上半身", "首");
            FakeVertex barelyShared = Vertex(0f, 13.66f, 0f, "上半身", "首");
            Now(barelyShared).Weight1 = 0.96f;
            Now(barelyShared).Weight2 = 0.04f;

            Add("upperBody2");

            Near(1f, Share(below, "上半身"));
            Near(1f, Share(above, "上半身2"));
            Near(0.64f, Share(between, "上半身2"));
            Near(0.36f, Share(between, "上半身"));
            Near(0.64f, Share(forward, "上半身2"));
            Near(0.5f, Share(sharedAbove, "上半身2"));
            Near(0f, Share(sharedAbove, "上半身"));
            Near(0.5f, Share(sharedBelow, "上半身"));
            Near(0f, Share(sharedBelow, "上半身2"));
            Near(0.96f, Share(barelyShared, "上半身2"));
            Near(0.04f, Share(barelyShared, "首"));
        }

        [Fact]
        public void UpperBody2TakesOverOnlyTheUpperBodyBodiesAtOrAboveIt()
        {
            FakeBody high = Body("胸", "上半身", 14f);
            FakeBody low = Body("腹", "上半身", 12f);

            Add("upperBody2");

            Assert.Same(Named("上半身2"), Now(high).Bone);
            Assert.Same(Named("上半身"), Now(low).Bone);
        }

        [Fact]
        public void TheWaistComesUnderTheLowerBodysParentAndCancelsOnTheLegs()
        {
            Add("waist");

            IPXBone waist = Named("腰");
            At(waist, 0f, 11.4f, 0.24f);
            Assert.Same(Named("センター"), waist.Parent);
            Assert.Same(waist, Named("下半身").Parent);
            Assert.Same(waist, Named("上半身").Parent);
            Assert.Same(Named("センター"), Named("センター先").Parent);
            Assert.Equal(IndexOf("センター") + 1, IndexOf("腰"));
            foreach (string side in new[] { "右", "左" })
            {
                IPXBone cancel = Named("腰キャンセル" + side);
                At(cancel, Named(side + "足").Position.X, 11f, 0f);
                Assert.Same(Named("下半身"), cancel.Parent);
                Assert.Same(cancel, Named(side + "足").Parent);
                Assert.True(cancel.IsAppendRotation);
                Assert.Same(waist, cancel.AppendParent);
                Assert.Equal(-1f, cancel.AppendRatio);
                Assert.False(cancel.Visible);
                Assert.Equal(IndexOf(side + "足") - 1, IndexOf("腰キャンセル" + side));
            }
        }

        [Fact]
        public void TheGrooveSitsAboveTheCenterAndTakesOverItsChildren()
        {
            Add("groove");

            IPXBone groove = Named("グルーブ");
            At(groove, 0f, 8.2f, 0f);
            Assert.Same(Named("センター"), groove.Parent);
            Assert.Same(groove, Named("上半身").Parent);
            Assert.Same(groove, Named("下半身").Parent);
            Assert.Same(Named("センター"), Named("センター先").Parent);
            Near(new[] { 0f, 1.4f, 0f }, groove.ToOffset);
            Assert.True(groove.IsRotation);
            Assert.True(groove.IsTranslation);
            Assert.True(groove.Visible);
            Assert.True(groove.Controllable);
        }

        [Fact]
        public void TheLegIkParentSitsOnTheFloorUnderTheLegIk()
        {
            Add("legIkParent");

            IPXBone made = Named("右足IK親");
            At(made, -1f, 0f, 0f);
            Assert.Null(made.Parent);
            Assert.Same(Named("右足ＩＫ"), made.ToBone);
            Assert.Same(made, Named("右足ＩＫ").Parent);
            Assert.Same(Named("左足IK親"), Named("左足ＩＫ").Parent);
            Assert.Equal(IndexOf("右足ＩＫ") - 1, IndexOf("右足IK親"));
            Assert.True(made.IsTranslation);
        }

        [Fact]
        public void TheLegDBonesFollowTheLegsAndAreHiddenFromTheUser()
        {
            Add("legD");

            IPXBone leg = Named("右足D");
            IPXBone knee = Named("右ひざD");
            IPXBone ankle = Named("右足首D");
            Assert.Same(Named("下半身"), leg.Parent);
            Assert.Same(leg, knee.Parent);
            Assert.Same(knee, ankle.Parent);
            At(knee, -1f, 6f, 0f);
            foreach (string name in new[] { "足", "ひざ", "足首" })
            {
                IPXBone made = Named("右" + name + "D");
                Assert.True(made.IsAppendRotation);
                Assert.Same(Named("右" + name), made.AppendParent);
                Assert.Equal(1f, made.AppendRatio);
                Assert.Equal(1, made.Level);
                Assert.False(made.Visible);
                Assert.False(made.Controllable);
                Assert.Null(made.ToBone);
            }

            IPXBone toe = Named("右足先EX");
            At(toe, -1f, 1f / 3f, -4f / 3f);
            Assert.Same(ankle, toe.Parent);
            Assert.Equal(1, toe.Level);
            Near(new[] { 0f, 0f, -1f }, toe.ToOffset);
            Assert.True(toe.Visible);
            Assert.True(toe.Controllable);
            Assert.False(toe.IsTranslation);
        }

        [Fact]
        public void TheLegDBonesTakeOverTheLegWeightsAndBodies()
        {
            FakeVertex thigh = Vertex(-1f, 9f, 0f, "右足");
            FakeVertex shin = Vertex(-1f, 4f, 0f, "右ひざ");
            FakeVertex heel = Vertex(-1f, 0.5f, 0.5f, "右足首");
            FakeVertex toes = Vertex(-1f, 0.2f, -1.2f, "右足首");
            FakeBody body = Body("右すね", "右ひざ", 4f);
            FakeVertex spread = Vertex(-1f, 0.2f, -1.2f, "右足首", "右ひざ");
            Now(spread).Weight1 = 0.98f;
            Now(spread).Weight2 = 0.01f;
            Now(spread).Bone3 = Named("右足");
            Now(spread).Weight3 = 0.01f;

            Add("legD");

            Near(0.3f, Share(spread, "右足先EX"));
            Near(0.7f, Share(spread, "右足首D"));
            Near(0f, Share(spread, "右ひざD"));
            Near(0f, Share(spread, "右足D"));

            Near(1f, Share(thigh, "右足D"));
            Near(1f, Share(shin, "右ひざD"));
            Near(1f, Share(heel, "右足首D"));
            Near(0.3f, Share(toes, "右足先EX"));
            Near(0.7f, Share(toes, "右足首D"));
            Assert.Same(Named("右ひざD"), Now(body).Bone);
        }

        [Fact]
        public void TheToeAndThumbSplitsKeepTheDeformOfTheVertex()
        {
            FakeVertex toes = Vertex(-1f, 0.2f, -1.2f, "右足首", "右ひざ");
            Now(toes).Weight1 = 0.98f;
            Now(toes).Weight2 = 0.02f;
            Now(toes).SDEF = true;
            FakeVertex thumb = Vertex(-8.5f, 14.5f, 0.2f, "右手首", "右親指１");
            Now(thumb).Weight1 = 0.98f;
            Now(thumb).Weight2 = 0.02f;
            Now(thumb).SDEF = true;

            Add("legD", "thumb0");

            Assert.True(Now(toes).SDEF);
            Near(0.3f, Share(toes, "右足先EX"));
            Assert.True(Now(thumb).SDEF);
            Assert.True(Share(thumb, "右親指０") > 0f);
        }

        [Fact]
        public void TheArmTwistSitsOnTheArmWithTheSplitBonesBeside()
        {
            Vertex(-3.233f, 15f, 0.4f, "右腕");

            Add("armTwist");

            IPXBone twist = Named("右腕捩");
            At(twist, -3.8f, 15f, 0f);
            At(Named("右ひじ"), -5f, 15f, 0f);
            Assert.Same(Named("右腕"), twist.Parent);
            Assert.Same(twist, Named("右ひじ").Parent);
            Assert.True(twist.IsFixAxis);
            Near(new[] { -1f, 0f, 0f }, twist.FixAxis);
            Assert.True(twist.Visible);
            float[] spots = { -2.96f, -3.56f, -4.16f };
            for (int at = 1; at <= 3; at++)
            {
                IPXBone split = Named("右腕捩" + at);
                At(split, spots[at - 1], 15f, 0f);
                Assert.Same(Named("右腕"), split.Parent);
                Assert.True(split.IsAppendRotation);
                Assert.Same(twist, split.AppendParent);
                Near(at / 4f, split.AppendRatio);
                Assert.False(split.Visible);
                Assert.Equal(IndexOf("右腕") + 1 + at, IndexOf("右腕捩" + at));
            }

            Assert.Equal(IndexOf("右腕") + 1, IndexOf("右腕捩"));
            Assert.NotNull(Named("左腕捩"));
        }

        [Fact]
        public void TheArmTwistSplitsTheArmWeightsAlongTheArm()
        {
            FakeVertex upper = Vertex(-3.233f, 15f, 0f, "右腕");
            FakeVertex elbow = Vertex(-4.5f, 15f, 0f, "右腕", "右ひじ");

            Add("armTwist");

            Near(0.45f, Share(upper, "右腕捩2"));
            Near(0.55f, Share(upper, "右腕捩1"));
            Near(0.5f, Share(elbow, "右腕捩"));
            Near(0f, Share(elbow, "右腕"));
            Near(0.5f, Share(elbow, "右ひじ"));
        }

        [Fact]
        public void TheWristTwistSitsOnTheForearm()
        {
            Add("wristTwist");

            IPXBone twist = Named("右手捩");
            At(twist, -6.8f, 15f, 0f);
            Assert.Same(Named("右ひじ"), twist.Parent);
            Assert.Same(twist, Named("右手首").Parent);
            Assert.NotNull(Named("右手捩3"));
            Assert.Equal(IndexOf("右ひじ") + 1, IndexOf("右手捩"));
        }

        [Fact]
        public void TheWristTwistSplitsTheForearmWeightsAlongTheForearm()
        {
            FakeVertex forearm = Vertex(-6.233f, 15f, 0f, "右ひじ");

            Add("wristTwist");

            Near(0.45f, Share(forearm, "右手捩2"));
            Near(0.55f, Share(forearm, "右手捩1"));
        }

        [Fact]
        public void TheShoulderPAndTheShoulderCCancelTheShoulderOnTheArm()
        {
            Add("shoulderP");

            IPXBone parent = Named("右肩P");
            IPXBone cancel = Named("右肩C");
            At(parent, -1f, 15f, 0f);
            Assert.Same(Named("上半身"), parent.Parent);
            Assert.Same(parent, Named("右肩").Parent);
            At(cancel, -2f, 15f, 0f);
            Assert.Same(Named("右肩"), cancel.Parent);
            Assert.Same(cancel, Named("右腕").Parent);
            Assert.True(cancel.IsAppendRotation);
            Assert.Same(parent, cancel.AppendParent);
            Assert.Equal(-1f, cancel.AppendRatio);
            Assert.False(cancel.Visible);
            Assert.Equal(IndexOf("右肩") - 1, IndexOf("右肩P"));
            Assert.Equal(IndexOf("右肩") + 1, IndexOf("右肩C"));
        }

        [Fact]
        public void TheThumb0SitsBetweenTheWristAndTheThumb()
        {
            Bone("右親指２", -9f, 14f, 0f, "右親指１");
            Bone("右人指１", -9f, 15.2f, 0f, "右手首");

            Add("thumb0");

            IPXBone made = Named("右親指０");
            At(made, -8.4f, 14.6f, 0f);
            Assert.Same(Named("右手首"), made.Parent);
            Assert.Same(Named("右親指１"), made.ToBone);
            Assert.Same(made, Named("右親指１").Parent);
            Assert.Equal(IndexOf("右親指１") - 1, IndexOf("右親指０"));
            Assert.False(made.IsLocalFrame);
            Assert.False(Named("右親指１").IsLocalFrame);
            Assert.False(Named("右親指２").IsLocalFrame);
        }

        [Fact]
        public void TheThumb0TakesTheWeightNearTheThumbBase()
        {
            FakeVertex near = Vertex(-8.5f, 14.5f, 0.2f, "右手首");
            FakeVertex far = Vertex(-8f, 15f, 0f, "右手首");

            Add("thumb0");

            double reach = Math.Sqrt(0.08) * 1.4;
            double wanted = (1.0 - (0.2 / reach)) * 1.3;
            Near((float)wanted, Share(near, "右親指０"));
            Near((float)(1.0 - wanted), Share(near, "右手首"));
            Near(1f, Share(far, "右手首"));
        }

        [Fact]
        public void TheDummySitsBesideTheHandUnderTheWrist()
        {
            Add("dummy");

            IPXBone right = Named("右ダミー");
            At(right, -8.5f, 14.75f, 0f);
            Assert.Same(Named("右手首"), right.Parent);
            Near(new[] { 0f, -1.2f, 0f }, right.ToOffset);
            Assert.True(right.IsTranslation);
            At(Named("左ダミー"), 8.5f, 14.75f, 0f);
            Assert.Equal(IndexOf("右手首") + 1, IndexOf("右ダミー"));
        }

        [Fact]
        public void TheMasterHoldsTheLooseBonesAndTheRootFrame()
        {
            Named("センター先").ToBone = Named("センター");

            Add("master");

            IPXBone master = _fixture.Model.Bone[0];
            Assert.Equal("全ての親", master.Name);
            Assert.Equal("master", master.NameE);
            Assert.Null(master.Parent);
            Assert.Same(master, Named("センター").Parent);
            Assert.Same(master, Named("右足ＩＫ").Parent);
            Assert.Same(Named("センター"), master.ToBone);
            Assert.Same(master, Named("センター先").ToBone);
            Assert.True(master.IsRotation);
            Assert.True(master.IsTranslation);
            Assert.Equal(new[] { master }, FrameBones(_fixture.Model.RootNode));
            IPXNode center = _fixture.Model.Node.Single(node => node.Name == "センター");
            Assert.Same(Named("センター"), FrameBones(center)[0]);
        }

        [Fact]
        public void TheViewCenterComesFirstWithoutTakingOverTheParents()
        {
            Named("センター先").ToBone = Named("センター");

            Add("viewCenter");

            IPXBone made = _fixture.Model.Bone[0];
            Assert.Equal("操作中心", made.Name);
            Assert.Null(made.Parent);
            Assert.Null(Named("センター").Parent);
            Assert.Same(made, Named("センター先").ToBone);
            Assert.True(made.IsTranslation);
            Assert.Equal(new[] { made }, FrameBones(_fixture.Model.RootNode));
        }

        [Fact]
        public void TheAddedBonesStandNextToTheirBaseInTheSameFrame()
        {
            Add("upperBody2", "legIkParent", "wristTwist", "thumb0", "dummy");

            IList<IPXBone> upper = FrameBones(Frame("体(上)"));
            Assert.Same(Named("上半身2"), upper[upper.IndexOf(Named("上半身")) + 1]);
            IList<IPXBone> legs = FrameBones(Frame("足"));
            Assert.Same(Named("右足IK親"), legs[legs.IndexOf(Named("右足ＩＫ")) - 1]);
            IList<IPXBone> arms = FrameBones(Frame("腕"));
            Assert.Same(Named("右手捩"), arms[arms.IndexOf(Named("右ひじ")) + 1]);
            Assert.Same(Named("右ダミー"), arms[arms.IndexOf(Named("右手首")) + 1]);
            IList<IPXBone> fingers = FrameBones(Frame("指"));
            Assert.Same(Named("右親指０"), fingers[fingers.IndexOf(Named("右親指１")) - 1]);
        }

        [Fact]
        public void TheGrooveGoesIntoACenterFrameWhenTheCenterIsInNoFrame()
        {
            Add("groove");

            IPXNode center = _fixture.Model.Node[0];
            Assert.Equal("センター", center.Name);
            Assert.Equal("center", center.NameE);
            Assert.Equal(new[] { Named("グルーブ") }, FrameBones(center));
        }

        [Fact]
        public void TheHelperBonesAreNotPutIntoFrames()
        {
            Add("waist", "legD", "armTwist", "shoulderP");

            IList<IPXBone> framed = _fixture.Model.Node.SelectMany(FrameBones).ToList();
            Assert.Contains(Named("右足先EX"), framed);
            Assert.Contains(Named("右腕捩"), framed);
            Assert.Contains(Named("右肩P"), framed);
            Assert.DoesNotContain(Named("腰キャンセル右"), framed);
            Assert.DoesNotContain(Named("右足D"), framed);
            Assert.DoesNotContain(Named("右腕捩1"), framed);
            Assert.DoesNotContain(Named("右肩C"), framed);
        }

        [Fact]
        public void FramesStayAsTheyWereWhenAddToFramesIsFalse()
        {
            IList<string> before = Frames();

            ComposedEditFixture.Value(Call(
                ComposedEditFixture.Given(Items, new object[] { "upperBody2", "groove", "viewCenter" }),
                ComposedEditFixture.Given(AddToFrames, false)));

            Assert.Equal(before, Frames());
            Assert.Equal(new[] { Named("センター") }, FrameBones(_fixture.Model.RootNode));
        }

        [Fact]
        public void TheMasterTakesTheRootFrameEvenWhenAddToFramesIsFalse()
        {
            IList<string> before = Frames();

            ComposedEditFixture.Value(Call(
                ComposedEditFixture.Given(Items, new object[] { "master", "viewCenter" }),
                ComposedEditFixture.Given(AddToFrames, false)));

            Assert.Equal(before, Frames());
            Assert.Equal(new[] { Named("全ての親") }, FrameBones(_fixture.Model.RootNode));
        }

        [Fact]
        public void TheKindsAreAddedInTheirOwnOrderWhateverOrderTheyAreGivenIn()
        {
            Add("legD", "waist");

            Assert.Same(Named("腰キャンセル右"), Named("右足D").Parent);
        }

        [Fact]
        public void ASideThatAlreadyHasTheBoneIsSkippedAndTheOtherSideIsAdded()
        {
            FakeBone held = new FakeBone("右足IK親");
            _fixture.Model.Bone.Add(held);

            IDictionary<string, object> value = Add("legIkParent");

            Assert.Single(_fixture.Model.Bone, bone => bone.Name == "右足IK親");
            Assert.Same(Named("左足IK親"), Named("左足ＩＫ").Parent);
            IDictionary<string, object> skip = Assert.Single(SkippedOf(value));
            Assert.Equal("legIkParent", skip["item"]);
            Assert.Equal("right", skip["side"]);
            Assert.Equal("exists", skip["reason"]);
            Assert.Empty((object[])skip["missing"]);
        }

        [Fact]
        public void ASideMissingABaseBoneIsSkippedWithTheMissingNames()
        {
            _fixture.Model.Bone.Remove(Named("左中指１"));

            IDictionary<string, object> value = Add("dummy", "groove");

            Assert.NotNull(Named("右ダミー"));
            Assert.DoesNotContain(_fixture.Model.Bone, bone => bone.Name == "左ダミー");
            IDictionary<string, object> skip = Assert.Single(SkippedOf(value));
            Assert.Equal("dummy", skip["item"]);
            Assert.Equal("left", skip["side"]);
            Assert.Equal("missingBase", skip["reason"]);
            Assert.Equal(new object[] { "左中指１" }, (object[])skip["missing"]);
        }

        [Fact]
        public void TheLegIkIsFoundOnlyByItsFullWidthName()
        {
            Named("左足ＩＫ").Name = "左足IK";

            IDictionary<string, object> value = Add("legIkParent");

            Assert.Same(Named("右足IK親"), Named("右足ＩＫ").Parent);
            Assert.Null(Named("左足IK").Parent);
            IDictionary<string, object> skip = Assert.Single(SkippedOf(value));
            Assert.Equal("left", skip["side"]);
            Assert.Equal("missingBase", skip["reason"]);
            Assert.Equal(new object[] { "左足ＩＫ" }, (object[])skip["missing"]);
        }

        [Fact]
        public void AVertexChangedByTwoKindsIsCountedOnce()
        {
            FakeVertex vertex = Vertex(-8.5f, 14.5f, 0.2f, "右手首", "上半身");

            IDictionary<string, object> value = Add("upperBody2", "thumb0");

            Assert.True(Share(vertex, "上半身2") > 0f);
            Assert.True(Share(vertex, "右親指０") > 0f);
            Assert.Equal(1, value[ChangedVertices]);
        }

        [Fact]
        public void AKindWithoutSidesIsSkippedWithTheSideNone()
        {
            _fixture.Model.Bone.Remove(Named("首"));

            IDictionary<string, object> value = Add("upperBody2");

            IDictionary<string, object> skip = Assert.Single(SkippedOf(value));
            Assert.Equal("upperBody2", skip["item"]);
            Assert.Equal("none", skip["side"]);
            Assert.Equal("missingBase", skip["reason"]);
            Assert.Equal(new object[] { "首" }, (object[])skip["missing"]);
            Assert.Empty((object[])value[Added]);
        }

        [Fact]
        public void TheVerticesOfAnExcludedMaterialKeepTheirWeights()
        {
            FakeVertex kept = Vertex(0f, 15f, 0f, "上半身");
            FakeVertex moved = Vertex(0f, 15f, 0f, "上半身");
            FakeMaterial cloth = new FakeMaterial("服");
            cloth.Faces.Add(new FakeFace(moved, kept, moved));
            FakeMaterial skin = new FakeMaterial("肌");
            skin.Faces.Add(new FakeFace(kept, kept, kept));
            _fixture.Model.Material.Add(cloth);
            _fixture.Model.Material.Add(skin);

            IDictionary<string, object> value = ComposedEditFixture.Value(Call(
                ComposedEditFixture.Given(Items, new object[] { "upperBody2" }),
                ComposedEditFixture.Given(ExcludeMaterialIndices, new object[] { 1L })));

            Near(1f, Share(kept, "上半身"));
            Near(1f, Share(moved, "上半身2"));
            Assert.Equal(1, value[ChangedVertices]);
        }

        [Fact]
        public void TheAnswerListsTheAddedBonesAndCountsTheChangedVertices()
        {
            Vertex(0f, 15f, 0f, "上半身");
            Vertex(0f, 12f, 0f, "上半身");
            Vertex(0f, 5f, 0f, "右ひざ");

            IDictionary<string, object> value = Add("upperBody2", "groove");

            int[] added = ((object[])value[Added]).Select(Convert.ToInt32).ToArray();
            Assert.Equal(new[] { IndexOf("グルーブ"), IndexOf("上半身2") }.OrderBy(at => at), added);
            Assert.Equal(1, value[ChangedVertices]);
            Assert.Empty(SkippedOf(value));
            Assert.Equal(1, _fixture.Commits);
        }

        [Fact]
        public void TheAddedBonesHoldTheFlagsTheyNeed()
        {
            Add("upperBody2", "waist", "armTwist");

            IPXBone upper = Named("上半身2");
            Assert.True(upper.IsRotation);
            Assert.False(upper.IsTranslation);
            Assert.True(upper.Visible);
            Assert.True(upper.Controllable);
            Assert.False(upper.IsIK);
            IPXBone cancel = Named("腰キャンセル右");
            Assert.True(cancel.IsRotation);
            Assert.False(cancel.Visible);
            Assert.True(cancel.Controllable);
            IPXBone split = Named("右腕捩1");
            Assert.True(split.IsRotation);
            Assert.False(split.IsTranslation);
            Assert.True(split.Controllable);
        }

        [Fact]
        public void EveryKindCanBeAddedInOneCall()
        {
            ISet<string> before = new HashSet<string>(_fixture.Model.Bone.Select(bone => bone.Name));

            IDictionary<string, object> value = Add(
                "upperBody2", "waist", "groove", "legIkParent", "legD", "armTwist", "wristTwist",
                "shoulderP", "thumb0", "dummy", "master", "viewCenter");

            Assert.Empty(SkippedOf(value));
            int[] made = Enumerable.Range(0, _fixture.Model.Bone.Count)
                .Where(at => !before.Contains(_fixture.Model.Bone[at].Name))
                .ToArray();
            Assert.Equal(made, ((object[])value[Added]).Select(Convert.ToInt32).ToArray());
            Assert.Equal("操作中心", _fixture.Model.Bone[0].Name);
            Assert.Equal("全ての親", _fixture.Model.Bone[1].Name);
            Assert.Equal(1, _fixture.Commits);
        }

        public static IEnumerable<object[]> RefusedItems()
        {
            yield return new object[] { null };
            yield return new object[] { new object[0] };
            yield return new object[] { new object[] { "tail" } };
            yield return new object[] { new object[] { "groove", "groove" } };
            yield return new object[] { "groove" };
        }

        [Theory]
        [MemberData(nameof(RefusedItems))]
        public void ItemsThatAreNotDistinctKnownKindsAreRefused(object items)
        {
            IDictionary<string, object> envelope = items == null
                ? Call()
                : Call(ComposedEditFixture.Given(Items, items));

            Assert.Equal(InvalidArgument, ComposedEditFixture.Code(envelope));
            Assert.Equal(0, _fixture.Commits);
        }

        [Fact]
        public void AnExcludedMaterialOutsideTheListIsRefused()
        {
            IDictionary<string, object> envelope = Call(
                ComposedEditFixture.Given(Items, new object[] { "groove" }),
                ComposedEditFixture.Given(ExcludeMaterialIndices, new object[] { 0L }));

            Assert.False(Equals(envelope["ok"], true));
            Assert.Equal(0, _fixture.Commits);
        }

        [Fact]
        public void AnAddToFramesThatIsNotABooleanIsRefused()
        {
            IDictionary<string, object> envelope = Call(
                ComposedEditFixture.Given(Items, new object[] { "groove" }),
                ComposedEditFixture.Given(AddToFrames, "yes"));

            Assert.Equal(InvalidArgument, ComposedEditFixture.Code(envelope));
        }

        private void Standard()
        {
            Bone("センター", 0f, 8f, 0f, null);
            Bone("センター先", 0f, 7f, 0f, "センター");
            Bone("上半身", 0f, 12f, 0f, "センター");
            Bone("首", 0f, 16f, 0f, "上半身");
            Bone("頭", 0f, 17f, 0f, "首");
            Bone("下半身", 0f, 12f, 0f, "センター");
            foreach (string side in new[] { "右", "左" })
            {
                float x = side == "右" ? -1f : 1f;
                Bone(side + "足", x, 11f, 0f, "下半身");
                Bone(side + "ひざ", x, 6f, 0f, side + "足");
                Bone(side + "足首", x, 1f, 0f, side + "ひざ");
            }

            foreach (string side in new[] { "右", "左" })
            {
                float x = side == "右" ? -1f : 1f;
                Bone(side + "肩", x, 15f, 0f, "上半身");
                Bone(side + "腕", 2f * x, 15f, 0f, side + "肩");
                Bone(side + "ひじ", 5f * x, 15f, 0f, side + "腕");
                Bone(side + "手首", 8f * x, 15f, 0f, side + "ひじ");
                Bone(side + "親指１", 8.6f * x, 14.4f, 0f, side + "手首");
                Bone(side + "中指１", 9f * x, 15f, 0f, side + "手首");
            }

            foreach (string side in new[] { "右", "左" })
            {
                float x = side == "右" ? -1f : 1f;
                Bone(side + "足ＩＫ", x, 1f, 0f, null);
                Bone(side + "つま先ＩＫ", x, 0f, -2f, side + "足ＩＫ");
            }

            foreach (IPXBone bone in _fixture.Model.Bone)
            {
                bone.Visible = true;
                bone.Controllable = true;
                bone.IsRotation = true;
            }

            _fixture.Model.RootNode.Items.Add(new FakeBoneNodeItem(Named("センター")));
            Node("体(上)", "上半身", "首", "頭");
            Node("腕", "右肩", "右腕", "右ひじ", "右手首", "左肩", "左腕", "左ひじ", "左手首");
            Node("指", "右親指１", "右中指１", "左親指１", "左中指１");
            Node("足", "下半身", "右足ＩＫ", "右足", "右ひざ", "右足首", "左足ＩＫ", "左足", "左ひざ", "左足首");
        }

        private void Bone(string name, float x, float y, float z, string parent)
        {
            FakeBone bone = new FakeBone(name)
            {
                Position = new V3(x, y, z),
                Parent = parent == null ? null : Named(parent),
            };
            _fixture.Model.Bone.Add(bone);
        }

        private void Node(string name, params string[] bones)
        {
            FakeNode node = new FakeNode(name);
            foreach (string bone in bones)
            {
                node.Items.Add(new FakeBoneNodeItem(Named(bone)));
            }

            _fixture.Model.Node.Add(node);
        }

        private IDictionary<string, object> Add(params string[] items)
        {
            return ComposedEditFixture.Value(Call(
                ComposedEditFixture.Given(Items, items.Cast<object>().ToArray())));
        }

        private IDictionary<string, object> Call(params KeyValuePair<string, object>[] given)
        {
            return _fixture.Call(ToolName, ComposedEditFixture.Arguments(given));
        }

        private static IList<IDictionary<string, object>> SkippedOf(IDictionary<string, object> value)
        {
            return ((object[])value[Skipped]).Cast<IDictionary<string, object>>().ToList();
        }

        /// <summary>エディタのいまのボーンのうち、その名前のもの。</summary>
        private IPXBone Named(string name)
        {
            return _fixture.Model.Bone.Single(bone => bone.Name == name);
        }

        private int IndexOf(string name)
        {
            return _fixture.Model.Bone.IndexOf(Named(name));
        }

        private IPXNode Frame(string name)
        {
            return _fixture.Model.Node.Single(node => node.Name == name);
        }

        private static IList<IPXBone> FrameBones(IPXNode node)
        {
            return node.Items.Where(item => item.IsBone).Select(item => item.BoneItem.Bone).ToList();
        }

        private IList<string> Frames()
        {
            return _fixture.Model.Node
                .Select(node => node.Name + ":" + string.Join(",", FrameBones(node).Select(bone => bone.Name)))
                .ToList();
        }

        private T Now<T>(T held)
            where T : class
        {
            return _fixture.Now(held);
        }

        private FakeVertex Vertex(float x, float y, float z, params string[] bones)
        {
            FakeVertex vertex = new FakeVertex(x, y, z);
            float share = 1f / bones.Length;
            if (bones.Length > 0)
            {
                vertex.Bone1 = Named(bones[0]);
                vertex.Weight1 = share;
            }

            if (bones.Length > 1)
            {
                vertex.Bone2 = Named(bones[1]);
                vertex.Weight2 = share;
            }

            _fixture.Model.Vertex.Add(vertex);

            return vertex;
        }

        private FakeBody Body(string name, string bone, float y)
        {
            FakeBody body = new FakeBody(name) { Bone = Named(bone), Position = new V3(0f, y, 0f) };
            _fixture.Model.Body.Add(body);

            return body;
        }

        /// <summary>その頂点がその名前のボーンへ振っているウェイトの合計。振っていなければ0。</summary>
        private float Share(IPXVertex given, string name)
        {
            IPXVertex now = Now(given);
            IPXBone[] held = { now.Bone1, now.Bone2, now.Bone3, now.Bone4 };
            float[] weights = { now.Weight1, now.Weight2, now.Weight3, now.Weight4 };
            float share = 0f;
            for (int at = 0; at < held.Length; at++)
            {
                if (held[at] != null && held[at].Name == name)
                {
                    share += weights[at];
                }
            }

            return share;
        }

        private static void At(IPXBone bone, float x, float y, float z)
        {
            Near(new[] { x, y, z }, bone.Position);
        }

        private static void Near(float[] wanted, V3 found)
        {
            Near(wanted[0], found.X);
            Near(wanted[1], found.Y);
            Near(wanted[2], found.Z);
        }

        private static void Near(float wanted, float found)
        {
            Assert.Equal(wanted, found, Digits);
        }
    }
}
