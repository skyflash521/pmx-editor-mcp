using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using PEPlugin.Pmx;
using Xunit;

namespace PmxEditorMcp.Tests
{
    [Collection(TimedCollection.Name)]
    public sealed class BuiltElementToolsTests : IDisposable
    {
        private const int StandingMorphs = 5;

        private const int CalledMorph = 4;

        private readonly GeneratedToolFixture _fixture = new GeneratedToolFixture();

        public void Dispose()
        {
            _fixture.Dispose();
        }

        [Fact]
        public void AGroupMorphKeepsTheOffsetBuiltWithTheMorphItCallsWhenTheOffsetIsAddedAfterIt()
        {
            StandMorphs();
            long morph = Built("model_morph");
            Succeeded(_fixture.Call(
                "model_update_morphs",
                Given(TargetNames.Element.Handles, new object[] { morph }),
                Given(ToolDispatch.ValueName, Value("kind", "Group"))));
            Succeeded(_fixture.Call(
                "model_add_morphs", Given(TargetNames.Element.Handles, new object[] { morph })));
            long offset = Built(
                "model_group_morph_offset", Given("morph", CalledMorph), Given("ratio", 1d));

            Succeeded(_fixture.Call(
                "model_add_morph_offsets",
                Given(
                    ToolDispatch.AssignmentsName,
                    new object[] { Assignment(ToolDispatch.ParentIndexName, StandingMorphs, offset) })));

            CallsTheMorph(StandingMorphs);
        }

        [Fact]
        public void AGroupMorphKeepsTheOffsetBuiltWithTheMorphItCallsWhenItIsAddedHoldingTheOffset()
        {
            StandMorphs();
            long morph = Built("model_morph");
            Succeeded(_fixture.Call(
                "model_update_morphs",
                Given(TargetNames.Element.Handles, new object[] { morph }),
                Given(ToolDispatch.ValueName, Value("kind", "Group"))));
            long offset = Built(
                "model_group_morph_offset", Given("morph", CalledMorph), Given("ratio", 1d));
            Succeeded(_fixture.Call(
                "model_add_morph_offsets",
                Given(
                    ToolDispatch.AssignmentsName,
                    new object[] { Assignment(ToolDispatch.ParentHandleName, morph, offset) })));

            Succeeded(_fixture.Call(
                "model_add_morphs", Given(TargetNames.Element.Handles, new object[] { morph })));

            CallsTheMorph(StandingMorphs);
        }

        [Fact]
        public void AGroupMorphKeepsAnOffsetWhoseMorphWasWrittenBeforeItWasAdded()
        {
            StandMorphs();
            long morph = Built("model_morph");
            Succeeded(_fixture.Call(
                "model_update_morphs",
                Given(TargetNames.Element.Handles, new object[] { morph }),
                Given(ToolDispatch.ValueName, Value("kind", "Group"))));
            Succeeded(_fixture.Call(
                "model_add_morphs", Given(TargetNames.Element.Handles, new object[] { morph })));
            long offset = Built("model_group_morph_offset");
            Succeeded(_fixture.Call(
                "model_update_morph_offsets",
                Given(TargetNames.Element.Handles, new object[] { offset }),
                Given(ToolDispatch.ItemTypeName, "group_morph_offset"),
                Given(ToolDispatch.ValueName, Value("morph", CalledMorph, "ratio", 1d))));

            Succeeded(_fixture.Call(
                "model_add_morph_offsets",
                Given(
                    ToolDispatch.AssignmentsName,
                    new object[] { Assignment(ToolDispatch.ParentIndexName, StandingMorphs, offset) })));

            CallsTheMorph(StandingMorphs);
        }

        [Fact]
        public void AVertexMorphOffsetBuiltWithAVertexAndACoordinateOffsetMovesThatVertexOnceAdded()
        {
            _fixture.Model.Vertex.Add(new FakeVertex(0f, 0f, 0f));
            _fixture.Model.Vertex.Add(new FakeVertex(1f, 0f, 0f));
            _fixture.Model.Morph.Add(new FakeMorph("頂点", MorphKind.Vertex));

            long offset = Built(
                "model_vertex_morph_offset",
                Given("vertex", 1),
                Given("offset", new object[] { 0d, 2d, 0d }));
            Succeeded(_fixture.Call(
                "model_add_morph_offsets",
                Given(
                    ToolDispatch.AssignmentsName,
                    new object[] { Assignment(ToolDispatch.ParentIndexName, 0, offset) })));

            IPXVertexMorphOffset added =
                (IPXVertexMorphOffset)Assert.Single(_fixture.Model.Morph[0].Offsets);
            Assert.Same(_fixture.Model.Vertex[1], added.Vertex);
            Assert.Equal(new[] { 0f, 2f, 0f }, new[] { added.Offset.X, added.Offset.Y, added.Offset.Z });
        }

