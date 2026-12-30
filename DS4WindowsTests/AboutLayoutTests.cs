using System.Runtime.CompilerServices;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Interop;
using DS4Windows;
using DS4WinWPF.DS4Forms.Themes;
using DS4WinWPF.DS4Forms;

namespace DS4WindowsTests;

[TestClass]
[DoNotParallelize]
public sealed class AboutLayoutTests
{
    [TestMethod]
    public void CheckForUpdatesAlignsWithTabsAcrossThemesAndExplainsLabRestriction()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            foreach (var theme in new[] { AppThemeChoice.Light, AppThemeChoice.Dark, AppThemeChoice.Midnight,
                AppThemeChoice.Graphite, AppThemeChoice.Paper, AppThemeChoice.HighContrast })
            {
                var window = new About();
                try
                {
                    var palette = AppThemeCatalog.Create(theme, highContrast: false);
                    window.Resources.MergedDictionaries.Add(palette);
                    var tabs = (TabControl)window.FindName("aboutTabs");
                    var root = (Grid)window.Content;
                    window.Content = null;
                    bool requestedResult = false;
                    var command = new ApplicationUpdateCommand(showResult =>
                    {
                        requestedResult = showResult;
                        return Task.CompletedTask;
                    }, isPortableLab: false);
                    var surface = new Border { Child = root, Resources = window.Resources, DataContext = command };
                    foreach (double width in new[] { 960d, 620d })
                    {
                        surface.Measure(new Size(width, 480));
                        surface.Arrange(new Rect(0, 0, width, 480));
                        surface.UpdateLayout();
                        surface.Dispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(() => { }));
                        surface.UpdateLayout();
                        var button = (Button)tabs.Template.FindName("aboutCheckUpdates", tabs);
                        var first = (TabItem)tabs.Items[0];
                        Point position = button.TranslatePoint(new Point(), tabs);
                        Assert.AreEqual(tabs.ActualWidth, position.X + button.ActualWidth, 1d);
                        Assert.AreEqual(first.ActualHeight, button.ActualHeight, 1d);
                        Assert.AreEqual(first.TranslatePoint(new Point(), tabs).Y, position.Y, 1d);
                        foreach (TabItem tab in tabs.Items)
                            Assert.IsTrue(tab.TranslatePoint(new Point(), tabs).X + tab.ActualWidth <= position.X);
                        Assert.AreSame(command, button.Command);
                        Assert.IsTrue(button.IsEnabled);
                        Assert.IsTrue(button.ActualWidth > 40);
                        button.Command.Execute(null);
                        Assert.IsTrue(requestedResult);
                    }
                    surface.DataContext = new ApplicationUpdateCommand(_ => Task.CompletedTask, isPortableLab: true);
                    surface.Dispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(() => { }));
                    var unavailable = (Button)tabs.Template.FindName("aboutCheckUpdates", tabs);
                    Assert.IsFalse(unavailable.IsEnabled);
                    Assert.IsTrue(ToolTipService.GetShowOnDisabled(unavailable));
                    Assert.IsNotNull(unavailable.ToolTip);
                }
                finally { window.Close(); }
            }
        });
    }

    [TestMethod]
    public async Task StartupAndManualUpdateChecksCannotOverlap()
    {
        var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        int checks = 0;
        var command = new ApplicationUpdateCommand(_ => { checks++; return gate.Task; }, isPortableLab: false);
        var startup = command.RunAsync(showResult: false);
        Assert.IsFalse(command.CanExecute(null));
        var manual = command.RunAsync(showResult: true);
        gate.SetResult(true);
        await Task.WhenAll(startup, manual);
        Assert.AreEqual(1, checks);
        Assert.IsTrue(command.CanExecute(null));
    }

    [TestMethod]
    public void AboutAndHotkeysUseTheThemeForTheirNativeSurfaceBeforeFirstRender()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var application = Application.Current;
            var shutdown = application?.ShutdownMode;
            var mainWindow = application?.MainWindow;
            if (application != null) application.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try
            {
                foreach (var theme in new[] { AppThemeChoice.Dark, AppThemeChoice.Light, AppThemeChoice.Graphite,
                    AppThemeChoice.Paper, AppThemeChoice.Midnight, AppThemeChoice.HighContrast })
                foreach (bool hotkeys in new[] { false, true })
                {
                    var window = new About(hotkeys);
                    try
                    {
                        var palette = AppThemeCatalog.Create(theme, highContrast: false);
                        window.Resources.MergedDictionaries.Add(palette);
                        Color expected = ((SolidColorBrush)palette["BackgroundColor"]).Color;
                        Color? firstSurface = null;
                        bool rendered = false;
                        window.ContentRendered += (_, _) => rendered = true;
                        window.SourceInitialized += (_, _) => firstSurface =
                            HwndSource.FromHwnd(new WindowInteropHelper(window).Handle).CompositionTarget.BackgroundColor;
                        new WindowInteropHelper(window).EnsureHandle();
                        Assert.IsFalse(window.IsVisible, "Checking the native surface must not show a desktop window.");
                        Assert.IsFalse(rendered, "Verify the initial clear colour before any content has rendered.");
                        AssertNativeEraseUsesTheme(window, expected);
                        Assert.AreEqual(expected, firstSurface, $"{theme}, hotkeys={hotkeys}: first paint must use the app palette.");
                        Assert.AreEqual(expected, ((SolidColorBrush)window.Background).Color);
                        Assert.AreEqual(hotkeys ? 1 : 0, ((TabControl)window.FindName("aboutTabs")).SelectedIndex);
                        window.Resources.MergedDictionaries[0] = AppThemeCatalog.Create(
                            theme == AppThemeChoice.Dark ? AppThemeChoice.Paper : AppThemeChoice.Dark, highContrast: false);
                        Color changed = ((SolidColorBrush)window.FindResource("BackgroundColor")).Color;
                        AssertNativeEraseUsesTheme(window, changed);
                        Assert.AreEqual(changed, HwndSource.FromHwnd(new WindowInteropHelper(window).Handle).CompositionTarget.BackgroundColor,
                            "The native clear colour must follow live theme changes too.");
                    }
                    finally { window.Close(); }
                }
            }
            finally
            {
                if (application != null) { application.MainWindow = mainWindow; application.ShutdownMode = shutdown.Value; }
            }
        });
    }

    [TestMethod]
    public void ProgrammaticPromptsPaintTheThemeBeforeContentRenders()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            foreach (var theme in new[] { AppThemeChoice.Dark, AppThemeChoice.Midnight,
                AppThemeChoice.Paper, AppThemeChoice.HighContrast })
            {
                var window = new Window { Width = 280, Height = 150 };
                try
                {
                    var palette = AppThemeCatalog.Create(theme, highContrast: false);
                    window.Resources.MergedDictionaries.Add(palette);
                    WindowFirstPaint.SetEnabled(window, true);
                    window.SetResourceReference(Window.BackgroundProperty, "SurfaceBackgroundColor");
                    var expected = ((SolidColorBrush)palette["SurfaceBackgroundColor"]).Color;
                    bool rendered = false;
                    window.ContentRendered += (_, _) => rendered = true;
                    var handle = new WindowInteropHelper(window).EnsureHandle();
                    Assert.IsFalse(window.IsVisible);
                    Assert.IsFalse(rendered);
                    Assert.AreEqual(expected, HwndSource.FromHwnd(handle).CompositionTarget.BackgroundColor);
                    AssertNativeEraseUsesTheme(window, expected);

                    window.Resources.MergedDictionaries[0] = AppThemeCatalog.Create(
                        theme == AppThemeChoice.Dark ? AppThemeChoice.Paper : AppThemeChoice.Dark, highContrast: false);
                    var changed = ((SolidColorBrush)window.FindResource("SurfaceBackgroundColor")).Color;
                    Assert.AreEqual(changed, HwndSource.FromHwnd(handle).CompositionTarget.BackgroundColor);
                    AssertNativeEraseUsesTheme(window, changed);
                }
                finally { window.Close(); }
            }
        });
    }

    internal static void AssertNativeEraseUsesTheme(Window window, Color expected)
    {
        IntPtr screen = GetDC(IntPtr.Zero);
        IntPtr dc = CreateCompatibleDC(screen);
        IntPtr bitmap = CreateCompatibleBitmap(screen, 1, 1);
        IntPtr previous = SelectObject(dc, bitmap);
        try
        {
            IntPtr result = SendMessage(new WindowInteropHelper(window).Handle, 0x0014, dc, IntPtr.Zero);
            Assert.AreEqual(new IntPtr(1), result, "The native erase must be handled before WPF renders.");
            uint pixel = GetPixel(dc, 0, 0);
            Assert.AreEqual((uint)(expected.R | expected.G << 8 | expected.B << 16), pixel,
                "Windows must erase the actual native DC with the theme colour, not its default white brush.");
        }
        finally
        {
            SelectObject(dc, previous); DeleteObject(bitmap); DeleteDC(dc); ReleaseDC(IntPtr.Zero, screen);
        }
    }
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int width, int height);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr value);
    [DllImport("gdi32.dll")] private static extern uint GetPixel(IntPtr dc, int x, int y);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr value);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);

    [TestMethod]
    [DataRow("DarkTheme", 912d, 704d)]
    [DataRow("DefaultTheme", 912d, 704d)]
    [DataRow("DarkTheme", 568d, 404d)]
    [DataRow("DefaultTheme", 568d, 404d)]
    public void AllPagesRemainReachableAndUseTheCurrentTheme(string theme, double width, double height)
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var window = new About();
            try
            {
                var dictionary = new ResourceDictionary { Source = new Uri($"/DS4Windows;component/DS4Forms/Themes/{theme}.xaml", UriKind.Relative) };
                window.Resources.MergedDictionaries.Add(dictionary);
                var root = (Grid)window.Content;
                root.Margin = new Thickness(0);
                window.Content = null;
                var surface = new Border { Child = root, Padding = new Thickness(24, 20, 24, 16), Resources = window.Resources };
                surface.SetResourceReference(Border.BackgroundProperty, "BackgroundColor");
                ((TextBlock)window.FindName("versionText")).Text = "Version " + typeof(About).Assembly.GetName().Version!.ToString(3);
                var tabs = (TabControl)window.FindName("aboutTabs");
                Assert.AreEqual(5, tabs.Items.Count);
                Assert.AreEqual(0, tabs.SelectedIndex);
                foreach (int index in Enumerable.Range(0, tabs.Items.Count))
                {
                    tabs.SelectedIndex = index;
                    surface.Measure(new Size(width, height));
                    surface.Arrange(new Rect(0, 0, width, height));
                    surface.UpdateLayout();
                    surface.Dispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(() => { }));
                    surface.UpdateLayout();
                    Assert.IsFalse(window.IsVisible, "Layout checks must not open a desktop window.");
                    FrameworkElement page = (FrameworkElement)((TabItem)tabs.Items[index]).Content;
                    Assert.IsTrue(page.ActualHeight > 20, "The page must retain a usable reading area.");
                    if (page is ScrollViewer scroll)
                    {
                        Assert.AreEqual(ScrollBarVisibility.Disabled, scroll.HorizontalScrollBarVisibility);
                        scroll.ScrollToEnd();
                        surface.UpdateLayout();
                        Assert.AreEqual(scroll.ScrollableHeight, scroll.VerticalOffset, 0.1);
                        scroll.ScrollToTop();
                        surface.UpdateLayout();
                        scroll.ScrollToEnd();
                        surface.UpdateLayout();
                        tabs.SelectedIndex = (index + 1) % tabs.Items.Count;
                        surface.UpdateLayout();
                        tabs.SelectedIndex = index;
                        surface.UpdateLayout();
                        Assert.IsTrue(scroll.Focusable && scroll.IsTabStop, "The scroll container must receive initial focus before any links.");
                        Assert.AreEqual(0d, scroll.VerticalOffset, 0.1, "The first layout must already be at the top, before idle callbacks can hide a flash.");
                        surface.Dispatcher.Invoke(DispatcherPriority.ContextIdle, new Action(() => { }));
                        surface.UpdateLayout();
                        Assert.AreEqual(0d, scroll.VerticalOffset, 0.1, "Idle processing must not move the page.");
                    }
                    foreach (var button in Descendants(page).OfType<Button>())
                    {
                        var chrome = button.Template.FindName("ButtonSurface", button) as Border;
                        if (chrome == null) continue;
                        var hoverKey = (DependencyPropertyKey)typeof(UIElement).GetField("IsMouseOverPropertyKey", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
                        button.SetValue(hoverKey, true);
                        Assert.AreEqual(((SolidColorBrush)dictionary["NavigationSelectionColor"]).Color, ((SolidColorBrush)chrome.Background).Color);
                        Assert.AreEqual(((SolidColorBrush)dictionary["ForegroundColor"]).Color, ((SolidColorBrush)button.Foreground).Color);
                        Assert.AreEqual(((SolidColorBrush)dictionary["AccentColor"]).Color, ((SolidColorBrush)chrome.BorderBrush).Color);
                        button.SetValue(hoverKey, false);
                        Assert.AreEqual(((SolidColorBrush)dictionary["RaisedBackgroundColor"]).Color, ((SolidColorBrush)chrome.Background).Color);
                    }
                    var firstCard = Descendants(page).OfType<Border>().FirstOrDefault(b => b.CornerRadius.TopLeft == 8);
                    if (firstCard != null && index != 0)
                        Assert.AreEqual(((SolidColorBrush)dictionary["CardBackgroundColor"]).Color, ((SolidColorBrush)firstCard.Background).Color);
                    string output = Environment.GetEnvironmentVariable("DS4W_ABOUT_ARTIFACTS");
                    if (!string.IsNullOrEmpty(output))
                    {
                        Directory.CreateDirectory(output);
                        foreach (double scale in new[] { 1d, 1.5d, 2d })
                        {
                            var bitmap = new RenderTargetBitmap((int)(width * scale), (int)(height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
                            bitmap.Render(surface);
                            var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
                            using var file = File.Create(Path.Combine(output, $"about-{theme}-{index}-{scale * 100:0}{(width < 900 ? "-compact" : "")}.png"));
                            encoder.Save(file);
                        }
                        if (index == 2)
                        {
                            var link = Descendants(page).OfType<Button>().First();
                            var hoverKey = (DependencyPropertyKey)typeof(UIElement).GetField("IsMouseOverPropertyKey", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
                            link.SetValue(hoverKey, true);
                            surface.UpdateLayout();
                            var bitmap = new RenderTargetBitmap((int)width, (int)height, 96, 96, PixelFormats.Pbgra32);
                            bitmap.Render(surface);
                            var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
                            using var file = File.Create(Path.Combine(output, $"hover-{theme}{(width < 900 ? "-compact" : "")}.png"));
                            encoder.Save(file);
                            link.SetValue(hoverKey, false);
                        }
                    }
                }
                window.Resources.MergedDictionaries.Clear();
                string other = theme == "DarkTheme" ? "DefaultTheme" : "DarkTheme";
                var replacement = new ResourceDictionary { Source = new Uri($"/DS4Windows;component/DS4Forms/Themes/{other}.xaml", UriKind.Relative) };
                window.Resources.MergedDictionaries.Add(replacement);
                tabs.SelectedIndex = 1;
                surface.UpdateLayout();
                var changedCard = Descendants((DependencyObject)((TabItem)tabs.Items[1]).Content).OfType<Border>().First(b => b.CornerRadius.TopLeft == 8);
                Assert.AreEqual(((SolidColorBrush)replacement["CardBackgroundColor"]).Color, ((SolidColorBrush)changedCard.Background).Color);
            }
            finally { window.Close(); }
        });
    }

    [TestMethod]
    [DataRow("COPYING", "DS4Windows.License.txt")]
    [DataRow("AGPL-3.0.txt", "DS4Windows.AgplLicense.txt")]
    [DataRow("DS5-BRIDGE-NOTICE.txt", "DS4Windows.DS5BridgeNotice.txt")]
    public void FullBundledLicensesMatchTheCanonicalCopies(string file, string resource)
    {
        string canonical = File.ReadAllText(Path.Combine(Path.GetDirectoryName(SourcePath())!, "..", file));
        string embedded = About.LoadLicenseResource(resource);
        Assert.AreEqual(canonical.Replace("\r\n", "\n"), embedded.Replace("\r\n", "\n"));
        StringAssert.Contains(About.LoadLicenseText(), embedded);
    }

    [TestMethod]
    [DataRow(1920d, 1080d, 960d, 780d)]
    [DataRow(640d, 360d, 616d, 336d)]
    public void WindowFitsScaledWorkingArea(double width, double height, double expectedWidth, double expectedHeight)
    {
        Size size = About.GetWindowSize(width, height);
        Assert.AreEqual(expectedWidth, size.Width);
        Assert.AreEqual(expectedHeight, size.Height);
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        yield return root;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var item in Descendants(VisualTreeHelper.GetChild(root, i))) yield return item;
    }

    private static string SourcePath([CallerFilePath] string file = "") => file;
}
