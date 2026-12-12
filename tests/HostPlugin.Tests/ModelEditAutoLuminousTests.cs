using System;
using System.Collections.Generic;
using System.Linq;
using PEPlugin.Pmx;
using PEPlugin.SDX;
using Xunit;

namespace PmxEditorMcp.Tests
{
    public sealed class ModelEditAutoLuminousTests : IDisposable
    {
        private const string ToolName = "model_edit_auto_luminous";

        private const string InvalidArgument = "TOOL_INVALID_ARGUMENT";

        private const int Digits = 5;

        private readonly ComposedEditFixture _fixture = new ComposedEditFixture();

        public void Dispose()
        {
            _fixture.Dispose();
        }

        [Fact]
        public void ApplyWithoutSettingsWritesTheMarkAndZerosToThePointedVerticesOnly()
        {
            Vertices(3);
            _fixture.Model.Vertex[0].UVA4 = new V4(1f, 2f, 3f, 4f);
            _fixture.Model.Vertex[1].UVA1 = new V4(5f, 6f, 7f, 8f);
            _fixture.Model.Vertex[2].UVA2 = new V4(9f, 9f, 9f, 9f);

            IDictionary<string, object> value = Apply(Indices(0, 2));

            Assert.Equal(2, value["changed"]);
            Assert.False(value.ContainsKey("morphIndex"));
            Assert.False(value.ContainsKey("morphOffsets"));
            foreach (int at in new[] { 0, 2 })
            {
                Near(new[] { 0.2f, 0.7f, 0f, 0f }, Vertex(at).UVA1);
                Near(new[] { 0f, 0f, 0f, 0f }, Vertex(at).UVA2);
                Near(new[] { 0f, 0f, 0f, 0f }, Vertex(at).UVA3);
            }

            Near(new[] { 1f, 2f, 3f, 4f }, Vertex(0).UVA4);
            Near(new[] { 5f, 6f, 7f, 8f }, Vertex(1).UVA1);
            Assert.Equal(1, _fixture.Commits);
        }

        [Fact]
        public void ApplyWritesEachSettingToItsComponent()
        {
            Vertices(1);

            Apply(
                Indices(0),
                Given("colorType", "hsv"),
                Given("textureMode", "highlight"),
                Given("textureSubtract", "0.25"),
                Given("popup", "3"),
                Given("red", "1"),
                Given("green", "0.5"),
                Given("blue", "0.125"),
                Given("power", "2"),
                Given("interval", "1.5"),
                Given("phase", "0.75"));

            Near(new[] { 0.2f, 0.7f, 1.5f, 12f }, Vertex(0).UVA1);
            Near(new[] { 1f, 0.5f, 0.125f, 2f }, Vertex(0).UVA2);
            Near(new[] { 0.25f, 0.75f, 3f, 0f }, Vertex(0).UVA3);
        }

        [Theory]
        [InlineData("rgb", "multiply", 0f)]
        [InlineData("rgb", "ignore", 1f)]
        [InlineData("rgb", "highlight", 2f)]
        [InlineData("hsv", "multiply", 10f)]
        [InlineData("hsv", "ignore", 11f)]
        [InlineData("hsv", "highlight", 12f)]
        public void TheFlagIsTheTextureModePlusTenTimesTheColorType(string color, string texture, float flag)
        {
            Vertices(1);

            Apply(Indices(0), Given("colorType", color), Given("textureMode", texture));

            Assert.Equal(flag, Vertex(0).UVA1.W);
        }

        [Theory]
        [InlineData("2", false, 2f)]
        [InlineData("-2", false, 2f)]
        [InlineData("2", true, -2f)]
        [InlineData("-2", true, -2f)]
        public void TheIntervalIsWrittenAsItsMagnitudeAndNegatedForARectangularBlink(
            string interval, bool rect, float written)
        {
            Vertices(1);

            Apply(Indices(0), Given("interval", interval), Given("rectBlink", rect));

            Assert.Equal(written, Vertex(0).UVA1.Z);
        }

