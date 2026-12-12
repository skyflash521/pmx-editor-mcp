using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PEPlugin;
using PEPlugin.Pmx;
using PEPlugin.SDX;

namespace PmxEditorMcp
{
    public static class ModelEditAutoLuminous
    {
        public const string ToolName = "model_edit_auto_luminous";

        public const string Apply = "apply";

        public const string Clear = "clear";

        public const string ColorTypeName = "colorType";

        public const string TextureModeName = "textureMode";

        public const string TextureSubtractName = "textureSubtract";

        public const string PopupName = "popup";

        public const string QName = "q";

        public const string RedName = "red";

        public const string GreenName = "green";

        public const string BlueName = "blue";

        public const string PowerName = "power";

        public const string IntervalName = "interval";

        public const string PhaseName = "phase";

        public const string RectBlinkName = "rectBlink";

        public const string MorphNameName = "morphName";

        public const string MorphRedName = "morphRed";

        public const string MorphGreenName = "morphGreen";

        public const string MorphBlueName = "morphBlue";

        public const string MorphPowerName = "morphPower";

        public const string OverwriteMorphName = "overwriteMorph";

        public const string ChangedName = "changed";

        public const string MorphIndexName = "morphIndex";

        public const string MorphOffsetsName = "morphOffsets";

        private const float MarkX = 0.2f;

        private const float MarkY = 0.7f;

        private const int LeastUvaCount = 3;

        private const int OtherPanel = 4;

        private static readonly string[] Operations = { Apply, Clear };

        private static readonly string[] ColorTypes = { "rgb", "hsv" };

        private static readonly string[] TextureModes = { "multiply", "ignore", "highlight" };

        private static readonly string[] Settings =
        {
            TextureSubtractName, PopupName, RedName, GreenName, BlueName, PowerName, IntervalName, PhaseName,
        };

        private static readonly string[] MorphComponents =
        {
            MorphRedName, MorphGreenName, MorphBlueName, MorphPowerName,
        };

        private static readonly string[] ApplyOnly = new[] { ColorTypeName, TextureModeName, QName }
            .Concat(Settings)
            .Concat(new[] { RectBlinkName, MorphNameName })
            .Concat(MorphComponents)
            .Concat(new[] { OverwriteMorphName })
            .ToArray();

        /// <summary><paramref name="builder"/> は新しい要素を作る相手を返す。</summary>
        public static void AddTo(McpMethodTable methods, ComposedEdit edit, Func<object> builder)
        {
            if (methods == null)
            {
                throw new ArgumentNullException(nameof(methods));
            }

            if (edit == null)
            {
                throw new ArgumentNullException(nameof(edit));
            }

            if (builder == null)
            {
                throw new ArgumentNullException(nameof(builder));
            }

            List<string> known = new List<string>(ModelFindVertexBounds.VertexPointing)
            {
                ComposedOperation.OperationName,
                ModelFindVertexBounds.MaterialIndicesName,
            };
            known.AddRange(ApplyOnly);
            methods.Add(
                ToolName,
                edit.Method(known, (context, pmx) => Run(context, (IPXPmx)pmx, (IPXPmxBuilder)builder())));
        }