        private void StandMorphs()
        {
            for (int at = 0; at < StandingMorphs; at++)
            {
                _fixture.Model.Morph.Add(new FakeMorph("頂点" + at, MorphKind.Vertex));
            }
        }

        private void CallsTheMorph(int at)
        {
            Assert.True(
                _fixture.Model.Morph.Count == StandingMorphs + 1,
                "足したグループモーフがモデルに無い。モーフの件数: " + _fixture.Model.Morph.Count);
            IPXMorph group = _fixture.Model.Morph[at];
            Assert.Equal(MorphKind.Group, group.Kind);
            IPXGroupMorphOffset offset = (IPXGroupMorphOffset)Assert.Single(group.Offsets);
            Assert.Same(_fixture.Model.Morph[CalledMorph], offset.Morph);
            Assert.Equal(1f, offset.Ratio);
        }

        private long Built(string tool, params KeyValuePair<string, object>[] given)
        {
            IDictionary<string, object> envelope = _fixture.Call(tool, given);
            Succeeded(envelope);
            object value = envelope["value"];
            IList row = value as IList;

            return Convert.ToInt64(row == null ? value : Assert.Single(row.Cast<object>()));
        }

        private static void Succeeded(IDictionary<string, object> envelope)
        {
            Assert.True(
                Equals(envelope["ok"], true),
                "成功でない包み: "
                    + (Equals(envelope["ok"], true) ? string.Empty : ComposedEditFixture.Message(envelope)));
        }

        [Fact]
        public void ANullWrittenToAnOffsetAddedToAHeldMorphSurvivesAddingTheMorph()
        {
            _fixture.Model.Body.Add(new FakeBody("一"));
            _fixture.Model.Body.Add(new FakeBody("二"));
            long morph = Built("model_morph");
            Succeeded(_fixture.Call(
                "model_update_morphs",
                Given(TargetNames.Element.Handles, new object[] { morph }),
                Given(ToolDispatch.ValueName, Value("kind", "Impulse"))));
            long offset = Built(
                "model_impulse_morph_offset",
                Given("body", 0),
                Given("local", false),
                Given("velocity", new object[] { 0d, 0d, 0d }),
                Given("torque", new object[] { 0d, 0d, 0d }));
            Succeeded(_fixture.Call(
                "model_update_morph_offsets",
                Given(TargetNames.Element.Handles, new object[] { offset }),
                Given(ToolDispatch.ItemTypeName, "impulse_morph_offset"),
                Given(ToolDispatch.ValueName, Value("body", 1))));
            Succeeded(_fixture.Call(
                "model_add_morph_offsets",
                Given(
                    ToolDispatch.AssignmentsName,
                    new object[] { Assignment(ToolDispatch.ParentHandleName, morph, offset) })));
            Succeeded(_fixture.Call(
                "model_update_morph_offsets",
                Given(TargetNames.Parent.Handles, new object[] { morph }),
                Given("all", true),
                Given(ToolDispatch.ItemTypeName, "impulse_morph_offset"),
                Given(ToolDispatch.ValueName, Value("body", null))));

            Succeeded(_fixture.Call(
                "model_add_morphs", Given(TargetNames.Element.Handles, new object[] { morph })));

            IPXMorph added = _fixture.Model.Morph.Last();
            Assert.Null(((IPXImpulseMorphOffset)Assert.Single(added.Offsets)).Body);
        }

        [Fact]
        public void APositionWrittenToAnOffsetAddedToAHeldMorphSurvivesAddingTheMorph()
        {
            _fixture.Model.Body.Add(new FakeBody("一"));
            _fixture.Model.Body.Add(new FakeBody("二"));
            long morph = Built("model_morph");
            Succeeded(_fixture.Call(
                "model_update_morphs",
                Given(TargetNames.Element.Handles, new object[] { morph }),
                Given(ToolDispatch.ValueName, Value("kind", "Impulse"))));
            long offset = Built(
                "model_impulse_morph_offset",
                Given("body", 0),
                Given("local", false),
                Given("velocity", new object[] { 0d, 0d, 0d }),
                Given("torque", new object[] { 0d, 0d, 0d }));
            Succeeded(_fixture.Call(
                "model_update_morph_offsets",
                Given(TargetNames.Element.Handles, new object[] { offset }),
                Given(ToolDispatch.ItemTypeName, "impulse_morph_offset"),
                Given(ToolDispatch.ValueName, Value("body", 1))));
            Succeeded(_fixture.Call(
                "model_add_morph_offsets",
                Given(
                    ToolDispatch.AssignmentsName,
                    new object[] { Assignment(ToolDispatch.ParentHandleName, morph, offset) })));
            Succeeded(_fixture.Call(
                "model_update_morph_offsets",
                Given(TargetNames.Parent.Handles, new object[] { morph }),
                Given("all", true),
                Given(ToolDispatch.ItemTypeName, "impulse_morph_offset"),
                Given(ToolDispatch.ValueName, Value("body", 0))));

            Succeeded(_fixture.Call(
                "model_add_morphs", Given(TargetNames.Element.Handles, new object[] { morph })));

            IPXMorph added = _fixture.Model.Morph.Last();
            Assert.Same(
                _fixture.Model.Body[0], ((IPXImpulseMorphOffset)Assert.Single(added.Offsets)).Body);
        }

