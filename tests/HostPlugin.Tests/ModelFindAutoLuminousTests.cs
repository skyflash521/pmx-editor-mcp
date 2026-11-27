using System;
using System.Collections.Generic;
using System.Linq;
using PEPlugin.SDX;
using Xunit;

namespace PmxEditorMcp.Tests
{
    public sealed class ModelFindAutoLuminousTests : IDisposable
    {
        private const string ToolName = "model_find_auto_luminous";

        private const string VertexCount = "vertexCount";

        private const string VertexRuns = "vertexRuns";

        private const string Total = "total";

        private const string NextOffset = "nextOffset";

        private const string InvalidArgument = "TOOL_INVALID_ARGUMENT";

        private readonly ComposedEditFixture _fixture = new ComposedEditFixture();

        public void Dispose()
        {
            _fixture.Dispose();
        }

        [Fact]
        public void TheLuminousVerticesAreGatheredIntoRunsOfConsecutivePositions()
        {
            Vertices(7);
            foreach (int at in new[] { 1, 2, 3, 5 })
            {
                Luminous(at);
            }

            IDictionary<string, object> value = Find();

            Assert.Equal(4, value[VertexCount]);
            Assert.Equal(2, value[Total]);
            Assert.Equal(new[] { new[] { 1, 3 }, new[] { 5, 1 } }, Runs(value));
            Assert.False(value.ContainsKey(NextOffset));
        }

        [Fact]
        public void AModelWithoutLuminousVerticesHasNoRuns()
        {
            Vertices(3);
            _fixture.Model.Vertex[1].UVA1 = new V4(0.2f, 0.5f, 0f, 0f);

            IDictionary<string, object> value = Find();

            Assert.Equal(0, value[VertexCount]);
            Assert.Equal(0, value[Total]);
            Assert.Empty(Runs(value));
            Assert.False(value.ContainsKey(NextOffset));
        }

        [Fact]
        public void OnlyTheFirstTwoComponentsOfTheFirstAdditionalUvAreLookedAt()
        {
            Vertices(2);
            _fixture.Model.Vertex[0].UVA1 = new V4(0.2f, 0.7f, -5f, 12f);
            _fixture.Model.Vertex[1].UVA2 = new V4(0.2f, 0.7f, 0f, 0f);
            _fixture.Model.Vertex[1].UVA3 = new V4(0.2f, 0.7f, 0f, 0f);

            IDictionary<string, object> value = Find();

            Assert.Equal(1, value[VertexCount]);
            Assert.Equal(new[] { new[] { 0, 1 } }, Runs(value));
        }

        [Theory]
        [InlineData(0.19899998605251312f, 0.7f, false)]
        [InlineData(0.19900000095367432f, 0.7f, true)]
        [InlineData(0.20099999010562897f, 0.7f, true)]
        [InlineData(0.20100000500679016f, 0.7f, false)]
        [InlineData(0.2f, 0.6989999413490295f, false)]
        [InlineData(0.2f, 0.6990000009536743f, true)]
        [InlineData(0.2f, 0.7009999752044678f, true)]
        [InlineData(0.2f, 0.7010000348091125f, false)]
        public void TheCodeIsJudgedStrictlyInsideTheRangesAroundPointTwoAndPointSeven(
            float x, float y, bool luminous)
        {
            Vertices(1);
            _fixture.Model.Vertex[0].UVA1 = new V4(x, y, 0f, 0f);

            IDictionary<string, object> value = Find();

            Assert.Equal(luminous ? 1 : 0, value[VertexCount]);
        }

        [Fact]
        public void TheRunsAreReadInPartsFromTheOffset()
        {
            Vertices(7);
            foreach (int at in new[] { 0, 2, 3, 5 })
            {
                Luminous(at);
            }

            IDictionary<string, object> first = Find(ComposedEditFixture.Given("limit", 2));
            IDictionary<string, object> last = Find(ComposedEditFixture.Given("offset", 2));

            Assert.Equal(4, first[VertexCount]);
            Assert.Equal(3, first[Total]);
            Assert.Equal(new[] { new[] { 0, 1 }, new[] { 2, 2 } }, Runs(first));
            Assert.Equal(2, first[NextOffset]);
            Assert.Equal(4, last[VertexCount]);
            Assert.Equal(3, last[Total]);
            Assert.Equal(new[] { new[] { 5, 1 } }, Runs(last));
            Assert.False(last.ContainsKey(NextOffset));
        }

