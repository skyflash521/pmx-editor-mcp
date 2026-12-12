using System;
using System.Collections.Generic;
using System.Linq;
using PEPlugin.Pmd;
using PEPlugin.Pmx;
using PEPlugin.SDX;
using Xunit;

namespace PmxEditorMcp.Tests
{
    public sealed class ModelEditFacesLoopCutTests : IDisposable
    {
        private const string LoopCut = "loopCut";

        private const string Ratios = "ratios";

        private const float Near = 0.0001f;

        private readonly ComposedEditFixture _fixture = new ComposedEditFixture();

        private readonly List<V3> _placed = new List<V3>();

        public void Dispose()
        {
            _fixture.Dispose();
        }

        [Fact]
        public void AnOpenStripGetsAVertexAtTheRatioOnEveryEdgeAcrossIt()
        {
            Band band = Strip(2);
            FakeMaterial material = Material("材質", band.Faces.ToArray());

            IDictionary<string, object> value = ComposedEditFixture.Value(Cut(
                ParentAll(), All(), RatiosOf(0.25)));

            IList<IPXVertex> made = Made();
            Assert.Equal(3, made.Count);
            Assert.All(made, v => Assert.Equal(0.75f, v.Position.Y, 4));
            Assert.Equal(new[] { 0f, 1f, 2f }, made.Select(v => v.Position.X).OrderBy(x => x).ToArray());
            Assert.Equal(8, Now(material).Faces.Count);
            Assert.Equal(4, value[ModelEditFaces.ChangedName]);
            Assert.Equal(3, value[ModelEditFaces.AddedVerticesName]);
            Assert.Equal(4, value[ModelEditFaces.AddedFacesName]);
            Assert.Empty(Cracks());
            Assert.Equal(1, _fixture.Commits);
        }

        [Fact]
        public void SeveralRatiosCutSeveralLinesInOneCall()
        {
            Band band = Strip(2);
            FakeMaterial material = Material("材質", band.Faces.ToArray());

            ComposedEditFixture.Value(Cut(ParentAll(), All(), RatiosOf(0.25, 0.5)));

            IList<IPXVertex> made = Made();
            Assert.Equal(6, made.Count);
            Assert.Equal(
                new[] { 0.5f, 0.5f, 0.5f, 0.75f, 0.75f, 0.75f },
                made.Select(v => (float)Math.Round(v.Position.Y, 4)).OrderBy(y => y).ToArray());
            Assert.Equal(12, Now(material).Faces.Count);
            Assert.Empty(Cracks());
        }

        [Fact]
        public void ARingIsCutAllTheWayRoundOnItsUprightEdges()
        {
            Band ring = Ring();
            FakeMaterial material = Material("材質", ring.Faces.ToArray());

            IDictionary<string, object> value = ComposedEditFixture.Value(Cut(
                ParentAll(), All(), RatiosOf(0.25, 0.75)));

            IList<IPXVertex> made = Made();
            Assert.Equal(8, made.Count);
            Assert.All(made, v => Assert.Contains(
                ring.Top,
                corner => Math.Abs(corner.Position.X - v.Position.X) < Near
                    && Math.Abs(corner.Position.Z - v.Position.Z) < Near));
            foreach (IPXVertex corner in ring.Top)
            {
                Assert.Equal(
                    new[] { 0.25f, 0.75f },
                    made.Where(v => Math.Abs(corner.Position.X - v.Position.X) < Near
                            && Math.Abs(corner.Position.Z - v.Position.Z) < Near)
                        .Select(v => (float)Math.Round(v.Position.Y, 4))
                        .OrderBy(y => y)
                        .ToArray());
            }

            Assert.Equal(24, Now(material).Faces.Count);
            Assert.Equal(16, value[ModelEditFaces.AddedFacesName]);
            Assert.Empty(Cracks());
        }

