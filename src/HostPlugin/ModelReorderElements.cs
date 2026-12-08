using System;
using System.Collections.Generic;
using System.Linq;

namespace PmxEditorMcp
{
    /// <summary>指した要素を、1つ上・1つ下・先頭・末尾・指した位置へ動かすツール。</summary>
    public static class ModelReorderElements
    {
        public const string ToolName = "model_reorder_elements";

        public const string MoveName = "move";

        public const string ToIndexName = "toIndex";

        public const string Up = "up";

        public const string Down = "down";

        public const string Top = "top";

        public const string Bottom = "bottom";

        public const string To = "to";

        public const string RangesName = "ranges";

        public const string GivenOrderName = "givenOrder";

        /// <summary>受け取れる動かし方。スキーマが並べる順。</summary>
        public static IList<string> Moves
        {
            get { return new[] { Up, Down, Top, Bottom, To }; }
        }

        public static void AddTo(McpMethodTable methods, ComposedEdit edit)
        {
            if (methods == null)
            {
                throw new ArgumentNullException(nameof(methods));
            }

            if (edit == null)
            {
                throw new ArgumentNullException(nameof(edit));
            }

            List<string> known = new List<string>(ElementScope.Names)
            {
                TargetNames.Element.Indices,
                TargetNames.Element.Range,
                TargetNames.Element.Ranges,
                TargetNames.Element.All,
                TargetNames.Element.Selected,
                TargetNames.Element.Numbered,
                TargetNames.Element.NumberedRanges,
                MoveName,
                ToIndexName,
                GivenOrderName,
            };
            methods.Add(ToolName, edit.Method(known, Run));
        }

        private static ComposedEditResult Run(McpMethodContext context, object pmx)
        {
            ElementKind kind;
            IList<object> owners;
            string code;
            string message;
            string move;
            int? to;
            bool listed;
            if (!ElementScope.TryTake(context, pmx, out kind, out owners, out code, out message)
                || !TryMove(context, out move, out to, out code, out message)
                || !TryGivenOrder(context, move, out listed, out code, out message))
            {
                return ComposedEditResult.Refuse(code, message);
            }

            List<IList<int>> picks = new List<IList<int>>();
            List<IList<int>> lands = new List<IList<int>>();
            List<object> moved = new List<object>();
            List<int> movedNumbers = new List<int>();
            bool numbered = TargetInput.Numbers(context.Params, TargetNames.Element);
            int before = 0;
            IList<IList<int>> pointed;
            if (!ElementScope.TryPositions(
                context, pmx, kind, owners, out pointed, out code, out message, listed))
            {
                return ComposedEditResult.Refuse(code, message);
            }

            for (int each = 0; each < owners.Count; each++)
            {
                object owner = owners[each];
                IList<int> chosen = pointed[each];

                int length = kind.Count(owner);
                if (chosen.Count != 0
                    && to.HasValue
                    && !PositionInput.TryWithin(to.Value, length, ToIndexName, out code, out message))
                {
                    return ComposedEditResult.Refuse(code, message);
                }

                IList<int> landed = Landed(move, to, chosen, length);
                picks.Add(chosen);
                lands.Add(landed);
                if (numbered)
                {
                    movedNumbers.AddRange(landed.Select(at => at + before));
                }
                else
                {
                    moved.AddRange(PositionRuns.Joined(landed));
                }

                before += length;
            }

            if (numbered)
            {
                moved.AddRange(PositionRuns.Joined(movedNumbers));
            }

            Dictionary<string, object> answer =
                new Dictionary<string, object>(StringComparer.Ordinal)
            {
                { RangesName, moved.ToArray() },
            };
            if (!ResponseSize.Fits(answer, context.BudgetChars))
            {
                return ComposedEditResult.Refuse(
                    ToolEnvelope.ResponseTooLarge,
                    "動いた後の位置が値の枠に収まらないので、何も動かさなかった。"
                        + "動かす要素を分けて呼ぶ。");
            }

            for (int each = 0; each < owners.Count; each++)
            {
                kind.Replace(
                    owners[each], Ordered(kind.Items(owners[each]), picks[each], lands[each]));
            }

            return ComposedEditResult.Complete(answer);
        }

