using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace PmxEditorMcp.Tests
{
    [Collection(TimedCollection.Name)]
    public sealed class FaceNumberRunsTests : IDisposable
    {
        private const string Tool = "view_set_selected_face_indices_pmd_view_connector";

        private const string Updating = "model_update_faces";

        private readonly GeneratedToolFixture _fixture = new GeneratedToolFixture();

        public FaceNumberRunsTests()
        {
            for (int material = 0; material < 2; material++)
            {
                FakeMaterial made = new FakeMaterial("材質");
                for (int face = 0; face < 2; face++)
                {
                    made.Faces.Add(new FakeFace());
                }

                _fixture.Model.Material.Add(made);
            }
        }

        public void Dispose()
        {
            _fixture.Dispose();
        }

        [Fact]
        public void FacesAreSelectedByRunsOfTheirNumberCountedOverTheWholeModel()
        {
            IDictionary<string, object> envelope = _fixture.Call(
                Tool, ComposedEditFixture.Given("ranges", new object[] { Run(2, 2), Run(0, 1) }));

            Assert.True((bool)envelope["ok"], Describe(envelope));
            Assert.Equal(
                new[] { 0, 1, 2, 6, 7, 8, 9, 10, 11 },
                _fixture.View.Selected[ElementKinds.Face].OrderBy(at => at).ToArray());
        }

        [Fact]
        public void AnEmptyListOfNumbersStillClearsTheSelection()
        {
            _fixture.Call(Tool, ComposedEditFixture.Given("indices", new object[] { 1 }));
            Assert.Equal(
                new[] { 3, 4, 5 }, _fixture.View.Selected[ElementKinds.Face].OrderBy(at => at).ToArray());

            IDictionary<string, object> envelope = _fixture.Call(
                Tool, ComposedEditFixture.Given("indices", new object[0]));

            Assert.True((bool)envelope["ok"], Describe(envelope));
            Assert.Empty(_fixture.View.Selected[ElementKinds.Face]);
        }

        [Fact]
        public void ARunOfFaceNumbersThatCarriesAMemberBesideTheTwoRemovesNothing()
        {
            IDictionary<string, object> run = Run(0, 1);
            run.Add("end", 3);

            IDictionary<string, object> envelope = _fixture.Call(
                "model_remove_faces", ComposedEditFixture.Given("modelRanges", new object[] { run }));

            Assert.Equal(ToolEnvelope.InvalidArgument, ComposedEditFixture.Code(envelope));
            Assert.Equal(4, _fixture.Model.Material.Sum(material => material.Faces.Count));
        }

        [Fact]
        public void RunsThatPointAtTheSameFaceTwiceAreRefused()
        {
            IDictionary<string, object> envelope = _fixture.Call(
                Tool, ComposedEditFixture.Given("ranges", new object[] { Run(0, 2), Run(1, 1) }));

            Assert.Equal(ToolEnvelope.InvalidArgument, ComposedEditFixture.Code(envelope));
            Assert.DoesNotContain("知らない引数", ComposedEditFixture.Message(envelope));
            Assert.Empty(_fixture.View.Selected[ElementKinds.Face]);
        }

        [Fact]
        public void ARunPastTheLastFaceIsRefused()
        {
            IDictionary<string, object> envelope = _fixture.Call(
                Tool, ComposedEditFixture.Given("ranges", new object[] { Run(3, 2) }));

            Assert.Equal(ToolEnvelope.IndexOutOfRange, ComposedEditFixture.Code(envelope));
            Assert.Empty(_fixture.View.Selected[ElementKinds.Face]);
        }

        [Fact]
        public void RunsTogetherWithNumbersAreRefused()
        {
            IDictionary<string, object> envelope = _fixture.Call(
                Tool,
                ComposedEditFixture.Given("indices", new object[] { 0 }),
                ComposedEditFixture.Given("ranges", new object[] { Run(1, 1) }));

            Assert.Equal(ToolEnvelope.InvalidArgument, ComposedEditFixture.Code(envelope));
            Assert.DoesNotContain("知らない引数", ComposedEditFixture.Message(envelope));
            Assert.Empty(_fixture.View.Selected[ElementKinds.Face]);
        }

        [Fact]
        public void RunsAcrossMaterialsGiveTheirValuesInTheOrderTheRunsWereGiven()
        {
            GiveEveryFaceAVertex();

            IDictionary<string, object> envelope = _fixture.Call(
                Updating,
                ComposedEditFixture.Given("modelRanges", new object[] { Run(2, 2), Run(0, 1) }),
                ComposedEditFixture.Given(
                    ToolDispatch.ValuesName, new object[] { Corners(1), Corners(2), Corners(3) }));

            Assert.True((bool)envelope["ok"], Describe(envelope));
            Assert.Equal(new[] { 3, 0, 1, 2 }, FirstCorners());
        }

        private static IDictionary<string, object> Run(int start, int count)
        {
            return new Dictionary<string, object>
            {
                { TargetInput.StartName, start },
                { TargetInput.CountName, count },
            };
        }

        private void GiveEveryFaceAVertex()
        {
            for (int at = 0; at < 4; at++)
            {
                _fixture.Model.Vertex.Add(new FakeVertex());
            }

            foreach (FakeMaterial material in _fixture.Model.Material.Cast<FakeMaterial>())
            {
                foreach (FakeFace face in material.Faces.Cast<FakeFace>())
                {
                    face.Vertex1 = _fixture.Model.Vertex[0];
                    face.Vertex2 = _fixture.Model.Vertex[0];
                    face.Vertex3 = _fixture.Model.Vertex[0];
                }
            }
        }

        private static IDictionary<string, object> Corners(int vertex)
        {
            return new Dictionary<string, object>
            {
                { "vertex1", vertex },
                { "vertex2", vertex },
                { "vertex3", vertex },
            };
        }

        private int[] FirstCorners()
        {
            return _fixture.Model.Material
                .SelectMany(material => material.Faces)
                .Select(face => _fixture.Model.Vertex.IndexOf(face.Vertex1))
                .ToArray();
        }

        private static string Describe(IDictionary<string, object> envelope)
        {
            return envelope.ContainsKey("error")
                ? ComposedEditFixture.Code(envelope) + ": " + ComposedEditFixture.Message(envelope)
                : string.Empty;
        }
    }
}