        [Fact]
        public void ARingWhoseLongerDiagonalsDoNotLineUpIsPairedTheOtherWay()
        {
            float[][] columns =
            {
                new[] { 1f, 0f, 1f, 2f },
                new[] { 0f, 1f, -1f, 1f },
                new[] { -1f, 0f, 1f, 2f },
                new[] { 0f, -1f, -1f, 1f },
            };
            List<IPXVertex> bottom = new List<IPXVertex>();
            List<IPXVertex> top = new List<IPXVertex>();
            foreach (float[] column in columns)
            {
                bottom.Add(Vertex(column[0], column[2], column[1]));
                top.Add(Vertex(column[0], column[3], column[1]));
            }

            List<IPXFace> faces = new List<IPXFace>();
            for (int at = 0; at < columns.Length; at++)
            {
                int next = (at + 1) % columns.Length;
                if (at % 2 == 0)
                {
                    faces.Add(new FakeFace(bottom[at], bottom[next], top[next]));
                    faces.Add(new FakeFace(bottom[at], top[next], top[at]));
                }
                else
                {
                    faces.Add(new FakeFace(bottom[at], bottom[next], top[at]));
                    faces.Add(new FakeFace(bottom[next], top[next], top[at]));
                }
            }

            Material("材質", faces.ToArray());

            ComposedEditFixture.Value(Cut(ParentAll(), All(), RatiosOf(0.5)));

            IList<IPXVertex> made = Made();
            Assert.Equal(4, made.Count);
            foreach (float[] column in columns)
            {
                IPXVertex middle = Assert.Single(made, v => Math.Abs(v.Position.X - column[0]) < Near
                    && Math.Abs(v.Position.Z - column[1]) < Near);
                Assert.Equal((column[2] + column[3]) / 2f, middle.Position.Y, 4);
            }

            Assert.Empty(Cracks());
        }

        [Fact]
        public void TheRatioCountsFromTheSideOfTheLowestNumberedVertexAlongTheWholeStrip()
        {
            List<IPXVertex> top = new List<IPXVertex>();
            List<IPXVertex> bottom = new List<IPXVertex>();
            top.Add(Vertex(0f, 1f, 0f));
            bottom.Add(Vertex(0f, 0f, 0f));
            for (int at = 1; at <= 2; at++)
            {
                bottom.Add(Vertex(at, 0f, 0f));
                top.Add(Vertex(at, 1f, 0f));
            }

            Material("材質", Faces(bottom, top).ToArray());

            ComposedEditFixture.Value(Cut(ParentAll(), All(), RatiosOf(0.25)));

            Assert.All(Made(), v => Assert.Equal(0.75f, v.Position.Y, 4));
        }

        [Fact]
        public void AFaceOutsideTheStripThatUsesACutEdgeIsCutTooAndLeavesNoCrack()
        {
            Band band = Strip(2);
            IPXVertex left = Vertex(-1f, 0.5f, 0f);
            IPXVertex right = Vertex(3f, 0.5f, 0f);
            IPXFace before = new FakeFace(band.Top[0], band.Bottom[0], left);
            FakeMaterial material = Material(
                "材質", band.Faces.Concat(new[] { before }).ToArray());
            FakeMaterial other = Material(
                "別", new FakeFace(band.Bottom[2], band.Top[2], right));

            ComposedEditFixture.Value(Cut(
                ComposedEditFixture.Given("parentIndices", new object[] { 0 }),
                ComposedEditFixture.Given("indices", new object[] { 0, 1, 2, 3 }),
                RatiosOf(0.5)));

            Assert.Equal(10, Now(material).Faces.Count);
            Assert.Equal(2, Now(other).Faces.Count);
            Assert.DoesNotContain(
                AllModelFaces(),
                face => Corners(face).Contains(At(band.Top[0]))
                    && Corners(face).Contains(At(band.Bottom[0])));
            Assert.Empty(Cracks());
        }

        [Fact]
        public void AFaceOutsideTheStripThatUsesACutEdgeAndAVertexMissingFromTheModelIsRefusedBeforeAnyChange()
        {
            Band band = Strip(2);
            IPXFace before = new FakeFace(band.Top[0], band.Bottom[0], new FakeVertex(-1f, 0.5f, 0f));
            Material("材質", band.Faces.Concat(new[] { before }).ToArray());
            int vertices = _fixture.Model.Vertex.Count;

            IDictionary<string, object> envelope = Cut(
                ComposedEditFixture.Given("parentIndices", new object[] { 0 }),
                ComposedEditFixture.Given("indices", new object[] { 0, 1, 2, 3 }),
                RatiosOf(0.5),
                _fixture.HoldModel());

            Assert.Equal(ToolEnvelope.InvalidArgument, ComposedEditFixture.Code(envelope));
            Assert.Contains("位置 0 の材質「材質」の面 4", ComposedEditFixture.Message(envelope));
            Assert.Equal(vertices, _fixture.Model.Vertex.Count);
        }

