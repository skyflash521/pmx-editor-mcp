using System;
using System.Linq;
using System.Text.Json;
using Json.Schema;
using Xunit;

namespace PmxEditorMcp.Bridge.Tests
{
    public sealed class FaceNumberRunsInputTests
    {
        private const string Run = "{\"start\":0,\"count\":1}";

        [Theory]
        [InlineData("model_list_faces", "{\"modelRanges\":[" + Run + "]}")]
        [InlineData("model_update_faces", "{\"modelRanges\":[" + Run + "],\"values\":[{\"vertex1\":0}]}")]
        [InlineData("model_remove_faces", "{\"modelRanges\":[" + Run + "]}")]
        [InlineData("model_clone_face", "{\"modelRanges\":[" + Run + "]}")]
        [InlineData("model_delete_elements", "{\"kind\":\"face\",\"modelRanges\":[" + Run + "]}")]
        [InlineData("model_edit_faces", "{\"operation\":\"flip\",\"modelRanges\":[" + Run + "]}")]
        [InlineData(
            "model_insert_elements", "{\"kind\":\"face\",\"operation\":\"clone\",\"modelRanges\":[" + Run + "]}")]
        [InlineData("model_reorder_elements", "{\"kind\":\"face\",\"move\":\"top\",\"modelRanges\":[" + Run + "]}")]
        [InlineData("model_edit_materials", "{\"operation\":\"extractFaces\",\"faceModelRanges\":[" + Run + "]}")]
        [InlineData(
            "model_edit_materials", "{\"operation\":\"extractFacesWithVertices\",\"faceModelIndices\":[0]}")]
        [InlineData("view_set_selected_face_indices_pmd_view_connector", "{\"ranges\":[" + Run + "]}")]
        [InlineData("view_set_selected_face_indices_c_plugin_connector", "{\"ranges\":[" + Run + "]}")]
        [InlineData("view_set_selected_face_indices_pmd_view_connector", "{\"indices\":[]}")]
        public void RunsOfFaceNumbersPassTheSchemaWhereTheHostTakesThem(string tool, string input)
        {
            Assert.True(Takes(tool, input));
        }

        [Theory]
        [InlineData("model_list_faces", "{\"modelRanges\":[" + Run + "],\"parentIndices\":[0]}")]
        [InlineData("model_list_faces", "{\"modelRanges\":[" + Run + "],\"modelIndices\":[0]}")]
        [InlineData("model_delete_elements", "{\"kind\":\"bone\",\"modelRanges\":[" + Run + "]}")]
        [InlineData("model_delete_elements", "{\"kind\":\"bone\",\"modelIndices\":[0]}")]
        [InlineData(
            "model_insert_elements", "{\"kind\":\"bone\",\"operation\":\"clone\",\"modelRanges\":[" + Run + "]}")]
        [InlineData(
            "model_insert_elements", "{\"kind\":\"face\",\"operation\":\"new\",\"modelRanges\":[" + Run + "]}")]
        [InlineData("model_reorder_elements", "{\"kind\":\"bone\",\"move\":\"top\",\"modelRanges\":[" + Run + "]}")]
        [InlineData("model_edit_materials", "{\"operation\":\"merge\",\"faceModelRanges\":[" + Run + "]}")]
        [InlineData("model_edit_materials", "{\"operation\":\"merge\",\"faceModelIndices\":[0]}")]
        [InlineData(
            "view_set_selected_face_indices_pmd_view_connector",
            "{\"indices\":[0],\"ranges\":[" + Run + "]}")]
        [InlineData("view_set_selected_face_indices_pmd_view_connector", "{}")]
        public void RunsOfFaceNumbersFailTheSchemaWhereTheHostRefusesThem(string tool, string input)
        {
            Assert.False(Takes(tool, input));
        }

        private static bool Takes(string tool, string input)
        {
            JsonSchema schema = JsonSchema.FromText(
                GeneratedToolDefinitions.Create()
                    .Single(d => string.Equals(d.Name, tool, StringComparison.Ordinal))
                    .InputSchema);
            using (JsonDocument document = JsonDocument.Parse(input))
            {
                return schema.Evaluate(document.RootElement).IsValid;
            }
        }
    }
}