        private static IList<int> Landed(string move, int? to, IList<int> chosen, int count)
        {
            switch (move)
            {
                case Up:
                    return Lifted(chosen);

                case Down:
                    return Lowered(chosen, count);

                case Top:
                    return Packed(0, chosen.Count);

                case Bottom:
                    return Packed(count - chosen.Count, chosen.Count);

                default:
                    return Packed(Math.Min(to.Value, count - chosen.Count), chosen.Count);
            }
        }

        private static IList<int> Lifted(IList<int> chosen)
        {
            List<int> landed = new List<int>();
            int floor = 0;
            foreach (int at in chosen)
            {
                int put = Math.Max(at - 1, floor);
                landed.Add(put);
                floor = put + 1;
            }

            return landed;
        }

        private static IList<int> Lowered(IList<int> chosen, int count)
        {
            int[] landed = new int[chosen.Count];
            int ceiling = count - 1;
            for (int at = chosen.Count - 1; at >= 0; at--)
            {
                int put = Math.Min(chosen[at] + 1, ceiling);
                landed[at] = put;
                ceiling = put - 1;
            }

            return landed;
        }

        private static IList<int> Packed(int from, int taken)
        {
            return Enumerable.Range(Math.Max(from, 0), taken).ToList();
        }

        /// <summary>動かした後の並び。指した要素を行き先へ置き、残りを元の順で埋める。</summary>
        private static IList<object> Ordered(
            IList<object> items, IList<int> chosen, IList<int> landed)
        {
            object[] written = new object[items.Count];
            bool[] filled = new bool[items.Count];
            for (int at = 0; at < chosen.Count; at++)
            {
                written[landed[at]] = items[chosen[at]];
                filled[landed[at]] = true;
            }

            HashSet<int> moved = new HashSet<int>(chosen);
            Queue<object> rest = new Queue<object>(
                items.Where((item, at) => !moved.Contains(at)));
            for (int at = 0; at < written.Length; at++)
            {
                if (!filled[at])
                {
                    written[at] = rest.Dequeue();
                }
            }

            return written;
        }

        private static bool TryGivenOrder(
            McpMethodContext context, string move, out bool listed, out string code, out string message)
        {
            listed = false;
            code = ToolEnvelope.InvalidArgument;
            object given;
            if (!context.Params.TryGetValue(GivenOrderName, out given))
            {
                code = null;
                message = null;

                return true;
            }

            if (!(given is bool))
            {
                message = GivenOrderName + " は真偽でなければならない。";

                return false;
            }

            listed = (bool)given;
            if (listed && (string.Equals(move, Up, StringComparison.Ordinal)
                || string.Equals(move, Down, StringComparison.Ordinal)))
            {
                message = GivenOrderName + " を真にできるのは " + MoveName + " が "
                    + Top + "・" + Bottom + "・" + To + " のときだけである。";

                return false;
            }

            string unordered = new[]
            {
                TargetNames.Element.Range, TargetNames.Element.All, TargetNames.Element.Selected,
            }.FirstOrDefault(name => context.Params.ContainsKey(name));
            if (listed && unordered != null)
            {
                message = GivenOrderName + " を真にするときは " + unordered + " でなく "
                    + TargetNames.Element.Indices + "・" + TargetNames.Element.Ranges + "・"
                    + TargetNames.Element.Numbered + "・" + TargetNames.Element.NumberedRanges
                    + " のどれかで、置きたい順に並べて指す。";

                return false;
            }

            code = null;
            message = null;

            return true;
        }

        private static bool TryMove(
            McpMethodContext context, out string move, out int? to, out string code, out string message)
        {
            move = null;
            to = null;
            code = ToolEnvelope.InvalidArgument;
            object given;
            context.Params.TryGetValue(MoveName, out given);
            move = given as string;
            if (move == null || !Moves.Contains(move, StringComparer.Ordinal))
            {
                message = MoveName + " は次のどれかでなければならない: "
                    + string.Join("・", Moves.ToArray());

                return false;
            }

            object wanted;
            bool pointed = context.Params.TryGetValue(ToIndexName, out wanted);
            if (string.Equals(move, To, StringComparison.Ordinal))
            {
                int taken;
                if (!PositionInput.TryRead(
                    wanted,
                    ToIndexName + " は " + To + " のときに渡す整数である。",
                    out taken,
                    out code,
                    out message))
                {
                    return false;
                }

                to = taken;
            }
            else if (pointed)
            {
                message = ToIndexName + " を渡せるのは " + MoveName + " が " + To + " のときだけである。";

                return false;
            }

            code = null;
            message = null;

            return true;
        }
    }
}
