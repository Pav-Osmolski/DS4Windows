using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml.Linq;
using DS4WinWPF;
using DS4WinWPF.DS4Forms;
using DS4WinWPF.DS4Forms.Themes;
using DS4Windows;

namespace DS4WindowsTests;

[TestClass]
public sealed class LogPageLayoutTests
{
    private static readonly string[] PlaybackLabels =
    {
        "Auto (Recommended)", "128 (Maximum buffer)", "96 (Larger buffer)", "80 (If audio skips)",
        "64 (Balanced)", "48 (Low latency)", "32 (Audio may skip)"
    };

    [TestMethod]
    [DataRow("DarkTheme", 600d)]
    [DataRow("DefaultTheme", 600d)]
    [DataRow("DarkTheme", 900d)]
    [DataRow("DefaultTheme", 900d)]
    public void LogToolsRemainReachableWithoutSqueezingTheVirtualizedList(string theme, double width)
    {
        Exception failure = null;
        Action thread = () =>
        {
            try
            {
                DockPanel root = Load(theme);
                var list = (ListView)root.FindName("logListView");
                using var scroller = new LogViewAutoScroller(list);
                using var host = HostLog(root, width, 480);
                list.ItemsSource = Enumerable.Range(0, 40).Select(i => new LogItem
                {
                    Datetime = new DateTime(2026, 10, 18, 12, 0, 0).AddSeconds(i),
                    Message = "DS4Windows diagnostic log example " + i
                }).ToArray();
                var retention = (ComboBox)root.FindName("logRetentionCombo");
                retention.ItemsSource = new[] { 1, 7, 14, 30, 90 };
                retention.SelectedItem = 30;
                root.Measure(new Size(width, 480));
                root.Arrange(new Rect(0, 0, width, 480));
                root.UpdateLayout();
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
                root.UpdateLayout();
                Assert.IsTrue(list.ActualHeight >= 200, $"{theme}/{width}: only {list.ActualHeight} pixels remain for log entries.");
                Assert.IsTrue(VirtualizingPanel.GetIsVirtualizing(list));
                var clearLogs = (Button)root.FindName("clearStoredLogsBtn");
                var captureHelp = (Button)root.FindName("viiperDebugHelpBtn");
                var actions = (WrapPanel)clearLogs.Parent;
                Assert.AreSame(actions, captureHelp.Parent);
                Assert.AreEqual(actions.Children.IndexOf(clearLogs) + 1, actions.Children.IndexOf(captureHelp));
                var tools = captureHelp.ContextMenu.Items.OfType<MenuItem>().ToArray();
                CollectionAssert.AreEqual(new[] { "Capture instructions", "Log colour palette", "Start haptics capture",
                    "Capture timed vibration pulses", "Export diagnostic ZIP", "Advanced diagnostics" },
                    tools.Select(item => (string)item.Header).ToArray());
                CollectionAssert.AreEqual(new[] { "Start haptics and Windows timing (administrator)",
                    "Bluetooth playback depth", "Benchmark grip latency" },
                    tools.Last().Items.OfType<MenuItem>().Select(item => (string)item.Header).ToArray());
                var depths = tools.Last().Items.OfType<MenuItem>().Single(item => item.Name == "hapticsDepthMenuItem");
                CollectionAssert.AreEqual(PlaybackLabels.Skip(1).ToArray(),
                    depths.Items.OfType<MenuItem>().Skip(1).Select(item => (string)item.Header).ToArray());
                foreach (string name in new[] { "openLogFolderBtn", "reportIssueBtn", "clearStoredLogsBtn", "copyLogBtn", "exportLogBtn", "clearLogBtn", "logVerboseCk", "logRetentionCombo", "viiperDebugLoggingCk", "viiperDebugHelpBtn", "controllerTimingCapture", "copyControllerTimingBtn" })
                {
                    var element = (FrameworkElement)root.FindName(name);
                    Point point = element.TranslatePoint(new Point(), root);
                    Assert.IsTrue(element.ActualHeight >= 20 && point.X >= -1 && point.X + element.ActualWidth <= width + 1 &&
                        point.Y >= -1 && point.Y + element.ActualHeight <= 481, $"{name} is clipped at {theme}/{width}.");
                }
                SaveLayout(root, $"Log-{theme}-{width}");
                list.ItemsSource = null;
            }
            catch (Exception exception) { failure = exception; }

        };
        HeadlessWpfDispatcher.Invoke(thread);
        if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
    }

