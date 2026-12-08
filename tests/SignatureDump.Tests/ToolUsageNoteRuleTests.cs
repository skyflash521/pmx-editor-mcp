using System;
using System.Collections.Generic;
using Xunit;

namespace PmxEditorMcp.SignatureDump.Tests
{
    public sealed class ToolUsageNoteRuleTests
    {
        [Fact]
        public void AListingCarriesTheWayToReadToTheEnd()
        {
            string note = Note(true, "indices", "range", "all", "offset", "limit");

            Assert.Contains("all", note, StringComparison.Ordinal);
            Assert.Contains("nextOffset", note, StringComparison.Ordinal);
            Assert.Contains("offset", note, StringComparison.Ordinal);
        }

        [Fact]
        public void AListingSaysThatTheTotalCountsThePointedElements()
        {
            string note = Note(true, "indices", "range", "all", "offset", "limit");

            Assert.Contains("total は指した要素の数", note, StringComparison.Ordinal);
        }

        [Fact]
        public void AListingThatTakesRunsSaysWhereTheRunsComeBack()
        {
            string note = Note(true, "offset", "limit", "runs");

            Assert.Contains("itemRuns", note, StringComparison.Ordinal);
        }

        [Fact]
        public void AListingUnderAParentSaysThatAllAloneListsUnderEveryParent()
        {
            string note = Note(
                true, "parentIndices", "parentRange", "parentAll", "indices", "range", "all",
                "offset", "limit");

            Assert.Contains("all だけを渡せばすべての親の下を並べ", note, StringComparison.Ordinal);
        }

        [Fact]
        public void AListingUnderAParentSaysThatPointingOnlyTheParentListsEverythingUnderIt()
        {
            string note = Note(
                true, "parentIndices", "parentRange", "parentAll", "indices", "range", "all",
                "offset", "limit");

            Assert.Contains("親だけを指せばその親の下の要素をすべて並べる", note, StringComparison.Ordinal);
        }

        [Fact]
        public void AToolThatPointsAtParentsAndPositionsSaysThePositionsAreCountedInsideEachParent()
        {
            string note = Note(
                false, "parentIndices", "parentRange", "parentAll", "indices", "range", "all");

            Assert.Contains(
                "indices・range の位置は、指した親のそれぞれの中で数える。", note, StringComparison.Ordinal);
        }

        [Fact]
        public void AToolWhoseParentsEachHoldOneChildDoesNotSayPositionsAreCountedInsideEachParent()
        {
            ToolSchema schema = Schema(
                false, new[] { "parentIndices", "parentRange", "parentAll", "indices", "range", "all" });

            Assert.DoesNotContain(
                "それぞれの中で数える",
                ToolUsageNoteRule.Compose(schema, false) ?? string.Empty,
                StringComparison.Ordinal);
        }

        [Fact]
        public void AToolThatPointsAtParentsByHandleSaysThePositionsAreCountedInsideEachParent()
        {
            string note = Note(false, "parentHandles", "indices", "range", "all");

            Assert.Contains(
                "indices・range の位置は、指した親のそれぞれの中で数える。", note, StringComparison.Ordinal);
        }

        [Fact]
        public void AToolThatPointsAtNoParentDoesNotSayPositionsAreCountedInsideEachParent()
        {
            Assert.DoesNotContain(
                "それぞれの中で数える",
                Note(true, "indices", "range", "all", "offset", "limit"),
                StringComparison.Ordinal);
        }

        [Fact]
        public void AToolThatTakesModelIndicesSaysTheyCountOverTheWholeModelAndTakeNoParent()
        {
            string note = Note(false, "modelIndices");

            Assert.Contains("modelIndices", note, StringComparison.Ordinal);
            Assert.Contains("モデル全体で数えた通し番号", note, StringComparison.Ordinal);
            Assert.Contains("親の指し方とは一緒に渡さない", note, StringComparison.Ordinal);
        }

        [Fact]
        public void AToolThatTakesModelRangesSaysTheyCountOverTheWholeModelToo()
        {
            string note = Note(false, "modelIndices", "modelRanges");

            Assert.Contains("modelIndices・modelRanges は", note, StringComparison.Ordinal);
            Assert.Contains("モデル全体で数えた通し番号", note, StringComparison.Ordinal);
        }

        [Fact]
        public void AToolThatDoesNotTakeModelIndicesDoesNotCarryIt()
        {
            Assert.DoesNotContain(
                "modelIndices",
                Note(true, "indices", "range", "all", "offset", "limit"),
                StringComparison.Ordinal);
        }

