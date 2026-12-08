using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Xunit;

namespace PmxEditorMcp.Tests
{
    [Collection(ModalWindowCollection.Name)]
    public sealed class EditorPressSavingItemTests : IDisposable
    {
        private readonly Func<string> _heldEditorFolder = EditorPressSavingItem.EditorFolder;

        private readonly Folder _editor = new Folder();

        public EditorPressSavingItemTests()
        {
            EditorPressSavingItem.EditorFolder = () => _editor.Root;
        }

        public void Dispose()
        {
            EditorPressSavingItem.EditorFolder = _heldEditorFolder;
            _editor.Dispose();
        }

        private string DefaultSetting
        {
            get { return Path.Combine(_editor.Root, "_data", "表示設定", "fx.xml"); }
        }

        [Fact]
        public void AnItemThatWritesToAFixedPlaceIsAFailureWhenTheFileIsNotWritten()
        {
            OnSta(() =>
            {
                using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                using (Screen screen = new Screen(fixture))
                {
                    screen.WriteNothing = true;

                    IDictionary<string, object> failed = Call(fixture, SaveDefault, null, true);

                    Assert.Equal(ToolEnvelope.OperationFailed, ComposedScreenFixture.Code(failed));
                    Assert.Contains("fx.xml", ComposedEditFixture.Message(failed));
                }
            });
        }

