using System;
using System.Collections.Generic;
using PEPlugin.Pmx;
using PEPlugin.SDX;
using Xunit;

namespace PmxEditorMcp.Tests
{
    public sealed class ModelEditWeightsFromAnotherSurfaceTests : IDisposable
    {
        private const string SurfacePmxHandle = "surfacePmxHandle";

        private const int Digits = 4;

        private readonly ComposedEditFixture _fixture = new ComposedEditFixture();

        private readonly FakePmx _source = new FakePmx();

        public void Dispose()
        {
            _fixture.Dispose();
        }

        [Fact]
        public void TheWeightsOfTheOtherModelsSurfaceLandOnTheBonesOfTheSameNameHere()
        {
            IList<IPXBone> theirs = TheirBones("一", "二", "三");
            FakeVertex[] corners = TheirTriangle(theirs[0], theirs[1], theirs[2]);
            IList<IPXBone> ours = OurBones("元", "三", "二", "一");
            FakeVertex target = Target(0.25f, 0.1f, 0.5f, ours[0]);

            IDictionary<string, object> value = ComposedEditFixture.Value(FromTheirSurface(0));

            Near(0.25, Share(target, ours[3]));
            Near(0.25, Share(target, ours[2]));
            Near(0.5, Share(target, ours[1]));
            Near(0.0, Share(target, ours[0]));
            Assert.Equal(1, value[ModelEditWeights.ChangedName]);
            Assert.Same(theirs[0], corners[0].Bone1);
            Assert.Single(_fixture.Model.Vertex);
        }

        [Fact]
        public void ABoneWithoutTheSameNameHereGoesToTheNearestAncestorThatHasOne()
        {
            IList<IPXBone> theirs = TheirBones("親", "子", "孫");
            ((FakeBone)theirs[1]).Parent = theirs[0];
            ((FakeBone)theirs[2]).Parent = theirs[1];
            TheirTriangle(theirs[2], theirs[2], theirs[2]);
            IList<IPXBone> ours = OurBones("元", "親");
            FakeVertex target = Target(0.25f, 0.1f, 0.5f, ours[0]);

            FromTheirSurface(0);

            Near(1.0, Share(target, ours[1]));
        }

        [Fact]
        public void OfTheAncestorsWithANameHereTheNearestOneIsTaken()
        {
            IList<IPXBone> theirs = TheirBones("祖父", "父", "子");
            ((FakeBone)theirs[1]).Parent = theirs[0];
            ((FakeBone)theirs[2]).Parent = theirs[1];
            TheirTriangle(theirs[2], theirs[2], theirs[2]);
            IList<IPXBone> ours = OurBones("元", "祖父", "父");
            FakeVertex target = Target(0.25f, 0.1f, 0.5f, ours[0]);

            FromTheirSurface(0);

            Near(1.0, Share(target, ours[2]));
            Near(0.0, Share(target, ours[1]));
        }

        [Fact]
        public void OfTheBonesSharingANameHereTheFirstIsTaken()
        {
            IList<IPXBone> theirs = TheirBones("一");
            TheirTriangle(theirs[0], theirs[0], theirs[0]);
            IList<IPXBone> ours = OurBones("元", "一", "一");
            FakeVertex target = Target(0.25f, 0.1f, 0.5f, ours[0]);

            FromTheirSurface(0);

            Near(1.0, Share(target, ours[1]));
            Near(0.0, Share(target, ours[2]));
        }

        [Fact]
        public void TheEditedModelItselfIsRefusedAsTheSurfaceModelAndNothingChanges()
        {
            IList<IPXBone> ours = OurBones("元", "一");
            FakeVertex[] corners =
            {
                new FakeVertex(0f, 0f, 0f) { Bone1 = ours[1], Weight1 = 1f },
                new FakeVertex(1f, 0f, 0f) { Bone1 = ours[1], Weight1 = 1f },
                new FakeVertex(0f, 0f, 1f) { Bone1 = ours[1], Weight1 = 1f },
            };
            foreach (FakeVertex corner in corners)
            {
                _fixture.Model.Vertex.Add(corner);
            }

            FakeMaterial surface = new FakeMaterial("面");
            surface.Faces.Add(new FakeFace(corners[0], corners[1], corners[2]));
            _fixture.Model.Material.Add(surface);
            FakeVertex target = Target(0.25f, 0.1f, 0.5f, ours[0]);
            KeyValuePair<string, object> held = _fixture.HoldModel();

            IDictionary<string, object> envelope = Weights(
                ComposedEditFixture.Given(ComposedOperation.OperationName, ModelEditWeights.FromSurface),
                ComposedEditFixture.Given("surfaceMaterialIndices", new object[] { 0 }),
                ComposedEditFixture.Given(SurfacePmxHandle, held.Value),
                ComposedEditFixture.Given("indices", new object[] { 3 }),
                held);

            Assert.Equal(ToolEnvelope.InvalidArgument, ComposedEditFixture.Code(envelope));
            Assert.Contains(SurfacePmxHandle, ComposedEditFixture.Message(envelope));
            Assert.Same(ours[0], target.Bone1);
            Assert.Equal(1f, target.Weight1);
        }