        [Fact]
        public void AListingWithNoParentDoesNotSayHowToListUnderEveryParent()
        {
            Assert.DoesNotContain(
                "すべての親の下を並べ", Note(true, "indices", "range", "all", "offset", "limit"),
                StringComparison.Ordinal);
        }

        [Fact]
        public void AToolThatTakesRunsSaysTheyAreNotClampedAndMayNotOverlap()
        {
            string note = Note(false, "indices", "range", "ranges");

            Assert.Contains("range・ranges は範囲外や区間の重なりを拒否する。", note, StringComparison.Ordinal);
        }

        [Fact]
        public void AToolThatTakesRunsOfFaceNumbersSaysTheyAreNotClampedAndMayNotOverlap()
        {
            string note = Note(false, "modelIndices", "modelRanges");

            Assert.Contains("modelRanges は範囲外や区間の重なりを拒否する。", note, StringComparison.Ordinal);
        }

        [Fact]
        public void AToolThatTakesRangeCarriesThatRangeIsNotClamped()
        {
            string note = Note(false, "indices", "range", "all");

            Assert.Contains("range", note, StringComparison.Ordinal);
            Assert.DoesNotContain("nextOffset", note, StringComparison.Ordinal);
        }

        [Fact]
        public void AListingThatTakesRangeCarriesBoth()
        {
            string note = Note(true, "indices", "range", "all", "offset", "limit");

            Assert.Contains("nextOffset", note, StringComparison.Ordinal);
            Assert.Contains("range", note, StringComparison.Ordinal);
        }

        [Fact]
        public void AListingThatTakesNameContainsCarriesWhatItNarrows()
        {
            string note = Note(true, "indices", "range", "all", "offset", "limit", "nameContains");

            Assert.Contains(
                "nameContains に並べた文字列のどれかを name に含む要素だけが残る。", note, StringComparison.Ordinal);
            Assert.Contains("大文字小文字は区別し", note, StringComparison.Ordinal);
            Assert.Contains("total は絞り込む前の件数のままになる。", note, StringComparison.Ordinal);
        }

        [Fact]
        public void AListingThatMustPointAtElementsSaysThatNameContainsAloneNarrowsTheWholeList()
        {
            ToolSchema schema = new ToolSchema(
                "model_list_vertices",
                new[]
                {
                    new SchemaBranch(
                        "only",
                        null,
                        null,
                        new[] { Item("all", "boolean", null, null), Item("nameContains", "text", null, null) },
                        new[] { new SchemaChoice(new[] { "all" }, true) }),
                },
                Listed(),
                null);

            Assert.Contains(
                "対象を指さずに nameContains を渡すと全件から絞り込む。",
                ToolUsageNoteRule.Compose(schema), StringComparison.Ordinal);
        }

        [Fact]
        public void AListingWithNoRequiredWayOfPointingDoesNotSayThatNameContainsAloneNarrowsTheWholeList()
        {
            Assert.DoesNotContain(
                "nameContains を渡すと全件から絞り込む。",
                Note(true, "indices", "range", "all", "offset", "limit", "nameContains"),
                StringComparison.Ordinal);
        }

        [Fact]
        public void AToolThatTakesSelectedSaysThatItTargetsWhatTheScreenHasSelected()
        {
            string note = Note(true, "indices", "range", "all", "selected", "offset", "limit");

            Assert.Contains(
                "selected に真を渡すと、画面がいま選んでいるものを対象にする。", note, StringComparison.Ordinal);
        }

        [Fact]
        public void AToolThatDoesNotTakeSelectedDoesNotSayItTargetsTheScreenSelection()
        {
            Assert.DoesNotContain(
                "画面がいま選んでいるもの",
                Note(true, "indices", "range", "all", "offset", "limit"),
                StringComparison.Ordinal);
        }

        [Fact]
        public void TheNoteLookedUpByNameLeavesOutHowToPointAtTheScreenSelection()
        {
            ToolSchema schema = Schema(true, new[] { "indices", "all", "selected", "offset", "limit" });

            string note = ToolUsageNoteRule.Of(schema.Tool, new ToolSchemaTable(new[] { schema }));

            Assert.Contains("total は指した要素の数", note, StringComparison.Ordinal);
            Assert.DoesNotContain("画面がいま選んでいるもの", note, StringComparison.Ordinal);
        }

