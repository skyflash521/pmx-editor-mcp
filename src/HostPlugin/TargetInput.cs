using System;
using System.Collections.Generic;
using System.Linq;

namespace PmxEditorMcp
{
    /// <summary>
    /// 要求が持ってきた項目から、要素の集合の指定を読み取る。読み取るだけで、範囲へ収まるかは
    /// <see cref="TargetSelection"/> が見る。
    /// </summary>
    public static class TargetInput
    {
        public const string StartName = "start";

        public const string CountName = "count";

        /// <summary>
        /// 選択の指定が1つも渡されていないことを確かめる。渡されていれば偽を返し、拒否の内容を渡す。
        /// <paramref name="wanted"/> は、その指定を渡せる操作の名前である。
        /// </summary>
        public static bool TryNoTarget(
            IDictionary<string, object> given,
            TargetNames names,
            IList<string> wanted,
            out string code,
            out string message)
        {
            if (given == null)
            {
                throw new ArgumentNullException(nameof(given));
            }

            if (names == null)
            {
                throw new ArgumentNullException(nameof(names));
            }

            code = null;
            message = null;
            string[] held =
            {
                names.Indices, names.Range, names.All, names.Selected, names.Numbered, names.Ranges, names.NumberedRanges,
            };
            foreach (string name in held.Where(n => n != null && given.ContainsKey(n)))
            {
                code = ToolEnvelope.InvalidArgument;
                message = name + " を渡せるのは "
                    + string.Join("・", wanted.ToArray()) + " のときだけである。";

                return false;
            }

            return true;
        }

        /// <summary>
        /// 1つの集合の指定を読む。<paramref name="handles"/> が偽なら、ハンドルの配列は読まない。
        /// 値の形が違えば偽で、拒否の内容を渡す。
        /// </summary>
        public static bool TryTake(
            IDictionary<string, object> parameters,
            TargetNames names,
            bool handles,
            out TargetRequest request,
            out string code,
            out string message)
        {
            if (parameters == null)
            {
                throw new ArgumentNullException(nameof(parameters));
            }

            if (names == null)
            {
                throw new ArgumentNullException(nameof(names));
            }

            request = null;
            IList<int> indices;
            IList<int> numbered;
            int? start;
            int? count;
            bool? all;
            bool? selected;
            IList<TargetRun> runs;
            IList<TargetRun> numberedRuns;
            IList<long> held = null;
            if (!TryIndices(parameters, names.Indices, out indices, out code, out message)
                || !TryIndices(parameters, names.Numbered, out numbered, out code, out message)
                || !TryRange(parameters, names, out start, out count, out code, out message)
                || !TryRanges(parameters, names.Ranges, out runs, out code, out message)
                || !TryRanges(parameters, names.NumberedRanges, out numberedRuns, out code, out message)
                || !TryAll(parameters, names, out all, out code, out message)
                || !TryFlag(parameters, names.Selected, out selected, out code, out message)
                || (handles && !TryHandles(parameters, names, out held, out code, out message)))
            {
                return false;
            }

            request = new TargetRequest(indices, start, count, all, held, selected, numbered, runs, numberedRuns);

            return true;
        }

        /// <summary>モデル全体で数えた通し番号で対象を指しているか。</summary>
        public static bool Numbers(IDictionary<string, object> parameters, TargetNames names)
        {
            if (parameters == null)
            {
                throw new ArgumentNullException(nameof(parameters));
            }

            if (names == null)
            {
                throw new ArgumentNullException(nameof(names));
            }

            return (names.Numbered != null && parameters.ContainsKey(names.Numbered))
                || (names.NumberedRanges != null && parameters.ContainsKey(names.NumberedRanges));
        }

        /// <summary>
        /// 受け取る名前だけが来ているかを見る。知らない名前が1つでもあれば偽で、拒否の内容を渡す。
        /// </summary>
        public static bool TryOnlyKnown(
            IDictionary<string, object> parameters,
            IList<string> known,
            out string code,
            out string message)
        {
            if (parameters == null)
            {
                throw new ArgumentNullException(nameof(parameters));
            }

            if (known == null)
            {
                throw new ArgumentNullException(nameof(known));
            }

            string unknown = parameters.Keys
                .Where(n => !known.Contains(n, StringComparer.Ordinal))
                .OrderBy(n => n, StringComparer.Ordinal)
                .FirstOrDefault();
            if (unknown != null)
            {
                code = ToolEnvelope.InvalidArgument;
                message = "知らない引数を渡している: " + unknown;

                return false;
            }

            code = null;
            message = null;

            return true;
        }

        /// <summary>
        /// その並びの中で、指した位置を解く。解けなければ偽で、拒否の内容を渡す。
        /// </summary>
        public static bool TryPositions(
            IDictionary<string, object> parameters,
            TargetNames names,
            int count,
            out IList<int> positions,
            out string code,
            out string message,
            ScreenPick selected = null,
            bool listed = false)
        {
            positions = null;
            TargetRequest request;
            if (!TryTake(parameters, names, false, out request, out code, out message))
            {
                return false;
            }

            TargetForm allowed = TargetForm.Indices | TargetForm.Range | TargetForm.All;
            if (selected != null)
            {
                allowed |= TargetForm.Selected;
            }

            ResolvedTargets resolved;
            if (!TargetSelection.TryResolve(
                request,
                allowed,
                count,
                id => false,
                out resolved,
                out code,
                out message,
                names,
                selected))
            {
                return false;
            }

            positions = listed
                ? resolved.Indices.ToList()
                : resolved.Indices.OrderBy(at => at).ToList();

            return true;
        }

