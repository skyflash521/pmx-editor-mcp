using System;
using System.Collections.Generic;
using System.Linq;
using PEPlugin.Pmx;
using PEPlugin.SDX;
using Xunit;

namespace PmxEditorMcp.Tests
{
    public sealed class ModelEditVerticesCopyFromBaseTests : IDisposable
    {
        private const string CopyFromBase = "copyFromBase";

        private const string BasePmxHandle = "basePmxHandle";

        private const string Changed = "changed";

        private readonly ComposedEditFixture _fixture = new ComposedEditFixture();

        public void Dispose()
        {
            _fixture.Dispose();
        }

        [Fact]
        public void ThePickedVerticesTakeThePositionAndNormalOfTheBase()
        {
            FakePmx held = Scene();
            FakeVertex source = (FakeVertex)held.Vertex[1];
            source.Position = new V3(4f, 5f, 6f);
            source.Normal = new V3(0f, 0f, 1f);

            IDictionary<string, object> value = ComposedEditFixture.Value(Run(Issue(held), 1));

            IPXVertex copied = _fixture.Model.Vertex[1];
            Assert.Equal(1, value[Changed]);
            Assert.Equal(6f, copied.Position.Z);
            Assert.Equal(1f, copied.Normal.Z);
        }

        [Fact]
        public void VerticesThatAreNotPickedKeepTheirValues()
        {
            FakePmx held = Scene();
            foreach (IPXVertex vertex in held.Vertex)
            {
                vertex.Position = new V3(9f, 9f, 9f);
            }

            Run(Issue(held), 1);

            Assert.Equal(0f, _fixture.Model.Vertex[0].Position.X);
            Assert.Equal(9f, _fixture.Model.Vertex[1].Position.X);
            Assert.Equal(0f, _fixture.Model.Vertex[2].Position.X);
        }

        [Fact]
        public void APickedVertexAlreadyLikeTheBaseIsNotCounted()
        {
            FakePmx held = Scene();

            Assert.Equal(0, ComposedEditFixture.Value(Run(Issue(held), 0, 1))[Changed]);
        }

        [Fact]
        public void ABaseWhoseVertexMaterialBoneAndFaceCountsDifferStillGivesItsValues()
        {
            FakePmx held = Scene();
            held.Vertex.Add(new FakeVertex(7f, 7f, 7f));
            held.Material.Add(new FakeMaterial("足した材質"));
            held.Material[0].Faces.Clear();
            held.Bone.Add(new FakeBone());
            ((FakeVertex)held.Vertex[1]).Position = new V3(4f, 5f, 6f);

            IDictionary<string, object> value = ComposedEditFixture.Value(Run(Issue(held), 1));

            Assert.Equal(1, value[Changed]);
            Assert.Equal(6f, _fixture.Model.Vertex[1].Position.Z);
        }

        [Fact]
        public void ABaseThatDiffersOnlyInBoneCountGivesItsValues()
        {
            FakePmx held = Scene();
            held.Bone.Add(new FakeBone());
            ((FakeVertex)held.Vertex[2]).Position = new V3(4f, 5f, 6f);

            IDictionary<string, object> value = ComposedEditFixture.Value(Run(Issue(held), 2));

            Assert.Equal(1, value[Changed]);
            Assert.Equal(6f, _fixture.Model.Vertex[2].Position.Z);
        }

        [Fact]
        public void ABaseWithFewerVerticesGivesTheValuesOfTheVerticesItHas()
        {
            FakePmx held = Scene();
            held.Vertex.RemoveAt(2);
            ((FakeVertex)held.Vertex[1]).Position = new V3(4f, 5f, 6f);

            IDictionary<string, object> value = ComposedEditFixture.Value(Run(Issue(held), 0, 1));

            Assert.Equal(1, value[Changed]);
            Assert.Equal(6f, _fixture.Model.Vertex[1].Position.Z);
        }

        [Fact]
        public void SdefValuesAreCopiedWhenBothVerticesUseBonesOfTheSameNamesInTheSameOrder()
        {
            FakePmx held = Scene();
            Sdef(held, "上", "下");
            Sdef(_fixture.Model, "上", "下");
            Radii(held, new V3(1f, 2f, 3f), new V3(2f, 3f, 4f), new V3(3f, 4f, 5f));

            Run(Issue(held), 1);

            IPXVertex copied = _fixture.Model.Vertex[1];
            Assert.Equal(3f, copied.SDEF_C.Z);
            Assert.Equal(4f, copied.SDEF_R0.Z);
            Assert.Equal(5f, copied.SDEF_R1.Z);
        }

        [Fact]
        public void WhenTheSameBonesComeInTheOtherOrderEachRadiusGoesToItsOwnBone()
        {
            FakePmx held = Scene();
            Sdef(held, "上", "下");
            Sdef(_fixture.Model, "下", "上");
            Radii(held, new V3(1f, 2f, 3f), new V3(2f, 3f, 4f), new V3(3f, 4f, 5f));

            Run(Issue(held), 1);

            IPXVertex copied = _fixture.Model.Vertex[1];
            Assert.Equal("下", copied.Bone1.Name);
            Assert.Equal(3f, copied.SDEF_C.Z);
            Assert.Equal(5f, copied.SDEF_R0.Z);
            Assert.Equal(4f, copied.SDEF_R1.Z);
        }