        [Fact]
        public void AReadingThatPointsByPositionOrByHandleSaysHowEachOfItsIdentifiersComesBack()
        {
            string note = ToolUsageNoteRule.Compose(Reading(
                new[] { "indices", "range", "all", "handles", "fields", "offset", "limit" },
                "index",
                "handle",
                "label"));

            Assert.Contains(
                "fields は handles ありなら handle、なしなら index を選べる。",
                note,
                StringComparison.Ordinal);
        }

        [Fact]
        public void AReadingUnderParentsSaysHowEachOfItsIdentifiersComesBackInOneSentence()
        {
            string note = ToolUsageNoteRule.Compose(Reading(
                new[]
                {
                    "parentIndices", "parentRange", "parentAll", "parentHandles", "indices", "range", "all",
                    "handles", "fields", "offset", "limit",
                },
                "handle",
                "parentIndex",
                "parentHandle",
                "indexInParent",
                "label"));

            Assert.Contains(
                "fields は handles ありなら handle、なしなら indexInParent と、"
                    + "parentHandles の有無で parentHandle か parentIndex を選べる。",
                note,
                StringComparison.Ordinal);
        }

        [Fact]
        public void AReadingUnderParentsTakenOnlyByPositionPutsTheParentIndexWithTheIndexInTheParent()
        {
            string note = ToolUsageNoteRule.Compose(Reading(
                new[]
                {
                    "parentIndices", "parentRange", "parentAll", "indices", "range", "all", "handles", "fields",
                    "offset", "limit",
                },
                "handle",
                "parentIndex",
                "indexInParent"));

            Assert.Contains(
                "fields は handles ありなら handle、なしなら indexInParent と parentIndex を選べる。",
                note,
                StringComparison.Ordinal);
        }

        [Fact]
        public void AReadingThatPointsOnlyByHandleDoesNotSayWhenTheIdentifiersComeBack()
        {
            Assert.DoesNotContain(
                "を選べる。",
                ToolUsageNoteRule.Compose(Reading(new[] { "handles", "fields", "offset", "limit" }, "handle"))
                    ?? string.Empty,
                StringComparison.Ordinal);
        }

        [Fact]
        public void AToolThatPointsByPositionOrByHandleWithoutFieldsDoesNotSayWhenTheIdentifiersComeBack()
        {
            Assert.DoesNotContain(
                "を選べる。",
                ToolUsageNoteRule.Compose(Reading(new[] { "indices", "range", "all", "handles" }, "index", "handle"))
                    ?? string.Empty,
                StringComparison.Ordinal);
        }

        [Fact]
        public void AListingWithoutNameContainsDoesNotCarryIt()
        {
            Assert.DoesNotContain(
                "nameContains", Note(true, "indices", "range", "all", "offset", "limit"),
                StringComparison.Ordinal);
        }

        [Fact]
        public void AToolThatTakesViewSaysWhichViewsSettingEachValueReaches()
        {
            string note = Note(false, "path", "view");

            Assert.Contains("view", note, StringComparison.Ordinal);
            Assert.Contains("pmxView", note, StringComparison.Ordinal);
            Assert.Contains("transformView", note, StringComparison.Ordinal);
            Assert.Contains("subView", note, StringComparison.Ordinal);
        }

        [Fact]
        public void ATargetingToolThatTakesNoRangeAndListsNothingCarriesNoNote()
        {
            Assert.Null(Note(false, "handles"));
        }

        [Fact]
        public void AToolThatActsOnHeldThingsAndTakesAModelSaysWhichModelItUses()
        {
            string note = ToolUsageNoteRule.Compose(TakingAModel("handles", "pmxHandle"));

            Assert.Contains("pmxHandle にPMXのハンドルを渡すと、そのPMXを使う", note, StringComparison.Ordinal);
            Assert.Contains("渡さなければ編集中のモデルを使う", note, StringComparison.Ordinal);
        }

        [Fact]
        public void AToolThatTakesAModelButNoHeldThingsDoesNotSayWhichModelItUses()
        {
            Assert.Null(ToolUsageNoteRule.Compose(TakingAModel("pmxHandle")));
        }

        [Fact]
        public void AToolThatActsOnHeldThingsWithoutTakingAModelDoesNotSayWhichModelItUses()
        {
            Assert.Null(Note(false, "handles", "pmxHandle"));
        }

        [Fact]
        public void AToolThatHandsBackHandlesSaysThatItMakesSomethingNew()
        {
            string note = ToolUsageNoteRule.Compose(Issuing());

            Assert.Contains("新しく作る", note, StringComparison.Ordinal);
            Assert.Contains("session_release_handle", note, StringComparison.Ordinal);
        }