        [Fact]
        public void TheCutPiecesTakeTheOriginalFacesPlacesInTheMaterial()
        {
            IPXVertex a = Vertex(10f, 0f, 0f);
            IPXVertex b = Vertex(11f, 0f, 0f);
            IPXVertex c = Vertex(10f, 1f, 0f);
            Band band = Strip(2);
            IPXFace first = new FakeFace(a, b, c);
            IPXFace last = new FakeFace(a, c, b);
            FakeMaterial material = Material(
                "材質", new[] { first }.Concat(band.Faces).Concat(new[] { last }).ToArray());

            ComposedEditFixture.Value(Cut(
                ComposedEditFixture.Given("parentIndices", new object[] { 0 }),
                ComposedEditFixture.Given("indices", new object[] { 1, 2, 3, 4 }),
                RatiosOf(0.5)));

            IList<IPXFace> faces = Now(material).Faces;
            Assert.Equal(10, faces.Count);
            Assert.Equal(Corners(first).Select(At), Corners(faces[0]));
            Assert.Equal(Corners(last).Select(At), Corners(faces[9]));
            Assert.All(faces.Skip(1).Take(4), f => Assert.All(Corners(f), v => Assert.True(v.Position.X <= 1f + Near)));
            Assert.All(faces.Skip(5).Take(4), f => Assert.All(Corners(f), v => Assert.True(v.Position.X >= 1f - Near)));
        }

        [Fact]
        public void TwoSeparateStripsAreEachCut()
        {
            Band one = Strip(2);
            Band two = Strip(2, 5f);
            FakeMaterial material = Material(
                "材質", one.Faces.Concat(two.Faces).ToArray());

            IDictionary<string, object> value = ComposedEditFixture.Value(Cut(
                ParentAll(), All(), RatiosOf(0.5)));

            Assert.Equal(6, value[ModelEditFaces.AddedVerticesName]);
            Assert.Equal(16, Now(material).Faces.Count);
            Assert.Empty(Cracks());
        }

        [Fact]
        public void FacesWithTheSameThreeVerticesAreCutTogether()
        {
            Band band = Strip(2);
            List<IPXFace> faces = band.Faces.ToList();
            faces.AddRange(band.Faces.Select(f => new FakeFace(f.Vertex1, f.Vertex3, f.Vertex2)));
            FakeMaterial material = Material("材質", faces.ToArray());

            IDictionary<string, object> value = ComposedEditFixture.Value(Cut(
                ParentAll(), All(), RatiosOf(0.5)));

            Assert.Equal(3, value[ModelEditFaces.AddedVerticesName]);
            Assert.Equal(16, Now(material).Faces.Count);
            Assert.Equal(8, Now(material).Faces.Count(f => Facing(f) > 0f));
            Assert.Equal(8, Now(material).Faces.Count(f => Facing(f) < 0f));
            Assert.Empty(Cracks());
        }

        [Fact]
        public void TheWeightsOfTheEndsAreBlendedIntoABdefOfTheBonesThatRemain()
        {
            Band band = Strip(2);
            Material("材質", band.Faces.ToArray());
            FakeBone upper = Bone("上");
            FakeBone lower = Bone("下");
            Single(band.Top[0], upper);
            Single(band.Bottom[0], lower);

            ComposedEditFixture.Value(Cut(ParentAll(), All(), RatiosOf(0.25)));

            IPXVertex made = MadeOn(0f);
            Assert.False(made.SDEF);
            Assert.Same(Now(upper), made.Bone1);
            Assert.Equal(0.75f, made.Weight1, 4);
            Assert.Same(Now(lower), made.Bone2);
            Assert.Equal(0.25f, made.Weight2, 4);
            Assert.Null(made.Bone3);
            Assert.Equal(0f, made.Weight3);
        }

        [Fact]
        public void EndsThatAreSdefOnTheSameTwoBonesGiveASdefWithItsCentreAndRadiiBlended()
        {
            Band band = Strip(2);
            Material("材質", band.Faces.ToArray());
            FakeBone upper = Bone("上");
            FakeBone lower = Bone("下");
            Sdef(band.Top[0], upper, lower, 0.2f, new V3(0f, 1f, 0f), new V3(0f, 0f, 0f), new V3(0f, 2f, 0f));
            Sdef(band.Bottom[0], upper, lower, 0.6f, new V3(0f, 0f, 0f), new V3(0f, 2f, 0f), new V3(0f, 4f, 0f));

            ComposedEditFixture.Value(Cut(ParentAll(), All(), RatiosOf(0.5)));

            IPXVertex made = MadeOn(0f);
            Assert.True(made.SDEF);
            Assert.Equal(0.4f, WeightOf(made, Now(upper)), 4);
            Assert.Equal(0.6f, WeightOf(made, Now(lower)), 4);
            Assert.Equal(0.5f, made.SDEF_C.Y, 4);
            Assert.Equal(1f, RadiusOf(made, Now(upper)).Y, 4);
            Assert.Equal(3f, RadiusOf(made, Now(lower)).Y, 4);
        }

