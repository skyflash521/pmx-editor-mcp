using System;
using System.Collections.Generic;
using System.Linq;
using PEPlugin.Pmx;

namespace PmxEditorMcp
{
    public sealed class PmxTarget
    {
        public PmxTarget(object pmx, bool current, bool editing = false)
        {
            Pmx = pmx;
            Current = current;
            HiddenInFrames = current && editing
                ? HiddenExpressionMorphs.Listed(pmx)
                : ReferenceCleanup.Held(new object[0]);
        }

        public object Pmx { get; }

        /// <summary>現在のPMXの複製か。偽ならハンドルが指すPMXのオブジェクト。</summary>
        public bool Current { get; }

        /// <summary>
        /// 複製を得た時点で表情枠に登録されていた、panel が 0 のモーフ。編集して反映する現在のPMXの
        /// 複製でなければ空。
        /// </summary>
        public ISet<object> HiddenInFrames { get; }
    }

    /// <summary>
    /// PMXのデータを相手にする呼び出しが、どのPMXを見るかを決め、複製編集の流れを閉じる。省略した
    /// 呼び出しは現在のPMXの状態を複製して相手にし、変えたぶんをまとめて反映する。指定した
    /// 呼び出しはそのハンドルが指すオブジェクトを直に相手にし、反映は要らない。
    /// このクラスの呼び出しはSDKへ届くので、UIスレッドへ委譲した中で使う。
    /// </summary>
    public sealed class PmxSession
    {
        public const string HandleName = "pmxHandle";

        /// <summary>1つの区分だけを反映する行へ渡す、区分の全体を表す位置。</summary>
        private const int WholeKind = -1;

        private static readonly Dictionary<string, PmxUpdateObject> Parts =
            new Dictionary<string, PmxUpdateObject>(StringComparer.Ordinal)
            {
                { ElementKinds.Vertex, PmxUpdateObject.Vertex },
                { ScreenRefresh.WeightKind, PmxUpdateObject.Vertex },
                { ElementKinds.Bone, PmxUpdateObject.Bone },
                { ElementKinds.Body, PmxUpdateObject.Body },
                { ElementKinds.Joint, PmxUpdateObject.Joint },
            };

        private readonly SdkRelayTable _relay;

        private readonly IDictionary<string, SdkReceiver> _receivers;

        private readonly ResidentConnection _connection;

        private readonly PmxFlow _flow;

        private readonly Type _pmxType;

        private readonly UndoSuppression _undo;

        private readonly CloneCache _cache;

        /// <summary>
        /// 中継・受け手の道・常駐と、複製編集の流れ・PMXの実体の型・Undoの抑止の枠を与えて
        /// 生成する。抑止の枠は接続をまたぐ1つの状態で、流れが2つでも同じものを渡す。
        /// </summary>
        public PmxSession(
            SdkRelayTable relay,
            IDictionary<string, SdkReceiver> receivers,
            ResidentConnection connection,
            PmxFlow flow,
            Type pmxType,
            UndoSuppression undo,
            CloneCache cache = null)
        {
            if (relay == null)
            {
                throw new ArgumentNullException(nameof(relay));
            }

            if (receivers == null)
            {
                throw new ArgumentNullException(nameof(receivers));
            }

            if (connection == null)
            {
                throw new ArgumentNullException(nameof(connection));
            }

            if (flow == null)
            {
                throw new ArgumentNullException(nameof(flow));
            }

            if (pmxType == null)
            {
                throw new ArgumentNullException(nameof(pmxType));
            }

            if (undo == null)
            {
                throw new ArgumentNullException(nameof(undo));
            }

            _relay = relay;
            _receivers = receivers;
            _connection = connection;
            _flow = flow;
            _pmxType = pmxType;
            _undo = undo;
            _cache = cache;
        }

        /// <summary>
        /// この流れでUndoの記録を止め戻しする相手。反映する行が止めるかどうかを引数で取る流れでは
        /// null。
        /// </summary>
        public IUndoLock UndoLock
        {
            get { return _flow.StopUndo == null ? null : new UndoRows(this); }
        }

