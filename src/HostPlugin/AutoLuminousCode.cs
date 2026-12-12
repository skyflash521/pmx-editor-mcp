using System;
using PEPlugin.Pmx;

namespace PmxEditorMcp
{
    /// <summary>
    /// AutoLuminous の頂点発光が追加UV1の X と Y に書く印。
    /// </summary>
    public static class AutoLuminousCode
    {
        public static bool IsLuminous(IPXVertex vertex)
        {
            if (vertex == null)
            {
                throw new ArgumentNullException(nameof(vertex));
            }

            double x = vertex.UVA1.X;
            double y = vertex.UVA1.Y;

            return 0.199 < x && x < 0.201 && 0.699 < y && y < 0.701;
        }
    }
}
