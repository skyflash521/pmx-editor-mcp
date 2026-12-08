using System;
using System.Linq;
using Xunit;

namespace PmxEditorMcp.Bridge.Tests
{
    public sealed class HeldPositionNoteTests
    {
        private const string ClonedHeld =
            " は写す元のモデルでの位置を持ち、ハンドルから写したときはそのハンドルが預かる位置を引き継ぐ。"
                + "位置だけで対応付ける。";

        private const string ClonedResolved =
            "写しをモデルへ入れる呼び出しが、入れる直前の並びのその位置の要素へ解く。";

        private const string ClonedThroughParent =
            "親をハンドルで指して加えたときは、その親をモデルへ入れる呼び出しが解く。";

        private const string AddedResolved = " の位置は、入れる直前の編集中のモデルの並びで解く。";

        private const string AddedCountsEarlier = "同じ呼び出しで先に入れた要素も数える。";

        private const string AddedFrom =
            "写しなら写す元での位置、作るときや書き換えたときに渡したならその位置を使い、"
                + "位置だけで対応付ける。範囲の外なら何も入れず index_out_of_range になる。";

        private const string AddedThroughParent =
            "親をハンドルで指したときは解かずに親へ預け、その親をモデルへ入れる呼び出しが解く。";

        private const string UpdatedByHandle =
            " に整数の位置を渡すと、モデルに在る要素ではその場で解いて範囲を確かめ、"
                + "handles で指した要素では値のまま預けてその要素をモデルへ入れる呼び出しが解く。"
                + "預けた位置の範囲は、解く呼び出しで確かめる。";

        private const string UpdatedByHandleOrParent =
            " に整数の位置を渡すと、モデルに在る要素ではその場で解いて範囲を確かめ、"
                + "handles で指した要素では値のまま預けてその要素をモデルへ入れる呼び出しが解き、"
                + "parentHandles で指した親の下では値のまま預けてその親をモデルへ入れる呼び出しが解く。"
                + "預けた位置の範囲は、解く呼び出しで確かめる。";

        private const string UpdatedIk =
            "target に整数の位置を渡すと、モデルに在る要素ではその場で解いて範囲を確かめ、"
                + "parentHandles で指した親の下では値のまま預けてその親をモデルへ入れる呼び出しが解く。"
                + "預けた位置の範囲は、解く呼び出しで確かめる。"
                + "handles で指した要素では預けたままで、解く呼び出しは無い。";

        private const string IssuedResolved =
            " は pmxHandle のモデル(省けば編集中のモデル)で範囲を確かめたうえで位置のまま預け、"
                + "編集中のモデルへ入れる呼び出しがその並びの同じ位置で解き直す。";

        private const string Held = "写す元のモデルでの位置";

        private const string Resolved = "入れる直前";

        private const string Pending = "値のまま預け";

        private const string Issued = "位置のまま預け";

        [Theory]
        [InlineData("model_clone_vertex", "bone1・bone2・bone3・bone4", false)]
        [InlineData("model_clone_joint", "bodyA・bodyB", false)]
        [InlineData("model_clone_material", "face の vertex1・vertex2・vertex3", false)]
        [InlineData("model_clone_soft_body", "material、soft_body_anchor の body・vertex", false)]
        [InlineData("model_clone_ik_link", "bone", false)]
        [InlineData("model_clone_face", "vertex1・vertex2・vertex3", true)]
        [InlineData("model_clone_vertex_morph_offset", "vertex", true)]
        [InlineData("model_clone_morph_offset", "bone・morph・body・material・vertex", true)]
        public void ACloneOfAListedElementSaysWhatItHoldsAndWhichCallResolvesIt(
            string tool, string members, bool throughParent)
        {
            string description = Description(tool);

            Assert.Contains("写しの " + members + ClonedHeld + ClonedResolved, description);
            Assert.Equal(throughParent, description.Contains(ClonedThroughParent));
            Assert.DoesNotContain("名前", description);
        }

