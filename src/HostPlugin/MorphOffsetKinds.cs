using System;
using System.Collections.Generic;
using System.Linq;
using PEPlugin.Pmx;

namespace PmxEditorMcp
{
    /// <summary>
    /// モーフの種類と、その種類のモーフが持てるオフセットの型の対応。エディタは反映のときに、
    /// モーフの種類が決める型としてオフセットを取り出し、型が合わないと null を辿って落ちる。
    /// </summary>
    public static class MorphOffsetKinds
    {
        public const string KindKey = "PEPlugin.Pmx.IPXMorph.Kind()";

        private sealed class Fit
        {
            public Fit(Func<object, bool> holds, string maker)
            {
                Holds = holds;
                Maker = maker;
            }

            public Func<object, bool> Holds { get; }

            public string Maker { get; }
        }

        private static readonly Fit Vertex = new Fit(o => o is IPXVertexMorphOffset, "model_vertex_morph_offset");

        private static readonly Fit Uv = new Fit(o => o is IPXUVMorphOffset, "model_uv_morph_offset");

        private static readonly Fit Bone = new Fit(o => o is IPXBoneMorphOffset, "model_bone_morph_offset");

        private static readonly Fit Material = new Fit(o => o is IPXMaterialMorphOffset, "model_material_morph_offset");

        private static readonly Fit Group = new Fit(o => o is IPXGroupMorphOffset, "model_group_morph_offset");

        private static readonly Fit Impulse = new Fit(o => o is IPXImpulseMorphOffset, "model_impulse_morph_offset");

        private static readonly IList<Fit> All = new[] { Vertex, Uv, Bone, Material, Group, Impulse };

        private static Fit Of(MorphKind kind)
        {
            switch (kind)
            {
                case MorphKind.Vertex:
                    return Vertex;

                case MorphKind.UV:
                case MorphKind.UVA1:
                case MorphKind.UVA2:
                case MorphKind.UVA3:
                case MorphKind.UVA4:
                    return Uv;

                case MorphKind.Bone:
                    return Bone;

                case MorphKind.Material:
                    return Material;

                case MorphKind.Group:
                case MorphKind.Flip:
                    return Group;

                case MorphKind.Impulse:
                    return Impulse;

                default:
                    return null;
            }
        }

        private static string Made(object offset)
        {
            Fit made = All.FirstOrDefault(f => f.Holds(offset));

            return made == null ? "どの種類のモーフにも合わないオフセット" : made.Maker + " で作るオフセット";
        }

        public static bool TryAdd(object owner, IEnumerable<object> offsets, out string message)
        {
            message = null;
            IPXMorph morph = owner as IPXMorph;
            Fit fit = morph == null ? null : Of(morph.Kind);
            if (fit == null)
            {
                return true;
            }

            object stray = offsets.FirstOrDefault(o => !fit.Holds(o));
            if (stray == null)
            {
                return true;
            }

            message = "種類が " + morph.Kind + " のモーフへ足せるのは " + fit.Maker
                + " で作るオフセットだけで、渡したのは " + Made(stray) + "である。";

            return false;
        }

        public static bool TryWrite(string rowKey, object item, object value, out string message)
        {
            message = null;
            IPXMorph morph = item as IPXMorph;
            if (morph == null
                || !(value is MorphKind)
                || !string.Equals(rowKey, KindKey, StringComparison.Ordinal))
            {
                return true;
            }

            MorphKind kind = (MorphKind)value;
            Fit fit = Of(kind);
            object stray = fit == null
                ? null
                : morph.Offsets.FirstOrDefault(o => !fit.Holds(o));
            if (stray == null)
            {
                return true;
            }

            message = "オフセットを持つモーフ「" + morph.Name + "」の種類を " + kind
                + " へ変えられない。持っているのは " + Made(stray) + "で、" + kind + " のモーフが持てるのは "
                + fit.Maker + " で作るオフセットだけである。先に model_remove_morph_offsets でオフセットを外す。";

            return false;
        }
    }
}