        [Theory]
        [InlineData("上", "下", "頭", "首", true)]
        [InlineData("上", "下", "上", "上", true)]
        [InlineData("上", "上", "上", "上", true)]
        [InlineData("", "", "", "", true)]
        [InlineData(null, null, null, null, true)]
        [InlineData("上", "下", "上", "下", false)]
        public void WithoutAOneToOneMatchOfTwoSdefBonesTheRadiiStayAndTheCenterIsPlacedOnTheBoneAxis(
            string baseFirst, string baseSecond, string first, string second, bool baseSdef)
        {
            FakePmx held = Scene();
            Sdef(held, baseFirst, baseSecond);
            held.Vertex[1].SDEF = baseSdef;
            Sdef(_fixture.Model, first, second);
            ((FakeVertex)held.Vertex[1]).Position = new V3(4f, 5f, 6f);
            Radii(held, new V3(1f, 2f, 3f), new V3(2f, 3f, 4f), new V3(3f, 4f, 5f));
            Radii(_fixture.Model, new V3(9f, 9f, 9f), new V3(7f, 7f, 7f), new V3(8f, 8f, 8f));

            IDictionary<string, object> value = ComposedEditFixture.Value(Run(Issue(held), 1));

            IPXVertex copied = _fixture.Model.Vertex[1];
            Assert.Equal(1, value[Changed]);
            Assert.Equal(6f, copied.Position.Z);
            Assert.Equal(new[] { 0f, 5f, 0f }, new[] { copied.SDEF_C.X, copied.SDEF_C.Y, copied.SDEF_C.Z });
            Assert.Equal(7f, copied.SDEF_R0.X);
            Assert.Equal(8f, copied.SDEF_R1.X);
        }

        [Fact]
        public void ANameThatAnotherBoneOfTheBaseAlsoHasDoesNotMatch()
        {
            FakePmx held = Paired();
            held.Bone.Add(new FakeBone("上"));

            AssertRadiiKeptAndCenterOnAxis(Run(Issue(held), 1));
        }

        [Fact]
        public void ANameThatAnotherBoneOfTheTargetAlsoHasDoesNotMatch()
        {
            FakePmx held = Paired();
            _fixture.Model.Bone.Add(new FakeBone("上"));

            AssertRadiiKeptAndCenterOnAxis(Run(Issue(held), 1));
        }

        [Fact]
        public void ABoneOutsideTheBoneListDoesNotMatchTheListedBoneOfItsName()
        {
            FakePmx held = Paired();
            held.Vertex[1].Bone1 = new FakeBone("上") { Position = new V3(0f, 10f, 0f) };

            AssertRadiiKeptAndCenterOnAxis(Run(Issue(held), 1));
        }

        [Fact]
        public void ABaseVertexWithOneNonzeroWeightGivesNoSdefValues()
        {
            FakePmx held = Paired();
            held.Vertex[1].Weight1 = 1f;
            held.Vertex[1].Weight2 = 0f;

            AssertRadiiKeptAndCenterOnAxis(Run(Issue(held), 1));
        }

        [Fact]
        public void ATargetVertexWithOneNonzeroWeightKeepsItsSdefValues()
        {
            FakePmx held = Paired();
            _fixture.Model.Vertex[1].Weight1 = 1f;
            _fixture.Model.Vertex[1].Weight2 = 0f;

            Run(Issue(held), 1);

            IPXVertex copied = _fixture.Model.Vertex[1];
            Assert.Equal(6f, copied.Position.Z);
            Assert.Equal(9f, copied.SDEF_C.X);
            Assert.Equal(7f, copied.SDEF_R0.X);
            Assert.Equal(8f, copied.SDEF_R1.X);
        }

        [Fact]
        public void ATargetThatIsNotSdefKeepsItsSdefValues()
        {
            FakePmx held = Scene();
            Sdef(held, "上", "下");
            Sdef(_fixture.Model, "上", "下");
            _fixture.Model.Vertex[1].SDEF = false;
            ((FakeVertex)held.Vertex[1]).Position = new V3(4f, 5f, 6f);
            Radii(held, new V3(1f, 2f, 3f), new V3(2f, 3f, 4f), new V3(3f, 4f, 5f));
            Radii(_fixture.Model, new V3(9f, 9f, 9f), new V3(7f, 7f, 7f), new V3(8f, 8f, 8f));

            Run(Issue(held), 1);

            IPXVertex copied = _fixture.Model.Vertex[1];
            Assert.Equal(6f, copied.Position.Z);
            Assert.Equal(9f, copied.SDEF_C.X);
            Assert.Equal(7f, copied.SDEF_R0.X);
            Assert.Equal(8f, copied.SDEF_R1.X);
        }