        /// <summary>
        /// 相手にするPMXを決める。ハンドルが有効でなければ偽で、拒否の内容を渡す。現在のPMXを
        /// 複製できなければ、その中継の拒否のしかたを渡す。<paramref name="editing"/> は、複製を編集して
        /// 反映する呼び出しのときに真。
        /// </summary>
        public bool TryTake(
            long? handle,
            HandleLedger handles,
            out PmxTarget target,
            out string code,
            out string message,
            bool editing = false,
            bool reading = false)
        {
            if (handles == null)
            {
                throw new ArgumentNullException(nameof(handles));
            }

            target = null;
            code = null;
            message = null;
            if (reading)
            {
                NoteRead();
            }

            if (handle.HasValue)
            {
                object held;
                if (handle.Value < int.MinValue || handle.Value > int.MaxValue
                    || !handles.TryGet((int)handle.Value, _pmxType.FullName, out held))
                {
                    code = ToolEnvelope.InvalidHandle;
                    message = HandleName + " が指すPMXが台帳に無い。";

                    return false;
                }

                target = new PmxTarget(held, false);

                return true;
            }

            if (editing && _cache != null)
            {
                _cache.NoteWrite();
            }

            bool kept = reading && _cache != null;
            object clone;
            if (kept)
            {
                if (_cache.TryGet(_flow, out clone))
                {
                    target = new PmxTarget(clone, true);

                    return true;
                }
            }

            SdkRelayRefusal refusal;
            if (!_relay.TryInvoke(
                _flow.StateRead, Receiver(), Passed(_flow.Reading, null), out clone, out refusal))
            {
                code = ToolEnvelope.NotApplicable;
                message = "現在のPMXを複製できない: " + _flow.StateRead;

                return false;
            }

            if (kept)
            {
                _cache.Put(_flow, clone);
            }

            target = new PmxTarget(clone, true, editing);

            return true;
        }

        /// <summary>
        /// 変えた複製をまとめて反映し、反映した中身をエディタの画面へ映す。現在のPMXを相手に
        /// していない呼び出しでは何もしない。<paramref name="suppressUndo"/> を指定されたら、この
        /// 反映をエディタのUndoへ積ませない。映せなかったときは <paramref name="context"/> へ
        /// その印を置く。反映できなければ偽で、拒否の内容を渡す。<paramref name="listRow"/> は
        /// 反映で変えたリストの行で、分からなければ null。<paramref name="rewritten"/> は要素の
        /// 数を変えずに中身だけを書き換えた種類で、渡せばそれを映し直しの手がかりにする。
        /// 反映で panel が 0 のまま表情枠に登録されたモーフが新しくできたら、その警告を
        /// <paramref name="context"/> へ置く。Undoの記録を止め戻しする行で抑止を指定され、<paramref name="vertices"/>
        /// を渡し、流れが位置の並びを取る反映の行を持てば、その位置の頂点だけを反映する。
        /// </summary>
        public bool TryCommit(
            PmxTarget target,
            bool suppressUndo,
            McpMethodContext context,
            ScreenRefresh refresh,
            out string code,
            out string message,
            string listRow = null,
            IList<string> rewritten = null,
            IList<int> vertices = null)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            code = null;
            message = null;
            if (!target.Current)
            {
                return true;
            }

            object part = Part(rewritten, suppressUndo);
            int[] indexed = vertices != null && _flow.IndexedCommit != null && _flow.StopUndo != null && suppressUndo
                ? vertices.ToArray()
                : null;
            bool reflected = false;
            if (_flow.StopUndo != null && suppressUndo)
            {
                _undo.Run(
                    new UndoRows(this),
                    () => reflected = indexed != null ? ReflectVertices(target, indexed) : Reflect(target, false, part));
            }
            else
            {
                reflected = Reflect(target, suppressUndo, part);
            }

            if (reflected)
            {
                foreach (string notice in HiddenExpressionMorphs.Arisen(target.HiddenInFrames, target.Pmx))
                {
                    context.Notices.Add(notice);
                }

                bool shown = rewritten == null
                    ? refresh.ApplyReflected(listRow)
                    : refresh.ApplyRewritten(rewritten);
                if (!shown)
                {
                    context.NotShown = true;
                }

                return true;
            }