        [Fact]
        public void APositionWrittenToAnOffsetBuiltWithoutABodyAndAddedToAHeldMorphSurvivesAddingTheMorph()
        {
            _fixture.Model.Body.Add(new FakeBody("一"));
            _fixture.Model.Body.Add(new FakeBody("二"));
            long morph = Built("model_morph");
            Succeeded(_fixture.Call(
                "model_update_morphs",
                Given(TargetNames.Element.Handles, new object[] { morph }),
                Given(ToolDispatch.ValueName, Value("kind", "Impulse"))));
            long offset = Built(
                "model_impulse_morph_offset",
                Given("body", null),
                Given("local", false),
                Given("velocity", new object[] { 0d, 0d, 0d }),
                Given("torque", new object[] { 0d, 0d, 0d }));
            Succeeded(_fixture.Call(
                "model_add_morph_offsets",
                Given(
                    ToolDispatch.AssignmentsName,
                    new object[] { Assignment(ToolDispatch.ParentHandleName, morph, offset) })));
            Succeeded(_fixture.Call(
                "model_update_morph_offsets",
                Given(TargetNames.Parent.Handles, new object[] { morph }),
                Given("all", true),
                Given(ToolDispatch.ItemTypeName, "impulse_morph_offset"),
                Given(ToolDispatch.ValueName, Value("body", 1))));

            Succeeded(_fixture.Call(
                "model_add_morphs", Given(TargetNames.Element.Handles, new object[] { morph })));

            IPXMorph added = _fixture.Model.Morph.Last();
            Assert.Same(
                _fixture.Model.Body[1], ((IPXImpulseMorphOffset)Assert.Single(added.Offsets)).Body);
        }

        [Fact]
        public void AnOffsetOfAnotherKindIsRefusedBeforeItIsAddedToAMorphInTheModel()
        {
            _fixture.Model.Material.Add(new FakeMaterial("材質"));
            _fixture.Model.Morph.Add(new FakeMorph("頂点", MorphKind.Vertex));
            long offset = Built("model_material_morph_offset");

            IDictionary<string, object> envelope = _fixture.Call(
                "model_add_morph_offsets",
                Given(
                    ToolDispatch.AssignmentsName,
                    new object[] { Assignment(ToolDispatch.ParentIndexName, 0, offset) }));

            Assert.Equal(ToolEnvelope.InvalidArgument, ComposedEditFixture.Code(envelope));
            Assert.Contains("model_vertex_morph_offset", ComposedEditFixture.Message(envelope));
            Assert.Empty(_fixture.Model.Morph[0].Offsets);
        }

        [Fact]
        public void AnOffsetOfAnotherKindIsRefusedBeforeItIsAddedToAHeldMorph()
        {
            long morph = Built("model_morph");
            Succeeded(_fixture.Call(
                "model_update_morphs",
                Given(TargetNames.Element.Handles, new object[] { morph }),
                Given(ToolDispatch.ValueName, Value("kind", "Bone"))));
            long offset = Built("model_vertex_morph_offset");

            IDictionary<string, object> envelope = _fixture.Call(
                "model_add_morph_offsets",
                Given(
                    ToolDispatch.AssignmentsName,
                    new object[] { Assignment(ToolDispatch.ParentHandleName, morph, offset) }));

            Assert.Equal(ToolEnvelope.InvalidArgument, ComposedEditFixture.Code(envelope));
            Assert.Contains("model_bone_morph_offset", ComposedEditFixture.Message(envelope));
        }

        [Fact]
        public void OffsetsMadeForTheKindOfTheMorphAreAdded()
        {
            _fixture.Model.Vertex.Add(new FakeVertex(0f, 0f, 0f));
            _fixture.Model.Morph.Add(new FakeMorph("UV", MorphKind.UVA2));
            _fixture.Model.Morph.Add(new FakeMorph("反転", MorphKind.Flip));
            long uv = Built(
                "model_uv_morph_offset",
                Given("vertex", 0),
                Given("offset", new object[] { 0d, 0d, 0d, 0d }));
            long group = Built("model_group_morph_offset", Given("morph", 0), Given("ratio", 1d));

            Succeeded(_fixture.Call(
                "model_add_morph_offsets",
                Given(
                    ToolDispatch.AssignmentsName,
                    new object[]
                    {
                        Assignment(ToolDispatch.ParentIndexName, 0, uv),
                        Assignment(ToolDispatch.ParentIndexName, 1, group),
                    })));

            Assert.IsAssignableFrom<IPXUVMorphOffset>(Assert.Single(_fixture.Model.Morph[0].Offsets));
            Assert.IsAssignableFrom<IPXGroupMorphOffset>(Assert.Single(_fixture.Model.Morph[1].Offsets));
        }