        [Theory]
        [InlineData(0, 3)]
        [InlineData(2, 3)]
        [InlineData(3, 3)]
        [InlineData(4, 4)]
        public void ApplyRaisesTheAdditionalUvCountToThree(int before, int after)
        {
            Vertices(1);
            _fixture.Model.Header.UVACount = before;

            Apply(Indices(0));

            Assert.Equal(after, _fixture.Model.Header.UVACount);
        }

        [Theory]
        [MemberData(nameof(Pointings))]
        public void TheVerticesArePointedInTheUsualWays(string name, object given, int[] pointed)
        {
            Vertices(5);
            _fixture.View.Selected[ElementKinds.Vertex] = new[] { 1, 3 };
            Material("一", Face(0, 1, 2));

            IDictionary<string, object> value = Apply(Given(name, given));

            Assert.Equal(pointed.Length, value["changed"]);
            Assert.Equal(
                pointed,
                Enumerable.Range(0, 5).Where(at => AutoLuminousCode.IsLuminous(Vertex(at))).ToArray());
        }

        public static IEnumerable<object[]> Pointings()
        {
            yield return new object[] { "indices", new object[] { 4, 0 }, new[] { 0, 4 } };
            yield return new object[] { "range", Run(1, 2), new[] { 1, 2 } };
            yield return new object[] { "ranges", new object[] { Run(0, 1), Run(3, 2) }, new[] { 0, 3, 4 } };
            yield return new object[] { "all", true, new[] { 0, 1, 2, 3, 4 } };
            yield return new object[] { "selected", true, new[] { 1, 3 } };
            yield return new object[] { "materialIndices", new object[] { 0 }, new[] { 0, 1, 2 } };
        }