        [Fact]
        public void AnItemThatWritesToAFixedPlaceSucceedsWhenTheFileIsWritten()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DefaultSetting));
            File.WriteAllText(DefaultSetting, "前の中身");
            File.SetLastWriteTimeUtc(DefaultSetting, new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            OnSta(() =>
            {
                using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                using (Screen screen = new Screen(fixture))
                {
                    ComposedScreenFixture.Value(Call(fixture, SaveDefault, null, true));
                }
            });

            Assert.Equal(Screen.Written, File.ReadAllText(DefaultSetting));
        }

        private const string Window = "PmxViewForm.EffectView";

        private static readonly string[] SaveAs = { "menuStrip1", "MenuItem_File", "MenuItem_SaveAs" };

        private static readonly string[] SaveDefault = { "menuStrip1", "MenuItem_File", "MenuItem_SaveDefault" };

        private static readonly string[] Reload = { "menuStrip1", "MenuItem_File", "MenuItem_Reload" };

        private const string Asked = "エディタの文面と違う問い";

        private const string Caution = "エディタの文面と違う注意";

        [Fact]
        public void AMessageTheItemDoesNotExpectIsReturnedAsAFailureAndTheExistingFileIsKept()
        {
            using (Folder folder = new Folder())
            {
                string path = folder.Path("設定.xml");
                File.WriteAllText(path, "前の中身");
                OnSta(() =>
                {
                    using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                    using (Screen screen = new Screen(fixture))
                    {
                        screen.FailWithMessage = "保存に失敗しました.";

                        IDictionary<string, object> answered = Call(fixture, SaveAs, path, true);

                        Assert.Equal(ToolEnvelope.OperationFailed, ComposedScreenFixture.Code(answered));
                        Assert.Contains("保存に失敗しました.", ComposedEditFixture.Message(answered));
                    }
                });

                Assert.Equal("前の中身", File.ReadAllText(path));
                Assert.Equal(new[] { path }, Directory.GetFiles(folder.Root));
            }
        }

        [Fact]
        public void AWriteTheEditorBreaksOffAndSwallowsIsAFailureAndTheExistingFileIsKept()
        {
            using (Folder folder = new Folder())
            {
                string path = folder.Path("設定.xml");
                File.WriteAllText(path, "前の中身");
                OnSta(() =>
                {
                    using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                    using (Screen screen = new Screen(fixture))
                    {
                        screen.BreakPartway = true;

                        IDictionary<string, object> answered = Call(fixture, SaveAs, path, true);

                        Assert.Equal(ToolEnvelope.OperationFailed, ComposedScreenFixture.Code(answered));
                        Assert.Contains("ディスクがいっぱい", ComposedEditFixture.Message(answered));
                    }
                });

                Assert.Equal("前の中身", File.ReadAllText(path));
                Assert.Equal(new[] { path }, Directory.GetFiles(folder.Root));
            }
        }

        [Fact]
        public void AWriteBrokenOffToANewFileLeavesNoFileBehind()
        {
            using (Folder folder = new Folder())
            {
                string path = folder.Path("設定.xml");
                OnSta(() =>
                {
                    using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                    using (Screen screen = new Screen(fixture))
                    {
                        screen.BreakPartway = true;

                        IDictionary<string, object> answered = Call(fixture, SaveAs, path, true);

                        Assert.Equal(ToolEnvelope.OperationFailed, ComposedScreenFixture.Code(answered));
                    }
                });

                Assert.Empty(Directory.GetFiles(folder.Root));
            }
        }

        [Fact]
        public void AWriteBrokenOffInAFixedPlaceIsAFailureAndTheFileBeforeIsKept()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DefaultSetting));
            File.WriteAllText(DefaultSetting, "前の中身");
            File.SetLastWriteTimeUtc(DefaultSetting, new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            OnSta(() =>
            {
                using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                using (Screen screen = new Screen(fixture))
                {
                    screen.BreakPartway = true;

                    IDictionary<string, object> failed = Call(fixture, SaveDefault, null, true);

                    Assert.Equal(ToolEnvelope.OperationFailed, ComposedScreenFixture.Code(failed));
                }
            });

            Assert.Equal("前の中身", File.ReadAllText(DefaultSetting));
            Assert.Equal(new[] { DefaultSetting }, Directory.GetFiles(Path.GetDirectoryName(DefaultSetting)));
        }

        [Fact]
        public void AReadOnlyFileInAFixedPlaceIsReportedAsTheFailureAndLeftAsItWas()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DefaultSetting));
            File.WriteAllText(DefaultSetting, "前の中身");
            File.SetAttributes(DefaultSetting, FileAttributes.ReadOnly);
            try
            {
                OnSta(() =>
                {
                    using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                    using (Screen screen = new Screen(fixture))
                    {
                        screen.BreakPartway = true;

                        IDictionary<string, object> failed = Call(fixture, SaveDefault, null, true);

                        Assert.Equal(ToolEnvelope.OperationFailed, ComposedScreenFixture.Code(failed));
                        Assert.Contains("画面に出さずに続けた", ComposedEditFixture.Message(failed));
                    }
                });

                Assert.Equal("前の中身", File.ReadAllText(DefaultSetting));
                Assert.Equal(new[] { DefaultSetting }, Directory.GetFiles(Path.GetDirectoryName(DefaultSetting)));
            }
            finally
            {
                File.SetAttributes(DefaultSetting, FileAttributes.Normal);
            }
        }

        [Fact]
        public void AFileLeftUnwrittenCarriesWhatTheEditorThrewInside()
        {
            using (Folder folder = new Folder())
            {
                string path = folder.Path("設定.xml");
                OnSta(() =>
                {
                    using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                    using (Screen screen = new Screen(fixture))
                    {
                        screen.FailInside = true;

                        IDictionary<string, object> answered = Call(fixture, SaveAs, path, true);

                        Assert.Equal(ToolEnvelope.OperationFailed, ComposedScreenFixture.Code(answered));
                        string message = ComposedEditFixture.Message(answered);
                        Assert.Contains("書かなかった", message);
                        Assert.Contains("System.InvalidOperationException", message);
                        Assert.Contains("描き出せない0", message);
                    }
                });
            }
        }

        [Fact]
        public void ADialogThatNeverOpensCarriesWhatTheEditorThrewInside()
        {
            using (Folder folder = new Folder())
            {
                string path = folder.Path("設定.xml");
                OnSta(() =>
                {
                    using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                    using (Screen screen = new Screen(fixture))
                    {
                        screen.FailBeforeDialog = true;

                        IDictionary<string, object> answered = Call(fixture, SaveAs, path, true);

                        Assert.Equal(ToolEnvelope.OperationFailed, ComposedScreenFixture.Code(answered));
                        string message = ComposedEditFixture.Message(answered);
                        Assert.Contains("System.ArgumentException", message);
                        Assert.Contains("初めのフォルダを決められない", message);
                    }
                });
            }
        }

        private const string PoseWindow = "PmxViewForm.TransformView";

        private static readonly string[] SavePose = { "menuStrip1", "MenuItem_Edit", "MenuItem_Vpd", "MenuItem_Vpd_Save" };

        [Fact]
        public void SavingAPoseForAModelWithoutAFileIsRefusedBeforePressing()
        {
            using (Folder folder = new Folder())
            {
                string path = folder.Path("姿勢.vpd");
                OnSta(() =>
                {
                    using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                    using (PoseScreen screen = new PoseScreen(fixture))
                    {
                        fixture.Model.FilePath = string.Empty;

                        IDictionary<string, object> answered = Call(fixture, PoseWindow, SavePose, path, true);

                        Assert.Equal(ToolEnvelope.NotApplicable, ComposedScreenFixture.Code(answered));
                        Assert.Equal(
                            "押さなかった。この項目で保存するには、編集中のモデルがファイルのパスを持つことが要る。session_save_pmx_file で保存するか、session_open_pmx_file で開いてから呼ぶ。",
                            ComposedEditFixture.Message(answered));
                        Assert.Equal(0, screen.Presses);
                    }
                });
            }
        }

        [Fact]
        public void SavingAPoseWhileItsWindowIsClosedPointsToOpeningItFirst()
        {
            using (Folder folder = new Folder())
            {
                string path = folder.Path("姿勢.vpd");
                OnSta(() =>
                {
                    using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                    {
                        fixture.Model.FilePath = string.Empty;

                        IDictionary<string, object> answered = Call(fixture, PoseWindow, SavePose, path, true);

                        Assert.Equal(ToolEnvelope.NotApplicable, ComposedScreenFixture.Code(answered));
                        Assert.Contains(UiOpenWindow.ToolName, ComposedEditFixture.Message(answered));
                    }
                });
            }
        }

        [Fact]
        public void SavingAPoseForAModelWithAFilePresses()
        {
            using (Folder folder = new Folder())
            {
                string path = folder.Path("姿勢.vpd");
                OnSta(() =>
                {
                    using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                    using (PoseScreen screen = new PoseScreen(fixture))
                    {
                        fixture.Model.FilePath = folder.Path("モデル.pmx");

                        Call(fixture, PoseWindow, SavePose, path, true);

                        Assert.Equal(1, screen.Presses);
                    }
                });
            }
        }

        [Fact]
        public void OnlyTheFirstOfManyExceptionsThrownInsideAreCarriedAndTheRestAreCounted()
        {
            using (Folder folder = new Folder())
            {
                string path = folder.Path("設定.xml");
                OnSta(() =>
                {
                    using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                    using (Screen screen = new Screen(fixture))
                    {
                        screen.FailInside = true;
                        screen.FailuresInside = 7;

                        string message = ComposedEditFixture.Message(Call(fixture, SaveAs, path, true));

                        Assert.Contains("描き出せない0", message);
                        Assert.Contains("描き出せない4", message);
                        Assert.DoesNotContain("描き出せない5", message);
                        Assert.Contains("ほか2件", message);
                    }
                });
            }
        }

        [Fact]
        public void APromptAnotherWindowShowsIsRefusedWithoutPressing()
        {
            OnSta(() =>
            {
                using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                using (Screen screen = new Screen(fixture))
                using (Form other = Offscreen("ほかのウィンドウ"))
                using (Form asking = Offscreen("確認"))
                {
                    other.Show();
                    asking.Show(other);
                    EnableWindow(other.Handle, false);

                    Assert.Equal(
                        ToolEnvelope.NotApplicable, ComposedScreenFixture.Code(Call(fixture, SaveDefault, null, true)));
                    Assert.Empty(screen.Answers);
                }
            });
        }

        [Fact]
        public void TheExportAnswersTheSizeFormAfterTheSaveDialog()
        {
            using (Folder folder = new Folder())
            {
                string path = folder.Path("書き出し.x");
                OnSta(() =>
                {
                    using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                    using (Form main = Offscreen("PmxForm"))
                    {
                        main.Name = "PmxForm";
                        List<DialogResult> sized = new List<DialogResult>();
                        Item(main, Export, () =>
                        {
                            string chosen = Chosen();
                            if (chosen == null)
                            {
                                return;
                            }

                            using (Form size = Offscreen("エディタの題と違う題"))
                            {
                                size.Name = "ExportForm";
                                size.Controls.Add(new Button { Name = "btnCancel", Text = "やめる", DialogResult = DialogResult.Cancel });
                                size.Controls.Add(new Button
                                {
                                    Name = "btnOK",
                                    Text = "決める",
                                    DialogResult = DialogResult.OK,
                                    Location = new Point(80, 0),
                                });
                                sized.Add(size.ShowDialog(main));
                            }

                            File.WriteAllText(chosen, Screen.Written);
                        });
                        main.Show();
                        fixture.Forms.Add(main);

                        ComposedScreenFixture.Value(Call(fixture, "PmxEditor.PmxForm", Export, path, true));

                        Assert.Equal(new[] { DialogResult.OK }, sized);
                    }
                });

                Assert.Equal(Screen.Written, File.ReadAllText(path));
            }
        }

        [Theory]
        [InlineData("書き出し.pmx", "session_save_pmx_file")]
        [InlineData("書き出し.PMD", "session_save_pmd_file")]
        [InlineData("書き出し.pmx ", "session_save_pmx_file")]
        public void AnExportThatTheSdkCanWriteIsRefusedAndTheToolIsNamed(string name, string tool)
        {
            using (Folder folder = new Folder())
            {
                OnSta(() =>
                {
                    using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                    using (Form main = Offscreen("PmxForm"))
                    {
                        main.Name = "PmxForm";
                        int pressed = 0;
                        Item(main, Export, () => pressed++);
                        main.Show();
                        fixture.Forms.Add(main);

                        IDictionary<string, object> refused =
                            Call(fixture, "PmxEditor.PmxForm", Export, folder.Path(name), true);

                        Assert.Equal(ToolEnvelope.NotApplicable, ComposedScreenFixture.Code(refused));
                        Assert.Contains(tool, ComposedEditFixture.Message(refused));
                        Assert.Equal(0, pressed);
                    }
                });
            }
        }

        [Fact]
        public void AnItemThatWritesTheClipboardWhileAutoCopyIsOnIsRefusedWithoutPressing()
        {
            using (Folder folder = new Folder())
            {
                OnSta(() =>
                {
                    using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                    using (Form view = Offscreen("CsvElementView"))
                    {
                        view.Name = "CsvElementView";
                        int pressed = 0;
                        Item(view, SaveCsv, () => pressed++);
                        Item(view, AutoCopy, () => { });
                        AutoCopyItem(view).Checked = true;
                        view.Show();
                        fixture.Forms.Add(view);

                        IDictionary<string, object> refused =
                            Call(fixture, CsvWindow, SaveCsv, folder.Path("一覧.csv"), true);

                        Assert.Equal(ToolEnvelope.NotApplicable, ComposedScreenFixture.Code(refused));
                        Assert.Equal(0, pressed);
                    }
                });

                Assert.Empty(Directory.GetFiles(folder.Root));
            }
        }

        [Fact]
        public void AnItemThatWritesTheClipboardOnlyWithAutoCopyIsPressedWhileAutoCopyIsOff()
        {
            using (Folder folder = new Folder())
            {
                string path = folder.Path("一覧.csv");
                OnSta(() =>
                {
                    using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                    using (Form view = Offscreen("CsvElementView"))
                    {
                        view.Name = "CsvElementView";
                        Item(view, SaveCsv, () =>
                        {
                            string chosen = Chosen();
                            if (chosen != null)
                            {
                                File.WriteAllText(chosen, Screen.Written);
                            }
                        });
                        Item(view, AutoCopy, () => { });
                        AutoCopyItem(view).Checked = false;
                        view.Show();
                        fixture.Forms.Add(view);

                        ComposedScreenFixture.Value(Call(fixture, CsvWindow, SaveCsv, path, true));
                    }
                });

                Assert.Equal(Screen.Written, File.ReadAllText(path));
            }
        }

        private const string CsvWindow = "PmxEditor.CsvElementView";

        private static readonly string[] SaveCsv = { "menuStrip1", "MenuItem_File", "MenuItem_SaveCsv" };

        private static readonly string[] AutoCopy = { "menuStrip1", "MenuItem_File", "MenuItem_AutoCopy" };

        private static ToolStripMenuItem AutoCopyItem(Form view)
        {
            return (ToolStripMenuItem)view.Controls.OfType<MenuStrip>().Single()
                .Items.Find(AutoCopy[AutoCopy.Length - 1], true).Single();
        }

        [Fact]
        public void ANoticeIsAgreedAndReturnedButAMotionFileLeftCutShortIsAFailureThatKeepsTheFileBefore()
        {
            using (Folder folder = new Folder())
            {
                string path = folder.Path("非物理化.vmd");
                OnSta(() =>
                {
                    using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                    using (Form view = Offscreen("VMDViewForm"))
                    {
                        view.Name = "VMDViewForm";
                        bool cut = false;
                        Item(view, SaveFixVmd, () =>
                        {
                            MessageBox.Show(Caution, "注意", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
                            string chosen = Chosen();
                            if (chosen == null)
                            {
                                return;
                            }

                            if (cut)
                            {
                                File.WriteAllBytes(chosen, Motion.Take(Motion.Length - 1).ToArray());
                                MessageBox.Show("保存に失敗しました.", "結果", MessageBoxButtons.OK);

                                return;
                            }

                            File.WriteAllBytes(chosen, Motion);
                            MessageBox.Show("保存完了", "結果", MessageBoxButtons.OK);
                        });
                        view.Show();
                        fixture.Forms.Add(view);

                        IDictionary<string, object> value = ComposedScreenFixture.Value(
                            Call(fixture, "VmdViewLib.VMDViewForm", SaveFixVmd, path, true));
                        Assert.Equal(
                            new[] { Caution, "保存完了" }, ((IEnumerable<object>)value["messages"]).Cast<string>());
                        Assert.Equal(Motion, File.ReadAllBytes(path));

                        cut = true;
                        IDictionary<string, object> answered =
                            Call(fixture, "VmdViewLib.VMDViewForm", SaveFixVmd, path, true);
                        Assert.Equal(ToolEnvelope.OperationFailed, ComposedScreenFixture.Code(answered));
                        Assert.Contains("VMD", ComposedEditFixture.Message(answered));
                        Assert.Contains("保存に失敗しました.", ComposedEditFixture.Message(answered));
                    }
                });

                Assert.Equal(Motion, File.ReadAllBytes(path));
            }
        }

        [Fact]
        public void ACautionBeyondWhatTheItemMayShowIsReturnedAsAFailure()
        {
            using (Folder folder = new Folder())
            {
                OnSta(() =>
                {
                    using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                    using (Form view = Offscreen("VMDViewForm"))
                    {
                        view.Name = "VMDViewForm";
                        Item(view, SaveFixVmd, () =>
                        {
                            MessageBox.Show(Caution, "注意", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
                            MessageBox.Show("二つ目の注意", "注意", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
                        });
                        view.Show();
                        fixture.Forms.Add(view);

                        IDictionary<string, object> answered =
                            Call(fixture, "VmdViewLib.VMDViewForm", SaveFixVmd, folder.Path("非物理化.vmd"), true);

                        Assert.Equal(ToolEnvelope.OperationFailed, ComposedScreenFixture.Code(answered));
                        Assert.StartsWith("エディタがダイアログを出したので閉じた", ComposedEditFixture.Message(answered));
                        Assert.Contains("二つ目の注意", ComposedEditFixture.Message(answered));
                        Assert.Contains(Caution, ComposedEditFixture.Message(answered));
                    }
                });
            }
        }

        [Fact]
        public void EveryItemTheToolPressesWritesAFileInTheCatalog()
        {
            foreach (string item in EditorPressSavingItem.Items)
            {
                string[] parts = item.Split('|');
                IDictionary<string, object> node = UiStructureCatalog.Node(
                    UiStructureCatalog.Window(parts[0]), UiStructureCatalog.RootName);
                foreach (string step in parts[1].Split('/'))
                {
                    node = node == null ? null : UiStructureCatalog.Child(node, step);
                }

                Assert.True(node != null, "台帳に無い項目: " + item);
                Assert.Equal("overwrite", UiStructureCatalog.Text(node, UiStructureCatalog.DangerName));
            }
        }

        [Fact]
        public void AnExistingFileIsReplacedByWhatTheEditorWritesToTheGivenFileItself()
        {
            using (Folder folder = new Folder())
            {
                string path = folder.Path("設定.xml");
                File.WriteAllText(path, "前の中身");
                OnSta(() =>
                {
                    using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                    using (Screen screen = new Screen(fixture))
                    {
                        ComposedScreenFixture.Value(Call(fixture, SaveAs, path, true));

                        Assert.Equal(1, screen.Saves);
                        Assert.Equal(new[] { path }, screen.Chosen);
                    }
                });

                Assert.Equal(Screen.Written, File.ReadAllText(path));
                Assert.Equal(new[] { path }, Directory.GetFiles(folder.Root));
            }
        }

        [Fact]
        public void AFileGivenWithForwardSlashesIsWrittenWhereItPoints()
        {
            using (Folder folder = new Folder())
            {
                string path = folder.Path("設定.xml");
                OnSta(() =>
                {
                    using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                    using (Screen screen = new Screen(fixture))
                    {
                        ComposedScreenFixture.Value(Call(fixture, SaveAs, path.Replace('\\', '/'), true));

                        Assert.Equal(new[] { path }, screen.Chosen);
                    }
                });

                Assert.Equal(Screen.Written, File.ReadAllText(path));
            }
        }

        [Fact]
        public void TheSaveDialogIsAnsweredWithoutShowingOnTheScreen()
        {
            using (Folder folder = new Folder())
            {
                string path = folder.Path("設定.xml");
                OnSta(() =>
                {
                    using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                    using (Screen screen = new Screen(fixture))
                    using (DialogSightings sightings = new DialogSightings())
                    {
                        ComposedScreenFixture.Value(Call(fixture, SaveAs, path, true));

                        Assert.Equal(0, sightings.Opaque);
                        Assert.NotEqual(0, sightings.Transparent);
                    }
                });

                Assert.Equal(Screen.Written, File.ReadAllText(path));
            }
        }

        [Fact]
        public void AConfirmationIsAgreedWithoutShowingOnTheScreen()
        {
            OnSta(() =>
            {
                using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                using (Screen screen = new Screen(fixture))
                using (DialogSightings sightings = new DialogSightings())
                {
                    ComposedScreenFixture.Value(Call(fixture, SaveDefault, null, true));

                    Assert.Equal(0, sightings.Opaque);
                    Assert.NotEqual(0, sightings.Transparent);
                }
            });
        }

        [Fact]
        public void AConfirmationTheItemAsksIsAgreedAndReturned()
        {
            OnSta(() =>
            {
                using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                using (Screen screen = new Screen(fixture))
                {
                    IDictionary<string, object> value = ComposedScreenFixture.Value(Call(fixture, SaveDefault, null, true));

                    Assert.Equal(new[] { DialogResult.Yes }, screen.Answers);
                    Assert.Equal(new[] { Asked }, ((IEnumerable<object>)value["messages"]).Cast<string>());
                }
            });
        }

        [Fact]
        public void AQuestionTheItemDoesNotExpectIsAnsweredNoAndReturnedAsAFailure()
        {
            OnSta(() =>
            {
                using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                using (Screen screen = new Screen(fixture))
                {
                    screen.Further = "ほかの設定も書き換えますか？";

                    IDictionary<string, object> answered = Call(fixture, SaveDefault, null, true);

                    Assert.Equal(ToolEnvelope.OperationFailed, ComposedScreenFixture.Code(answered));
                    Assert.Contains(Asked, ComposedEditFixture.Message(answered));
                    Assert.Contains("ほかの設定も書き換えますか？", ComposedEditFixture.Message(answered));
                    Assert.Equal(new[] { DialogResult.Yes, DialogResult.No }, screen.Answers);
                }
            });
        }

        [Fact]
        public void ACallWithoutConfirmIsRefusedWithoutPressing()
        {
            OnSta(() =>
            {
                using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                using (Screen screen = new Screen(fixture))
                {
                    Assert.Equal(
                        ToolEnvelope.ConfirmRequired,
                        ComposedScreenFixture.Code(Call(fixture, SaveDefault, null, false)));
                    Assert.Empty(screen.Answers);
                }
            });
        }

        [Fact]
        public void AnItemThatDoesNotWriteAFileIsRefused()
        {
            OnSta(() =>
            {
                using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                using (Screen screen = new Screen(fixture))
                {
                    Assert.Equal(
                        ToolEnvelope.NotApplicable, ComposedScreenFixture.Code(Call(fixture, Reload, null, true)));
                    Assert.Equal(0, screen.Reloads);
                }
            });
        }

        [Fact]
        public void TheFileIsGivenExactlyWhenTheItemAsksForOne()
        {
            using (Folder folder = new Folder())
            {
                OnSta(() =>
                {
                    using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                    using (Screen screen = new Screen(fixture))
                    {
                        Assert.Equal(
                            ToolEnvelope.InvalidArgument,
                            ComposedScreenFixture.Code(Call(fixture, SaveAs, null, true)));
                        Assert.Equal(
                            ToolEnvelope.InvalidArgument,
                            ComposedScreenFixture.Code(Call(fixture, SaveAs, "設定.xml", true)));
                        Assert.Equal(
                            ToolEnvelope.InvalidArgument,
                            ComposedScreenFixture.Code(Call(fixture, SaveAs, folder.Path("無い\\設定.xml"), true)));
                        Assert.Equal(
                            ToolEnvelope.InvalidArgument,
                            ComposedScreenFixture.Code(Call(fixture, SaveAs, folder.Root.Substring(0, 2) + "設定.xml", true)));
                        Assert.Equal(
                            ToolEnvelope.InvalidArgument,
                            ComposedScreenFixture.Code(Call(fixture, SaveAs, folder.Root.Substring(2) + "\\設定.xml", true)));
                        Assert.Equal(
                            ToolEnvelope.InvalidArgument,
                            ComposedScreenFixture.Code(Call(fixture, SaveAs, folder.Path("設定"), true)));
                        Assert.Equal(
                            ToolEnvelope.InvalidArgument,
                            ComposedScreenFixture.Code(Call(fixture, SaveAs, folder.Path("設:定.xml"), true)));
                        Assert.Equal(
                            ToolEnvelope.InvalidArgument,
                            ComposedScreenFixture.Code(Call(fixture, SaveAs, folder.Path("設定.xml."), true)));
                        Assert.Equal(
                            ToolEnvelope.InvalidArgument,
                            ComposedScreenFixture.Code(Call(fixture, SaveAs, folder.Path("設定. "), true)));
                        Assert.Equal(
                            ToolEnvelope.InvalidArgument,
                            ComposedScreenFixture.Code(Call(fixture, SaveAs, @"\\?\" + folder.Root + "/設定.xml", true)));
                        Assert.Equal(
                            ToolEnvelope.InvalidArgument,
                            ComposedScreenFixture.Code(Call(fixture, SaveDefault, folder.Path("設定.xml"), true)));
                        Assert.Equal(0, screen.Saves);
                        Assert.Empty(screen.Answers);
                    }
                });
            }
        }

        [Fact]
        public void AClosedWindowIsRefused()
        {
            OnSta(() =>
            {
                using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                {
                    Assert.Equal(
                        ToolEnvelope.NotApplicable, ComposedScreenFixture.Code(Call(fixture, SaveDefault, null, true)));
                }
            });
        }

        [Fact]
        public void TheEditorWritingNothingIsAFailure()
        {
            using (Folder folder = new Folder())
            {
                OnSta(() =>
                {
                    using (ComposedScreenFixture fixture = new ComposedScreenFixture())
                    using (Screen screen = new Screen(fixture))
                    {
                        screen.WriteNothing = true;

                        Assert.Equal(
                            ToolEnvelope.OperationFailed,
                            ComposedScreenFixture.Code(Call(fixture, SaveAs, folder.Path("設定.xml"), true)));
                        Assert.Equal(1, screen.Saves);
                    }
                });

                Assert.Empty(Directory.GetFiles(folder.Root));
            }
        }

        private static readonly string[] Export = { "menuStrip1", "MenuItem_File", "MenuItem_Export" };

        private static readonly string[] SaveFixVmd = { "menuStrip1", "MenuItem_File", "MenuItem_SaveFixVmd" };

        private static readonly byte[] Motion =
            VmdSamples.Bytes(visibleIkThird: false, bones: 1, morphs: 1, cameras: 0, iks: 0);

        private static IDictionary<string, object> Call(
            ComposedScreenFixture fixture, string[] path, string file, bool confirm)
        {
            return Call(fixture, Window, path, file, confirm);
        }

        private static IDictionary<string, object> Call(
            ComposedScreenFixture fixture, string window, string[] path, string file, bool confirm)
        {
            List<KeyValuePair<string, object>> given = new List<KeyValuePair<string, object>>
            {
                ComposedScreenFixture.Given("window", window),
                ComposedScreenFixture.Given("path", path.Cast<object>().ToArray()),
                ComposedScreenFixture.Given("confirm", confirm),
            };
            if (file != null)
            {
                given.Add(ComposedScreenFixture.Given("file", file));
            }

            return fixture.Call(EditorPressSavingItem.ToolName, ComposedScreenFixture.Arguments(given.ToArray()));
        }

        /// <summary>保存のダイアログを持ち主なしで出し、選ばれた名前を返す。キャンセルされたら null。</summary>
        private static string Chosen()
        {
            using (SaveFileDialog dialog = new SaveFileDialog { Filter = "すべて(*.*)|*.*", InitialDirectory = DialogStartFolder.Path })
            {
                return dialog.ShowDialog() == DialogResult.OK ? dialog.FileName : null;
            }
        }

        private static void Item(Form form, string[] path, Action click)
        {
            MenuStrip strip = form.Controls.OfType<MenuStrip>().FirstOrDefault();
            if (strip == null)
            {
                strip = new MenuStrip { Name = path[0] };
                form.Controls.Add(strip);
            }

            ToolStripItemCollection items = strip.Items;
            ToolStripMenuItem at = null;
            foreach (string step in path.Skip(1))
            {
                at = items.OfType<ToolStripMenuItem>().FirstOrDefault(i => i.Name == step);
                if (at == null)
                {
                    at = new ToolStripMenuItem(step) { Name = step };
                    items.Add(at);
                }

                items = at.DropDownItems;
            }

            at.Click += (sender, e) => click();
        }

        private static Form Offscreen(string text)
        {
            return new Form
            {
                Text = text,
                ShowInTaskbar = false,
                StartPosition = FormStartPosition.Manual,
                Location = new Point(-32000, -32000),
            };
        }

        [DllImport("user32.dll")]
        private static extern bool EnableWindow(IntPtr window, bool enable);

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
            thread.IsBackground = true;
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "表示が閉じられず、STAのスレッドが終わらなかった。");
            if (caught != null)
            {
                throw new InvalidOperationException("STAのスレッドで落ちた。", caught);
            }
        }

        private sealed class Folder : IDisposable
        {
            internal Folder()
            {
                Root = System.IO.Path.Combine(
                    System.IO.Path.GetTempPath(), "pmx-editor-mcp-tests", Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Root);
            }

            internal string Root { get; }

            internal string Path(string name)
            {
                return System.IO.Path.Combine(Root, name);
            }

            public void Dispose()
            {
                Directory.Delete(Root, true);
            }
        }

        private sealed class PoseScreen : IDisposable
        {
            private readonly Form _view;

            internal PoseScreen(ComposedScreenFixture fixture)
            {
                _view = new Form
                {
                    Name = "TransformView",
                    ShowInTaskbar = false,
                    StartPosition = FormStartPosition.Manual,
                    Location = new Point(-32000, -32000),
                };
                ToolStripMenuItem save = new ToolStripMenuItem("VPD保存") { Name = SavePose[3] };
                save.Click += (sender, e) => Presses++;
                ToolStripMenuItem vpd = new ToolStripMenuItem("VPD") { Name = SavePose[2] };
                vpd.DropDownItems.Add(save);
                ToolStripMenuItem edit = new ToolStripMenuItem("編集") { Name = SavePose[1] };
                edit.DropDownItems.Add(vpd);
                MenuStrip strip = new MenuStrip { Name = SavePose[0] };
                strip.Items.Add(edit);
                _view.Controls.Add(strip);
                _view.Show();
                fixture.Forms.Add(_view);
            }

            internal int Presses { get; private set; }

            public void Dispose()
            {
                _view.Dispose();
            }
        }

        private sealed class Screen : IDisposable
        {
            internal const string Written = "表示の設定";

            private readonly Form _view;

            internal Screen(ComposedScreenFixture fixture)
            {
                _view = new Form
                {
                    Name = "EffectView",
                    ShowInTaskbar = false,
                    StartPosition = FormStartPosition.Manual,
                    Location = new Point(-32000, -32000),
                };
                ToolStripMenuItem saveAs = new ToolStripMenuItem("設定の保存") { Name = "MenuItem_SaveAs" };
                saveAs.Click += (sender, e) => Save();
                ToolStripMenuItem saveDefault = new ToolStripMenuItem("標準設定へ保存") { Name = "MenuItem_SaveDefault" };
                saveDefault.Click += (sender, e) => SaveToDefault();
                ToolStripMenuItem reload = new ToolStripMenuItem("設定の読み込み") { Name = "MenuItem_Reload" };
                reload.Click += (sender, e) => Reloads++;
                ToolStripMenuItem menu = new ToolStripMenuItem("ファイル") { Name = "MenuItem_File" };
                menu.DropDownItems.Add(saveAs);
                menu.DropDownItems.Add(saveDefault);
                menu.DropDownItems.Add(reload);
                MenuStrip strip = new MenuStrip { Name = "menuStrip1" };
                strip.Items.Add(menu);
                _view.Controls.Add(strip);
                _view.Show();
                fixture.Forms.Add(_view);
            }

            internal int Saves { get; private set; }

            internal int Reloads { get; private set; }

            internal List<DialogResult> Answers { get; } = new List<DialogResult>();

            internal List<string> Chosen { get; } = new List<string>();

            internal string FailWithMessage { get; set; }

            internal string Further { get; set; }

            internal bool WriteNothing { get; set; }

            internal bool BreakPartway { get; set; }

            internal bool FailInside { get; set; }

            internal bool FailBeforeDialog { get; set; }

            internal int FailuresInside { get; set; } = 1;

            public void Dispose()
            {
                _view.Dispose();
            }

            private void Save()
            {
                Saves++;
                if (FailBeforeDialog)
                {
                    try
                    {
                        throw new ArgumentException("初めのフォルダを決められない");
                    }
                    catch (Exception)
                    {
                    }

                    return;
                }

                using (SaveFileDialog dialog = new SaveFileDialog { Filter = "XML(*.xml)|*.xml", InitialDirectory = DialogStartFolder.Path })
                {
                    if (dialog.ShowDialog() != DialogResult.OK)
                    {
                        return;
                    }

                    if (FailWithMessage != null)
                    {
                        MessageBox.Show(FailWithMessage, "エラー", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);

                        return;
                    }

                    Chosen.Add(dialog.FileName);
                    if (FailInside)
                    {
                        for (int at = 0; at < FailuresInside; at++)
                        {
                            try
                            {
                                throw new InvalidOperationException("描き出せない" + at);
                            }
                            catch (Exception)
                            {
                            }
                        }

                        return;
                    }

                    if (BreakPartway)
                    {
                        try
                        {
                            File.WriteAllText(dialog.FileName, "書きかけ");
                            throw new IOException("ディスクがいっぱい");
                        }
                        catch (Exception)
                        {
                        }

                        return;
                    }

                    if (!WriteNothing)
                    {
                        File.WriteAllText(dialog.FileName, Written);
                    }
                }
            }

            private void SaveToDefault()
            {
                Answers.Add(MessageBox.Show(Asked, "確認", MessageBoxButtons.YesNo, MessageBoxIcon.Question));
                if (Further != null)
                {
                    Answers.Add(MessageBox.Show(Further, "確認", MessageBoxButtons.YesNo, MessageBoxIcon.Question));
                }

                if (WriteNothing || Answers.Any(answer => answer != DialogResult.Yes))
                {
                    return;
                }

                string target = Path.Combine(EditorPressSavingItem.EditorFolder(), "_data", "表示設定", "fx.xml");
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                if (BreakPartway)
                {
                    try
                    {
                        File.WriteAllText(target, "書きかけ");
                        throw new IOException("ディスクがいっぱい");
                    }
                    catch (Exception)
                    {
                    }

                    return;
                }

                File.WriteAllText(target, Written);
            }
        }
    }
}