        [Fact]
        public void TheNormalIsBlendedAndMadeUnitLength()
        {
            Band band = Strip(2);
            Material("材質", band.Faces.ToArray());
            band.Top[0].Normal = new V3(0f, 1f, 0f);
            band.Bottom[0].Normal = new V3(1f, 0f, 0f);

            ComposedEditFixture.Value(Cut(ParentAll(), All(), RatiosOf(0.5)));

            V3 normal = MadeOn(0f).Normal;
            Assert.Equal(0.7071f, normal.X, 3);
            Assert.Equal(0.7071f, normal.Y, 3);
            Assert.Equal(0f, normal.Z, 4);
        }

        [Fact]
        public void NormalsThatCancelOutLeaveTheNormalOfTheRatioZeroEnd()
        {
            Band band = Strip(2);
            Material("材質", band.Faces.ToArray());
            band.Top[0].Normal = new V3(0f, 1f, 0f);
            band.Bottom[0].Normal = new V3(0f, -1f, 0f);

            ComposedEditFixture.Value(Cut(ParentAll(), All(), RatiosOf(0.5)));

            V3 normal = MadeOn(0f).Normal;
            Assert.Equal(0f, normal.X, 4);
            Assert.Equal(1f, normal.Y, 4);
            Assert.Equal(0f, normal.Z, 4);
        }

        [Fact]
        public void TheUvTheAdditionalUvAndTheEdgeScaleAreBlended()
        {
            Band band = Strip(2);
            Material("材質", band.Faces.ToArray());
            band.Top[0].UV = new V2(0f, 0f);
            band.Bottom[0].UV = new V2(1f, 1f);
            band.Top[0].UVA1 = new V4(0f, 0f, 0f, 0f);
            band.Bottom[0].UVA1 = new V4(4f, 4f, 4f, 4f);
            band.Top[0].EdgeScale = 1f;
            band.Bottom[0].EdgeScale = 3f;

            ComposedEditFixture.Value(Cut(ParentAll(), All(), RatiosOf(0.25)));

            IPXVertex made = MadeOn(0f);
            Assert.Equal(0.25f, made.UV.X, 4);
            Assert.Equal(0.25f, made.UV.Y, 4);
            Assert.Equal(1f, made.UVA1.W, 4);
            Assert.Equal(1.5f, made.EdgeScale, 4);
        }

        [Fact]
        public void AVertexMorphOffsetOnEitherEndIsBlendedOntoTheNewVertex()
        {
            Band band = Strip(2);
            Material("材質", band.Faces.ToArray());
            FakeMorph morph = new FakeMorph("頂点", MorphKind.Vertex);
            morph.Offsets.Add(new FakeVertexMorphOffset(band.Top[0]) { Offset = new V3(0f, 2f, 0f) });
            _fixture.Model.Morph.Add(morph);

            ComposedEditFixture.Value(Cut(ParentAll(), All(), RatiosOf(0.25)));

            IPXVertexMorphOffset offset = Now(morph).Offsets
                .OfType<IPXVertexMorphOffset>()
                .Single(o => ReferenceEquals(o.Vertex, MadeOn(0f)));
            Assert.Equal(1.5f, offset.Offset.Y, 4);
            Assert.Equal(2, Now(morph).Offsets.Count);
        }