        [Fact]
        public void NotPointingAtVerticesOrPointingTwiceIsRefused()
        {
            Vertices(2);

            IDictionary<string, object> none = Call("apply");
            IDictionary<string, object> twice = Call("apply", Indices(0), Given("all", true));

            Assert.Equal(InvalidArgument, ComposedEditFixture.Code(none));
            Assert.Equal(InvalidArgument, ComposedEditFixture.Code(twice));
            Assert.Equal(0, _fixture.Commits);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ApplyToNoVerticesIsNotApplicableAndChangesNothing(bool faceless)
        {
            Vertices(1);
            Material("空");

            IDictionary<string, object> envelope = Call(
                "apply",
                Given("materialIndices", faceless ? new object[] { 0 } : new object[0]),
                Given("red", "1+"),
                Given("morphName", "光"));

            Assert.Equal("TOOL_NOT_APPLICABLE", ComposedEditFixture.Code(envelope));
            Assert.Equal(0, _fixture.Commits);
            Assert.Empty(_fixture.Model.Morph);
            Assert.Equal(0, _fixture.Model.Header.UVACount);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("set")]
        public void AnOperationThatIsNotApplyOrClearIsRefused(string operation)
        {
            Vertices(1);
            List<KeyValuePair<string, object>> given = new List<KeyValuePair<string, object>> { Indices(0) };
            if (operation != null)
            {
                given.Add(Given("operation", operation));
            }

            IDictionary<string, object> envelope = _fixture.Call(ToolName, ComposedEditFixture.Arguments(given.ToArray()));

            Assert.Equal(InvalidArgument, ComposedEditFixture.Code(envelope));
        }

        [Theory]
        [InlineData("colorType", "cmy")]
        [InlineData("textureMode", "add")]
        [InlineData("rectBlink", "true")]
        [InlineData("red", 1)]
        [InlineData("overwriteMorph", "false")]
        public void SettingsOfTheWrongKindAreRefused(string name, object given)
        {
            Vertices(1);

            IDictionary<string, object> envelope = Call(
                "apply", Indices(0), Given("morphName", "光"), Given(name, given));

            Assert.Equal(InvalidArgument, ComposedEditFixture.Code(envelope));
            Assert.Contains(name, ComposedEditFixture.Message(envelope));
            Assert.Equal(0, _fixture.Commits);
        }

        [Fact]
        public void ClearZerosTheFirstThreeAdditionalUvsOfTheLuminousVerticesOnly()
        {
            Vertices(3);
            Luminous(0);
            Luminous(2);
            _fixture.Model.Vertex[0].UVA4 = new V4(1f, 2f, 3f, 4f);
            _fixture.Model.Vertex[1].UVA1 = new V4(1f, 2f, 3f, 4f);
            _fixture.Model.Vertex[1].UVA2 = new V4(5f, 6f, 7f, 8f);
            _fixture.Model.Header.UVACount = 1;
            FakeMorph held = new FakeMorph("光", MorphKind.UVA2);
            held.Offsets.Add(new FakeUVMorphOffset(_fixture.Model.Vertex[0]) { Offset = new V4(1f, 0f, 0f, 0f) });
            _fixture.Model.Morph.Add(held);

            IDictionary<string, object> value = Call("clear", Given("all", true));

            Assert.Equal(2, ComposedEditFixture.Value(value)["changed"]);
            foreach (int at in new[] { 0, 2 })
            {
                Near(new[] { 0f, 0f, 0f, 0f }, Vertex(at).UVA1);
                Near(new[] { 0f, 0f, 0f, 0f }, Vertex(at).UVA2);
                Near(new[] { 0f, 0f, 0f, 0f }, Vertex(at).UVA3);
            }

            Near(new[] { 1f, 2f, 3f, 4f }, Vertex(0).UVA4);
            Near(new[] { 1f, 2f, 3f, 4f }, Vertex(1).UVA1);
            Near(new[] { 5f, 6f, 7f, 8f }, Vertex(1).UVA2);
            Assert.Equal(1, _fixture.Model.Header.UVACount);
            Assert.Single(_fixture.Model.Morph);
            Assert.Single(_fixture.Model.Morph[0].Offsets);
        }

        [Fact]
        public void ClearWithoutLuminousVerticesChangesNothing()
        {
            Vertices(2);
            _fixture.Model.Vertex[0].UVA1 = new V4(1f, 2f, 3f, 4f);

            IDictionary<string, object> value = ComposedEditFixture.Value(Call("clear", Given("all", true)));

            Assert.Equal(0, value["changed"]);
            Assert.Equal(0, _fixture.Commits);
            Near(new[] { 1f, 2f, 3f, 4f }, Vertex(0).UVA1);
        }

        [Theory]
        [InlineData("red", "1")]
        [InlineData("colorType", "hsv")]
        [InlineData("rectBlink", true)]
        [InlineData("morphName", "光")]
        [InlineData("overwriteMorph", true)]
        public void ClearRefusesTheSettingsOfApply(string name, object given)
        {
            Vertices(1);
            Luminous(0);

            IDictionary<string, object> envelope = Call("clear", Indices(0), Given(name, given));

            Assert.Equal(InvalidArgument, ComposedEditFixture.Code(envelope));
            Assert.True(AutoLuminousCode.IsLuminous(Vertex(0)));
        }

        [Fact]
        public void TheMorphIsAnAdditionalUv2MorphOfTheChangeFromTheWrittenValues()
        {
            Vertices(2);

            IDictionary<string, object> value = Apply(
                Given("all", true),
                Given("red", "1"),
                Given("blue", "0.5"),
                Given("power", "2"),
                Given("morphName", "光"),
                Given("morphRed", "base*3"),
                Given("morphBlue", "0.25"),
                Given("morphPower", "0"));

            Assert.Equal(0, value["morphIndex"]);
            Assert.Equal(2, value["morphOffsets"]);
            IPXMorph morph = Assert.Single(_fixture.Model.Morph);
            Assert.Equal("光", morph.Name);
            Assert.Equal(MorphKind.UVA2, morph.Kind);
            Assert.Equal(4, morph.Panel);
            Assert.Equal(2, morph.Offsets.Count);
            for (int at = 0; at < 2; at++)
            {
                IPXUVMorphOffset offset = Assert.IsAssignableFrom<IPXUVMorphOffset>(morph.Offsets[at]);
                Assert.Same(Vertex(at), offset.Vertex);
                Near(new[] { 2f, 0f, -0.25f, -2f }, offset.Offset);
            }

            Near(new[] { 1f, 0f, 0.5f, 2f }, Vertex(0).UVA2);
        }

        [Fact]
        public void ANewMorphIsRegisteredAtTheEndOfTheExpressionFrame()
        {
            Vertices(1);
            FakeMorph held = new FakeMorph("まばたき");
            _fixture.Model.Morph.Add(held);
            _fixture.Model.ExpressionNode.Items.Add(new FakeMorphNodeItem(held));

            IDictionary<string, object> value = Apply(Indices(0), Given("morphName", "光"));

            Assert.Equal(1, value["morphIndex"]);
            IList<IPXNodeItem> items = _fixture.Model.ExpressionNode.Items;
            Assert.Equal(2, items.Count);
            Assert.Equal("まばたき", items[0].MorphItem.Morph.Name);
            Assert.Same(_fixture.Model.Morph[1], items[1].MorphItem.Morph);
        }

        [Fact]
        public void TheFirstMorphOfTheSameNameIsReplacedInPlaceAndKeepsItsRegistration()
        {
            Vertices(2);
            FakeMorph first = new FakeMorph("光", MorphKind.Vertex) { Panel = 2 };
            first.Offsets.Add(new FakeVertexMorphOffset(_fixture.Model.Vertex[1]));
            FakeMorph second = new FakeMorph("光", MorphKind.Vertex);
            second.Offsets.Add(new FakeVertexMorphOffset(_fixture.Model.Vertex[1]));
            _fixture.Model.Morph.Add(new FakeMorph("前"));
            _fixture.Model.Morph.Add(first);
            _fixture.Model.Morph.Add(second);
            _fixture.Model.ExpressionNode.Items.Add(new FakeMorphNodeItem(first));

            IDictionary<string, object> value = Apply(
                Indices(0), Given("power", "1"), Given("morphName", "光"), Given("morphPower", "3"));

            Assert.Equal(1, value["morphIndex"]);
            Assert.Equal(1, value["morphOffsets"]);
            Assert.Equal(3, _fixture.Model.Morph.Count);
            IPXMorph replaced = _fixture.Model.Morph[1];
            Assert.Equal(MorphKind.UVA2, replaced.Kind);
            IPXUVMorphOffset offset = Assert.IsAssignableFrom<IPXUVMorphOffset>(Assert.Single(replaced.Offsets));
            Assert.Same(Vertex(0), offset.Vertex);
            Near(new[] { 0f, 0f, 0f, 2f }, offset.Offset);
            Assert.Equal(MorphKind.Vertex, _fixture.Model.Morph[2].Kind);
            Assert.Same(Vertex(1), ((IPXVertexMorphOffset)Assert.Single(_fixture.Model.Morph[2].Offsets)).Vertex);
            Assert.Same(replaced, Assert.Single(_fixture.Model.ExpressionNode.Items).MorphItem.Morph);
        }

        [Fact]
        public void WithoutOverwritingANewMorphIsAddedBesideTheOneOfTheSameName()
        {
            Vertices(1);
            FakeMorph held = new FakeMorph("光", MorphKind.Vertex);
            _fixture.Model.Morph.Add(held);
            _fixture.Model.ExpressionNode.Items.Add(new FakeMorphNodeItem(held));

            IDictionary<string, object> value = Apply(
                Indices(0), Given("morphName", "光"), Given("overwriteMorph", false));

            Assert.Equal(1, value["morphIndex"]);
            Assert.Equal(2, _fixture.Model.Morph.Count);
            Assert.Equal(MorphKind.Vertex, _fixture.Model.Morph[0].Kind);
            Assert.Equal(MorphKind.UVA2, _fixture.Model.Morph[1].Kind);
            Assert.Equal(2, _fixture.Model.ExpressionNode.Items.Count);
        }

        [Theory]
        [InlineData("morphRed")]
        [InlineData("morphGreen")]
        [InlineData("morphBlue")]
        [InlineData("morphPower")]
        [InlineData("overwriteMorph")]
        public void TheMorphSettingsWithoutAMorphNameAreRefused(string name)
        {
            Vertices(1);
            object given = name == "overwriteMorph" ? (object)true : "1";

            IDictionary<string, object> envelope = Call("apply", Indices(0), Given(name, given));

            Assert.Equal(InvalidArgument, ComposedEditFixture.Code(envelope));
            Assert.Equal(0, _fixture.Commits);
        }

        [Fact]
        public void AnEmptyMorphNameIsRefused()
        {
            Vertices(1);

            IDictionary<string, object> envelope = Call("apply", Indices(0), Given("morphName", string.Empty));

            Assert.Equal(InvalidArgument, ComposedEditFixture.Code(envelope));
            Assert.Empty(_fixture.Model.Morph);
        }

        [Fact]
        public void AVertexUsedByTwoMaterialsIsOffsetOnceByTheLaterMaterialInTheModel()
        {
            Vertices(4);
            FakeMaterial early = Material("前", Face(0, 1, 2));
            early.Diffuse = new V4(0.25f, 0f, 0f, 1f);
            FakeMaterial late = Material("後", Face(1, 2, 3));
            late.Diffuse = new V4(0.75f, 0f, 0f, 1f);

            IDictionary<string, object> value = Apply(
                Given("materialIndices", new object[] { 1, 0 }),
                Given("red", "DR"),
                Given("morphName", "光"),
                Given("morphRed", "base*2"));

            Assert.Equal(4, value["changed"]);
            Assert.Equal(4, value["morphOffsets"]);
            Assert.Equal(0.25f, Vertex(0).UVA2.X, Digits);
            foreach (int at in new[] { 1, 2, 3 })
            {
                Assert.Equal(0.75f, Vertex(at).UVA2.X, Digits);
            }

            IPXMorph morph = Assert.Single(_fixture.Model.Morph);
            Dictionary<IPXVertex, float> offsets = morph.Offsets
                .Cast<IPXUVMorphOffset>()
                .ToDictionary(offset => offset.Vertex, offset => offset.Offset.X);
            Assert.Equal(0.25f, offsets[Vertex(0)], Digits);
            Assert.Equal(0.75f, offsets[Vertex(1)], Digits);
            Assert.Equal(0.75f, offsets[Vertex(3)], Digits);
        }

        [Fact]
        public void TheMaterialVariablesComeFromTheMaterialWhenMaterialsArePointed()
        {
            Vertices(3);
            FakeMaterial material = Material("一", Face(0, 1, 2));
            material.Diffuse = new V4(0.1f, 0.2f, 0.3f, 0.4f);
            material.Specular = new V3(0.5f, 0.6f, 0.7f);
            material.Power = 8f;
            material.Ambient = new V3(0.01f, 0.02f, 0.03f);

            Apply(
                Given("materialIndices", new object[] { 0 }),
                Given("red", "DR+DG"),
                Given("green", "DB+DA"),
                Given("blue", "SR+SG+SB"),
                Given("power", "SP"),
                Given("textureSubtract", "AR+AG+AB"));

            Near(new[] { 0.3f, 0.7f, 1.8f, 8f }, Vertex(1).UVA2);
            Assert.Equal(0.06f, Vertex(1).UVA3.X, Digits);
        }

        [Fact]
        public void WithoutMaterialsTheDiffuseAlphaIsOneAndTheOtherMaterialVariablesAreZero()
        {
            Vertices(1);

            Apply(
                Indices(0),
                Given("red", "DA"),
                Given("green", "DR+DG+DB+SR+SG+SB+SP+AR+AG+AB"));

            Assert.Equal(1f, Vertex(0).UVA2.X);
            Assert.Equal(0f, Vertex(0).UVA2.Y);
        }

        [Fact]
        public void TheVertexVariablesAreTakenFromEachVertex()
        {
            Vertices(2);
            for (int at = 0; at < 2; at++)
            {
                FakeVertex vertex = (FakeVertex)_fixture.Model.Vertex[at];
                float k = at + 1;
                vertex.Position = new V3(k, 2f * k, 3f * k);
                vertex.Normal = new V3(0.1f * k, 0.2f * k, 0.3f * k);
                vertex.UV = new V2(0.25f * k, 0.125f * k);
            }

            Apply(
                Given("all", true),
                Given("red", "X+Y+Z"),
                Given("green", "NX+NY+NZ"),
                Given("blue", "U"),
                Given("power", "V"));

            Near(new[] { 6f, 0.6f, 0.25f, 0.125f }, Vertex(0).UVA2);
            Near(new[] { 12f, 1.2f, 0.5f, 0.25f }, Vertex(1).UVA2);
        }

        [Fact]
        public void QIsComputedForEachVertexAndUsableByTheOtherSettings()
        {
            Vertices(2);
            ((FakeVertex)_fixture.Model.Vertex[1]).Position = new V3(3f, 0f, 0f);

            Apply(
                Given("all", true),
                Given("q", "x*2"),
                Given("red", "q+1"),
                Given("phase", "Q"),
                Given("morphName", "光"),
                Given("morphGreen", "q"));

            Assert.Equal(1f, Vertex(0).UVA2.X);
            Assert.Equal(7f, Vertex(1).UVA2.X);
            Assert.Equal(6f, Vertex(1).UVA3.Y);
            IPXUVMorphOffset offset = _fixture.Model.Morph[0].Offsets.Cast<IPXUVMorphOffset>()
                .Single(one => ReferenceEquals(one.Vertex, Vertex(1)));
            Assert.Equal(6f, offset.Offset.Y);
        }

        [Theory]
        [InlineData("q", "q+1")]
        [InlineData("red", "base")]
        [InlineData("power", "BASE*2")]
        public void QInsideQAndBaseOutsideTheMorphSettingsAreRefused(string name, string formula)
        {
            Vertices(1);

            IDictionary<string, object> envelope = Call(
                "apply", Indices(0), Given("morphName", "光"), Given(name, formula));

            Assert.Equal(InvalidArgument, ComposedEditFixture.Code(envelope));
            Assert.Contains(name, ComposedEditFixture.Message(envelope));
        }

        [Theory]
        [InlineData("morphRed", "red")]
        [InlineData("morphGreen", "green")]
        [InlineData("morphBlue", "blue")]
        [InlineData("morphPower", "power")]
        public void BaseInAMorphSettingIsTheValueWrittenToItsComponent(string morph, string written)
        {
            Vertices(1);

            Apply(Indices(0), Given(written, "1.5"), Given("morphName", "光"), Given(morph, "base*4"));

            IPXUVMorphOffset offset = (IPXUVMorphOffset)Assert.Single(_fixture.Model.Morph[0].Offsets);
            float[] expected = new float[4];
            expected[Array.IndexOf(new[] { "morphRed", "morphGreen", "morphBlue", "morphPower" }, morph)] = 4.5f;
            Near(expected, offset.Offset);
        }

        [Theory]
        [InlineData("green", "1+")]
        [InlineData("popup", "foo")]
        [InlineData("q", "max(1)")]
        [InlineData("interval", "1/0")]
        [InlineData("red", "1.0/0")]
        [InlineData("power", "pow(10,39)")]
        [InlineData("blue", "sqrt(-1)")]
        [InlineData("morphRed", "pow(10,39)")]
        [InlineData("morphPower", "1+")]
        public void AFormulaErrorOrANonFiniteValueIsRefusedWithTheInputNameAndChangesNothing(
            string name, string formula)
        {
            Vertices(2);
            Luminous(1);
            _fixture.Model.Header.UVACount = 0;

            IDictionary<string, object> envelope = Call(
                "apply", Given("all", true), Given("morphName", "光"), Given(name, formula));

            Assert.Equal(InvalidArgument, ComposedEditFixture.Code(envelope));
            Assert.Contains(name, ComposedEditFixture.Message(envelope));
            Assert.Equal(0, _fixture.Commits);
            Assert.False(AutoLuminousCode.IsLuminous(Vertex(0)));
            Assert.Empty(_fixture.Model.Morph);
            Assert.Equal(0, _fixture.Model.Header.UVACount);
        }

        [Fact]
        public void AMorphOffsetBeyondSinglePrecisionIsRefused()
        {
            Vertices(1);

            IDictionary<string, object> envelope = Call(
                "apply",
                Indices(0),
                Given("red", "-3e38"),
                Given("morphName", "光"),
                Given("morphRed", "3e38"));

            Assert.Equal(InvalidArgument, ComposedEditFixture.Code(envelope));
            Assert.Contains("morphRed", ComposedEditFixture.Message(envelope));
            Assert.Equal(0, _fixture.Commits);
        }

        private IDictionary<string, object> Apply(params KeyValuePair<string, object>[] given)
        {
            return ComposedEditFixture.Value(Call("apply", given));
        }

        private IDictionary<string, object> Call(string operation, params KeyValuePair<string, object>[] given)
        {
            return _fixture.Call(
                ToolName,
                ComposedEditFixture.Arguments(new[] { Given("operation", operation) }.Concat(given).ToArray()));
        }

        private static KeyValuePair<string, object> Given(string name, object value)
        {
            return ComposedEditFixture.Given(name, value);
        }

        private static KeyValuePair<string, object> Indices(params int[] at)
        {
            return Given("indices", at.Cast<object>().ToArray());
        }

        private static IDictionary<string, object> Run(int start, int count)
        {
            return new Dictionary<string, object>(StringComparer.Ordinal) { { "start", start }, { "count", count } };
        }

        private void Vertices(int count)
        {
            for (int at = 0; at < count; at++)
            {
                _fixture.Model.Vertex.Add(new FakeVertex());
            }
        }

        private void Luminous(int at)
        {
            _fixture.Model.Vertex[at].UVA1 = new V4(0.2f, 0.7f, 1f, 0f);
            _fixture.Model.Vertex[at].UVA2 = new V4(1f, 1f, 1f, 1f);
            _fixture.Model.Vertex[at].UVA3 = new V4(0.5f, 0.5f, 0.5f, 0f);
        }

        private IPXVertex Vertex(int at)
        {
            return _fixture.Model.Vertex[at];
        }

        private FakeFace Face(int first, int second, int third)
        {
            return new FakeFace(Vertex(first), Vertex(second), Vertex(third));
        }

        private FakeMaterial Material(string name, params FakeFace[] faces)
        {
            FakeMaterial material = new FakeMaterial(name);
            foreach (FakeFace face in faces)
            {
                material.Faces.Add(face);
            }

            _fixture.Model.Material.Add(material);

            return material;
        }

        private static void Near(float[] expected, V4 actual)
        {
            Assert.Equal(expected[0], actual.X, Digits);
            Assert.Equal(expected[1], actual.Y, Digits);
            Assert.Equal(expected[2], actual.Z, Digits);
            Assert.Equal(expected[3], actual.W, Digits);
        }
    }
}