        [Fact]
        public void RunsTooManyForTheAnswerAreCutAtWhatFitsAndSayWhereToGoOn()
        {
            Vertices(6000);
            for (int at = 0; at < 6000; at += 2)
            {
                Luminous(at);
            }

            IDictionary<string, object> envelope = _fixture.Call(
                ToolName, ComposedEditFixture.Arguments(), ResponseBudget.MinimumChars);

            IDictionary<string, object> value = ComposedEditFixture.Value(envelope);
            int[][] taken = Runs(value);
            Assert.Equal(3000, value[VertexCount]);
            Assert.Equal(3000, value[Total]);
            Assert.InRange(taken.Length, 1, 2999);
            Assert.Equal(taken.Length, value[NextOffset]);
            Assert.Equal(Enumerable.Range(0, taken.Length).Select(at => new[] { at * 2, 1 }), taken);
            Assert.Contains(
                ((object[])envelope[ToolEnvelope.WarningsName]).Cast<string>(),
                warning => warning.Contains("件数を減らした"));
        }

        [Fact]
        public void TheModelIsNotChanged()
        {
            Vertices(2);
            Luminous(1);

            Find();

            Assert.Equal(0, _fixture.Commits);
            Assert.Equal(0.2f, _fixture.Model.Vertex[1].UVA1.X);
        }

        [Theory]
        [InlineData("limit", 0)]
        [InlineData("offset", -1)]
        public void ALimitBelowOneAndANegativeOffsetAreRefused(string name, int given)
        {
            Vertices(1);
            Luminous(0);

            IDictionary<string, object> envelope = _fixture.Call(
                ToolName, ComposedEditFixture.Arguments(ComposedEditFixture.Given(name, given)));

            Assert.Equal(InvalidArgument, ComposedEditFixture.Code(envelope));
        }

        [Theory]
        [MemberData(nameof(PointingInputs))]
        public void InputsThatPointAtVerticesAreRefused(string name, object given)
        {
            Vertices(2);
            Luminous(0);

            IDictionary<string, object> envelope = _fixture.Call(
                ToolName, ComposedEditFixture.Arguments(ComposedEditFixture.Given(name, given)));

            Assert.Equal(InvalidArgument, ComposedEditFixture.Code(envelope));
        }

        public static IEnumerable<object[]> PointingInputs()
        {
            yield return new object[] { "indices", new object[] { 0 } };
            yield return new object[] { "all", true };
            yield return new object[] { "selected", true };
            yield return new object[] { "materialIndices", new object[] { 0 } };
        }

        private void Vertices(int count)
        {
            for (int at = 0; at < count; at++)
            {
                _fixture.Model.Vertex.Add(new FakeVertex(at, 0f, 0f));
            }
        }

        private void Luminous(int at)
        {
            _fixture.Model.Vertex[at].UVA1 = new V4(0.2f, 0.7f, 1f, 0f);
        }

        private IDictionary<string, object> Find(params KeyValuePair<string, object>[] given)
        {
            return ComposedEditFixture.Value(_fixture.Call(ToolName, ComposedEditFixture.Arguments(given)));
        }

        private static int[][] Runs(IDictionary<string, object> value)
        {
            object parsed = ResponseSize.Serializer.DeserializeObject(
                ResponseSize.Serializer.Serialize(value[VertexRuns]));

            return Assert.IsType<object[]>(parsed)
                .Select(run => Assert.IsAssignableFrom<IDictionary<string, object>>(run))
                .Select(run => new[] { Assert.IsType<int>(run["start"]), Assert.IsType<int>(run["count"]) })
                .ToArray();
        }
    }
}
