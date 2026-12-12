using System;
using System.Collections.Generic;
using System.Linq;

namespace PmxEditorMcp
{
    public sealed class ComposedEditResult
    {
        private ComposedEditResult(
            bool done,
            object value,
            string code,
            string message,
            IList<string> warnings,
            IList<string> rewritten = null,
            bool untouched = false,
            IList<int> vertices = null)
        {
            IsDone = done;
            Untouched = untouched;
            Vertices = vertices;
            Value = value;
            Code = code;
            Message = message;
            Warnings = warnings;
            Rewritten = rewritten;
        }

        public bool IsDone { get; }

        /// <summary>モデルを何も変えずに済み、反映しない結末か。</summary>
        public bool Untouched { get; }

        public object Value { get; }

        public string Code { get; }

        public string Message { get; }

        /// <summary>済んだときに包みへ添える警告。添えないときは null。</summary>
        public IList<string> Warnings { get; }

        /// <summary>
        /// 要素の数を変えずに中身だけを書き換えた種類。それ以外も変えうるときは null で、反映の
        /// あとはビューのモデルを丸ごと作り直す。
        /// </summary>
        public IList<string> Rewritten { get; }

        /// <summary>
        /// 頂点だけを書き換えたときの、書き換えた頂点の位置。Undoの記録を止める呼び出しでは、反映をこの頂点に
        /// 限る。ほかは null。
        /// </summary>
        public IList<int> Vertices { get; }

        public static ComposedEditResult Complete(object value)
        {
            return Complete(value, null);
        }

        public static ComposedEditResult Complete(object value, IList<string> warnings)
        {
            return new ComposedEditResult(
                true, value, null, null, warnings != null && warnings.Count > 0 ? warnings : null);
        }

        /// <summary>
        /// 要素の数を変えずに、<paramref name="kinds"/> の種類の中身だけを書き換えて済んだ結末を
        /// 作る。種類は <see cref="ElementKinds"/> の名前で渡す。
        /// </summary>
        public static ComposedEditResult CompleteRewriting(object value, IList<string> kinds)
        {
            if (kinds == null)
            {
                throw new ArgumentNullException(nameof(kinds));
            }

            return new ComposedEditResult(true, value, null, null, null, kinds);
        }

        /// <summary>
        /// 頂点の中身だけを書き換えて済んだ結末を作る。<paramref name="vertices"/> に書き換えた頂点の位置を
        /// 渡す。Undoの記録を止める呼び出しでは、反映をその頂点に限る。
        /// </summary>
        public static ComposedEditResult CompleteRewritingVertices(
            object value, IList<string> kinds, IList<int> vertices)
        {
            if (kinds == null)
            {
                throw new ArgumentNullException(nameof(kinds));
            }

            if (vertices == null)
            {
                throw new ArgumentNullException(nameof(vertices));
            }

            return new ComposedEditResult(true, value, null, null, null, kinds, false, vertices);
        }

        /// <summary>モデルを何も変えずに済んだ結末を作る。モデルを反映しない。</summary>
        public static ComposedEditResult CompleteUntouched(object value)
        {
            return new ComposedEditResult(true, value, null, null, null, null, true);
        }

        public static ComposedEditResult Refuse(string code, string message)
        {
            if (code == null)
            {
                throw new ArgumentNullException(nameof(code));
            }

            if (message == null)
            {
                throw new ArgumentNullException(nameof(message));
            }

            return new ComposedEditResult(false, null, code, message, null);
        }
    }

    /// <summary>
    /// 1メンバーへ写らない組み立てのツールを、生成したツールと同じ複製編集の経路へ乗せる枠。
    /// どのPMXを相手にするかの解決・UIスレッドへの委譲・まとめての反映・失敗したときの状態の
    /// 言い方はここが引き受ける。
    /// </summary>
    public sealed class ComposedEdit
    {
        private readonly PmxSession _session;

        private readonly UndoBarrier _barrier;

        private readonly ScreenRefresh _refresh;

        public ComposedEdit(PmxSession session, UndoBarrier barrier, ScreenRefresh refresh)
        {
            if (session == null)
            {
                throw new ArgumentNullException(nameof(session));
            }

            if (barrier == null)
            {
                throw new ArgumentNullException(nameof(barrier));
            }

            if (refresh == null)
            {
                throw new ArgumentNullException(nameof(refresh));
            }

            _session = session;
            _barrier = barrier;
            _refresh = refresh;
        }

        /// <summary>
        /// <paramref name="body"/> を複製編集の経路へ乗せた呼び出しにする。
        /// <paramref name="known"/> はそのツールが受け取る項目の名前で、どのPMXを相手にするかの
        /// 指定とUndoの抑止の指定はここが足す。<paramref name="body"/> はUIスレッドの上で、
        /// 相手にするPMXを受け取って呼ばれる。
        /// </summary>
        public McpMethod Method(
            IList<string> known, Func<McpMethodContext, object, ComposedEditResult> body)
        {
            if (known == null)
            {
                throw new ArgumentNullException(nameof(known));
            }

            if (body == null)
            {
                throw new ArgumentNullException(nameof(body));
            }

            List<string> names = new List<string>(known)
            {
                UndoBarrier.SuppressName,
                PmxSession.HandleName,
            };

            return _barrier.Guard(EditKind.DuplicateEdit, context => Run(context, names, body));
        }