        [Fact]
        public void AListingDoesNotSayThatItMakesSomethingNew()
        {
            Assert.DoesNotContain(
                "session_release_handle",
                Note(true, "indices", "range", "all", "offset", "limit"),
                StringComparison.Ordinal);
        }

        [Fact]
        public void AnUpdateThatTakesValuesSaysHowTheyPairWithTheTargets()
        {
            string note = Note(false, "indices", "value", "values");

            Assert.Contains("values は指した対象の並びの順に1件ずつ当て", note, StringComparison.Ordinal);
            Assert.Contains("value は指した対象の全部へ同じ値を当てる", note, StringComparison.Ordinal);
        }

        [Fact]
        public void ACallThatTakesArgsListSaysHowItPairsWithTheTargets()
        {
            string note = Note(false, "handles", "args", "argsList");

            Assert.Contains("argsList は指した対象の並びの順に1件ずつ当て", note, StringComparison.Ordinal);
            Assert.Contains("args は指した対象の全部へ同じ引数を当てる", note, StringComparison.Ordinal);
        }

        [Fact]
        public void TheArgumentsAreChecked()
        {
            Assert.Throws<ArgumentNullException>(() => ToolUsageNoteRule.Compose(null));
        }

        [Fact]
        public void AToolThatTakesExactlyOneOfItsInputsSaysSo()
        {
            List<SchemaItem> inputs = new List<SchemaItem>
            {
                Item("selectedBoneIndex", "number", null, null),
                Item("morphValue", "number", null, null),
            };
            ToolSchema schema = new ToolSchema(
                "motion_update_transform_view_connector",
                new[]
                {
                    new SchemaBranch(
                        "only",
                        null,
                        null,
                        inputs,
                        new[] { new SchemaChoice(new[] { "selectedBoneIndex", "morphValue" }, true) }),
                },
                Item(null, "boolean", null, null),
                null);

            Assert.Contains("1回の呼び出しで1つだけ", ToolUsageNoteRule.Compose(schema), StringComparison.Ordinal);
        }

        [Fact]
        public void AChoiceOfHowToPointDoesNotSayOnlyOneInputIsTaken()
        {
            List<SchemaItem> inputs = new List<SchemaItem>
            {
                Item("indices", "number", null, null),
                Item("all", "boolean", null, null),
                Item("offset", "number", null, null),
            };
            ToolSchema schema = new ToolSchema(
                "model_list_vertices",
                new[]
                {
                    new SchemaBranch(
                        "only", null, null, inputs, new[] { new SchemaChoice(new[] { "indices", "all" }, true) }),
                },
                Listed(),
                null);

            Assert.DoesNotContain("1回の呼び出しで1つだけ", ToolUsageNoteRule.Compose(schema), StringComparison.Ordinal);
        }

        [Fact]
        public void AToolAnsweringOnlyTheSelectedCountSaysWhatItCounts()
        {
            ToolSchema schema = new ToolSchema(
                "view_set_selected_bone_indices_pmd_view_connector",
                new[]
                {
                    new SchemaBranch(
                        "only",
                        null,
                        null,
                        new List<SchemaItem> { Item("indices", null, null, Item(null, "number", null, null)) },
                        new SchemaChoice[0]),
                },
                Item(null, null, new List<SchemaItem> { Item("selected", "number", null, null) }, null),
                null);

            Assert.Contains("selected", ToolUsageNoteRule.Compose(schema), StringComparison.Ordinal);
        }

        [Fact]
        public void AToolThatTakesRangeAloneSaysOnlyThatItRefusesOutOfRange()
        {
            string note = Note(false, "indices", "range", "all");

            Assert.Contains("range は範囲外を拒否する。", note, StringComparison.Ordinal);
            Assert.DoesNotContain("重なり", note, StringComparison.Ordinal);
        }

        [Fact]
        public void AScreenSelectionThatTakesRunsSaysItPointsAtFacesByTheirNumberOverTheWholeModel()
        {
            ToolSchema schema = ScreenSelection(
                "view_set_selected_face_indices_pmd_view_connector",
                Item("ranges", null, null, Item(null, null, new List<SchemaItem>
                {
                    Item("start", "number", null, null),
                    Item("count", "number", null, null),
                }, null)));

            Assert.Contains(
                "indices・ranges はモデル全体で数えた面の通し番号で面を指す。",
                ToolUsageNoteRule.Compose(schema),
                StringComparison.Ordinal);
        }