        [Fact]
        public void UvMorphOffsetsIncludingAdditionalUvAreBlendedOntoTheNewVertex()
        {
            Band band = Strip(2);
            Material("材質", band.Faces.ToArray());
            FakeMorph uv = new FakeMorph("UV", MorphKind.UV);
            uv.Offsets.Add(new FakeUVMorphOffset(band.Bottom[1]) { Offset = new V4(4f, 0f, 0f, 0f) });
            FakeMorph extra = new FakeMorph("追加UV1", MorphKind.UVA1);
            extra.Offsets.Add(new FakeUVMorphOffset(band.Top[1]) { Offset = new V4(0f, 0f, 0f, 2f) });
            _fixture.Model.Morph.Add(uv);
            _fixture.Model.Morph.Add(extra);

            ComposedEditFixture.Value(Cut(ParentAll(), All(), RatiosOf(0.25)));

            IPXVertex made = MadeOn(1f);
            Assert.Equal(1f, Now(uv).Offsets.OfType<IPXUVMorphOffset>()
                .Single(o => ReferenceEquals(o.Vertex, made)).Offset.X, 4);
            Assert.Equal(1.5f, Now(extra).Offsets.OfType<IPXUVMorphOffset>()
                .Single(o => ReferenceEquals(o.Vertex, made)).Offset.W, 4);
            Assert.Equal(2, Now(uv).Offsets.Count);
            Assert.Equal(2, Now(extra).Offsets.Count);
        }

        [Fact]
        public void AMorphOffsetThatBlendsToZeroIsNotAdded()
        {
            Band band = Strip(2);
            Material("材質", band.Faces.ToArray());
            FakeMorph morph = new FakeMorph("頂点", MorphKind.Vertex);
            morph.Offsets.Add(new FakeVertexMorphOffset(band.Top[0]) { Offset = new V3(0f, 1f, 0f) });
            morph.Offsets.Add(new FakeVertexMorphOffset(band.Bottom[0]) { Offset = new V3(0f, -3f, 0f) });
            _fixture.Model.Morph.Add(morph);

            ComposedEditFixture.Value(Cut(ParentAll(), All(), RatiosOf(0.25)));

            Assert.Equal(2, Now(morph).Offsets.Count);
        }

        [Fact]
        public void MissingRatiosAreRefused()
        {
            Material("材質", Strip(2).Faces.ToArray());

            AssertRefused(Cut(ParentAll(), All()));
        }

        [Theory]
        [InlineData(new double[0])]
        [InlineData(new[] { 0.0 })]
        [InlineData(new[] { 1.0 })]
        [InlineData(new[] { -0.5 })]
        [InlineData(new[] { 0.5, 0.25 })]
        [InlineData(new[] { 0.5, 0.5 })]
        public void RatiosThatAreEmptyOutOfRangeOrNotRisingAreRefused(double[] ratios)
        {
            Material("材質", Strip(2).Faces.ToArray());

            AssertRefused(Cut(ParentAll(), All(), RatiosOf(ratios)));
        }

        [Fact]
        public void RatiosAreRefusedWhenTheOperationDoesNotCut()
        {
            Material("材質", Strip(2).Faces.ToArray());

            AssertRefused(EditFaces(
                ComposedEditFixture.Given(ComposedOperation.OperationName, ModelEditFaces.Flip),
                ComposedEditFixture.Given("parentAll", true),
                ComposedEditFixture.Given("all", true),
                RatiosOf(0.5)));
        }

        [Fact]
        public void FacesThatCannotBePairedIntoSquaresAreRefused()
        {
            Band band = Strip(2);
            Material("材質", band.Faces.Take(3).ToArray());

            AssertRefused(Cut(ParentAll(), All(), RatiosOf(0.5)));
        }

        [Fact]
        public void ThreeSquaresSharingOneEdgeAreRefused()
        {
            IPXVertex low = Vertex(0f, 0f, 0f);
            IPXVertex high = Vertex(0f, 1f, 0f);
            List<IPXFace> faces = new List<IPXFace>();
            for (int at = 0; at < 3; at++)
            {
                double angle = at * 2 * Math.PI / 3;
                float x = (float)Math.Cos(angle);
                float z = (float)Math.Sin(angle);
                IPXVertex wingLow = Vertex(x, 0f, z);
                IPXVertex wingHigh = Vertex(x, 1f, z);
                faces.Add(new FakeFace(low, wingLow, wingHigh));
                faces.Add(new FakeFace(low, wingHigh, high));
            }

            Material("材質", faces.ToArray());

            AssertRefused(Cut(ParentAll(), All(), RatiosOf(0.5)));
        }

        private void AssertRefused(IDictionary<string, object> envelope)
        {
            Assert.Equal(ToolEnvelope.InvalidArgument, ComposedEditFixture.Code(envelope));
            Assert.Equal(0, _fixture.Commits);
        }