        private static ComposedEditResult Run(McpMethodContext context, IPXPmx model, IPXPmxBuilder builder)
        {
            string operation;
            string code;
            string message;
            if (!ComposedOperation.TryTake(context, Operations, out operation, out code, out message))
            {
                return ComposedEditResult.Refuse(code, message);
            }

            if (string.Equals(operation, Clear, StringComparison.Ordinal))
            {
                string extra = ApplyOnly.FirstOrDefault(context.Params.ContainsKey);
                if (extra != null)
                {
                    return ComposedEditResult.Refuse(
                        ToolEnvelope.InvalidArgument, extra + " を渡せるのは " + Apply + " のときだけである。");
                }
            }

            IEnumerable<int> chosen;
            if (!ModelFindVertexBounds.TryChosen(context, model, out chosen, out code, out message))
            {
                return ComposedEditResult.Refuse(code, message);
            }

            int[] pointed = new SortedSet<int>(chosen).ToArray();
            if (string.Equals(operation, Clear, StringComparison.Ordinal))
            {
                return RunClear(model, pointed);
            }

            if (pointed.Length == 0)
            {
                return ComposedEditResult.Refuse(ToolEnvelope.NotApplicable, "指した頂点が無い。");
            }

            Setting setting;
            if (!TrySetting(context, out setting, out message))
            {
                return ComposedEditResult.Refuse(ToolEnvelope.InvalidArgument, message);
            }

            IDictionary<int, IPXMaterial> sources;
            if (!TrySources(context, model, out sources, out code, out message))
            {
                return ComposedEditResult.Refuse(code, message);
            }

            List<Written> written = new List<Written>();
            foreach (int at in pointed)
            {
                IPXMaterial source;
                sources.TryGetValue(at, out source);
                Written one;
                if (!TryCompute(setting, model.Vertex[at], at, source, out one, out message))
                {
                    return ComposedEditResult.Refuse(ToolEnvelope.InvalidArgument, message);
                }

                written.Add(one);
            }

            foreach (Written one in written)
            {
                one.Vertex.UVA1 = one.Uva1;
                one.Vertex.UVA2 = one.Uva2;
                one.Vertex.UVA3 = one.Uva3;
            }

            if (model.Header.UVACount < LeastUvaCount)
            {
                model.Header.UVACount = LeastUvaCount;
            }

            Dictionary<string, object> value = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                { ChangedName, written.Count },
            };
            if (setting.MorphName != null)
            {
                value.Add(MorphIndexName, Morph(model, builder, setting, written));
                value.Add(MorphOffsetsName, written.Count);
            }

            return ComposedEditResult.Complete(value);
        }

        private static ComposedEditResult RunClear(IPXPmx model, IList<int> pointed)
        {
            int changed = 0;
            foreach (int at in pointed)
            {
                IPXVertex vertex = model.Vertex[at];
                if (!AutoLuminousCode.IsLuminous(vertex))
                {
                    continue;
                }

                vertex.UVA1 = new V4(0f, 0f, 0f, 0f);
                vertex.UVA2 = new V4(0f, 0f, 0f, 0f);
                vertex.UVA3 = new V4(0f, 0f, 0f, 0f);
                changed++;
            }

            Dictionary<string, object> value = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                { ChangedName, changed },
            };