    [TestMethod]
    [DataRow("DarkTheme", "en-US", 12d)]
    [DataRow("DefaultTheme", "en-US", 12d)]
    [DataRow("DarkTheme", "de-DE", 14d)]
    [DataRow("DefaultTheme", "en-US", 16d)]
    public void TimeColumnFitsTheWidestTimestampWithoutShiftingOrUndoingAResize(string theme, string language, double size)
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            DockPanel root = Load(theme);
            root.Language = XmlLanguage.GetLanguage(language);
            TextElement.SetFontSize(root, size);
            var list = (ListView)root.FindName("logListView");
            using var scroller = new LogViewAutoScroller(list);
            list.Items.Add(new LogItem { Datetime = new DateTime(2026, 1, 1, 7, 45, 44), Message = "Starting" });
            using var host = HostLog(root, 760, 480);
            void Layout()
            {
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
                root.UpdateLayout();
            }
            Layout();
            var time = ((GridView)list.View).Columns[0];
            double initial = time.ActualWidth;
            double widest = 0;
            foreach (int hour in new[] { 7, 10, 19, 22 })
            {
                var item = new LogItem { Datetime = new DateTime(2026, 12, 26, hour, 45, 44), Message = "Connected" };
                list.Items.Add(item);
                Layout();
                Assert.AreEqual(initial, time.ActualWidth, 0.01);
                // Measure the real timestamp template without a width constraint.
                var cell = (TextBlock)time.CellTemplate.LoadContent();
                cell.Language = list.Language;
                cell.FontFamily = list.FontFamily;
                cell.FontSize = list.FontSize;
                cell.DataContext = item;
                ((Canvas)host.RootVisual).Children.Add(cell);
                Layout();
                Assert.IsFalse(string.IsNullOrEmpty(cell.Text));
                widest = Math.Max(widest, cell.DesiredSize.Width);
            }
            // The row presenter adds 6 units either side of the cell's own margins.
            Assert.IsTrue(initial >= widest + 11 && initial <= widest + 14,
                $"Time uses {initial} for a {widest} cell plus 12 units of presenter padding.");
            SaveLayout(root, $"Time-{theme}-{language}-{size}");
            time.Width = initial + 25;
            list.Visibility = Visibility.Collapsed;
            list.Visibility = Visibility.Visible;
            Layout();
            Assert.AreEqual(initial + 25, time.ActualWidth, 0.01);
        });
    }

    [TestMethod]
    [DataRow("DarkTheme", false, false)]
    [DataRow("DarkTheme", true, false)]
    [DataRow("DarkTheme", false, true)]
    [DataRow("DarkTheme", true, true)]
    [DataRow("DefaultTheme", false, false)]
    [DataRow("DefaultTheme", true, false)]
    [DataRow("DefaultTheme", false, true)]
    [DataRow("DefaultTheme", true, true)]
    public void LogFrameAndHeaderStayAlignedWithEitherScrollbar(string theme, bool vertical, bool horizontal)
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            DockPanel root = Load(theme);
            var list = (ListView)root.FindName("logListView");
            foreach (int i in Enumerable.Range(0, vertical ? 90 : 1))
            {
                list.Items.Add(new LogItem
                {
                    Datetime = new DateTime(2026, 12, 26, 9, 55, 12).AddSeconds(i),
                    Message = horizontal && i == 40 ? new string('W', 220) : "Connected"
                });
            }
            using var host = HostLog(root, 760, 530);
            using var scroller = new LogViewAutoScroller(list);
            void Layout()
            {
                root.UpdateLayout();
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
                root.UpdateLayout();
            }
            Layout();
            var viewer = (ScrollViewer)list.Template.FindName("PART_ScrollViewer", list);
            var header = (Border)viewer.Template.FindName("LogHeader", viewer);
            var headerView = (ScrollViewer)header.Child;
            var vBar = (ScrollBar)viewer.Template.FindName("PART_VerticalScrollBar", viewer);
            var hBar = (ScrollBar)viewer.Template.FindName("PART_HorizontalScrollBar", viewer);
            if (horizontal)
            {
                var latest = new LogItem
                {
                    Datetime = new DateTime(2026, 12, 26, 9, 57, 12),
                    Message = "VIIPER diagnostics " + new string('W', 100)
                };
                list.Items.Add(latest);
                Layout();
            }
            Rect Bounds(FrameworkElement part) => new(part.TranslatePoint(new Point(), list), part.RenderSize);
            Assert.AreEqual(vertical, vBar.Visibility == Visibility.Visible);
            Assert.AreEqual(horizontal, hBar.Visibility == Visibility.Visible);
            Assert.AreEqual(0d, Bounds((Button)root.FindName("copyLogBtn")).Left, 0.01);
            Assert.AreEqual(list.ActualWidth, Bounds((Button)root.FindName("clearLogBtn")).Right, 0.01);
            double scale = VisualTreeHelper.GetDpi(list).DpiScaleX;
            int Px(double value) => (int)Math.Round(scale * value);
            int edge = Px(1);
            Assert.AreEqual(edge, Px(Bounds(header).Left));
            Assert.AreEqual(Px(vertical ? Bounds(vBar).Left : list.ActualWidth) - edge, Px(Bounds(header).Right));
            if (vertical) Assert.AreEqual(Px(list.ActualWidth) - edge, Px(Bounds(vBar).Right));
            if (horizontal) Assert.AreEqual(Px(list.ActualHeight) - edge, Px(Bounds(hBar).Bottom));
            if (vertical && horizontal) SaveLayout(root, $"Log-{theme}-both");

            // Inspect the rendered rules, including the padding beyond the last data cell.
            var bitmap = Render(root, scale);
            Point origin = list.TranslatePoint(new Point(), root);
            int width = Px(list.ActualWidth), height = Px(list.ActualHeight);
            int[] pixels = new int[width * height];
            bitmap.CopyPixels(new Int32Rect(Px(origin.X), Px(origin.Y), width, height), pixels, width * 4, 0);
            int rule = pixels[0];
            Assert.AreNotEqual(0, rule);
            int underline = Px(Bounds(header).Bottom) - edge;
            int divider = Px(((GridView)list.View).Columns[0].ActualWidth);
            for (int x = edge; x < Px(Bounds(header).Right); x++)
            {
                bool atDivider = x >= divider && x < divider + edge;
                for (int dy = 0; dy < edge; dy++)
                    Assert.AreEqual(rule, pixels[(underline + dy) * width + x], $"Header rule at {x}");
                Assert.AreEqual(atDivider, pixels[width * Px(3) + x] == rule, $"Column divider at {x}");
                Assert.AreEqual(atDivider, pixels[(underline - 1) * width + x] == rule, $"Double rule at {x}");
            }
            int innerCorner = width * height - 1 - edge * (width + 1);
            Assert.AreEqual(rule, pixels[innerCorner + 1]);
            Assert.AreEqual(rule, pixels[innerCorner + width]);
            Assert.AreNotEqual(rule, pixels[innerCorner]);
            if (horizontal)
            {
                viewer.ScrollToHorizontalOffset(90);
                Layout();
                Assert.AreEqual(90d, viewer.HorizontalOffset, 0.1);
                Assert.AreEqual(viewer.HorizontalOffset, headerView.HorizontalOffset, 0.1);
                if (vertical)
                {
                    double tailWidth = viewer.ScrollableWidth;
                    list.ScrollIntoView(list.Items[40]);
                    Layout();
                    Assert.IsTrue(viewer.ScrollableWidth > tailWidth + 100,
                        $"History needs more room than the tail ({viewer.ScrollableWidth} / {tailWidth})");
                    viewer.ScrollToBottom();
                    Layout();
                    Assert.AreEqual(Visibility.Visible, hBar.Visibility);
                }
                var data = ((GridView)list.View).Columns[1];
                data.Width = 650;
                list.Items.Add(new LogItem { Message = "New entry" });
                Layout();
                Assert.AreEqual(650d, data.ActualWidth, 0.1, "Preserve the user's column width.");
            }
            list.Items.Clear();
        });
    }

    [TestMethod]
    [DataRow(AppThemeChoice.Dark, "TokyoNight", "Dracula")]
    [DataRow(AppThemeChoice.Midnight, "TokyoNight", "Mocha")]
    [DataRow(AppThemeChoice.Graphite, "Dracula", "TokyoNight")]
    [DataRow(AppThemeChoice.Light, "Latte", "RosePineDawn")]
    [DataRow(AppThemeChoice.Paper, "RosePineDawn", "SolarizedLight")]
    public void PaletteDefaultsRespectTheThemeAndSavedChoices(AppThemeChoice theme, string expected, string alternative)
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var list = new ListView();
            var menu = new MenuItem();
            var preferences = new LogPaletteSettings();
            int saves = 0;
            void Apply(AppThemeChoice target) => LogPalette.Configure(list, menu, target, preferences, () => saves++);
            void CheckPalette(string id)
            {
                var selected = menu.Items.Cast<MenuItem>().Single(item => item.IsChecked);
                Assert.AreEqual(id, selected.Tag);
                var palette = LogPalette.Choices(theme).Single(p => p.Id == id);
                Assert.AreEqual(AppThemeCatalog.Brush(palette.Background).Color,
                    ((SolidColorBrush)list.Resources["LogBackgroundBrush"]).Color);
            }

            Apply(theme);
            CheckPalette(expected);
            Assert.IsNull(preferences.Get(theme));
            preferences.Set(theme, "unknown");
            Apply(theme);
            CheckPalette(expected);
            Assert.AreEqual(0, saves);

            menu.Items.Cast<MenuItem>().Single(item => (string)item.Tag == alternative)
                .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Apply(theme == AppThemeChoice.Dark ? AppThemeChoice.Light : AppThemeChoice.Dark);
            Apply(theme);
            CheckPalette(alternative);
            Assert.AreEqual(1, saves);
        });
    }

    [TestMethod]
    [DataRow("DarkTheme", AppThemeChoice.Dark, "Tokyo Night", "Dracula", "Catppuccin Mocha")]
    [DataRow("DefaultTheme", AppThemeChoice.Light, "Catppuccin Latte", "Rosé Pine Dawn", "Solarized Light")]
    public void PaletteChangesRecolourLiveRowsWithoutChangingLogData(
        string theme, AppThemeChoice choice, string first, string second, string third)
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            DockPanel root = Load(theme);
            var list = (ListView)root.FindName("logListView");
            var menu = ((Button)root.FindName("viiperDebugHelpBtn")).ContextMenu.Items
                .OfType<MenuItem>().Single(item => item.Name == "logPaletteMenuItem");
            var preferences = new LogPaletteSettings { Dark = "Latte", Light = "bad value" };
            int saves = 0;
            void Apply(AppThemeChoice target) => LogPalette.Configure(list, menu, target, preferences, () => saves++);
            Apply(choice);
            var items = menu.Items.Cast<MenuItem>().ToArray();
            string standardLabel = DS4WinWPF.Translations.Strings.ResourceManager.GetString("LogStandardPalette");
            CollectionAssert.AreEqual(new[] { first, second, third, standardLabel },
                items.Select(System.Windows.Automation.AutomationProperties.GetName).ToArray());
            Assert.IsTrue(items[0].IsChecked);
            var when = new DateTime(2026, 12, 29, 10, 18, 40);
            list.Items.Add(new LogItem { Datetime = when, Message = "DS4Windows started" });
            list.Items.Add(new LogItem { Datetime = when, Message = "Checking the controller", Temporary = true });
            list.Items.Add(new LogItem { Datetime = when, Message = "Battery is low", Temporary = true, Warning = true });
            list.Items.Add(new LogItem { Datetime = when, Message = "Controller disconnected", Warning = true, RequiresAttention = true });
            list.SelectedIndex = 2;
            using var host = HostLog(root, 760, 540);
            // Return to a coloured palette after Standard to exercise live font and colour changes.
            foreach (var item in items.Append(items[2]))
            {
                bool standard = (string)item.Tag == "Standard";
                item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                root.UpdateLayout();
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
                root.UpdateLayout();
                Assert.AreEqual(1, items.Count(i => i.IsChecked));
                Assert.IsTrue(item.IsChecked);
                Assert.AreEqual(2, list.SelectedIndex);
                var keys = new[] { "LogTextBrush", "LogStatusBrush", "LogAdvisoryBrush", "LogAttentionBrush" };
                for (int i = 0; i < keys.Length; i++)
                {
                    var row = (ListViewItem)list.ItemContainerGenerator.ContainerFromIndex(i);
                    Assert.AreSame(list.FindResource(keys[i]), row.Foreground);
                    Assert.AreEqual(i == 3 && !standard ? FontWeights.SemiBold : FontWeights.Normal, row.FontWeight);
                }
                if (standard)
                {
                    foreach (string key in keys.Append("LogTimeBrush"))
                        Assert.AreSame(list.FindResource("ForegroundColor"), list.FindResource(key));
                    Assert.AreSame(list.FindResource("BackgroundColor"), list.Background);
                    Assert.AreSame(list.FindResource("RaisedBackgroundColor"), list.FindResource("LogHoverBrush"));
                    Assert.AreSame(list.FindResource("NavigationSelectionColor"), list.FindResource("LogSelectionBrush"));
                    SaveLayout(root, $"Palette-Standard-{theme}");
                    continue;
                }
                foreach (var key in keys.Append("LogTimeBrush"))
                foreach (var surface in new[] { "LogBackgroundBrush", "LogHoverBrush", "LogSelectionBrush" })
                    Assert.IsTrue(AppThemeCatalog.Contrast(((SolidColorBrush)list.FindResource(key)).Color,
                        ((SolidColorBrush)list.FindResource(surface)).Color) >= 4.5, $"{item.Tag}/{key}/{surface}");
                SaveLayout(root, $"Palette-{item.Tag}");
            }
            Assert.AreEqual(5, saves);
            Assert.AreEqual("Controller disconnected", ((LogItem)list.Items[3]).Message);
            Apply(AppThemeChoice.HighContrast);
            Assert.IsFalse(menu.IsEnabled);
            Assert.AreEqual(0, menu.Items.Count);
            Assert.AreSame(list.FindResource("ForegroundColor"), list.FindResource("LogAttentionBrush"));
            Apply(choice);
            Assert.IsTrue(((MenuItem)menu.Items[2]).IsChecked);
            Assert.AreEqual(5, saves);
        });
    }

    [TestMethod]
    public void GrowingTheViewportExposesLongerMessagesWithoutScrolling()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var root = Load("DarkTheme");
            var list = (ListView)root.FindName("logListView");
            LogPalette.Configure(list, new MenuItem(), AppThemeChoice.Dark, new LogPaletteSettings(), () => { });
            for (int i = 0; i < 90; i++)
                list.Items.Add(new LogItem { Message = i == 14 ? new string('W', 180) : "Connected" });
            using var host = HostLog(root, 850, 440);
            using var scroller = new LogViewAutoScroller(list);
            void Layout()
            {
                root.UpdateLayout();
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
                root.UpdateLayout();
            }
            Layout();
            var viewer = (ScrollViewer)list.Template.FindName("PART_ScrollViewer", list);
            Assert.AreEqual(0d, viewer.ScrollableWidth);
            root.Height = 930;
            Layout();
            Assert.AreEqual(0d, viewer.VerticalOffset);
            Assert.IsNotNull(list.ItemContainerGenerator.ContainerFromIndex(14));
            Assert.IsTrue(viewer.ScrollableWidth > 100);
        });
    }

    [TestMethod]
    [DataRow("DarkTheme", AppThemeChoice.Dark, "TokyoNight")]
    [DataRow("DefaultTheme", AppThemeChoice.Light, "Standard")]
    public void ScrollingWithinMeasuredWidthDoesNotResetAutoOrPanToTheRight(
        string theme, AppThemeChoice choice, string palette)
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var root = Load(theme);
            var list = (ListView)root.FindName("logListView");
            var preferences = new LogPaletteSettings();
            preferences.Set(choice, palette);
            LogPalette.Configure(list, new MenuItem(), choice, preferences, () => { });
            string message = "VIIPER stats: " + string.Concat(Enumerable.Repeat("submitted=421 ", 25));
            for (int i = 0; i < 150; i++)
                list.Items.Add(new LogItem { Message = message, Datetime = DateTime.Today.AddSeconds(i) });
            using var host = HostLog(root, 850, 600);
            using var scroller = new LogViewAutoScroller(list);
            void Layout()
            {
                root.UpdateLayout();
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
                root.UpdateLayout();
            }
            Layout();
            var viewer = (ScrollViewer)list.Template.FindName("PART_ScrollViewer", list);
            var data = ((GridView)list.View).Columns[1];
            Assert.IsTrue(double.IsNaN(data.Width));
            Assert.IsTrue(viewer.ScrollableWidth > 100);
            viewer.ScrollToHorizontalOffset(90);
            Layout();
            int resets = 0;
            ((System.ComponentModel.INotifyPropertyChanged)data).PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(GridViewColumn.Width)) resets++;
            };

            foreach (int row in new[] { 3, 6, 9, 65, 100, 15 })
            {
                viewer.ScrollToVerticalOffset(row);
                Layout();
                Assert.AreEqual((double)row, viewer.VerticalOffset, 0.01);
                Assert.AreEqual(90d, viewer.HorizontalOffset, 0.01);
            }
            Assert.AreEqual(0, resets, "Rows which fit must not force another GridView layout.");

            double oldWidth = viewer.ScrollableWidth;
            list.Items.Add(new LogItem { Message = message + message + "\r\nEnd of diagnostic" });
            Layout();
            Assert.AreEqual(viewer.ScrollableHeight, viewer.VerticalOffset, 0.01);
            Assert.AreEqual(90d, viewer.HorizontalOffset, 0.01);
            Assert.IsTrue(viewer.ScrollableWidth > oldWidth + 100);
            list.Items.Clear();
            Layout();
            Assert.AreEqual(0d, viewer.ScrollableWidth, 0.01);
        });
    }

    [TestMethod]
    [DataRow("DarkTheme", AppThemeChoice.Dark)]
    [DataRow("DefaultTheme", AppThemeChoice.Light)]
    public void LogSyntaxOnlyColoursTheVisibleText(string theme, AppThemeChoice choice)
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            DockPanel root = Load(theme);
            var list = (ListView)root.FindName("logListView");
            var menu = new MenuItem();
            var preferences = new LogPaletteSettings();
            void Apply(AppThemeChoice target) => LogPalette.Configure(list, menu, target, preferences, () => { });
            Apply(choice);
            var messages = new[]
            {
                "VIIPER DualSense writer stats: submitted=52885 written=52840 queueGapMaxMs=144.17",
                "Controller 1 Bluetooth access check for playback PID 33016: NotObserved, protected before normal scan=True, retained=True.",
                "DualSense Edge (AA:BB:CC:DD:EE:FF, BT) connected with profile=\"Focusrite50\"",
                @"DS4Windows loaded C:\Tools\Profiles.xml from %APPDATA% // user settings",
                "DualSense Bluetooth combined stream stats: frames=12680 silentFrames=12680 scheduleMisses=0",
                "VIIPER feedback path (DualSense, controller 1, stream 2): controlFrames=2461 speakerFrames=0",
                "Playback interrupted for controller 1. Check the connection."
            };
            var entries = messages.Select((message, i) => new LogItem
            {
                Message = message, Datetime = new DateTime(2026, 12, 30, 14, 36, i), Warning = i == 6, RequiresAttention = i == 6
            }).ToList();
            var plain = string.Concat(entries.Select(e => $"{e.Datetime}: {e.Message}{Environment.NewLine}"));
            list.ItemsSource = entries;
            list.SelectedIndex = 1;
            using var host = HostLog(root, 1120, 510);
            var items = menu.Items.Cast<MenuItem>().ToArray();
            foreach (var item in items.Append(items[0]))
            {
                item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                root.UpdateLayout();
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
                root.UpdateLayout();
                var cells = Cells(list).ToDictionary(c => c.Message);
                foreach (var message in messages)
                {
                    Assert.AreEqual(message, string.Concat(Glyphs(cells[message]).Select(TextOf)));
                    Assert.AreEqual(message, System.Windows.Automation.AutomationProperties.GetName(cells[message]));
                }
                Assert.AreEqual(plain, LogWriter.Format(entries));
                var brushes = (Brush[])list.FindResource("LogSyntaxBrushes");
                if ((string)item.Tag == "Standard")
                {
                    Assert.AreEqual(0, brushes.Length);
                    Assert.IsTrue(cells.Values.All(c => Glyphs(c).All(g => g.ForegroundBrush == c.Foreground)));
                    continue;
                }
                Assert.AreEqual(Enum.GetValues<LogSyntaxKind>().Length, brushes.Cast<SolidColorBrush>().Select(b => b.Color).Distinct().Count());
                foreach (SolidColorBrush brush in brushes)
                foreach (var surface in new[] { "LogBackgroundBrush", "LogHoverBrush", "LogSelectionBrush" })
                    Assert.IsTrue(AppThemeCatalog.Contrast(brush.Color, ((SolidColorBrush)list.FindResource(surface)).Color) >= 4.5);
                void Expect(int i, string word, LogSyntaxKind kind)
                {
                    // A font fallback or script change can split a coloured span into multiple glyph runs.
                    var colours = Glyphs(cells[messages[i]]).SelectMany(g =>
                        Enumerable.Repeat(g.ForegroundBrush, TextOf(g).Length)).ToArray();
                    int start = messages[i].IndexOf(word, StringComparison.Ordinal);
                    for (int p = start; p < start + word.Length; p++)
                        Assert.AreSame(brushes[(int)kind], colours[p], word);
                }
                Expect(0, "submitted", LogSyntaxKind.Parameter);
                Expect(0, "52885", LogSyntaxKind.Value);
                Expect(1, "NotObserved", LogSyntaxKind.Constant);
                Expect(2, "DualSense Edge", LogSyntaxKind.Entity);
                Expect(2, "connected", LogSyntaxKind.Keyword);
                Expect(2, "\"Focusrite50\"", LogSyntaxKind.String);
                Expect(3, @"C:\Tools\Profiles.xml", LogSyntaxKind.Storage);
                Expect(3, "%APPDATA%", LogSyntaxKind.Variable);
                Expect(3, "// user settings", LogSyntaxKind.Comment);
                Assert.AreSame(list.FindResource("LogAttentionBrush"), Glyphs(cells[messages[6]]).First().ForegroundBrush);
                SaveLayout(root, $"Syntax-{item.Tag}");
            }
            string path = Path.GetTempFileName();
            try
            {
                new LogWriter(path, entries).Process();
                Assert.AreEqual(plain, File.ReadAllText(path));
            }
            finally { File.Delete(path); }
            Apply(AppThemeChoice.HighContrast);
            root.UpdateLayout();
            Assert.IsTrue(Cells(list).All(c => Glyphs(c).All(g => g.ForegroundBrush == c.Foreground)));
        });

        static string TextOf(GlyphRunDrawing glyph) => new(glyph.GlyphRun.Characters.ToArray());

        static IEnumerable<GlyphRunDrawing> Glyphs(LogSyntaxText cell) =>
            Descendants(VisualTreeHelper.GetDrawing(cell));

        static IEnumerable<GlyphRunDrawing> Descendants(Drawing drawing)
        {
            if (drawing is GlyphRunDrawing glyph) yield return glyph;
            if (drawing is DrawingGroup group)
                foreach (var child in group.Children)
                    foreach (var run in Descendants(child)) yield return run;
        }

        static IEnumerable<LogSyntaxText> Cells(DependencyObject root)
        {
            if (root is LogSyntaxText text) yield return text;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
                foreach (var cell in Cells(VisualTreeHelper.GetChild(root, i))) yield return cell;
        }
    }

    [TestMethod]
    public void StandardLogFollowsEachAppThemeAndKeepsOtherPaletteChoices()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var list = new ListView();
            var menu = new MenuItem();
            var preferences = new LogPaletteSettings();
            int saves = 0;
            void Apply(AppThemeChoice target)
            {
                list.Resources.MergedDictionaries.Clear();
                list.Resources.MergedDictionaries.Add(AppThemeCatalog.Create(target, highContrast: false));
                LogPalette.Configure(list, menu, target, preferences, () => saves++);
            }
            MenuItem Selected() => menu.Items.Cast<MenuItem>().Single(item => item.IsChecked);

            foreach (var theme in new[] { AppThemeChoice.Light, AppThemeChoice.Dark, AppThemeChoice.Graphite,
                         AppThemeChoice.Midnight, AppThemeChoice.Paper })
            {
                Apply(theme);
                var standard = menu.Items.Cast<MenuItem>().Single(item => (string)item.Tag == "Standard");
                standard.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                standard.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Assert.AreEqual("Standard", preferences.Get(theme));
                Apply(AppThemeChoice.HighContrast);
                Assert.IsFalse(menu.IsEnabled);
                Assert.AreEqual(0, menu.Items.Count);
                Assert.AreEqual(FontWeights.SemiBold, list.Resources["LogAttentionWeight"]);
                Apply(theme);
                Assert.AreEqual("Standard", Selected().Tag);
                Assert.AreSame(list.FindResource("BackgroundColor"), list.FindResource("LogBackgroundBrush"));
                Assert.AreSame(list.FindResource("ForegroundColor"), list.FindResource("LogAttentionBrush"));
                Assert.AreEqual(FontWeights.Normal, list.Resources["LogAttentionWeight"]);
            }
            Assert.AreEqual(5, saves);
            Apply(AppThemeChoice.Dark);
            ((MenuItem)menu.Items[1]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Apply(AppThemeChoice.Midnight);
            Assert.AreEqual("Standard", Selected().Tag);
            Apply(AppThemeChoice.Dark);
            Assert.AreEqual("Dracula", Selected().Tag);
            Assert.AreEqual(6, saves);
        });
    }

    private static RenderTargetBitmap Render(FrameworkElement element, double scale = 1)
    {
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth * scale),
            (int)Math.Ceiling(element.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(element);
        return bitmap;
    }

    private static void SaveLayout(FrameworkElement root, string name)
    {
        string directory = Environment.GetEnvironmentVariable("DS4W_LOG_LAYOUT_ARTIFACTS");
        if (string.IsNullOrEmpty(directory)) return;
        Directory.CreateDirectory(directory);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(Render(root)));
        using var stream = File.Create(Path.Combine(directory, name + ".png"));
        encoder.Save(stream);
    }

    [TestMethod]
    [DataRow("DarkTheme")]
    [DataRow("DefaultTheme")]
    public void TimingCheckboxStartsAtTheLeftWhenItWraps(string theme)
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            DockPanel root = Load(theme);
            var verbose = (CheckBox)root.FindName("logVerboseCk");
            var timing = (CheckBox)root.FindName("controllerTimingCapture");
            var options = (WrapPanel)timing.Parent;
            options.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double width = options.DesiredSize.Width - timing.DesiredSize.Width;
            options.Measure(new Size(width, double.PositiveInfinity));
            options.Arrange(new Rect(0, 0, width, options.DesiredSize.Height));

            Point first = verbose.TranslatePoint(new Point(), options);
            Point wrapped = timing.TranslatePoint(new Point(), options);
            Assert.IsGreaterThan(first.Y + verbose.ActualHeight, wrapped.Y, "The timing checkbox should wrap.");
            Assert.AreEqual(first.X, wrapped.X, 0.1, "The wrapped checkbox should align with the first row.");
        });
    }

    [TestMethod]
    public void PlaybackOptionsKeepTheSavedSelectionAndExposeEveryManualDepth()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var markup = PlaybackMenu();
            var combo = (ComboBox)XamlReader.Parse(markup.ToString());
            string hint = System.Windows.Automation.AutomationProperties.GetHelpText(combo);
            Assert.AreEqual(hint, combo.ToolTip as string);
            StringAssert.Contains(hint, "unitless buffer levels");
            StringAssert.Contains(hint, "64 or higher");
            StringAssert.Contains(hint, "80");
            var settings = new PlaybackSettings();
            combo.DataContext = settings;
            combo.Measure(new Size(400, 50));
            combo.Arrange(new Rect(0, 0, 400, 50));
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            Assert.AreEqual("Auto", combo.SelectedValue);
            CollectionAssert.AreEqual(PlaybackLabels, combo.Items.OfType<ComboBoxItem>()
                .Select(item => (string)item.Content).ToArray());
            string[] choices = { "Auto", "128", "96", "80", "64", "48", "32" };
            CollectionAssert.AreEqual(choices, combo.Items.OfType<ComboBoxItem>().Select(i => (string)i.Tag).ToArray());
            for (int i = 1; i < choices.Length; i++)
            {
                combo.SetCurrentValue(ComboBox.SelectedIndexProperty, i);
                Assert.AreEqual(choices[i], settings.BluetoothPlaybackDepth);
            }
            combo.DataContext = new PlaybackSettings { BluetoothPlaybackDepth = "48" };
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            Assert.AreEqual(5, combo.SelectedIndex);
        });
    }

    private sealed class PlaybackSettings
    {
        public string BluetoothPlaybackDepth { get; set; } = "Auto";
    }

    private static XElement PlaybackMenu([CallerFilePath] string source = "")
    {
        string file = Path.Combine(Path.GetDirectoryName(source)!, "..", "DS4Windows", "DS4Forms", "MainWindow.xaml");
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XElement combo = new(LocalizedSource.Load(file).Descendants()
            .Single(element => (string)element.Attribute(x + "Name") == "bluetoothPlaybackDepthCombo"));
        combo.SetAttributeValue(XNamespace.Xmlns + "x", x.NamespaceName);
        foreach (var attribute in combo.DescendantsAndSelf().Attributes())
            if (attribute.Value.StartsWith("{lex:Loc ")) attribute.Value = LocalizedSource.Resolve(attribute.Value);
        return combo;
    }

    private static HwndSource HostLog(DockPanel root, double width, double height)
    {
        // Auto-sized GridView columns only measure on-screen rows in a connected visual tree.
        var host = new HwndSource(new HwndSourceParameters("DS4Windows log layout")
            { Width = (int)width * 3, Height = (int)height * 3, WindowStyle = unchecked((int)0x80000000) });
        root.Width = width;
        root.Height = height;
        host.RootVisual = new Canvas { Children = { root } };
        return host;
    }

    private static DockPanel Load(string theme, [CallerFilePath] string source = "")
    {
        string forms = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", "DS4Windows", "DS4Forms"));
        XNamespace wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XElement tab = LocalizedSource.Load(Path.Combine(forms, "MainWindow.xaml")).Descendants(wpf + "TabItem")
            .Single(element => (string)element.Attribute(x + "Name") == "logTab");
        var markup = new XElement(tab.Element(wpf + "DockPanel")!);
        markup.SetAttributeValue(XNamespace.Xmlns + "x", x.NamespaceName);
        markup.SetAttributeValue(XNamespace.Xmlns + "theme", tab.GetNamespaceOfPrefix("theme")!.NamespaceName);
        foreach (XAttribute attribute in markup.DescendantsAndSelf().Attributes().ToArray())
        {
            if (attribute.Name.LocalName is "Click" or "MouseDoubleClick" ||
                attribute.Value.StartsWith("{Binding") && attribute.Name.LocalName != "Text" &&
                attribute.Parent?.Name.LocalName != nameof(LogSyntaxText)) attribute.Remove();
            else if (attribute.Value.StartsWith("{lex:Loc ")) attribute.Value = LocalizedSource.Resolve(attribute.Value);
        }
        var root = (DockPanel)XamlReader.Parse(LocalizedSource.Markup(markup));
        root.Resources.MergedDictionaries.Add(LogResources(theme, source));
        root.Background = (Brush)root.FindResource("BackgroundColor");
        TextElement.SetForeground(root, (Brush)root.FindResource("ForegroundColor"));
        TextElement.SetFontFamily(root, new FontFamily("Segoe UI"));
        TextElement.SetFontSize(root, 14);
        return root;
    }

    internal static ResourceDictionary LogResources(string theme, [CallerFilePath] string source = "")
    {
        XNamespace wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        string forms = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", "DS4Windows", "DS4Forms"));
        XElement bridge = LocalizedSource.Load(Path.Combine(forms, "Themes", "BridgeShellStyles.xaml")).Root!;
        bridge.AddFirst(new XElement(wpf + "ResourceDictionary.MergedDictionaries",
            new XElement(wpf + "ResourceDictionary", new XAttribute("Source", $"/DS4Windows;component/DS4Forms/Themes/{theme}.xaml"))));
        return (ResourceDictionary)XamlReader.Parse(LocalizedSource.Markup(bridge));
    }
}
