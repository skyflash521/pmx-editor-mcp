// ComposedScreen に載る合成ツール。

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;

namespace PmxEditorMcp
{
    public static class MotionSetTransformViewFrame
    {
        public const string ToolName = "motion_set_transform_view_frame";

        public const string FrameName = "frame";

        private const string TransformForm = "PmxViewForm.TransformView";

        private static readonly string[] PlayPath = { "menuStrip1", "MenuItem_Mode", "MenuItem_MotionPlay" };

        private static readonly string[] StartFramePath =
            { "menuStrip1", "MenuItem_Mode", "MenuItem_MotionPlay_StartFrameNode", "MenuItem_MotionPlay_StartFrame" };

        private static readonly string[] InitPath = { "menuStrip1", "MenuItem_Mode", "MenuItem_MotionFrameInit" };

        /// <summary><paramref name="forms"/> は開いているウィンドウを返す。UIスレッドで呼ばれる。</summary>
        public static void AddTo(McpMethodTable methods, ComposedScreen screen, Func<IEnumerable<Form>> forms)
        {
            if (methods == null)
            {
                throw new ArgumentNullException(nameof(methods));
            }

            if (screen == null)
            {
                throw new ArgumentNullException(nameof(screen));
            }

            if (forms == null)
            {
                throw new ArgumentNullException(nameof(forms));
            }

            methods.Add(
                ToolName,
                screen.Method(
                    new List<string> { FrameName },
                    ScreenNeeds.None,
                    ScreenRefreshKind.None,
                    (context, parts) => Run(context, forms)));
        }

        private static ComposedEditResult Run(McpMethodContext context, Func<IEnumerable<Form>> forms)
        {
            object given;
            int frame;
            if (!context.Params.TryGetValue(FrameName, out given) || !ValueInput.TryIndex(given, out frame)
                || frame < 0)
            {
                return ComposedEditResult.Refuse(
                    ToolEnvelope.InvalidArgument, FrameName + " は0以上の整数でなければならない。");
            }

            Form view = UiLive.Shown(forms(), TransformForm);
            if (view == null)
            {
                return ComposedEditResult.Refuse(
                    ToolEnvelope.NotApplicable,
                    "TransformView が開いていない。" + UiOpenWindow.ToolName + " で開いてから呼ぶ。");
            }

            bool found;
            bool? playing = UiLive.CheckedState(view, PlayPath, out found);
            ToolStripTextBox startFrame = UiLive.Find(view, StartFramePath, new List<UiMenu>()) as ToolStripTextBox;
            if (playing == null || startFrame == null)
            {
                return ComposedEditResult.Refuse(
                    ToolEnvelope.NotApplicable,
                    "TransformView のモードメニューに、モーション再生と再生開始フレーム位置の項目が見つからない。");
            }

            if (!playing.Value)
            {
                return ComposedEditResult.Refuse(
                    ToolEnvelope.NotApplicable,
                    "TransformView のモーション再生が切れている。" + UiPressItem.ToolName + " で window に "
                        + TransformForm + " を、path に " + string.Join("/", PlayPath)
                        + " を、checked に真を渡して入れてから呼ぶ。");
            }

            // エディタは「再生フレーム位置を初期化」で、再生開始フレーム位置の欄の番号のフレームへ移る。
            string kept = startFrame.Text;
            string failure;
            try
            {
                startFrame.Text = frame.ToString(CultureInfo.InvariantCulture);
                failure = UiLive.Press(view, TransformForm, InitPath);
            }
            finally
            {
                startFrame.Text = kept;
            }

            if (failure != null)
            {
                return ComposedEditResult.Refuse(ToolEnvelope.NotApplicable, failure);
            }

            return ComposedEditResult.Complete(
                new Dictionary<string, object>(StringComparer.Ordinal) { { FrameName, frame } });
        }
    }
}
