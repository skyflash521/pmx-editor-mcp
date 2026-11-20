using System;
using System.Collections.Generic;
using System.Linq;
using PEPlugin.SDX;
using Xunit;

namespace PmxEditorMcp.Tests
{
    public sealed class ModelFindUnpairedMirrorVerticesToolsTests : IDisposable
    {
        private const string ToolName = "model_find_unpaired_mirror_vertices";

        private const string InvalidArgument = "TOOL_INVALID_ARGUMENT";

        private const int Digits = 5;

        private readonly ComposedEditFixture _fixture = new ComposedEditFixture();

        public void Dispose()
        {
            _fixture.Dispose();
        }

        [Fact]
        public void ASymmetricModelHasNoUnpairedOrInexactVertices()
        {
            Symmetric();

            IDictionary<string, object> value = Find("x", All());

            Assert.Equal(0, value["count"]);
            Assert.Equal(0, value["inexactCount"]);
            Assert.Empty(Listed(value));
            Assert.False(value.ContainsKey("nextOffset"));
        }

        [Fact]
        public void AVertexMovedBeyondTheToleranceAndItsPartnerAreBothListedWithTheMove()
        {
            Symmetric();
            Move(0, 1.1f, 0f, 0f);

            IDictionary<string, object> value = Find("x", All());

            Assert.Equal(2, value["count"]);
            Assert.Equal(0, value["inexactCount"]);
            IDictionary<string, object>[] listed = Listed(value);
            Assert.Equal(new[] { 0, 1 }, listed.Select(row => (int)row["vertex"]).ToArray());
            Assert.Equal(0.1, Convert.ToDouble(listed[0]["gap"]), Digits);
            Assert.Equal(0.1, Convert.ToDouble(listed[1]["gap"]), Digits);
        }

        [Fact]
        public void AVertexMovedWithinTheToleranceIsNotUnpairedButInexact()
        {
            Symmetric();
            Move(0, 1.0005f, 0f, 0f);

            IDictionary<string, object> value = Find("x", All());

            Assert.Equal(0, value["count"]);
            Assert.Equal(2, value["inexactCount"]);
        }

        [Fact]
        public void AVertexNextToTheAxisIsItsOwnPartnerAndNotInexact()
        {
            Vertex(0.0004f, 3f, 1f);

            IDictionary<string, object> value = Find("x", All());

            Assert.Equal(0, value["count"]);
            Assert.Equal(0, value["inexactCount"]);
        }

        [Fact]
        public void TheVerticesAreListedFromTheLargestGap()
        {
            Symmetric();
            Move(0, 1.1f, 0f, 0f);
            Move(2, 2.5f, 1f, 0f);

            IDictionary<string, object> value = Find("x", All());

            Assert.Equal(new[] { 2, 3, 0, 1 }, Listed(value).Select(row => (int)row["vertex"]).ToArray());
        }

        [Fact]
        public void TheGapIsTheDistanceToTheNearestVertexFromTheFlippedPosition()
        {
            Symmetric();
            Move(2, 2.3f, 1.4f, 0f);

            IDictionary<string, object> value = Find("x", All());

            IDictionary<string, object> moved = Listed(value).Single(row => (int)row["vertex"] == 2);
            Assert.Equal(0.5, Convert.ToDouble(moved["gap"]), Digits);
        }

        [Fact]
        public void OnlyThePointedVerticesAreJudgedButThePartnerCanBeAnyVertex()
        {
            Symmetric();
            Move(0, 1.1f, 0f, 0f);

            IDictionary<string, object> pointed = Find("x", ComposedEditFixture.Given("indices", new object[] { 1, 2 }));

            Assert.Equal(1, pointed["count"]);
            Assert.Equal(new[] { 1 }, Listed(pointed).Select(row => (int)row["vertex"]).ToArray());
        }

        [Theory]
        [InlineData("y")]
        [InlineData("z")]
        public void TheOtherAxesFlipTheirOwnCoordinate(string axis)
        {
            float[] spot = axis == "y" ? new[] { 1f, 2f, 0.5f } : new[] { 1f, 0.5f, 2f };
            float[] flipped = axis == "y" ? new[] { 1f, -2f, 0.5f } : new[] { 1f, 0.5f, -2f };
            Vertex(spot[0], spot[1], spot[2]);
            Vertex(flipped[0], flipped[1], flipped[2]);

            IDictionary<string, object> paired = Find(axis, All());
            Assert.Equal(0, paired["count"]);

            float[] moved = axis == "y" ? new[] { 1f, 2.2f, 0.5f } : new[] { 1f, 0.5f, 2.2f };
            Move(0, moved[0], moved[1], moved[2]);

            IDictionary<string, object> value = Find(axis, All());

            Assert.Equal(2, value["count"]);
            Assert.Equal(0.2, Convert.ToDouble(Listed(value)[0]["gap"]), Digits);
        }

