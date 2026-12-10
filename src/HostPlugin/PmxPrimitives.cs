using System;
using System.Drawing;
using PEPlugin.Pmx;
using PEPlugin.SDX;
using PXCPlugin;

namespace PmxEditorMcp
{
    /// <summary>
    /// PMXのプリミティブ作成。自分のプリミティブ作成を持たないPMXには、Cプラグイン用の
    /// プリミティブ作成を、そのPMXへ足すものとして渡す。
    /// </summary>
    public static class PmxPrimitives
    {
        public const string BuilderType = "PXCPlugin.IPXCPrimitiveBuilder";

        private const string RowKey = "PEPlugin.Pmx.IPXPmx.Primitive()";

        /// <summary>UIスレッドで呼ぶ。</summary>
        public static IPXCPrimitiveBuilder Builder(IPXCPluginConnector connector)
        {
            PXCBridge.PrimitiveBuilderInitialize(connector);

            return PXCBridge.PrimitiveBuilder;
        }

        /// <summary>
        /// 辿った先が無かった段の代わり。プリミティブ作成の段でなければ null。
        /// <paramref name="builder"/> は、その段のときだけ呼ぶ。
        /// </summary>
        public static object Missing(string rowKey, object owner, Func<object> builder)
        {
            IPXPmx pmx = owner as IPXPmx;
            if (rowKey != RowKey || pmx == null)
            {
                return null;
            }

            IPXCPrimitiveBuilder found = builder() as IPXCPrimitiveBuilder;

            return found == null ? null : new Bound(pmx, found);
        }

        private sealed class Bound : IPXPrimitiveBuilder
        {
            private readonly IPXPmx _pmx;

            private readonly IPXCPrimitiveBuilder _builder;

            public Bound(IPXPmx pmx, IPXCPrimitiveBuilder builder)
            {
                _pmx = pmx;
                _builder = builder;
            }

            public void AddPlane(int material, V3 pos, float width, float height, int uc, int vc, int dir, bool uv, IPXBone bone)
            {
                _builder.AddPlane(_pmx, material, pos, width, height, uc, vc, dir, uv, bone);
            }

            public void AddBox(int material, V3 pos, float width, float height, float depth, IPXBone bone)
            {
                _builder.AddBox(_pmx, material, pos, width, height, depth, bone);
            }

            public void AddSphere(int material, V3 pos, float r, int slices, int stacks, IPXBone bone)
            {
                _builder.AddSphere(_pmx, material, pos, r, slices, stacks, bone);
            }

            public void AddCylinder(int material, V3 pos, float r1, float r2, float length, int slices, int stacks, IPXBone bone)
            {
                _builder.AddCylinder(_pmx, material, pos, r1, r2, length, slices, stacks, bone);
            }

            public void AddTorus(int material, V3 pos, float r1, float r2, int sides, int rings, IPXBone bone)
            {
                _builder.AddTorus(_pmx, material, pos, r1, r2, sides, rings, bone);
            }

            public void AddText(int material, V3 pos, Font font, string text, float d, float ex, IPXBone bone)
            {
                _builder.AddText(_pmx, material, pos, font, text, d, ex, bone);
            }
        }
    }
}
