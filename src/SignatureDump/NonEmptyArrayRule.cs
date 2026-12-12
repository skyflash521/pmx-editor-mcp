using System;
using System.Collections.ObjectModel;
using System.Linq;

namespace PmxEditorMcp.SignatureDump
{
    public static class NonEmptyArrayRule
    {
        /// <summary>空にできない並びの名前。</summary>
        private static readonly ReadOnlyCollection<string> Names = Array.AsReadOnly(new[]
        {
            "assignments",
            "faceIndices",
            "faceModelIndices",
            "faceModelRanges",
            "handles",
            "indices",
            "kinds",
            "modelIndices",
            "modelRanges",
            "nameContains",
            "parentHandles",
            "parentIndices",
            "ramp",
            "ranges",
            "refIndices",
            "surfaceMaterialIndices",
            "targets",
        });

        public static bool NonEmptyName(string name)
        {
            return name != null && Names.Contains(name, StringComparer.Ordinal);
        }

        /// <summary>その項目が空にできない並びか。並びでない項目は空にできるかを問われない。</summary>
        public static bool NonEmpty(SchemaItem item)
        {
            if (item == null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            return item.Element != null && !item.EmptyAllowed && NonEmptyName(item.Name);
        }
    }
}