        /// <summary>
        /// <paramref name="body"/> を、相手にするPMXを読むだけの呼び出しにする。現在のPMXは
        /// 複製を渡して反映せず(続く読み取りへ残した複製を渡すことがある)、ハンドルが指すPMXは
        /// 台帳の実体をそのまま渡す。<paramref name="body"/> はどちらを渡されても変えてはならない。
        /// Undoへは何も積まない。
        /// </summary>
        public McpMethod Read(
            IList<string> known, Func<McpMethodContext, object, ComposedEditResult> body)
        {
            if (known == null)
            {
                throw new ArgumentNullException(nameof(known));
            }

            if (body == null)
            {
                throw new ArgumentNullException(nameof(body));
            }

            List<string> names = new List<string>(known) { PmxSession.HandleName };

            return _barrier.Guard(EditKind.Read, context => Look(context, names, body));
        }

        private object Look(
            McpMethodContext context,
            IList<string> names,
            Func<McpMethodContext, object, ComposedEditResult> body)
        {
            string code;
            string message;
            long? handle;
            if (!TargetInput.TryOnlyKnown(context.Params, names, out code, out message)
                || !TryHandle(context, out handle, out code, out message))
            {
                return ToolEnvelope.Failure(code, message);
            }

            ComposedEditResult answered = null;
            string refusedCode = null;
            string refusedMessage = null;
            Exception caught = null;
            UiInvocation invocation = context.Ui.TryInvokeOnUi(() =>
            {
                try
                {
                    PmxTarget target;
                    if (!_session.TryTake(
                        handle,
                        context.Handles,
                        out target,
                        out refusedCode,
                        out refusedMessage,
                        reading: true))
                    {
                        return;
                    }

                    ComposedEditResult made = body(context, target.Pmx);
                    if (!made.IsDone)
                    {
                        refusedCode = made.Code;
                        refusedMessage = made.Message;

                        return;
                    }

                    answered = made;
                }
                catch (Exception exception)
                {
                    caught = exception;
                }
            });

            if (!invocation.DidRun)
            {
                return ToolFailure.Unavailable(invocation);
            }

            if (caught != null)
            {
                return ToolFailure.Failed(caught, EditStage.BeforeCommit);
            }

            return answered == null
                ? ToolEnvelope.Failure(refusedCode, refusedMessage)
                : ToolEnvelope.Success(answered.Value, answered.Warnings);
        }

        private object Run(
            McpMethodContext context,
            IList<string> names,
            Func<McpMethodContext, object, ComposedEditResult> body)
        {
            string code;
            string message;
            long? handle;
            bool suppress;
            if (!TargetInput.TryOnlyKnown(context.Params, names, out code, out message)
                || !TryHandle(context, out handle, out code, out message)
                || !UndoBarrier.TrySuppress(context, out suppress, out code, out message))
            {
                return ToolEnvelope.Failure(code, message);
            }

            ComposedEditResult answered = null;
            string refusedCode = null;
            string refusedMessage = null;
            EditStage stage = EditStage.BeforeCommit;
            Exception caught = null;
            UiInvocation invocation = context.Ui.TryInvokeOnUi(() =>
            {
                try
                {
                    PmxTarget target;
                    if (!_session.TryTake(
                        handle,
                        context.Handles,
                        out target,
                        out refusedCode,
                        out refusedMessage,
                        true))
                    {
                        return;
                    }

                    stage = target.Current ? EditStage.BeforeCommit : EditStage.AtCommit;
                    ComposedEditResult made = body(context, target.Pmx);
                    if (!made.IsDone)
                    {
                        refusedCode = made.Code;
                        refusedMessage = made.Message;

                        return;
                    }

                    if (made.Untouched)
                    {
                        answered = made;

                        return;
                    }

                    if (target.Current)
                    {
                        stage = EditStage.AtCommit;
                    }

                    if (_session.TryCommit(
                        target,
                        suppress,
                        context,
                        _refresh,
                        out refusedCode,
                        out refusedMessage,
                        rewritten: made.Rewritten,
                        vertices: made.Vertices))
                    {
                        answered = made;
                    }
                }
                catch (Exception exception)
                {
                    caught = exception;
                }
            });

            if (!invocation.DidRun)
            {
                return ToolFailure.Unavailable(invocation);
            }

            if (caught != null)
            {
                return ToolFailure.Failed(caught, stage);
            }

            return answered == null
                ? ToolEnvelope.Failure(refusedCode, refusedMessage)
                : ToolEnvelope.Success(
                    answered.Value,
                    ScreenRefresh.Noted(
                        (answered.Warnings ?? new string[0]).Concat(context.Notices).ToList(),
                        !context.NotShown));
        }

        private static bool TryHandle(
            McpMethodContext context, out long? handle, out string code, out string message)
        {
            code = null;
            message = null;
            handle = null;
            object value;
            if (!context.Params.TryGetValue(PmxSession.HandleName, out value))
            {
                return true;
            }

            long taken;
            if (!ValueInput.TryInteger(value, out taken))
            {
                code = ToolEnvelope.InvalidArgument;
                message = PmxSession.HandleName + " は整数でなければならない。";

                return false;
            }

            handle = taken;

            return true;
        }
    }
}
