using System;
using System.Collections.Generic;
using System.Linq;
using PEPlugin.Pmx;
using Xunit;

namespace PmxEditorMcp.Tests
{
    public sealed class ModelAddAutoLuminousMorphsTests : IDisposable
    {
        private const string ToolName = "model_add_auto_luminous_morphs";

        private const string Names = "names";

        private const string Added = "added";

        private const string Skipped = "skipped";

        private const string InvalidArgument = "TOOL_INVALID_ARGUMENT";

        private const string NotApplicable = "TOOL_NOT_APPLICABLE";

        private static readonly string[] AllNames =
        {
            "LightUp", "LightOff", "LightBlink", "LightBS", "LightUpE", "LightDuty", "LightMin", "LClockUp",
            "LClockDown",
        };

        private readonly ComposedEditFixture _fixture = new ComposedEditFixture();

        public ModelAddAutoLuminousMorphsTests()
        {
            _fixture.Model.Vertex.Add(new FakeVertex(1f, 2f, 3f));
            _fixture.Model.Vertex.Add(new FakeVertex(4f, 5f, 6f));
        }

        public void Dispose()
        {
            _fixture.Dispose();
        }

        [Fact]
        public void AllNineMorphsAreAddedInTheirOrderWhenNamesAreOmitted()
        {
            IDictionary<string, object> value = Add();

            Assert.Equal(AllNames, _fixture.Model.Morph.Select(morph => morph.Name).ToArray());
            Assert.Equal(Enumerable.Range(0, 9).ToArray(), Positions(value));
            Assert.Empty(Skips(value));
            Assert.Equal(1, _fixture.Commits);
        }

        [Fact]
        public void EachMorphIsAVertexMorphOnTheOtherPanelThatDoesNotMoveTheFirstVertex()
        {
            Add();

            foreach (IPXMorph morph in _fixture.Model.Morph)
            {
                Assert.Equal(MorphKind.Vertex, morph.Kind);
                Assert.Equal(4, morph.Panel);
                IPXVertexMorphOffset offset = Assert.IsAssignableFrom<IPXVertexMorphOffset>(
                    Assert.Single(morph.Offsets));
                Assert.Same(_fixture.Model.Vertex[0], offset.Vertex);
                Assert.Equal(0f, offset.Offset.X);
                Assert.Equal(0f, offset.Offset.Y);
                Assert.Equal(0f, offset.Offset.Z);
            }
        }

        [Fact]
        public void TheAddedMorphsAreRegisteredAtTheEndOfTheExpressionFrame()
        {
            FakeMorph held = new FakeMorph("まばたき");
            _fixture.Model.Morph.Add(held);
            _fixture.Model.ExpressionNode.Items.Add(new FakeMorphNodeItem(held));

            Add();

            IList<IPXNodeItem> items = _fixture.Model.ExpressionNode.Items;
            Assert.Equal(10, items.Count);
            Assert.Equal("まばたき", items[0].MorphItem.Morph.Name);
            Assert.Same(_fixture.Model.Morph[0], items[0].MorphItem.Morph);
            for (int at = 1; at < items.Count; at++)
            {
                Assert.True(items[at].IsMorph);
                Assert.Same(_fixture.Model.Morph[at], items[at].MorphItem.Morph);
            }
        }

        [Fact]
        public void ANameThatAMorphAlreadyHasIsSkippedAndThatMorphIsLeftAsItIs()
        {
            FakeMorph held = new FakeMorph("LightBlink", MorphKind.Group) { Panel = 1 };
            _fixture.Model.Morph.Add(held);

            IDictionary<string, object> value = Add();

            Assert.Equal(new[] { "LightBlink" }, Skips(value));
            Assert.Equal(Enumerable.Range(1, 8).ToArray(), Positions(value));
            Assert.Equal(9, _fixture.Model.Morph.Count);
            Assert.Equal(1, _fixture.Model.Morph.Count(morph => morph.Name == "LightBlink"));
            IPXMorph kept = _fixture.Model.Morph[0];
            Assert.Equal(MorphKind.Group, kept.Kind);
            Assert.Equal(1, kept.Panel);
            Assert.Empty(kept.Offsets);
            Assert.Equal(8, _fixture.Model.ExpressionNode.Items.Count);
            Assert.DoesNotContain(
                _fixture.Model.ExpressionNode.Items, item => item.MorphItem.Morph.Name == "LightBlink");
        }