            return changed == 0
                ? ComposedEditResult.CompleteUntouched(value)
                : ComposedEditResult.CompleteRewriting(value, new[] { ElementKinds.Vertex });
        }

        private static bool TrySetting(McpMethodContext context, out Setting setting, out string message)
        {
            setting = new Setting();
            int colorType;
            int textureMode;
            bool rect;
            bool overwrite;
            if (!TryChoice(context, ColorTypeName, ColorTypes, out colorType, out message)
                || !TryChoice(context, TextureModeName, TextureModes, out textureMode, out message)
                || !TryFlag(context, RectBlinkName, false, out rect, out message)
                || !TryFlag(context, OverwriteMorphName, true, out overwrite, out message))
            {
                return false;
            }

            setting.Flag = textureMode + colorType * 10;
            setting.RectBlink = rect;
            setting.Overwrite = overwrite;
            foreach (string name in new[] { QName }.Concat(Settings))
            {
                FormulaCalculator formula;
                if (!TryFormula(context, name, out formula, out message))
                {
                    return false;
                }

                setting.Formulas[name] = formula;
            }

            object given;
            if (context.Params.TryGetValue(MorphNameName, out given))
            {
                setting.MorphName = given as string;
                if (string.IsNullOrEmpty(setting.MorphName))
                {
                    message = MorphNameName + " は空でない文字でなければならない。";

                    return false;
                }
            }
            else
            {
                string orphan = MorphComponents.Concat(new[] { OverwriteMorphName })
                    .FirstOrDefault(context.Params.ContainsKey);
                if (orphan != null)
                {
                    message = orphan + " を渡せるのは " + MorphNameName + " を渡したときだけである。";

                    return false;
                }
            }

            foreach (string name in MorphComponents.Where(context.Params.ContainsKey))
            {
                FormulaCalculator formula;
                if (!TryFormula(context, name, out formula, out message))
                {
                    return false;
                }

                setting.Formulas[name] = formula;
            }

            message = null;

            return true;
        }

        private static bool TryChoice(
            McpMethodContext context, string name, IList<string> choices, out int chosen, out string message)
        {
            chosen = 0;
            message = null;
            object given;
            if (!context.Params.TryGetValue(name, out given))
            {
                return true;
            }

            chosen = choices.IndexOf(given as string);
            if (chosen >= 0)
            {
                return true;
            }

            message = name + " は次のどれかでなければならない: " + string.Join("・", choices.ToArray());

            return false;
        }

        private static bool TryFlag(
            McpMethodContext context, string name, bool fallback, out bool flag, out string message)
        {
            flag = fallback;
            message = null;
            object given;
            if (!context.Params.TryGetValue(name, out given))
            {
                return true;
            }

            if (!(given is bool))
            {
                message = name + " は真か偽でなければならない。";

                return false;
            }

            flag = (bool)given;

            return true;
        }

        private static bool TryFormula(
            McpMethodContext context, string name, out FormulaCalculator formula, out string message)
        {
            object given;
            string text = context.Params.TryGetValue(name, out given) ? given as string : "0";
            if (text == null)
            {
                formula = null;
                message = name + " は数式の文字でなければならない。";

                return false;
            }

            string failed;
            if (!FormulaCalculator.TryRead(text, out formula, out failed))
            {
                message = name + " の数式を読めない: " + failed;

                return false;
            }

            message = null;

            return true;
        }

        private static bool TrySources(
            McpMethodContext context,
            IPXPmx model,
            out IDictionary<int, IPXMaterial> sources,
            out string code,
            out string message)
        {
            sources = new Dictionary<int, IPXMaterial>();
            code = null;
            message = null;
            object given;
            if (!context.Params.TryGetValue(ModelFindVertexBounds.MaterialIndicesName, out given))
            {
                return true;
            }

            List<int> materials;
            if (!PositionInput.TryMany(
                    given,
                    ModelFindVertexBounds.MaterialIndicesName,
                    ModelFindVertexBounds.MaterialIndicesName + " は材質の位置の並びでなければならない。",
                    model.Material.Count,
                    true,
                    out materials,
                    out code,
                    out message))
            {
                return false;
            }

            foreach (int material in new SortedSet<int>(materials))
            {
                foreach (int at in ModelFindMaterialVertices.Used(model, new[] { material }))
                {
                    sources[at] = model.Material[material];
                }
            }

            return true;
        }

        private static bool TryCompute(
            Setting setting, IPXVertex vertex, int at, IPXMaterial source, out Written written, out string message)
        {
            written = null;
            Dictionary<string, double> variables = Variables(vertex, source);
            double q;
            if (!TryEvaluate(setting, QName, variables, at, out q, out message))
            {
                return false;
            }

            variables.Add("Q", q);
            Dictionary<string, double> values = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (string name in Settings)
            {
                double one;
                if (!TryEvaluate(setting, name, variables, at, out one, out message))
                {
                    return false;
                }

                values[name] = one;
            }

            double interval = Math.Abs(values[IntervalName]);
            values[IntervalName] = setting.RectBlink ? -interval : interval;
            foreach (string name in Settings)
            {
                if (!IsSingle(values[name]))
                {
                    message = NotSingle(name, at);

                    return false;
                }
            }

            float[] offset = new float[4];
            string[] bases = { RedName, GreenName, BlueName, PowerName };
            for (int component = 0; component < 4; component++)
            {
                string name = MorphComponents[component];
                if (!setting.Formulas.ContainsKey(name))
                {
                    continue;
                }

                double before = values[bases[component]];
                variables["BASE"] = before;
                double after;
                if (!TryEvaluate(setting, name, variables, at, out after, out message))
                {
                    return false;
                }

                variables.Remove("BASE");
                double change = after - before;
                if (!IsSingle(change))
                {
                    message = NotSingle(name, at);

                    return false;
                }

                offset[component] = (float)change;
            }

            written = new Written
            {
                Vertex = vertex,
                Uva1 = new V4(MarkX, MarkY, (float)values[IntervalName], setting.Flag),
                Uva2 = new V4(
                    (float)values[RedName], (float)values[GreenName], (float)values[BlueName], (float)values[PowerName]),
                Uva3 = new V4((float)values[TextureSubtractName], (float)values[PhaseName], (float)values[PopupName], 0f),
                Offset = new V4(offset[0], offset[1], offset[2], offset[3]),
            };

            return true;
        }

        private static Dictionary<string, double> Variables(IPXVertex vertex, IPXMaterial source)
        {
            Dictionary<string, double> variables = new Dictionary<string, double>(StringComparer.Ordinal)
            {
                { "DR", source == null ? 0f : source.Diffuse.X },
                { "DG", source == null ? 0f : source.Diffuse.Y },
                { "DB", source == null ? 0f : source.Diffuse.Z },
                { "DA", source == null ? 1f : source.Diffuse.W },
                { "SR", source == null ? 0f : source.Specular.X },
                { "SG", source == null ? 0f : source.Specular.Y },
                { "SB", source == null ? 0f : source.Specular.Z },
                { "SP", source == null ? 0f : source.Power },
                { "AR", source == null ? 0f : source.Ambient.X },
                { "AG", source == null ? 0f : source.Ambient.Y },
                { "AB", source == null ? 0f : source.Ambient.Z },
                { "X", vertex.Position.X },
                { "Y", vertex.Position.Y },
                { "Z", vertex.Position.Z },
                { "NX", vertex.Normal.X },
                { "NY", vertex.Normal.Y },
                { "NZ", vertex.Normal.Z },
                { "U", vertex.UV.X },
                { "V", vertex.UV.Y },
            };

            return variables;
        }

        private static bool TryEvaluate(
            Setting setting,
            string name,
            IDictionary<string, double> variables,
            int at,
            out double value,
            out string message)
        {
            string failed;
            if (setting.Formulas[name].TryEvaluate(variables, out value, out failed))
            {
                message = null;

                return true;
            }

            message = name + " を頂点 " + at.ToString(CultureInfo.InvariantCulture) + " で計算できない: " + failed;

            return false;
        }

        private static bool IsSingle(double value)
        {
            float single = (float)value;

            return !float.IsNaN(single) && !float.IsInfinity(single);
        }

        private static string NotSingle(string name, int at)
        {
            return name + " の頂点 " + at.ToString(CultureInfo.InvariantCulture)
                + " での値が、単精度で表せる有限の数にならない。";
        }

        private static int Morph(IPXPmx model, IPXPmxBuilder builder, Setting setting, IList<Written> written)
        {
            IPXMorph morph = setting.Overwrite
                ? model.Morph.FirstOrDefault(held => string.Equals(held.Name, setting.MorphName, StringComparison.Ordinal))
                : null;
            if (morph == null)
            {
                morph = builder.Morph();
                morph.Name = setting.MorphName;
                morph.Panel = OtherPanel;
                model.Morph.Add(morph);
                model.ExpressionNode.Items.Add(builder.MorphNodeItem(morph));
            }

            morph.Kind = MorphKind.UVA2;
            morph.Offsets.Clear();
            foreach (Written one in written)
            {
                morph.Offsets.Add(builder.UVMorphOffset(one.Vertex, one.Offset));
            }

            return model.Morph.IndexOf(morph);
        }

        private sealed class Setting
        {
            public int Flag { get; set; }

            public bool RectBlink { get; set; }

            public bool Overwrite { get; set; }

            public string MorphName { get; set; }

            public IDictionary<string, FormulaCalculator> Formulas { get; } =
                new Dictionary<string, FormulaCalculator>(StringComparer.Ordinal);
        }

        private sealed class Written
        {
            public IPXVertex Vertex { get; set; }

            public V4 Uva1 { get; set; }

            public V4 Uva2 { get; set; }

            public V4 Uva3 { get; set; }

            public V4 Offset { get; set; }
        }
    }
}