        private IDictionary<string, object> Cut(params KeyValuePair<string, object>[] given)
        {
            return EditFaces(new[]
            {
                ComposedEditFixture.Given(ComposedOperation.OperationName, LoopCut),
            }.Concat(given).ToArray());
        }

        private IDictionary<string, object> EditFaces(params KeyValuePair<string, object>[] given)
        {
            return _fixture.Call(ModelEditFaces.ToolName, ComposedEditFixture.Arguments(given));
        }

        private static KeyValuePair<string, object> ParentAll()
        {
            return ComposedEditFixture.Given("parentAll", true);
        }

        private static KeyValuePair<string, object> All()
        {
            return ComposedEditFixture.Given("all", true);
        }

        private static KeyValuePair<string, object> RatiosOf(params double[] ratios)
        {
            return ComposedEditFixture.Given(Ratios, ratios.Cast<object>().ToArray());
        }

        private sealed class Band
        {
            public IList<IPXVertex> Top { get; set; }

            public IList<IPXVertex> Bottom { get; set; }

            public IList<IPXFace> Faces { get; set; }
        }

        /// <summary>
        /// X方向へ並べた四角の開いた帯。上(Y=1)と下(Y=0)の頂点を、X の小さい順に上・下の順で足す。
        /// </summary>
        private Band Strip(int quads, float z = 0f)
        {
            List<IPXVertex> top = new List<IPXVertex>();
            List<IPXVertex> bottom = new List<IPXVertex>();
            for (int at = 0; at <= quads; at++)
            {
                top.Add(Vertex(at, 1f, z));
                bottom.Add(Vertex(at, 0f, z));
            }

            return new Band { Top = top, Bottom = bottom, Faces = Faces(bottom, top) };
        }

        /// <summary>
        /// Y軸を囲む正方形の筒。立った辺(長さ1)が四角どうしの共有辺で、四角の対角線はそれより長い。
        /// 面の並びは2枚目の三角から始まり、位置の最も小さい面を位置の小さい隣と組むと、立った辺を共有する2枚の組になる。
        /// </summary>
        private Band Ring()
        {
            float[][] around = { new[] { 1f, 0f }, new[] { 0f, 1f }, new[] { -1f, 0f }, new[] { 0f, -1f } };
            List<IPXVertex> top = new List<IPXVertex>();
            List<IPXVertex> bottom = new List<IPXVertex>();
            foreach (float[] at in around)
            {
                top.Add(Vertex(at[0], 1f, at[1]));
                bottom.Add(Vertex(at[0], 0f, at[1]));
            }

            List<IPXFace> faces = new List<IPXFace>();
            for (int at = 0; at < around.Length; at++)
            {
                int next = (at + 1) % around.Length;
                faces.Add(new FakeFace(bottom[at], bottom[next], top[next]));
                faces.Add(new FakeFace(bottom[at], top[next], top[at]));
            }

            List<IPXFace> turned = faces.Skip(1).Concat(faces.Take(1)).ToList();

            return new Band { Top = top, Bottom = bottom, Faces = turned };
        }

        private static IList<IPXFace> Faces(IList<IPXVertex> bottom, IList<IPXVertex> top)
        {
            List<IPXFace> faces = new List<IPXFace>();
            for (int at = 0; at + 1 < bottom.Count; at++)
            {
                faces.Add(new FakeFace(bottom[at], bottom[at + 1], top[at + 1]));
                faces.Add(new FakeFace(bottom[at], top[at + 1], top[at]));
            }

            return faces;
        }

        private IPXVertex Vertex(float x, float y, float z)
        {
            FakeVertex vertex = new FakeVertex(x, y, z);
            _fixture.Model.Vertex.Add(vertex);
            _placed.Add(new V3(x, y, z));

            return vertex;
        }

        private FakeMaterial Material(string name, params IPXFace[] faces)
        {
            FakeMaterial material = new FakeMaterial(name);
            foreach (IPXFace face in faces)
            {
                material.Faces.Add(face);
            }

            _fixture.Model.Material.Add(material);

            return material;
        }

        private FakeBone Bone(string name)
        {
            FakeBone bone = new FakeBone(name);
            _fixture.Model.Bone.Add(bone);

            return bone;
        }

        private static void Single(IPXVertex vertex, IPXBone bone)
        {
            vertex.Bone1 = bone;
            vertex.Weight1 = 1f;
        }