        [Fact]
        public void ABoneWhoseAncestorsHaveNoNameHereIsRefusedAndNothingChanges()
        {
            IList<IPXBone> theirs = TheirBones("一", "孤");
            TheirTriangle(theirs[0], theirs[1], theirs[0]);
            IList<IPXBone> ours = OurBones("元", "一");
            FakeVertex target = Target(0.25f, 0.1f, 0.5f, ours[0]);

            IDictionary<string, object> envelope = FromTheirSurface(0, _fixture.HoldModel());

            Assert.Equal(ToolEnvelope.NotApplicable, ComposedEditFixture.Code(envelope));
            Assert.Contains("孤", ComposedEditFixture.Message(envelope));
            Assert.Same(ours[0], target.Bone1);
            Assert.Equal(1f, target.Weight1);
            Assert.Null(target.Bone2);
        }

        [Fact]
        public void TheExcludedBonesAreThePositionsHereAndApplyAfterTheNamesAreMatched()
        {
            IList<IPXBone> theirs = TheirBones("一", "二", "三");
            TheirTriangle(theirs[0], theirs[1], theirs[2]);
            IList<IPXBone> ours = OurBones("元", "三", "二", "一");
            FakeVertex target = Target(0.25f, 0.1f, 0.5f, ours[0]);

            FromTheirSurface(0, ComposedEditFixture.Given("excludeBones", new object[] { 1 }));

            Near(0.5, Share(target, ours[3]));
            Near(0.5, Share(target, ours[2]));
            Near(0.0, Share(target, ours[1]));
        }

        [Fact]
        public void AnSdefPairOfTheOtherModelBecomesTheSdefPairOfTheSameNamesHere()
        {
            IList<IPXBone> theirs = TheirBones("一", "二");
            FakeVertex[] corners = TheirTriangle(theirs[0], theirs[0], theirs[0]);
            foreach (FakeVertex corner in corners)
            {
                corner.Bone2 = theirs[1];
                corner.Weight1 = 0.7f;
                corner.Weight2 = 0.3f;
                corner.SDEF = true;
                corner.SDEF_C = new V3(0f, 1f, 0f);
                corner.SDEF_R0 = new V3(0f, 2f, 0f);
                corner.SDEF_R1 = new V3(0f, 3f, 0f);
            }

            IList<IPXBone> ours = OurBones("元", "二", "一");
            FakeVertex target = Target(0.25f, 0.1f, 0.5f, ours[0]);

            FromTheirSurface(0);

            IPXVertex made = _fixture.Now((IPXVertex)target);
            Assert.True(made.SDEF);
            bool first = ReferenceEquals(_fixture.Now(ours[2]), made.Bone1);
            Assert.Same(_fixture.Now(first ? ours[2] : ours[1]), made.Bone1);
            Assert.Same(_fixture.Now(first ? ours[1] : ours[2]), made.Bone2);
            Near(0.7, Share(target, ours[2]));
            Near(2.0, (first ? made.SDEF_R0 : made.SDEF_R1).Y);
            Near(1.0, made.SDEF_C.Y);
        }

        [Fact]
        public void TheSurfaceMaterialsAreCountedInTheOtherModel()
        {
            IList<IPXBone> theirs = TheirBones("一");
            TheirTriangle(theirs[0], theirs[0], theirs[0]);
            IList<IPXBone> ours = OurBones("元", "一");
            Target(0.25f, 0.1f, 0.5f, ours[0]);
            _fixture.Model.Material.Add(new FakeMaterial("ここ1"));
            _fixture.Model.Material.Add(new FakeMaterial("ここ2"));

            IDictionary<string, object> envelope = FromTheirSurface(1);

            Assert.Equal(ToolEnvelope.IndexOutOfRange, ComposedEditFixture.Code(envelope));
        }