        private static bool TryIndices(
            IDictionary<string, object> parameters,
            string name,
            out IList<int> indices,
            out string code,
            out string message)
        {
            code = null;
            message = null;
            indices = null;
            object value;
            if (name == null || !parameters.TryGetValue(name, out value))
            {
                return true;
            }

            object[] items = value as object[];
            if (items == null)
            {
                code = ToolEnvelope.InvalidArgument;
                message = name + " は位置の配列でなければならない。";

                return false;
            }

            List<int> taken = new List<int>();
            foreach (object item in items)
            {
                int number;
                if (!ValueInput.TryIndex(item, out number))
                {
                    code = ToolEnvelope.InvalidArgument;
                    message = name + " は整数の配列でなければならない。";

                    return false;
                }

                taken.Add(number);
            }

            indices = taken;

            return true;
        }

        private static bool TryRange(
            IDictionary<string, object> parameters,
            TargetNames names,
            out int? start,
            out int? count,
            out string code,
            out string message)
        {
            code = null;
            message = null;
            start = null;
            count = null;
            object value;
            if (!parameters.TryGetValue(names.Range, out value))
            {
                return true;
            }

            TargetRun run;
            if (!TryRun(value, out run))
            {
                code = ToolEnvelope.InvalidArgument;
                message = names.Range + " は " + Pair + "でなければならない。";

                return false;
            }

            start = run.Start;
            count = run.Count;

            return true;
        }

        private static bool TryRanges(
            IDictionary<string, object> parameters,
            string name,
            out IList<TargetRun> runs,
            out string code,
            out string message)
        {
            code = null;
            message = null;
            runs = null;
            object value;
            if (name == null || !parameters.TryGetValue(name, out value))
            {
                return true;
            }

            code = ToolEnvelope.InvalidArgument;
            message = name + " は " + Pair + "の配列でなければならない。";
            object[] items = value as object[];
            if (items == null)
            {
                return false;
            }

            List<TargetRun> taken = new List<TargetRun>();
            foreach (object item in items)
            {
                TargetRun run;
                if (!TryRun(item, out run))
                {
                    return false;
                }

                taken.Add(run);
            }

            code = null;
            message = null;
            runs = taken;

            return true;
        }

        private static bool TryRun(object value, out TargetRun run)
        {
            run = null;
            IDictionary<string, object> members = value as IDictionary<string, object>;
            object given;
            int start;
            int count;
            if (members == null
                || members.Keys.Any(
                    key => !string.Equals(key, StartName, StringComparison.Ordinal)
                        && !string.Equals(key, CountName, StringComparison.Ordinal))
                || !members.TryGetValue(StartName, out given)
                || !ValueInput.TryIndex(given, out start)
                || !members.TryGetValue(CountName, out given)
                || !ValueInput.TryIndex(given, out count))
            {
                return false;
            }

            run = new TargetRun(start, count);

            return true;
        }

        private static string Pair
        {
            get { return StartName + " と " + CountName + " だけを持つ組"; }
        }

        private static bool TryAll(
            IDictionary<string, object> parameters,
            TargetNames names,
            out bool? all,
            out string code,
            out string message)
        {
            return TryFlag(parameters, names.All, out all, out code, out message);
        }

        private static bool TryFlag(
            IDictionary<string, object> parameters,
            string name,
            out bool? flag,
            out string code,
            out string message)
        {
            code = null;
            message = null;
            flag = null;
            object value;
            if (name == null || !parameters.TryGetValue(name, out value))
            {
                return true;
            }

            if (!(value is bool))
            {
                code = ToolEnvelope.InvalidArgument;
                message = name + " は真偽でなければならない。";

                return false;
            }

            flag = (bool)value;

            return true;
        }

        private static bool TryHandles(
            IDictionary<string, object> parameters,
            TargetNames names,
            out IList<long> handles,
            out string code,
            out string message)
        {
            code = null;
            message = null;
            handles = null;
            object value;
            if (!parameters.TryGetValue(names.Handles, out value))
            {
                return true;
            }

            if (!TryHandleList(value, names.Handles, out handles, out message))
            {
                code = ToolEnvelope.InvalidArgument;

                return false;
            }

            return true;
        }

        /// <summary>
        /// ハンドルの配列を読む。配列でないか整数でない要素を含めば偽を返し、
        /// <paramref name="name"/> を挙げて拒否の内容を渡す。
        /// </summary>
        internal static bool TryHandleList(object value, string name, out IList<long> handles, out string message)
        {
            handles = null;
            message = null;
            object[] items = value as object[];
            if (items == null)
            {
                message = name + " はハンドルの配列でなければならない。";

                return false;
            }

            List<long> taken = new List<long>();
            foreach (object item in items)
            {
                long number;
                if (!ValueInput.TryInteger(item, out number))
                {
                    message = name + " は整数の配列でなければならない。";

                    return false;
                }

                taken.Add(number);
            }

            handles = taken;

            return true;
        }
    }
}