        [Fact]
        public void AMorphHoldingOffsetsCannotTurnIntoAKindTheyDoNotFit()
        {
            _fixture.Model.Vertex.Add(new FakeVertex(0f, 0f, 0f));
            _fixture.Model.Morph.Add(new FakeMorph("頂点", MorphKind.Vertex));
            long offset = Built(
                "model_vertex_morph_offset",
                Given("vertex", 0),
                Given("offset", new object[] { 0d, 1d, 0d }));
            Succeeded(_fixture.Call(
                "model_add_morph_offsets",
                Given(
                    ToolDispatch.AssignmentsName,
                    new object[] { Assignment(ToolDispatch.ParentIndexName, 0, offset) })));

            IDictionary<string, object> envelope = _fixture.Call(
                "model_update_morphs",
                Given("indices", new object[] { 0 }),
                Given(ToolDispatch.ValueName, Value("kind", "Material")));

            Assert.Equal(ToolEnvelope.InvalidArgument, ComposedEditFixture.Code(envelope));
            Assert.Contains("model_remove_morph_offsets", ComposedEditFixture.Message(envelope));
            Assert.Equal(MorphKind.Vertex, _fixture.Model.Morph[0].Kind);
        }

        [Fact]
        public void AHeldMorphHoldingOffsetsCannotTurnIntoAKindTheyDoNotFit()
        {
            _fixture.Model.Vertex.Add(new FakeVertex(0f, 0f, 0f));
            long morph = Built("model_morph");
            Succeeded(_fixture.Call(
                "model_update_morphs",
                Given(TargetNames.Element.Handles, new object[] { morph }),
                Given(ToolDispatch.ValueName, Value("kind", "Vertex"))));
            long offset = Built(
                "model_vertex_morph_offset",
                Given("vertex", 0),
                Given("offset", new object[] { 0d, 1d, 0d }));
            Succeeded(_fixture.Call(
                "model_add_morph_offsets",
                Given(
                    ToolDispatch.AssignmentsName,
                    new object[] { Assignment(ToolDispatch.ParentHandleName, morph, offset) })));

            IDictionary<string, object> envelope = _fixture.Call(
                "model_update_morphs",
                Given(TargetNames.Element.Handles, new object[] { morph }),
                Given(ToolDispatch.ValueName, Value("kind", "Bone")));

            Assert.Equal(ToolEnvelope.InvalidArgument, ComposedEditFixture.Code(envelope));
            Succeeded(_fixture.Call(
                "model_add_morphs", Given(TargetNames.Element.Handles, new object[] { morph })));
            Assert.Equal(MorphKind.Vertex, _fixture.Model.Morph.Last().Kind);
        }

        [Fact]
        public void AMorphHoldingOffsetsTurnsIntoAKindTheyFit()
        {
            _fixture.Model.Vertex.Add(new FakeVertex(0f, 0f, 0f));
            _fixture.Model.Morph.Add(new FakeMorph("UV", MorphKind.UV));
            long offset = Built(
                "model_uv_morph_offset",
                Given("vertex", 0),
                Given("offset", new object[] { 0d, 0d, 0d, 0d }));
            Succeeded(_fixture.Call(
                "model_add_morph_offsets",
                Given(
                    ToolDispatch.AssignmentsName,
                    new object[] { Assignment(ToolDispatch.ParentIndexName, 0, offset) })));

            Succeeded(_fixture.Call(
                "model_update_morphs",
                Given("indices", new object[] { 0 }),
                Given(ToolDispatch.ValueName, Value("kind", "UVA3"))));

            Assert.Equal(MorphKind.UVA3, _fixture.Model.Morph[0].Kind);
        }

        private static IDictionary<string, object> Assignment(string parentName, long parent, long handle)
        {
            return new Dictionary<string, object>(StringComparer.Ordinal)
            {
                { parentName, parent },
                { TargetNames.Element.Handles, new object[] { handle } },
            };
        }

        private static IDictionary<string, object> Value(params object[] pairs)
        {
            Dictionary<string, object> value = new Dictionary<string, object>(StringComparer.Ordinal);
            for (int at = 0; at < pairs.Length; at += 2)
            {
                value.Add((string)pairs[at], pairs[at + 1]);
            }

            return value;
        }

        private static KeyValuePair<string, object> Given(string name, object value)
        {
            return ComposedEditFixture.Given(name, value);
        }
    }
}
