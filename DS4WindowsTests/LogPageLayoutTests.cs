using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml.Linq;
using DS4WinWPF;

namespace DS4WindowsTests;

[TestClass]
public sealed class LogPageLayoutTests
{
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
                CollectionAssert.AreEqual(new[] { "Capture instructions", "Start haptics capture",
                    "Capture timed vibration pulses", "Export diagnostic ZIP", "Advanced diagnostics" },
                    tools.Select(item => (string)item.Header).ToArray());
                CollectionAssert.AreEqual(new[] { "Start haptics and Windows timing (administrator)",
                    "Experimental low-latency Bluetooth haptics", "Test VIIPER backlog recovery",
                    "Bluetooth playback depth", "Benchmark grip latency" },
                    tools.Last().Items.OfType<MenuItem>().Select(item => (string)item.Header).ToArray());
                foreach (string name in new[] { "openLogFolderBtn", "reportIssueBtn", "clearStoredLogsBtn", "copyLogBtn", "exportLogBtn", "clearLogBtn", "logVerboseCk", "logRetentionCombo", "viiperDebugLoggingCk", "viiperDebugHelpBtn", "controllerTimingCapture", "copyControllerTimingBtn" })
                {
                    var element = (FrameworkElement)root.FindName(name);
                    Point point = element.TranslatePoint(new Point(), root);
                    Assert.IsTrue(element.ActualHeight >= 20 && point.X >= -1 && point.X + element.ActualWidth <= width + 1 &&
                        point.Y >= -1 && point.Y + element.ActualHeight <= 481, $"{name} is clipped at {theme}/{width}.");
                }
                string directory = Environment.GetEnvironmentVariable("DS4W_LOG_LAYOUT_ARTIFACTS");
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                    var bitmap = new RenderTargetBitmap((int)width, 480, 96, 96, PixelFormats.Pbgra32);
                    bitmap.Render(root);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(bitmap));
                    using var stream = File.Create(Path.Combine(directory, $"Log-{theme}-{width}.png"));
                    encoder.Save(stream);
                }
                list.ItemsSource = null;
            }
            catch (Exception exception) { failure = exception; }

        };
        HeadlessWpfDispatcher.Invoke(thread);
        if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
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
            var settings = new PlaybackSettings();
            combo.DataContext = settings;
            combo.Measure(new Size(400, 50));
            combo.Arrange(new Rect(0, 0, 400, 50));
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            Assert.AreEqual("Auto", combo.SelectedValue);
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

    private static DockPanel Load(string theme, [CallerFilePath] string source = "")
    {
        string forms = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", "DS4Windows", "DS4Forms"));
        XNamespace wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XElement tab = LocalizedSource.Load(Path.Combine(forms, "MainWindow.xaml")).Descendants(wpf + "TabItem")
            .Single(element => (string)element.Attribute(x + "Name") == "logTab");
        var markup = new XElement(tab.Element(wpf + "DockPanel")!);
        markup.SetAttributeValue(XNamespace.Xmlns + "x", x.NamespaceName);
        foreach (XAttribute attribute in markup.DescendantsAndSelf().Attributes().ToArray())
        {
            if (attribute.Name.LocalName is "Click" or "MouseDoubleClick" ||
                attribute.Value.StartsWith("{Binding") && attribute.Name.LocalName != "Text") attribute.Remove();
            else if (attribute.Value.StartsWith("{lex:Loc ")) attribute.Value = LocalizedSource.Resolve(attribute.Value);
        }
        XElement bridge = LocalizedSource.Load(Path.Combine(forms, "Themes", "BridgeShellStyles.xaml")).Root!;
        bridge.AddFirst(new XElement(wpf + "ResourceDictionary.MergedDictionaries",
            new XElement(wpf + "ResourceDictionary", new XAttribute("Source", $"/DS4Windows;component/DS4Forms/Themes/{theme}.xaml"))));
        var root = (DockPanel)XamlReader.Parse(LocalizedSource.Markup(markup));
        root.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(LocalizedSource.Markup(bridge)));
        var list = (ListView)root.FindName("logListView");
        if (root.TryFindResource("ListViewStyle") is Style listStyle) list.Style = listStyle;
        if (root.TryFindResource("ListViewItemStyle") is Style itemStyle) list.ItemContainerStyle = itemStyle;
        if (root.TryFindResource("GridViewColumnHeaderStyle") is Style headerStyle)
            ((GridView)list.View).ColumnHeaderContainerStyle = headerStyle;
        list.Foreground = (Brush)root.FindResource("ForegroundColor");
        root.Background = (Brush)root.FindResource("BackgroundColor");
        TextElement.SetForeground(root, (Brush)root.FindResource("ForegroundColor"));
        TextElement.SetFontFamily(root, new FontFamily("Segoe UI"));
        TextElement.SetFontSize(root, 14);
        return root;
    }
}