        [Fact]
        public void TheVerticesOfTheGivenMaterialsArePointed()
        {
            Symmetric();
            Move(0, 1.1f, 0f, 0f);
            FakeMaterial right = new FakeMaterial("右");
            right.Faces.Add(new FakeFace(_fixture.Model.Vertex[1], _fixture.Model.Vertex[3], _fixture.Model.Vertex[4]));
            _fixture.Model.Material.Add(right);

            IDictionary<string, object> value = Find(
                "x", ComposedEditFixture.Given("materialIndices", new object[] { 0 }));

            Assert.Equal(new[] { 1 }, Listed(value).Select(row => (int)row["vertex"]).ToArray());
        }

        [Fact]
        public void TheListIsReadFromTheOffsetAndSaysWhereToGoOn()
        {
            Symmetric();
            Move(0, 1.1f, 0f, 0f);
            Move(2, 2.5f, 1f, 0f);

            IDictionary<string, object> first = Find("x", All(), ComposedEditFixture.Given("limit", 3));
            IDictionary<string, object> last = Find("x", All(), ComposedEditFixture.Given("offset", 3));

            Assert.Equal(4, first["count"]);
            Assert.Equal(new[] { 2, 3, 0 }, Listed(first).Select(row => (int)row["vertex"]).ToArray());
            Assert.Equal(3, first["nextOffset"]);
            Assert.Equal(new[] { 1 }, Listed(last).Select(row => (int)row["vertex"]).ToArray());
            Assert.False(last.ContainsKey("nextOffset"));
        }

        [Fact]
        public void TheModelIsNotChanged()
        {
            Symmetric();
            Move(0, 1.1f, 0f, 0f);

            Find("x", All());

            Assert.Equal(0, _fixture.Commits);
            Assert.Equal(1.1f, _fixture.Model.Vertex[0].Position.X);
        }

        [Theory]
        [InlineData("limit", 0)]
        [InlineData("offset", -1)]
        public void ALimitBelowOneAndANegativeOffsetAreRefused(string name, int given)
        {
            Symmetric();

            IDictionary<string, object> envelope = _fixture.Call(
                ToolName,
                ComposedEditFixture.Arguments(
                    ComposedEditFixture.Given("axis", "x"), All(), ComposedEditFixture.Given(name, given)));

            Assert.Equal(InvalidArgument, ComposedEditFixture.Code(envelope));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("w")]
        public void AnAxisThatIsNotXYOrZIsRefused(string axis)
        {
            Symmetric();
            List<KeyValuePair<string, object>> given = new List<KeyValuePair<string, object>> { All() };
            if (axis != null)
            {
                given.Add(ComposedEditFixture.Given("axis", axis));
            }

            IDictionary<string, object> envelope = _fixture.Call(ToolName, ComposedEditFixture.Arguments(given.ToArray()));

            Assert.Equal(InvalidArgument, ComposedEditFixture.Code(envelope));
        }

        private void Symmetric()
        {
            Vertex(1f, 0f, 0f);
            Vertex(-1f, 0f, 0f);
            Vertex(2f, 1f, 0f);
            Vertex(-2f, 1f, 0f);
            Vertex(0f, 3f, 0f);
        }

        private void Vertex(float x, float y, float z)
        {
            _fixture.Model.Vertex.Add(new FakeVertex(x, y, z));
        }

        private void Move(int at, float x, float y, float z)
        {
            _fixture.Model.Vertex[at].Position = new V3(x, y, z);
        }

        private static KeyValuePair<string, object> All()
        {
            return ComposedEditFixture.Given("all", true);
        }

        private IDictionary<string, object> Find(string axis, params KeyValuePair<string, object>[] given)
        {
            KeyValuePair<string, object>[] arguments =
                new[] { ComposedEditFixture.Given("axis", axis) }.Concat(given).ToArray();

            return ComposedEditFixture.Value(_fixture.Call(ToolName, ComposedEditFixture.Arguments(arguments)));
        }

        private static IDictionary<string, object>[] Listed(IDictionary<string, object> value)
        {
            return ((object[])value["vertices"]).Cast<IDictionary<string, object>>().ToArray();
        }
    }
}
