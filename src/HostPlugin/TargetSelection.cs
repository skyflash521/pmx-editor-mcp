using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PmxEditorMcp
{
    [Flags]
    public enum TargetForm
    {
        None = 0,

        /// <summary>位置の整数の配列。</summary>
        Indices = 1,

        /// <summary>始まりの位置と件数の組。</summary>
        Range = 2,

        /// <summary>対象のリストの全要素。</summary>
        All = 4,

        /// <summary>まだリストへ加えていない生成物のハンドルの配列。</summary>
        Handles = 8,

        /// <summary>画面がいま選んでいるもの。</summary>
        Selected = 16,

        Numbered = 32,

        Ranges = 64,

        NumberedRanges = 128,
    }

    public sealed class TargetRun
    {
        public TargetRun(int start, int count)
        {
            Start = start;
            Count = count;
        }

        public int Start { get; }

        public int Count { get; }
    }

    /// <summary>1つの集合を指す項目の名前。解く集合に合わせてこれを渡す。</summary>
    public sealed class TargetNames
    {
        public TargetNames(
            string indices,
            string range,
            string all,
            string handles,
            string selected = null,
            string numbered = null,
            string ranges = null,
            string numberedRanges = null)
        {
            if (string.IsNullOrWhiteSpace(indices))
            {
                throw new ArgumentException("空にできない。", nameof(indices));
            }

            if (string.IsNullOrWhiteSpace(range))
            {
                throw new ArgumentException("空にできない。", nameof(range));
            }

            if (string.IsNullOrWhiteSpace(all))
            {
                throw new ArgumentException("空にできない。", nameof(all));
            }

            if (string.IsNullOrWhiteSpace(handles))
            {
                throw new ArgumentException("空にできない。", nameof(handles));
            }

            Indices = indices;
            Range = range;
            All = all;
            Handles = handles;
            Selected = selected;
            Numbered = numbered;
            Ranges = ranges;
            NumberedRanges = numberedRanges;
        }

        public static TargetNames Element { get; } = new TargetNames(
            "indices", "range", "all", "handles", "selected", "modelIndices", "ranges", "modelRanges");

        public static TargetNames Parent { get; } =
            new TargetNames("parentIndices", "parentRange", "parentAll", "parentHandles");

        public string Indices { get; }

        public string Range { get; }

        public string All { get; }

        public string Handles { get; }

        /// <summary>画面の選択を指す名前。その組が画面の選択を名指ししないなら null。</summary>
        public string Selected { get; }

        public string Numbered { get; }

        /// <summary>組の並びを指す名前。その組が組の並びを受け付けないなら null。</summary>
        public string Ranges { get; }

        /// <summary>通し番号の組の並びを指す名前。その組が通し番号の組を受け付けないなら null。</summary>
        public string NumberedRanges { get; }
    }

    /// <summary>要求が持ってきた集合の指定。持たない形は null を渡す。</summary>
    public sealed class TargetRequest
    {
        public TargetRequest(
            IList<int> indices = null,
            int? rangeStart = null,
            int? rangeCount = null,
            bool? all = null,
            IList<long> handles = null,
            bool? selected = null,
            IList<int> numbered = null,
            IList<TargetRun> ranges = null,
            IList<TargetRun> numberedRanges = null)
        {
            Indices = indices;
            RangeStart = rangeStart;
            RangeCount = rangeCount;
            All = all;
            Handles = handles;
            Selected = selected;
            Numbered = numbered;
            Ranges = ranges;
            NumberedRanges = numberedRanges;
        }

        /// <summary>位置の配列。指定が無ければ null。</summary>
        public IList<int> Indices { get; }

        /// <summary>範囲の始まり。指定が無ければ null。</summary>
        public int? RangeStart { get; }

        /// <summary>範囲の件数。指定が無ければ null。</summary>
        public int? RangeCount { get; }

        /// <summary>全要素の指定。指定が無ければ null。</summary>
        public bool? All { get; }

        /// <summary>ハンドルの配列。指定が無ければ null。</summary>
        public IList<long> Handles { get; }

        /// <summary>画面の選択の指定。指定が無ければ null。</summary>
        public bool? Selected { get; }

        public IList<int> Numbered { get; }

        /// <summary>始まりの位置と件数の組の並び。指定が無ければ null。</summary>
        public IList<TargetRun> Ranges { get; }

        /// <summary>通し番号の始まりと件数の組の並び。指定が無ければ null。</summary>
        public IList<TargetRun> NumberedRanges { get; }
    }

    public sealed class ResolvedTargets
    {
        public ResolvedTargets(TargetForm form, IList<int> indices, IList<long> handles)
        {
            Form = form;
            Indices = indices;
            Handles = handles;
        }

        public TargetForm Form { get; }

        /// <summary>位置で解決した対象。ハンドルで解決したときは null。</summary>
        public IList<int> Indices { get; }

        /// <summary>ハンドルで解決した対象。位置で解決したときは null。</summary>
        public IList<long> Handles { get; }

        public int Count
        {
            get { return Indices != null ? Indices.Count : Handles.Count; }
        }
    }

    /// <summary>
    /// 要素の集合の指定を、順序の付いた対象へ解く。解けなかったときは、返すエラーコードと説明を
    /// 添えて拒否する。
    /// </summary>
    public static class TargetSelection
    {
        /// <summary>
        /// <paramref name="request"/> を解く。<paramref name="allowed"/> は、そのツールが
        /// 受け付ける指し方。<paramref name="listCount"/> は対象のリストの件数で、
        /// <paramref name="isUsableHandle"/> はハンドルが使えるかを答えるもの。
        /// <paramref name="names"/> は解く集合を指す項目の名前で、説明はこの名前で書く。
        /// <paramref name="selected"/> は画面の選択を読む手段で、
        /// <see cref="TargetForm.Selected"/> を受け付けるなら渡す。画面を読むのは、その指し方で
        /// 指された回だけである。
        /// </summary>
        public static bool TryResolve(
            TargetRequest request,
            TargetForm allowed,
            int listCount,
            Func<long, bool> isUsableHandle,
            out ResolvedTargets resolved,
            out string code,
            out string message,
            TargetNames names,
            ScreenPick selected = null)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (isUsableHandle == null)
            {
                throw new ArgumentNullException(nameof(isUsableHandle));
            }

            if (listCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(listCount), listCount, "0以上でなければならない。");
            }

            if (names == null)
            {
                throw new ArgumentNullException(nameof(names));
            }

            if (names.Selected == null)
            {
                allowed &= ~TargetForm.Selected;
            }

            if (names.Numbered == null)
            {
                allowed &= ~TargetForm.Numbered;
            }

            allowed = (allowed & TargetForm.Range) == TargetForm.Range && names.Ranges != null
                ? allowed | TargetForm.Ranges
                : allowed & ~TargetForm.Ranges;
            allowed = (allowed & TargetForm.Numbered) == TargetForm.Numbered && names.NumberedRanges != null
                ? allowed | TargetForm.NumberedRanges
                : allowed & ~TargetForm.NumberedRanges;

            if ((allowed & TargetForm.Selected) == TargetForm.Selected && selected == null)
            {
                throw new ArgumentNullException(nameof(selected));
            }

            resolved = null;
            code = null;
            message = null;

            TargetForm given = Given(request);
            if (!TryTakeSoleForm(given, allowed, names, out TargetForm form, out code, out message))
            {
                return false;
            }

            switch (form)
            {
                case TargetForm.Indices:
                    return TryResolveIndices(
                        request.Indices, listCount, names.Indices, TargetForm.Indices,
                        out resolved, out code, out message);

                case TargetForm.Numbered:
                    return TryResolveIndices(
                        request.Numbered, listCount, names.Numbered, TargetForm.Numbered,
                        out resolved, out code, out message);

                case TargetForm.Range:
                    return TryResolveRange(
                        request.RangeStart, request.RangeCount, listCount, names,
                        out resolved, out code, out message);

                case TargetForm.Ranges:
                    return TryResolveRanges(
                        request.Ranges, listCount, names.Ranges, TargetForm.Ranges,
                        out resolved, out code, out message);

                case TargetForm.NumberedRanges:
                    return TryResolveRanges(
                        request.NumberedRanges, listCount, names.NumberedRanges, TargetForm.NumberedRanges,
                        out resolved, out code, out message);

                case TargetForm.All:
                    return TryResolveAll(
                        request.All.Value, listCount, names, out resolved, out code, out message);

                case TargetForm.Selected:
                    return TryResolveSelected(
                        request.Selected.Value, selected, listCount, names,
                        out resolved, out code, out message);

                default:
                    return TryResolveHandles(
                        request.Handles, isUsableHandle, names, out resolved, out code, out message);
            }
        }

        public static bool Points(TargetRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            return Given(request) != TargetForm.None;
        }

        /// <summary>要求が持ってきた指し方。2つ以上あればその全部が立つ。</summary>
        private static TargetForm Given(TargetRequest request)
        {
            TargetForm given = TargetForm.None;
            if (request.Indices != null)
            {
                given |= TargetForm.Indices;
            }

            if (request.RangeStart.HasValue || request.RangeCount.HasValue)
            {
                given |= TargetForm.Range;
            }

            if (request.All.HasValue)
            {
                given |= TargetForm.All;
            }

            if (request.Handles != null)
            {
                given |= TargetForm.Handles;
            }

            if (request.Selected.HasValue)
            {
                given |= TargetForm.Selected;
            }

            if (request.Numbered != null)
            {
                given |= TargetForm.Numbered;
            }

            if (request.Ranges != null)
            {
                given |= TargetForm.Ranges;
            }

            if (request.NumberedRanges != null)
            {
                given |= TargetForm.NumberedRanges;
            }

            return given;
        }

        /// <summary>指し方がちょうど1つで、そのツールが受け付けるものかを見る。</summary>
        private static bool TryTakeSoleForm(
            TargetForm given,
            TargetForm allowed,
            TargetNames names,
            out TargetForm form,
            out string code,
            out string message)
        {
            form = TargetForm.None;
            code = ToolEnvelope.InvalidArgument;
            message = null;

            TargetForm[] present = All().Where(f => (given & f) == f).ToArray();
            if (present.Length == 0)
            {
                message = "対象の指定が無い。" + AllowedText(allowed, names) + "のどれか1つを指定する。";
                return false;
            }

            if (present.Length > 1)
            {
                message = "対象の指定が重なっている: "
                    + string.Join("・", present.Select(f => Name(f, names)).ToArray())
                    + "。どれか1つだけを指定する。";
                return false;
            }

            if ((allowed & present[0]) != present[0])
            {
                message = Name(present[0], names) + " はこのツールでは指定できない。"
                    + AllowedText(allowed, names) + "のどれか1つを指定する。";
                return false;
            }

            form = present[0];
            code = null;

            return true;
        }

        private static bool TryResolveIndices(
            IList<int> indices,
            int listCount,
            string name,
            TargetForm form,
            out ResolvedTargets resolved,
            out string code,
            out string message)
        {
            resolved = null;
            code = null;
            message = null;

            if (indices.Count == 0)
            {
                code = ToolEnvelope.InvalidArgument;
                message = name + " が空である。空だと対象が決まらない。";
                return false;
            }

            HashSet<int> seen = new HashSet<int>();
            foreach (int index in indices)
            {
                if (!seen.Add(index))
                {
                    code = ToolEnvelope.InvalidArgument;
                    message = string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} が同じ位置を二度指している: {1}",
                        name,
                        index);
                    return false;
                }
            }

            foreach (int index in indices)
            {
                if (!PositionInput.TryWithin(
                    index, listCount, name, out code, out message, PositionInput.ListCountName))
                {
                    return false;
                }
            }

            resolved = new ResolvedTargets(form, indices.ToArray(), null);

            return true;
        }

        private static bool TryResolveRange(
            int? start,
            int? count,
            int listCount,
            TargetNames names,
            out ResolvedTargets resolved,
            out string code,
            out string message)
        {
            resolved = null;
            code = null;
            message = null;

            if (!start.HasValue || !count.HasValue)
            {
                code = ToolEnvelope.InvalidArgument;
                message = names.Range + " は start と count の両方を持たなければならない。";
                return false;
            }

            if (!PositionInput.TryRange(start.Value, count.Value, listCount, names.Range, out code, out message))
            {
                return false;
            }

            resolved = new ResolvedTargets(
                TargetForm.Range,
                Enumerable.Range(start.Value, count.Value).ToArray(),
                null);

            return true;
        }

        private static bool TryResolveRanges(
            IList<TargetRun> runs,
            int listCount,
            string name,
            TargetForm form,
            out ResolvedTargets resolved,
            out string code,
            out string message)
        {
            resolved = null;
            code = null;
            message = null;

            if (runs.Count == 0)
            {
                code = ToolEnvelope.InvalidArgument;
                message = name + " が空である。空だと対象が決まらない。";
                return false;
            }

            foreach (TargetRun run in runs)
            {
                if (!PositionInput.TryRange(run.Start, run.Count, listCount, name, out code, out message))
                {
                    return false;
                }
            }

            TargetRun[] sorted = runs.OrderBy(run => run.Start).ToArray();
            for (int at = 1; at < sorted.Length; at++)
            {
                if (sorted[at].Start < sorted[at - 1].Start + sorted[at - 1].Count)
                {
                    code = ToolEnvelope.InvalidArgument;
                    message = string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} が同じ位置を二度指している: {1}",
                        name,
                        sorted[at].Start);
                    return false;
                }
            }

            resolved = new ResolvedTargets(
                form,
                runs.SelectMany(run => Enumerable.Range(run.Start, run.Count)).ToArray(),
                null);

            return true;
        }

        private static bool TryResolveAll(
            bool all,
            int listCount,
            TargetNames names,
            out ResolvedTargets resolved,
            out string code,
            out string message)
        {
            resolved = null;
            code = null;
            message = null;

            if (!all)
            {
                code = ToolEnvelope.InvalidArgument;
                message = names.All + " は真でなければならない。全要素を指さないなら、この指定を持たせない。";
                return false;
            }

            resolved = new ResolvedTargets(TargetForm.All, Enumerable.Range(0, listCount).ToArray(), null);

            return true;
        }

        private static bool TryResolveSelected(
            bool asked,
            ScreenPick selected,
            int listCount,
            TargetNames names,
            out ResolvedTargets resolved,
            out string code,
            out string message)
        {
            resolved = null;
            code = null;
            message = null;

            if (!asked)
            {
                code = ToolEnvelope.InvalidArgument;
                message = names.Selected
                    + " は真でなければならない。画面の選択を指さないなら、この指定を持たせない。";
                return false;
            }

            int[] inside = selected.Taken().Where(at => at >= 0 && at < listCount).ToArray();
            if (inside.Length == 0)
            {
                code = ToolEnvelope.NotApplicable;
                message = "画面で何も選ばれていない。" + selected.Picking + " で選んでから呼ぶ。";
                return false;
            }

            resolved = new ResolvedTargets(TargetForm.Selected, inside, null);

            return true;
        }

        private static bool TryResolveHandles(
            IList<long> handles,
            Func<long, bool> isUsableHandle,
            TargetNames names,
            out ResolvedTargets resolved,
            out string code,
            out string message)
        {
            resolved = null;
            code = null;
            message = null;

            if (handles.Count == 0)
            {
                code = ToolEnvelope.InvalidArgument;
                message = names.Handles + " が空である。空だと対象が決まらない。";
                return false;
            }

            HashSet<long> seen = new HashSet<long>();
            foreach (long handle in handles)
            {
                if (!seen.Add(handle))
                {
                    code = ToolEnvelope.InvalidArgument;
                    message = string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} が同じハンドルを二度指している: {1}",
                        names.Handles,
                        handle);
                    return false;
                }
            }

            foreach (long handle in handles)
            {
                if (!isUsableHandle(handle))
                {
                    code = ToolEnvelope.InvalidHandle;
                    message = string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} に使えないハンドルがある: {1}",
                        names.Handles,
                        handle);
                    return false;
                }
            }

            resolved = new ResolvedTargets(TargetForm.Handles, null, handles.ToArray());

            return true;
        }

        private static IEnumerable<TargetForm> All()
        {
            yield return TargetForm.Indices;
            yield return TargetForm.Range;
            yield return TargetForm.All;
            yield return TargetForm.Handles;
            yield return TargetForm.Selected;
            yield return TargetForm.Numbered;
            yield return TargetForm.Ranges;
            yield return TargetForm.NumberedRanges;
        }

        private static string AllowedText(TargetForm allowed, TargetNames names)
        {
            TargetForm[] forms = All().Where(f => (allowed & f) == f).ToArray();

            return forms.Length == 0
                ? "(受け付ける指定が無い)"
                : string.Join("・", forms.Select(f => Name(f, names)).ToArray());
        }

        private static string Name(TargetForm form, TargetNames names)
        {
            switch (form)
            {
                case TargetForm.Indices:
                    return names.Indices;

                case TargetForm.Range:
                    return names.Range;

                case TargetForm.All:
                    return names.All;

                case TargetForm.Handles:
                    return names.Handles;

                case TargetForm.Selected:
                    return names.Selected;

                case TargetForm.Numbered:
                    return names.Numbered;

                case TargetForm.Ranges:
                    return names.Ranges;

                case TargetForm.NumberedRanges:
                    return names.NumberedRanges;

                default:
                    throw new ArgumentOutOfRangeException(nameof(form), form, "知らない指し方。");
            }
        }
    }
}