            code = ToolEnvelope.NotApplicable;
            message = "複製したPMXを反映できない: "
                + (indexed != null ? _flow.IndexedCommit : part == null ? _flow.Commit : _flow.PartialCommit);

            return false;
        }

        public void NoteRead()
        {
            if (_cache != null)
            {
                _cache.NoteRead();
            }
        }

        /// <summary>
        /// 1つの区分だけを反映できるときの、その区分。Undoの記録を止め戻しする行で抑止を指定され、
        /// 書き換えた種類が1つの区分に収まり、流れがその行を持つときだけ返す。ほかは null で、
        /// 複製の全体を反映する。
        /// </summary>
        private object Part(IList<string> rewritten, bool suppressUndo)
        {
            if (rewritten == null || _flow.PartialCommit == null
                || !suppressUndo || _flow.StopUndo == null)
            {
                return null;
            }

            List<PmxUpdateObject> parts = new List<PmxUpdateObject>();
            foreach (string kind in rewritten)
            {
                PmxUpdateObject part;
                if (!Parts.TryGetValue(kind, out part))
                {
                    return null;
                }

                if (!parts.Contains(part))
                {
                    parts.Add(part);
                }
            }

            return parts.Count == 1 ? (object)parts[0] : null;
        }

        /// <summary>複製のうち、並べた位置の頂点だけを反映する行を1度呼ぶ。</summary>
        private bool ReflectVertices(PmxTarget target, int[] vertices)
        {
            object ignored;
            SdkRelayRefusal refusal;

            return _relay.TryInvoke(
                _flow.IndexedCommit,
                Receiver(),
                new[] { target.Pmx, PmxUpdateObject.Vertex, (object)vertices },
                out ignored,
                out refusal);
        }

        /// <summary>
        /// まとめて反映する行を1度呼ぶ。<paramref name="part"/> を渡せば、複製のうちその区分だけを
        /// 反映する。
        /// </summary>
        private bool Reflect(PmxTarget target, bool suppressUndo, object part)
        {
            object ignored;
            SdkRelayRefusal refusal;
            if (part != null)
            {
                return _relay.TryInvoke(
                    _flow.PartialCommit,
                    Receiver(),
                    new[] { target.Pmx, part, (object)WholeKind },
                    out ignored,
                    out refusal);
            }

            return _relay.TryInvoke(
                _flow.Commit,
                Receiver(),
                Passed(_flow.Reflecting, target.Pmx, suppressUndo),
                out ignored,
                out refusal);
        }

        private object[] Passed(IList<FlowSlot> slots, object pmx, bool suppressUndo = false)
        {
            object[] passed = new object[slots.Count];
            for (int at = 0; at < slots.Count; at++)
            {
                switch (slots[at])
                {
                    case FlowSlot.Connector:
                        passed[at] = _connection.Use();
                        break;

                    case FlowSlot.Pmx:
                        passed[at] = pmx;
                        break;

                    default:
                        passed[at] = suppressUndo;
                        break;
                }
            }

            return passed;
        }

        private sealed class UndoRows : IUndoLock
        {
            private readonly PmxSession _session;

            public UndoRows(PmxSession session)
            {
                _session = session;
            }

            public void Lock()
            {
                Invoke(_session._flow.StopUndo);
            }

            public void Unlock()
            {
                Invoke(_session._flow.ResumeUndo);
            }

            private void Invoke(string rowKey)
            {
                object ignored;
                SdkRelayRefusal refusal;
                if (!_session._relay.TryInvoke(
                    rowKey, _session.Receiver(), new object[0], out ignored, out refusal))
                {
                    throw new InvalidOperationException("Undoの記録を動かせない: " + rowKey);
                }
            }
        }

        private object Receiver()
        {
            if (_flow.ReceiverType == null)
            {
                return null;
            }

            SdkReceiver receiver;
            if (!_receivers.TryGetValue(_flow.ReceiverType, out receiver))
            {
                throw new InvalidOperationException("受け手を得る道が無い: " + _flow.ReceiverType);
            }

            return receiver(_connection);
        }
    }
}
