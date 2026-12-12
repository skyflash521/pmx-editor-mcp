using System;
using System.Collections.Generic;
using System.Drawing;
using PEPlugin.Pmx;
using PEPlugin.SDX;
using Xunit;

namespace PmxEditorMcp.Tests
{
    /// <summary>作ったPMXは、自分のプリミティブ作成を持たない。</summary>
    [Collection(TimedCollection.Name)]
    public sealed class PmxPrimitivesTests : IDisposable
    {
        private readonly GeneratedToolFixture _fixture = new GeneratedToolFixture();

        public void Dispose()
        {
            _fixture.Dispose();
        }

        [Fact]
        public void APrimitiveIsAddedToAModelThatHoldsNoBuilderOfItsOwn()
        {
            FakePmx model = new FakePmx { Primitive = null };
            model.Material.Add(new FakeMaterial());
            int handle = _fixture.Handles.Issue(typeof(IPXPmx).FullName, model, () => { });

            IDictionary<string, object> envelope = _fixture.Call(
                "model_add_box_primitive_builder",
                ComposedEditFixture.Given(PmxSession.HandleName, handle),
                ComposedEditFixture.Given("material", 0),
                ComposedEditFixture.Given("pos", new object[] { 1, 2, 3 }),
                ComposedEditFixture.Given("width", 4),
                ComposedEditFixture.Given("height", 5),
                ComposedEditFixture.Given("depth", 6),
                ComposedEditFixture.Given("bone", null));

            Assert.True(Equals(envelope["ok"], true), "成功でない包み");
            object[] call = Assert.Single(_fixture.Primitives.Calls);
            Assert.Equal("AddBox", call[0]);
            Assert.Same(model, call[1]);
            Assert.Equal(0, call[2]);
            V3 pos = (V3)call[3];
            Assert.Equal(new[] { 1f, 2f, 3f }, new[] { pos.X, pos.Y, pos.Z });
            Assert.Equal(new object[] { 4f, 5f, 6f, null }, new[] { call[4], call[5], call[6], call[7] });
        }

        [Fact]
        public void EveryShapeReachesTheModelWithItsArgumentsInOrder()
        {
            FakePmx model = new FakePmx();
            RecordingPrimitiveBuilder recorder = new RecordingPrimitiveBuilder();
            IPXPrimitiveBuilder bound = (IPXPrimitiveBuilder)PmxPrimitives.Missing(
                "PEPlugin.Pmx.IPXPmx.Primitive()", model, () => recorder);
            V3 pos = new V3(1f, 2f, 3f);
            IPXBone bone = new FakeBone();
            using (Font font = new Font(FontFamily.GenericSansSerif, 9f))
            {
                bound.AddPlane(1, pos, 3f, 4f, 5, 6, 7, true, bone);
                bound.AddBox(1, pos, 3f, 4f, 5f, bone);
                bound.AddSphere(1, pos, 3f, 4, 5, bone);
                bound.AddCylinder(1, pos, 3f, 4f, 5f, 6, 7, bone);
                bound.AddTorus(1, pos, 3f, 4f, 5, 6, bone);
                bound.AddText(1, pos, font, "字", 5f, 6f, bone);

                Assert.Equal(
                    new[]
                    {
                        new object[] { "AddPlane", model, 1, pos, 3f, 4f, 5, 6, 7, true, bone },
                        new object[] { "AddBox", model, 1, pos, 3f, 4f, 5f, bone },
                        new object[] { "AddSphere", model, 1, pos, 3f, 4, 5, bone },
                        new object[] { "AddCylinder", model, 1, pos, 3f, 4f, 5f, 6, 7, bone },
                        new object[] { "AddTorus", model, 1, pos, 3f, 4f, 5, 6, bone },
                        new object[] { "AddText", model, 1, pos, font, "字", 5f, 6f, bone },
                    },
                    recorder.Calls);
            }
        }

        [Fact]
        public void AnotherMissingStepIsLeftMissing()
        {
            Assert.Null(PmxPrimitives.Missing(
                "PEPlugin.Pmx.IPXPmx.Header()",
                new FakePmx(),
                () => throw new InvalidOperationException("呼ばれた")));
        }
    }

    public sealed class RecordingPrimitiveBuilder : PXCPlugin.IPXCPrimitiveBuilder
    {
        public List<object[]> Calls { get; } = new List<object[]>();

        public void AddPlane(IPXPmx pmx, int material, V3 pos, float width, float height, int uc, int vc, int dir, bool uv, IPXBone bone)
        {
            Calls.Add(new object[] { "AddPlane", pmx, material, pos, width, height, uc, vc, dir, uv, bone });
        }

        public void AddBox(IPXPmx pmx, int material, V3 pos, float width, float height, float depth, IPXBone bone)
        {
            Calls.Add(new object[] { "AddBox", pmx, material, pos, width, height, depth, bone });
        }

        public void AddSphere(IPXPmx pmx, int material, V3 pos, float r, int slices, int stacks, IPXBone bone)
        {
            Calls.Add(new object[] { "AddSphere", pmx, material, pos, r, slices, stacks, bone });
        }

        public void AddCylinder(IPXPmx pmx, int material, V3 pos, float r1, float r2, float length, int slices, int stacks, IPXBone bone)
        {
            Calls.Add(new object[] { "AddCylinder", pmx, material, pos, r1, r2, length, slices, stacks, bone });
        }

        public void AddTorus(IPXPmx pmx, int material, V3 pos, float r1, float r2, int sides, int rings, IPXBone bone)
        {
            Calls.Add(new object[] { "AddTorus", pmx, material, pos, r1, r2, sides, rings, bone });
        }

        public void AddText(IPXPmx pmx, int material, V3 pos, Font font, string text, float d, float ex, IPXBone bone)
        {
            Calls.Add(new object[] { "AddText", pmx, material, pos, font, text, d, ex, bone });
        }
    }
}