        [Fact]
        public void AScreenSelectionWithoutRunsSaysNothingAboutFaceNumbers()
        {
            ToolSchema schema = ScreenSelection("view_set_selected_bone_indices_pmd_view_connector");

            Assert.DoesNotContain("通し番号", ToolUsageNoteRule.Compose(schema), StringComparison.Ordinal);
        }

        private static ToolSchema ScreenSelection(string tool, params SchemaItem[] more)
        {
            List<SchemaItem> inputs = new List<SchemaItem>
            {
                Item("indices", null, null, Item(null, "number", null, null)),
            };
            inputs.AddRange(more);

            return new ToolSchema(
                tool,
                new[] { new SchemaBranch("only", null, null, inputs, new SchemaChoice[0]) },
                Item(null, null, new List<SchemaItem> { Item("selected", "number", null, null) }, null),
                null);
        }

        [Fact]
        public void AnItemThatSaysWhatNullMeansCarriesItToTheNote()
        {
            SchemaItem material = new SchemaItem(
                null, null, null, "material", null, false, null, false, null, true, null, false,
                null, false, nullMeaning: "全材質を指す");
            ToolSchema schema = new ToolSchema(
                "model_update_morph_offsets",
                new[]
                {
                    new SchemaBranch(
                        "only", null, null, new[] { material }, new SchemaChoice[0]),
                },
                Item(null, "boolean", null, null),
                null);

            Assert.Contains(
                "material に null を渡すと全材質を指す。",
                ToolUsageNoteRule.Compose(schema),
                StringComparison.Ordinal);
        }

        private static string Note(bool listing, params string[] inputs)
        {
            return ToolUsageNoteRule.Compose(Schema(listing, inputs));
        }

        private static ToolSchema Schema(bool listing, string[] inputs)
        {
            List<SchemaItem> taken = new List<SchemaItem>();
            foreach (string name in inputs)
            {
                taken.Add(Item(name, "number", null, null));
            }

            return new ToolSchema(
                "model_list_vertices",
                new[] { new SchemaBranch("only", null, null, taken, new SchemaChoice[0]) },
                listing ? Listed() : Item(null, "boolean", null, null),
                null);
        }

        private static ToolSchema Reading(string[] inputs, params string[] returned)
        {
            List<SchemaItem> taken = new List<SchemaItem>();
            foreach (string name in inputs)
            {
                taken.Add(Item(name, "number", null, null));
            }

            List<SchemaItem> members = new List<SchemaItem>();
            foreach (string name in returned)
            {
                members.Add(Item(name, "number", null, null));
            }

            return new ToolSchema(
                "model_list_vertices",
                new[] { new SchemaBranch("only", null, null, taken, new SchemaChoice[0]) },
                Item(
                    null,
                    null,
                    new List<SchemaItem>
                    {
                        Item("total", "number", null, null),
                        Item("items", null, null, Item(null, null, members, null)),
                    },
                    null),
                null);
        }

        private static ToolSchema TakingAModel(params string[] inputs)
        {
            List<SchemaItem> taken = new List<SchemaItem>();
            foreach (string name in inputs)
            {
                taken.Add(Item(name, "number", null, null));
            }

            taken.Add(new SchemaItem(
                null, null, null, "pmx", null, null, null, false, null, null, null, true, null));

            return new ToolSchema(
                "motion_init_vmd",
                new[] { new SchemaBranch("held", null, null, taken, new SchemaChoice[0]) },
                Item(null, "boolean", null, null),
                null);
        }

        private static ToolSchema Issuing()
        {
            return new ToolSchema(
                "model_material",
                new[]
                {
                    new SchemaBranch(
                        "plain",
                        null,
                        null,
                        new List<SchemaItem> { Item("count", "number", null, null) },
                        new SchemaChoice[0]),
                },
                Item(null, null, null, Item(null, "number", null, null)),
                null);
        }

        private static SchemaItem Listed()
        {
            return Item(
                null,
                null,
                new List<SchemaItem>
                {
                    Item("total", "number", null, null),
                    Item("items", null, null, Item(null, "number", null, null)),
                },
                null);
        }

        private static SchemaItem Item(
            string name, string shape, IList<SchemaItem> members, SchemaItem element)
        {
            return new SchemaItem(
                shape,
                members,
                element,
                name,
                ItemOrigin.HostInput,
                null,
                null,
                false,
                null,
                null,
                null,
                false,
                null);
        }
    }
}
