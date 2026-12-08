using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace PmxEditorMcp.SignatureDump.Tests
{
    public sealed class HandleMakerRuleTests
    {
        private const string Offset = "PEPlugin.Pmx.IPXMorphOffset";

        private const string MaterialOffset = "PEPlugin.Pmx.IPXMaterialMorphOffset";

        private const string VertexOffset = "PEPlugin.Pmx.IPXVertexMorphOffset";

        private const string Face = "PEPlugin.Pmx.IPXFace";

        private const string Builder = "PEPlugin.IPXPmxBuilder";

        private const string VmeBone = "PEPlugin.Vme.IPEVmeBone";

        private const string VmeObject = "PEPlugin.Vme.IPEVmeObject";

        private const string Vme = "PEPlugin.Vme.IPEVme";

        [Fact]
        public void AMethodThatMakesADetachedElementIsASource()
        {
            IDictionary<string, string> sources = Sources(
                new HandleSource("model_face", "B.Face()", Face, Builder, true),
                new HandleSource("model_clone_face", "F.Clone()", Face, Face, true));

            Assert.Equal(Face, sources["model_face"]);
            Assert.Equal(Face, sources["model_clone_face"]);
        }

        [Fact]
        public void AValueReadFromAPropertyIsNotASource()
        {
            Assert.Empty(Sources(new HandleSource(
                "motion_fov_vme_camera", "C.FOV()", VmeBone, "PEPlugin.Vme.IPEVmeCamera", false)));
        }

        [Fact]
        public void ARowThatReturnsAnExistingElementIsNotASource()
        {
            Assert.Empty(Sources(new HandleSource(
                "motion_get_bone_vme_group_bone", "G.GetBone(System.Int32)", VmeBone,
                "PEPlugin.Vme.IPEVmeGroupBone", true)));
        }

        [Fact]
        public void AMethodOnTheOwnerOfTheListOrOnATypeThatInheritsItIsNotASource()
        {
            Assert.Empty(Sources(
                new HandleSource("motion_add_bone_vme", "V.AddBone()", VmeBone, Vme, true),
                new HandleSource("motion_add_bone_vme_object", "O.AddBone()", VmeBone, VmeObject, true)));
        }

        [Fact]
        public void RowsOfOneToolThatReturnDifferentTypesStop()
        {
            InvalidOperationException error = Assert.Throws<InvalidOperationException>(
                () => Sources(
                    new HandleSource("model_face", "B.Face()", Face, Builder, true),
                    new HandleSource("model_face", "B.Face(x)", MaterialOffset, Builder, true)));

            Assert.Contains("model_face", error.Message, StringComparison.Ordinal);
        }

        [Fact]
        public void AnAddingToolIsServedByEverySourceOfATypeItTakes()
        {
            IDictionary<string, IList<string>> makers = HandleMakerRule.Makers(
                OffsetSources(), new[] { OffsetTarget(), FaceTarget() }, Roles());

            Assert.Equal(
                new[]
                {
                    "model_clone_material_morph_offset",
                    "model_clone_morph_offset",
                    "model_material_morph_offset",
                    "model_vertex_morph_offset",
                },
                makers["model_add_morph_offsets"].ToArray());
            Assert.Equal(new[] { "model_face" }, makers["model_add_faces"].ToArray());
        }

        [Fact]
        public void ALeafWithoutASourceStopsEvenIfAnotherLeafHasOne()
        {
            Dictionary<string, string> sources = new Dictionary<string, string>(OffsetSources());
            sources.Remove("model_vertex_morph_offset");

            InvalidOperationException error = Assert.Throws<InvalidOperationException>(
                () => HandleMakerRule.Makers(sources, new[] { OffsetTarget() }, Roles()));

            Assert.Contains(VertexOffset, error.Message, StringComparison.Ordinal);
        }

        [Fact]
        public void ALeafWithoutANameBesideANamedOneStops()
        {
            IDictionary<string, TypeRoleRecord> roles = Roles();
            roles[VertexOffset] = Role(VertexOffset, "vertex_morph_offset", string.Empty);

            InvalidOperationException error = Assert.Throws<InvalidOperationException>(
                () => HandleMakerRule.Makers(OffsetSources(), new[] { OffsetTarget() }, roles));

            Assert.Contains(VertexOffset, error.Message, StringComparison.Ordinal);
        }

        [Fact]
        public void AnAddingToolWhoseLeavesHaveNoNameAndNoSourceIsLeftUnguided()
        {
            HandleTarget target = new HandleTarget("motion_add_vme_bones", new[] { VmeBone }, new[] { VmeBone });

            Assert.Empty(HandleMakerRule.Makers(OffsetSources(), new[] { target }, Roles()));
        }

        [Fact]
        public void AnAddingToolWithASourceButNoNameStops()
        {
            HandleTarget target = new HandleTarget("motion_add_vme_bones", new[] { VmeBone }, new[] { VmeBone });
            Dictionary<string, string> sources = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "motion_create_vme_bone", VmeBone },
            };

            InvalidOperationException error = Assert.Throws<InvalidOperationException>(
                () => HandleMakerRule.Makers(sources, new[] { target }, Roles()));

            Assert.Contains("motion_add_vme_bones", error.Message, StringComparison.Ordinal);
        }

        [Fact]
        public void ASourceCarriesTheNounAndTheNameOfTheTypeItReturns()
        {
            IDictionary<string, IList<string>> makers = HandleMakerRule.Makers(
                OffsetSources(), new[] { OffsetTarget() }, Roles());

            IDictionary<string, IndexTerm> terms = HandleMakerRule.Terms(OffsetSources(), makers, Roles());

            Assert.Equal(
                makers["model_add_morph_offsets"].ToArray(),
                terms.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
            Assert.Equal("material_morph_offset", terms["model_material_morph_offset"].Name);
            Assert.Equal("材質モーフオフセット", terms["model_material_morph_offset"].JapaneseName);
            Assert.Equal("モーフオフセット", terms["model_clone_morph_offset"].JapaneseName);
        }

        [Fact]
        public void AToolThatIsNoSourceOfAnyAddingToolCarriesNoTerm()
        {
            IDictionary<string, IList<string>> makers = HandleMakerRule.Makers(
                OffsetSources(), new[] { FaceTarget() }, Roles());

            Assert.Equal(
                new[] { "model_face" },
                HandleMakerRule.Terms(OffsetSources(), makers, Roles()).Keys.ToArray());
        }

        [Fact]
        public void ABaseTypeThatNoSourceReturnsNeedsNoName()
        {
            IDictionary<string, TypeRoleRecord> roles = Roles();
            roles[Offset] = Role(Offset, "morph_offset", string.Empty);
            Dictionary<string, string> sources = new Dictionary<string, string>(OffsetSources());
            sources.Remove("model_clone_morph_offset");

            IDictionary<string, IList<string>> makers = HandleMakerRule.Makers(
                sources, new[] { OffsetTarget() }, roles);

            Assert.DoesNotContain(
                "model_clone_morph_offset", HandleMakerRule.Terms(sources, makers, roles).Keys);
        }

        [Fact]
        public void ASourceOfANamelessBaseTypeStops()
        {
            IDictionary<string, TypeRoleRecord> roles = Roles();
            roles[Offset] = Role(Offset, "morph_offset", string.Empty);

            IDictionary<string, IList<string>> makers = HandleMakerRule.Makers(
                OffsetSources(), new[] { OffsetTarget() }, roles);
            InvalidOperationException error = Assert.Throws<InvalidOperationException>(
                () => HandleMakerRule.Terms(OffsetSources(), makers, roles));

            Assert.Contains("model_clone_morph_offset", error.Message, StringComparison.Ordinal);
        }

        [Fact]
        public void OnlyAGuidedTargetOfMorphOffsetsAsksForOffsetsThatSuitTheMorph()
        {
            HandleTarget faces = new HandleTarget("model_add_faces", new[] { Face }, new[] { Face });
            HandleTarget unguided = new HandleTarget(
                "model_add_other_offsets", new[] { Offset }, new[] { MaterialOffset });
            Dictionary<string, IList<string>> makers = new Dictionary<string, IList<string>>
            {
                { "model_add_morph_offsets", new[] { "model_clone_morph_offset" } },
                { "model_add_faces", new[] { "model_face" } },
            };

            IDictionary<string, string> notes = HandleMakerRule.KindMatched(
                new[] { OffsetTarget(), faces, unguided }, makers);

            KeyValuePair<string, string> note = Assert.Single(notes);
            Assert.Equal("model_add_morph_offsets", note.Key);
            Assert.Equal("handles には足す先のモーフの種類に合うオフセットのハンドルを渡す。", note.Value);
            Assert.Throws<ArgumentNullException>(() => HandleMakerRule.KindMatched(null, makers));
            Assert.Throws<ArgumentNullException>(() => HandleMakerRule.KindMatched(new HandleTarget[0], null));
        }

        [Fact]
        public void TheArgumentsAreChecked()
        {
            ISet<string> none = new HashSet<string>();
            Dictionary<string, ICollection<string>> empty = new Dictionary<string, ICollection<string>>();
            Assert.Throws<ArgumentNullException>(() => HandleMakerRule.Sources(null, none, empty, empty));
            Assert.Throws<ArgumentNullException>(
                () => HandleMakerRule.Sources(new HandleSource[0], null, empty, empty));
            Assert.Throws<ArgumentNullException>(
                () => HandleMakerRule.Sources(new HandleSource[0], none, null, empty));
            Assert.Throws<ArgumentNullException>(
                () => HandleMakerRule.Sources(new HandleSource[0], none, empty, null));
            Assert.Throws<ArgumentNullException>(
                () => HandleMakerRule.Makers(null, new HandleTarget[0], Roles()));
            Assert.Throws<ArgumentNullException>(() => HandleMakerRule.Makers(OffsetSources(), null, Roles()));
            Assert.Throws<ArgumentNullException>(
                () => HandleMakerRule.Makers(OffsetSources(), new HandleTarget[0], null));
            Assert.Throws<ArgumentNullException>(
                () => HandleMakerRule.Terms(null, new Dictionary<string, IList<string>>(), Roles()));
            Assert.Throws<ArgumentNullException>(() => HandleMakerRule.Terms(OffsetSources(), null, Roles()));
            Assert.Throws<ArgumentNullException>(
                () => HandleMakerRule.Terms(OffsetSources(), new Dictionary<string, IList<string>>(), null));
            Assert.Throws<ArgumentNullException>(() => new HandleSource(null, "k", Face, Builder, true));
            Assert.Throws<ArgumentNullException>(() => new HandleTarget("t", null, new string[0]));
        }

        private static IDictionary<string, string> Sources(params HandleSource[] issuing)
        {
            return HandleMakerRule.Sources(
                issuing,
                new HashSet<string>(StringComparer.Ordinal) { "G.GetBone(System.Int32)" },
                new Dictionary<string, ICollection<string>>(StringComparer.Ordinal)
                {
                    { VmeBone, new[] { VmeObject } },
                    { Face, new[] { "PEPlugin.Pmx.IPXMaterial" } },
                },
                new Dictionary<string, ICollection<string>>(StringComparer.Ordinal)
                {
                    { Vme, new[] { VmeObject } },
                });
        }

        private static HandleTarget OffsetTarget()
        {
            return new HandleTarget(
                "model_add_morph_offsets",
                new[] { Offset, MaterialOffset, VertexOffset },
                new[] { MaterialOffset, VertexOffset });
        }

        private static HandleTarget FaceTarget()
        {
            return new HandleTarget("model_add_faces", new[] { Face }, new[] { Face });
        }

        private static IDictionary<string, string> OffsetSources()
        {
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "model_material_morph_offset", MaterialOffset },
                { "model_vertex_morph_offset", VertexOffset },
                { "model_clone_material_morph_offset", MaterialOffset },
                { "model_clone_morph_offset", Offset },
                { "model_face", Face },
            };
        }

        private static IDictionary<string, TypeRoleRecord> Roles()
        {
            return new[]
            {
                Role(Offset, "morph_offset", "モーフオフセット"),
                Role(MaterialOffset, "material_morph_offset", "材質モーフオフセット"),
                Role(VertexOffset, "vertex_morph_offset", "頂点モーフオフセット"),
                Role(Face, "face", "面"),
                Role(VmeBone, "vme_bone", string.Empty),
            }.ToDictionary(r => r.TypeName, StringComparer.Ordinal);
        }

        private static TypeRoleRecord Role(string typeName, string noun, string japaneseName)
        {
            return new TypeRoleRecord(
                typeName,
                TypeRole.OperationTarget,
                typeName + " の根拠。",
                noun,
                noun + "s",
                CapabilityOwner.None,
                japaneseName);
        }
    }
}