        private static void Sdef(
            IPXVertex vertex, IPXBone first, IPXBone second, float weight, V3 centre, V3 near, V3 far)
        {
            vertex.Bone1 = first;
            vertex.Bone2 = second;
            vertex.Weight1 = weight;
            vertex.Weight2 = 1f - weight;
            vertex.SDEF = true;
            vertex.SDEF_C = centre;
            vertex.SDEF_R0 = near;
            vertex.SDEF_R1 = far;
        }

        private static float WeightOf(IPXVertex vertex, IPXBone bone)
        {
            return VertexWeights.Read(vertex)
                .Where(share => ReferenceEquals(share.Key, bone))
                .Sum(share => share.Value);
        }

        /// <summary>SDEF の頂点で、そのボーンの枠に対応する R0 か R1。</summary>
        private static V3 RadiusOf(IPXVertex vertex, IPXBone bone)
        {
            return ReferenceEquals(vertex.Bone1, bone) ? vertex.SDEF_R0 : vertex.SDEF_R1;
        }

        /// <summary>題材として置いたどの位置にもない頂点。</summary>
        private IList<IPXVertex> Made()
        {
            return _fixture.Model.Vertex
                .Where(v => !_placed.Any(p => Close(p, v.Position)))
                .ToList();
        }

        /// <summary>題材として置いた頂点と同じ位置にある、いまのモデルの頂点。</summary>
        private IPXVertex At(IPXVertex held)
        {
            return _fixture.Model.Vertex.Single(v => Close(held.Position, v.Position));
        }

        private static bool Close(V3 one, V3 other)
        {
            return Math.Abs(one.X - other.X) < Near
                && Math.Abs(one.Y - other.Y) < Near
                && Math.Abs(one.Z - other.Z) < Near;
        }

        /// <summary>足された頂点のうち、X がその値のもの。</summary>
        private IPXVertex MadeOn(float x)
        {
            return Made().Single(v => Math.Abs(v.Position.X - x) < Near);
        }

        private IEnumerable<IPXFace> AllModelFaces()
        {
            return _fixture.Model.Material.SelectMany(m => m.Faces);
        }

        /// <summary>
        /// 面の辺の内側に、別の頂点が乗っている箇所。辺を分けたのに、その辺を使う面を分けずに残すと現れる。
        /// </summary>
        private IList<string> Cracks()
        {
            List<string> found = new List<string>();
            foreach (IPXFace face in AllModelFaces())
            {
                IPXVertex[] corners = Corners(face);
                for (int at = 0; at < corners.Length; at++)
                {
                    IPXVertex from = corners[at];
                    IPXVertex to = corners[(at + 1) % corners.Length];
                    foreach (IPXVertex vertex in _fixture.Model.Vertex)
                    {
                        if (!ReferenceEquals(vertex, from) && !ReferenceEquals(vertex, to)
                            && Inside(from.Position, to.Position, vertex.Position))
                        {
                            found.Add(_fixture.Model.Vertex.IndexOf(vertex) + " が辺の内側にある");
                        }
                    }
                }
            }

            return found;
        }

        private static bool Inside(V3 from, V3 to, V3 point)
        {
            V3 along = new V3(to.X - from.X, to.Y - from.Y, to.Z - from.Z);
            V3 toPoint = new V3(point.X - from.X, point.Y - from.Y, point.Z - from.Z);
            float length = (along.X * along.X) + (along.Y * along.Y) + (along.Z * along.Z);
            float t = ((toPoint.X * along.X) + (toPoint.Y * along.Y) + (toPoint.Z * along.Z)) / length;
            if (t <= Near || t >= 1f - Near)
            {
                return false;
            }

            float dx = toPoint.X - (along.X * t);
            float dy = toPoint.Y - (along.Y * t);
            float dz = toPoint.Z - (along.Z * t);

            return (dx * dx) + (dy * dy) + (dz * dz) < Near * Near;
        }

        /// <summary>XY 平面の面の向き。表が +Z を向けば正。</summary>
        private static float Facing(IPXFace face)
        {
            V3 a = face.Vertex1.Position;
            V3 b = face.Vertex2.Position;
            V3 c = face.Vertex3.Position;

            return ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));
        }

        private static IPXVertex[] Corners(IPXFace face)
        {
            return new[] { face.Vertex1, face.Vertex2, face.Vertex3 };
        }

        private T Now<T>(T held)
            where T : class
        {
            return _fixture.Now(held);
        }
    }
}
