using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Xunit;

namespace PmxEditorMcp.Tests
{
    public sealed class MotionSetTransformViewFrameTests
    {
        private const string ToolName = "motion_set_transform_view_frame";

        [Fact]
        public void TheFrameIsGivenToTheStartFrameWhenTheFramePositionIsInitialized()
        {
            OnSta(() =>
            {
                using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                using (Screen screen = new Screen(fixture, true, "-1"))
                {
                    IDictionary<string, object> value = ComposedScreenFixture.Value(Call(fixture, 2369));

                    Assert.Equal(new[] { "2369" }, screen.Initialized.ToArray());
                    Assert.Equal(2369, value["frame"]);
                }
            });
        }

        [Fact]
        public void TheStartFrameTheUserHadIsPutBack()
        {
            OnSta(() =>
            {
                using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                using (Screen screen = new Screen(fixture, true, "120"))
                {
                    ComposedScreenFixture.Value(Call(fixture, 0));

                    Assert.Equal(new[] { "0" }, screen.Initialized.ToArray());
                    Assert.Equal("120", screen.StartFrame);
                }
            });
        }

        [Fact]
        public void MotionPlayingSwitchedOffIsRefusedWithoutMovingTheFrame()
        {
            OnSta(() =>
            {
                using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                using (Screen screen = new Screen(fixture, false, "-1"))
                {
                    Assert.Equal(ToolEnvelope.NotApplicable, ComposedScreenFixture.Code(Call(fixture, 10)));
                    Assert.Empty(screen.Initialized);
                    Assert.Equal("-1", screen.StartFrame);
                }
            });
        }

        [Fact]
        public void AClosedTransformViewIsRefused()
        {
            OnSta(() =>
            {
                using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                {
                    Assert.Equal(ToolEnvelope.NotApplicable, ComposedScreenFixture.Code(Call(fixture, 10)));
                }
            });
        }

        [Fact]
        public void AMissingNegativeOrNonIntegerFrameIsRefusedWithoutMovingTheFrame()
        {
            OnSta(() =>
            {
                using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                using (Screen screen = new Screen(fixture, true, "-1"))
                {
                    Assert.Equal(
                        ToolEnvelope.InvalidArgument,
                        ComposedScreenFixture.Code(fixture.Call(ToolName, ComposedScreenFixture.Arguments())));
                    Assert.Equal(ToolEnvelope.InvalidArgument, ComposedScreenFixture.Code(Call(fixture, -1)));
                    Assert.Equal(ToolEnvelope.InvalidArgument, ComposedScreenFixture.Code(Call(fixture, 1.5)));
                    Assert.Equal(ToolEnvelope.InvalidArgument, ComposedScreenFixture.Code(Call(fixture, "10")));
                    Assert.Empty(screen.Initialized);
                }
            });
        }

        private static IDictionary<string, object> Call(ComposedScreenFixture fixture, object frame)
        {
            return fixture.Call(
                ToolName, ComposedScreenFixture.Arguments(ComposedScreenFixture.Given("frame", frame)));
        }

        private static void OnSta(Action action)
        {
            Exception caught = null;
            Thread thread = new Thread(() =>
            {
                try
                {
                    action();
                }
                catch (Exception exception)
                {
                    caught = exception;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (caught != null)
            {
                throw new InvalidOperationException("STAのスレッドで落ちた。", caught);
            }
        }

        private sealed class Screen : IDisposable
        {
            private readonly Form _view;

            private readonly ToolStripTextBox _startFrame;

            internal Screen(ComposedScreenFixture fixture, bool motionPlaying, string startFrame)
            {
                _view = new Form
                {
                    Name = "TransformView",
                    ShowInTaskbar = false,
                    StartPosition = FormStartPosition.Manual,
                    Location = new Point(-32000, -32000),
                };
                MenuStrip strip = new MenuStrip { Name = "menuStrip1" };
                ToolStripMenuItem mode = new ToolStripMenuItem("モード(&M)") { Name = "MenuItem_Mode" };
                ToolStripMenuItem play = new ToolStripMenuItem("モーション再生") { Name = "MenuItem_MotionPlay", Checked = motionPlaying };
                ToolStripMenuItem node = new ToolStripMenuItem("再生開始フレーム位置(&S)") { Name = "MenuItem_MotionPlay_StartFrameNode" };
                _startFrame = new ToolStripTextBox { Name = "MenuItem_MotionPlay_StartFrame", Text = startFrame };
                node.DropDownItems.Add(_startFrame);
                ToolStripMenuItem init = new ToolStripMenuItem("再生フレーム位置を初期化(&I)") { Name = "MenuItem_MotionFrameInit" };
                init.Click += (sender, e) => Initialized.Add(_startFrame.Text);
                mode.DropDownItems.AddRange(new ToolStripItem[] { play, node, init });
                strip.Items.Add(mode);
                _view.MainMenuStrip = strip;
                _view.Controls.Add(strip);
                _view.Show();
                fixture.Forms.Add(_view);
            }

            /// <summary>「再生フレーム位置を初期化」が押されたときの、再生開始フレーム位置の欄の文字列。</summary>
            internal List<string> Initialized { get; } = new List<string>();

            internal string StartFrame
            {
                get { return _startFrame.Text; }
            }

            public void Dispose()
            {
                _view.Dispose();
            }
        }
    }
}