        [Fact]
        public void TheNameIsComparedExactly()
        {
            _fixture.Model.Morph.Add(new FakeMorph("lightup"));

            IDictionary<string, object> value = Add(ComposedEditFixture.Given(Names, new object[] { "LightUp" }));

            Assert.Equal(new[] { 1 }, Positions(value));
            Assert.Equal("LightUp", _fixture.Model.Morph[1].Name);
        }

        [Fact]
        public void OnlyTheGivenNamesAreAddedInTheOrderOfTheNineMorphs()
        {
            _fixture.Model.Morph.Add(new FakeMorph("LightOff"));

            IDictionary<string, object> value = Add(
                ComposedEditFixture.Given(Names, new object[] { "LClockDown", "LightUp", "LightMin" }));

            Assert.Equal(
                new[] { "LightOff", "LightUp", "LightMin", "LClockDown" },
                _fixture.Model.Morph.Select(morph => morph.Name).ToArray());
            Assert.Equal(new[] { 1, 2, 3 }, Positions(value));
            Assert.Empty(Skips(value));
            Assert.Equal(3, _fixture.Model.ExpressionNode.Items.Count);
        }

        [Fact]
        public void WhenEveryNameIsAlreadyThereTheModelIsNotUpdated()
        {
            foreach (string name in AllNames)
            {
                _fixture.Model.Morph.Add(new FakeMorph(name));
            }

            IDictionary<string, object> value = Add();

            Assert.Empty(Positions(value));
            Assert.Equal(AllNames.OrderBy(name => name, StringComparer.Ordinal), Skips(value));
            Assert.Equal(0, _fixture.Commits);
            Assert.Empty(_fixture.Model.ExpressionNode.Items);
        }

        [Fact]
        public void AModelWithoutVerticesIsNotApplicable()
        {
            _fixture.Model.Vertex.Clear();

            IDictionary<string, object> envelope = _fixture.Call(ToolName, ComposedEditFixture.Arguments());

            Assert.Equal(NotApplicable, ComposedEditFixture.Code(envelope));
            Assert.Empty(_fixture.Model.Morph);
            Assert.Equal(0, _fixture.Commits);
        }

        [Theory]
        [MemberData(nameof(RefusedNames))]
        public void NamesThatAreNotAListOfTheNineWithoutRepeatsAreRefused(object given)
        {
            IDictionary<string, object> envelope = _fixture.Call(
                ToolName, ComposedEditFixture.Arguments(ComposedEditFixture.Given(Names, given)));

            Assert.Equal(InvalidArgument, ComposedEditFixture.Code(envelope));
            Assert.Empty(_fixture.Model.Morph);
            Assert.Equal(0, _fixture.Commits);
        }

        public static IEnumerable<object[]> RefusedNames()
        {
            yield return new object[] { null };
            yield return new object[] { new object[0] };
            yield return new object[] { new object[] { "LightUp", "LightUp" } };
            yield return new object[] { new object[] { "LightUp", "ALMorph1" } };
            yield return new object[] { new object[] { "lightup" } };
            yield return new object[] { new object[] { 1 } };
            yield return new object[] { "LightUp" };
        }

        private static int[] Positions(IDictionary<string, object> value)
        {
            return Listed(value[Added]).Select(Assert.IsType<int>).ToArray();
        }

        private static string[] Skips(IDictionary<string, object> value)
        {
            return Listed(value[Skipped])
                .Select(Assert.IsType<string>)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
        }

        private static IEnumerable<object> Listed(object given)
        {
            object parsed = ResponseSize.Serializer.DeserializeObject(ResponseSize.Serializer.Serialize(given));

            return Assert.IsType<object[]>(parsed);
        }

        private IDictionary<string, object> Add(params KeyValuePair<string, object>[] given)
        {
            return ComposedEditFixture.Value(_fixture.Call(ToolName, ComposedEditFixture.Arguments(given)));
        }
    }
}