        [Fact]
        public void ACloneOfAnIkSaysOnlyWhatItHolds()
        {
            string description = Description("model_clone_ik");

            Assert.Contains("写しの target、ik_link の bone" + ClonedHeld, description);
            Assert.DoesNotContain(Resolved, description);
        }

        [Theory]
        [InlineData("model_add_vertices", "bone1・bone2・bone3・bone4", false, false)]
        [InlineData("model_add_joints", "bodyA・bodyB", false, false)]
        [InlineData("model_add_materials", "face の vertex1・vertex2・vertex3", false, false)]
        [InlineData("model_add_ik_links", "bone", false, false)]
        [InlineData("model_add_faces", "vertex1・vertex2・vertex3", false, true)]
        [InlineData("model_add_morph_offsets", "bone・morph・body・material・vertex", false, true)]
        [InlineData("model_add_soft_body_anchors", "body・vertex", false, true)]
        [InlineData(
            "model_add_bones",
            "appendParent・parent・toBone、ik の target、ik_link の bone",
            true,
            false)]
        [InlineData("model_add_morphs", "morph_offset の bone・morph・body・material・vertex", true, false)]
        public void AddingSaysWhereTheHeldPositionsAreResolved(
            string tool, string members, bool countsEarlier, bool throughParent)
        {
            string description = Description(tool);

            Assert.Contains(
                "ハンドルの要素が預かる " + members + AddedResolved
                    + (countsEarlier ? AddedCountsEarlier : string.Empty) + AddedFrom,
                description);
            Assert.Equal(throughParent, description.Contains(AddedThroughParent));
            Assert.DoesNotContain("名前", description);
        }

        [Theory]
        [InlineData("model_update_vertices", "bone1・bone2・bone3・bone4", false)]
        [InlineData("model_update_ik_links", "bone", false)]
        [InlineData("model_update_faces", "vertex1・vertex2・vertex3", true)]
        [InlineData("model_update_morph_offsets", "material・vertex・bone・morph・body", true)]
        [InlineData("model_update_node_items", "bone・morph", true)]
        [InlineData("model_update_soft_body_anchors", "body・vertex", true)]
        public void WritingAPositionSaysWhenItIsResolved(string tool, string members, bool underParent)
        {
            Assert.Contains(
                members + (underParent ? UpdatedByHandleOrParent : UpdatedByHandle), Description(tool));
        }

        [Fact]
        public void WritingTheTargetOfAnIkSaysOnlyTheHeldBoneResolvesIt()
        {
            Assert.Contains(UpdatedIk, Description("model_update_iks"));
        }

        [Theory]
        [InlineData("model_vertex_morph_offset", "vertex")]
        [InlineData("model_bone_node_item", "bone")]
        [InlineData("model_ik_link", "bone")]
        public void MakingWithAPositionSaysItIsResolvedAgainWhenAdded(string tool, string members)
        {
            Assert.Contains(members + IssuedResolved, Description(tool));
        }

        [Theory]
        [InlineData("model_clone_pmx")]
        [InlineData("model_clone_header")]
        [InlineData("motion_clone_vmd_bone_key")]
        [InlineData("model_add_semi_standard_bones")]
        [InlineData("motion_add_vmd_bone_keys")]
        [InlineData("model_update_materials")]
        [InlineData("motion_update_vmd_bone_keys")]
        [InlineData("model_material_morph_offset")]
        public void AToolThatHoldsNoPositionSaysNothingAboutThem(string tool)
        {
            string description = Description(tool);

            Assert.DoesNotContain(Held, description);
            Assert.DoesNotContain(Pending, description);
            Assert.DoesNotContain(Issued, description);
            Assert.DoesNotContain("ハンドルの要素が預かる", description);
        }

        [Fact]
        public void APinOfASoftBodyIsNotSaidToBeHeld()
        {
            Assert.DoesNotContain("pins", Description("model_clone_soft_body"));
            Assert.DoesNotContain("pins", Description("model_add_soft_bodies"));
        }

        private static string Description(string tool)
        {
            return GeneratedToolDefinitions.Create()
                .Single(d => string.Equals(d.Name, tool, StringComparison.Ordinal))
                .Description;
        }
    }
}