        [Fact]
        public void AHandleWithoutAModelIsRefused()
        {
            OurBones("元");
            Target(0.25f, 0.1f, 0.5f, _fixture.Model.Bone[0]);

            IDictionary<string, object> envelope = Weights(
                ComposedEditFixture.Given(ComposedOperation.OperationName, ModelEditWeights.FromSurface),
                ComposedEditFixture.Given("surfaceMaterialIndices", new object[] { 0 }),
                ComposedEditFixture.Given(SurfacePmxHandle, 987654L),
                ComposedEditFixture.Given("all", true));

            Assert.Equal(ToolEnvelope.InvalidHandle, ComposedEditFixture.Code(envelope));
            Assert.Contains(SurfacePmxHandle, ComposedEditFixture.Message(envelope));
        }

        [Fact]
        public void TheHandleIsTakenOnlyByFromSurface()
        {
            OurBones("元");
            Target(0.25f, 0.1f, 0.5f, _fixture.Model.Bone[0]);
            int handle = _fixture.Handles.Issue(typeof(IPXPmx).FullName, _source, () => { });

            IDictionary<string, object> envelope = Weights(
                ComposedEditFixture.Given(ComposedOperation.OperationName, ModelEditWeights.Normalize),
                ComposedEditFixture.Given(SurfacePmxHandle, (long)handle),
                ComposedEditFixture.Given("all", true));

            Assert.Equal(ToolEnvelope.InvalidArgument, ComposedEditFixture.Code(envelope));
            Assert.Contains(SurfacePmxHandle, ComposedEditFixture.Message(envelope));
        }

        private IDictionary<string, object> FromTheirSurface(
            int material, params KeyValuePair<string, object>[] more)
        {
            int handle = _fixture.Handles.Issue(typeof(IPXPmx).FullName, _source, () => { });
            List<KeyValuePair<string, object>> all = new List<KeyValuePair<string, object>>
            {
                ComposedEditFixture.Given(ComposedOperation.OperationName, ModelEditWeights.FromSurface),
                ComposedEditFixture.Given("surfaceMaterialIndices", new object[] { material }),
                ComposedEditFixture.Given(SurfacePmxHandle, (long)handle),
                ComposedEditFixture.Given("all", true),
            };
            all.AddRange(more);

            return Weights(all.ToArray());
        }

        private IDictionary<string, object> Weights(params KeyValuePair<string, object>[] given)
        {
            return _fixture.Call(ModelEditWeights.ToolName, ComposedEditFixture.Arguments(given));
        }

        private IList<IPXBone> TheirBones(params string[] names)
        {
            List<IPXBone> made = new List<IPXBone>();
            foreach (string name in names)
            {
                FakeBone bone = new FakeBone(name);
                _source.Bone.Add(bone);
                made.Add(bone);
            }

            return made;
        }

        private IList<IPXBone> OurBones(params string[] names)
        {
            List<IPXBone> made = new List<IPXBone>();
            foreach (string name in names)
            {
                FakeBone bone = new FakeBone(name);
                _fixture.Model.Bone.Add(bone);
                made.Add(bone);
            }

            return made;
        }

        private FakeVertex[] TheirTriangle(IPXBone first, IPXBone second, IPXBone third)
        {
            FakeVertex[] corners =
            {
                new FakeVertex(0f, 0f, 0f),
                new FakeVertex(1f, 0f, 0f),
                new FakeVertex(0f, 0f, 1f),
            };
            IPXBone[] given = { first, second, third };
            for (int at = 0; at < corners.Length; at++)
            {
                corners[at].Bone1 = given[at];
                corners[at].Weight1 = 1f;
                _source.Vertex.Add(corners[at]);
            }

            FakeMaterial surface = new FakeMaterial("面");
            surface.Faces.Add(new FakeFace(corners[0], corners[1], corners[2]));
            _source.Material.Add(surface);

            return corners;
        }

        private FakeVertex Target(float x, float y, float z, IPXBone bone)
        {
            FakeVertex target = new FakeVertex(x, y, z) { Bone1 = bone, Weight1 = 1f };
            _fixture.Model.Vertex.Add(target);

            return target;
        }

        private float Share(IPXVertex given, IPXBone weighed)
        {
            IPXVertex now = _fixture.Now(given);
            IPXBone target = _fixture.Now(weighed);
            IPXBone[] held = { now.Bone1, now.Bone2, now.Bone3, now.Bone4 };
            float[] weights = { now.Weight1, now.Weight2, now.Weight3, now.Weight4 };
            float share = 0f;
            for (int at = 0; at < held.Length; at++)
            {
                if (ReferenceEquals(held[at], target))
                {
                    share += weights[at];
                }
            }

            return share;
        }

        private static void Near(double wanted, double found)
        {
            Assert.Equal(wanted, found, Digits);
        }
    }
}