        [Fact]
        public void WithoutABaseTheGuidanceDoesNotAskForAClone()
        {
            Scene();

            IDictionary<string, object> envelope = _fixture.Call(
                ModelEditVertices.ToolName,
                ComposedEditFixture.Arguments(
                    ComposedEditFixture.Given("operation", CopyFromBase),
                    ComposedEditFixture.Given("indices", new object[] { 0 })));

            Assert.Equal(ToolEnvelope.InvalidArgument, ComposedEditFixture.Code(envelope));
            Assert.DoesNotContain("複製", ComposedEditFixture.Message(envelope));
        }

        [Fact]
        public void APickedVertexThatTheBaseDoesNotHaveIsRefusedAndNothingIsCopied()
        {
            FakePmx held = Scene();
            held.Vertex.RemoveAt(2);
            ((FakeVertex)held.Vertex[0]).Position = new V3(4f, 5f, 6f);

            Assert.Equal(ToolEnvelope.IndexOutOfRange, ComposedEditFixture.Code(Run(Issue(held), 0, 2)));
            Assert.Equal(0f, _fixture.Model.Vertex[0].Position.X);
        }

        [Fact]
        public void WithoutABaseItIsRefused()
        {
            Scene();

            IDictionary<string, object> envelope = _fixture.Call(
                ModelEditVertices.ToolName,
                ComposedEditFixture.Arguments(
                    ComposedEditFixture.Given("operation", CopyFromBase),
                    ComposedEditFixture.Given("indices", new object[] { 0 })));

            Assert.Equal(ToolEnvelope.InvalidArgument, ComposedEditFixture.Code(envelope));
        }

        private FakePmx Scene()
        {
            FakePmx held = new FakePmx();
            Fill(held);
            Fill(_fixture.Model);

            return held;
        }

        private int Issue(FakePmx held)
        {
            return _fixture.Handles.Issue(typeof(IPXPmx).FullName, held, () => { });
        }

        private static void Fill(FakePmx model)
        {
            model.Vertex.Add(new FakeVertex(0f, 0f, 0f));
            model.Vertex.Add(new FakeVertex(0f, 1f, 0f));
            model.Vertex.Add(new FakeVertex(0f, 0f, 1f));
            FakeMaterial material = new FakeMaterial("材質");
            material.Faces.Add(new FakeFace(model.Vertex[0], model.Vertex[1], model.Vertex[2]));
            model.Material.Add(material);
        }

        private static void Sdef(FakePmx model, string first, string second)
        {
            FakeBone one = new FakeBone(first) { Position = new V3(0f, 10f, 0f) };
            FakeBone two = new FakeBone(second) { Position = new V3(0f, 0f, 0f) };
            model.Bone.Add(one);
            model.Bone.Add(two);
            IPXVertex vertex = model.Vertex[1];
            vertex.SDEF = true;
            vertex.Bone1 = one;
            vertex.Bone2 = two;
            vertex.Weight1 = 0.5f;
            vertex.Weight2 = 0.5f;
        }

        private FakePmx Paired()
        {
            FakePmx held = Scene();
            Sdef(held, "上", "下");
            Sdef(_fixture.Model, "上", "下");
            ((FakeVertex)held.Vertex[1]).Position = new V3(4f, 5f, 6f);
            Radii(held, new V3(1f, 2f, 3f), new V3(2f, 3f, 4f), new V3(3f, 4f, 5f));
            Radii(_fixture.Model, new V3(9f, 9f, 9f), new V3(7f, 7f, 7f), new V3(8f, 8f, 8f));

            return held;
        }

        private void AssertRadiiKeptAndCenterOnAxis(IDictionary<string, object> envelope)
        {
            IPXVertex copied = _fixture.Model.Vertex[1];
            Assert.Equal(1, ComposedEditFixture.Value(envelope)[Changed]);
            Assert.Equal(6f, copied.Position.Z);
            Assert.Equal(new[] { 0f, 5f, 0f }, new[] { copied.SDEF_C.X, copied.SDEF_C.Y, copied.SDEF_C.Z });
            Assert.Equal(7f, copied.SDEF_R0.X);
            Assert.Equal(8f, copied.SDEF_R1.X);
        }

        private static void Radii(FakePmx model, V3 center, V3 r0, V3 r1)
        {
            IPXVertex vertex = model.Vertex[1];
            vertex.SDEF_C = center;
            vertex.SDEF_R0 = r0;
            vertex.SDEF_R1 = r1;
        }

        private IDictionary<string, object> Run(int handle, params int[] picked)
        {
            return _fixture.Call(
                ModelEditVertices.ToolName,
                ComposedEditFixture.Arguments(
                    ComposedEditFixture.Given("operation", CopyFromBase),
                    ComposedEditFixture.Given("indices", picked.Cast<object>().ToArray()),
                    ComposedEditFixture.Given(BasePmxHandle, (long)handle)));
        }
    }
}
