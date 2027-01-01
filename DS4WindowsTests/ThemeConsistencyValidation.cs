using System.Runtime.CompilerServices;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml.Linq;
using DS4Windows;
using DS4WinWPF.DS4Forms;

namespace DS4WindowsTests;

internal static class ThemeConsistencyValidation
{
    internal static void Validate(Application application, string directory, List<string> renderedFiles)
    {
        var original = application.Resources.MergedDictionaries.ToArray();
        var settings = Global.store.triggerLabSettings[8];
        try
        {
            application.Resources.MergedDictionaries.Clear();
            var dark = Dictionary("DarkTheme");
            application.Resources.MergedDictionaries.Add(dark);
            application.Resources.MergedDictionaries.Add(Dictionary("BridgeShellStyles"));
            Global.store.triggerLabSettings[8] = new TriggerLabProfileSettings { Enabled = true };
            // Construct under Dark as the main window does, then keep the same
            // controls and styles alive while switching to Light and back.
            var lab = new TriggerLabControl();
            lab.SetDevice(8);
            lab.SetResourceReference(Control.ForegroundProperty, "ForegroundColor");
            var toolbar = Extract("MainWindow", "profOptsToolbar");
            var auto = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (string name in new[] { "addProgramsBtn", "hideUncheckedBtn" })
                auto.Children.Add(Extract("AutoProfiles", name));
            foreach (string theme in new[] { "DarkTheme", "DefaultTheme", "DarkTheme" })
            {
                application.Resources.MergedDictionaries[0] = Dictionary(theme);
                var host = new StackPanel();
                host.SetResourceReference(Panel.BackgroundProperty, "SurfaceBackgroundColor");
                host.Children.Add(toolbar); host.Children.Add(auto); host.Children.Add(lab);
                Layout(host, 1500, 1250);
                Color foreground = ((SolidColorBrush)application.FindResource("ForegroundColor")).Color;
                Color raised = ((SolidColorBrush)application.FindResource("RaisedBackgroundColor")).Color;
                if (theme == "DefaultTheme") Assert.AreEqual(Color.FromRgb(234, 241, 250), raised);
                var texts = Visuals(lab).OfType<TextBlock>().ToArray();
                foreach (var title in texts.Where(t => t.Text is "L2" or "R2" or "Full-pull action" or "Game rumble vibration"))
                    Assert.AreEqual(foreground, ((SolidColorBrush)title.Foreground).Color, title.Text);
                var surfaces = Visuals(lab).OfType<Border>().Where(b =>
                    b.Style == lab.FindResource("LabRaisedSurface")).ToArray();
                Assert.AreEqual(8, surfaces.Length);
                foreach (var surface in surfaces) Assert.AreEqual(raised, ((SolidColorBrush)surface.Background).Color);
                foreach (var button in Visuals(toolbar).OfType<Button>().Concat(auto.Children.OfType<Button>()))
                {
                    button.IsEnabled = true;
                    bool primary = button.Name == "newProfListBtn";
                    Color expected = primary ? Colors.White : button.Name == "deleteProfBtn"
                        ? ((SolidColorBrush)application.FindResource("DangerColor")).Color : foreground;
                    Assert.AreEqual(expected, ((SolidColorBrush)button.Foreground).Color, button.Name);
                    foreach (var text in Visuals(button).OfType<TextBlock>())
                        Assert.AreEqual(expected, ((SolidColorBrush)text.Foreground).Color, button.Name + ": " + text.Text);
                    if (!primary)
                    {
                        var chrome = (Border)button.Template.FindName("Chrome", button);
                        var hoverKey = (DependencyPropertyKey)typeof(UIElement).GetField("IsMouseOverPropertyKey",
                            BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null);
                        button.SetValue(hoverKey, true);
                        Assert.AreEqual(raised, ((SolidColorBrush)chrome.Background).Color, "Hover must follow the current theme.");
                        button.SetValue(hoverKey, false);
                        button.IsEnabled = false;
                        Assert.AreEqual(0.5, button.Opacity, "Unavailable actions must remain visibly distinct.");
                        button.IsEnabled = true;
                    }
                }
                Save(host, Path.Combine(directory, "Theme-consistency-" + theme + ".png"), 1500, 1250);
                host.Children.Clear();
                ValidateResponsiveCards(new TriggerLabControl());
                ValidateRgb(theme, directory);
            }
            foreach (string theme in new[] { "DarkTheme", "DefaultTheme" })
            foreach (string prefix in new[] { "Theme-consistency-", "Lightbar-colours-" })
                renderedFiles.Add(Path.Combine(directory, prefix + theme + ".png"));
        }
        finally
        {
            Global.store.triggerLabSettings[8] = settings;
            application.Resources.MergedDictionaries.Clear();
            foreach (var item in original) application.Resources.MergedDictionaries.Add(item);
        }
    }

    private static void ValidateResponsiveCards(UserControl page)
    {
        var second = (Border)page.FindName("secondaryCard");
        var cards = (Grid)second.Parent;
        var first = cards.Children.OfType<Border>().First();
        var host = new Border { Child = page };
        foreach (double width in new[] { 900d, ControllerPageLayout.SplitWidth - 1, ControllerPageLayout.SplitWidth })
        {
            Layout(host, width, 650);
            Assert.AreEqual(width, page.ActualWidth, 0.1, page.GetType().Name);
            var firstPosition = first.TranslatePoint(new Point(), cards);
            var secondPosition = second.TranslatePoint(new Point(), cards);
            Assert.AreEqual(first.ActualWidth, second.ActualWidth, 0.1);
            if (width < ControllerPageLayout.SplitWidth)
            {
                Assert.AreEqual(firstPosition.X, secondPosition.X, 0.1);
                Assert.AreEqual(firstPosition.Y + first.ActualHeight + 16, secondPosition.Y, 0.1);
            }
            else
            {
                Assert.AreEqual(firstPosition.Y, secondPosition.Y, 0.1);
                Assert.AreEqual(firstPosition.X + first.ActualWidth + 16, secondPosition.X, 0.1);
            }
        }
    }

    internal static void ValidatePageWidths(string theme, FrameworkElement profilesHost, ScrollViewer profiles)
    {
        var overview = new ControllerOverviewControl { DataContext = ControllerOverviewAudioTests.JoystickOverviewModel() };
        CheckScroller(overview, (ScrollViewer)overview.FindName("overviewScroll"),
            (Border)overview.FindName("overviewControllerCard"));

        var audio = new AudioHapticsControl();
        var audioScroll = (ScrollViewer)audio.FindName("audioHapticsScroll");
        CheckScroller(audio, audioScroll, (FrameworkElement)audioScroll.Content);
        var triggerLab = new TriggerLabControl();
        var triggerScroll = (ScrollViewer)triggerLab.FindName("triggerLabScroll");
        CheckScroller(triggerLab, triggerScroll, (FrameworkElement)triggerScroll.Content);
        ValidateTriggerLabStatus(triggerLab, theme);
        CheckScroller(profilesHost, profiles, (FrameworkElement)profiles.Content);

        var autoProfiles = new AutoProfiles(new DS4WinWPF.AutoProfileHolder(false));
        var sidebar = (ScrollViewer)autoProfiles.FindName("sidebarScrollViewer");
        CheckScroller(autoProfiles, sidebar, (FrameworkElement)sidebar.Content);
        var editor = (Border)sidebar.Parent;
        Assert.AreEqual(0d, editor.TranslatePoint(new Point(), autoProfiles).Y, 0.1, $"{theme} Auto Profiles top");
        Assert.AreEqual(autoProfiles.ActualWidth, editor.TranslatePoint(new Point(editor.ActualWidth, 0), autoProfiles).X,
            0.1, $"{theme} Auto Profiles right");

        var slots = new OutputSlotManagerControl();
        Layout(slots, 1100, 780);
        foreach (FrameworkElement item in ((Grid)slots.Content).Children)
            CheckEdges(slots, item, slots.ActualWidth, theme);

        void CheckScroller(FrameworkElement host, ScrollViewer scroll, FrameworkElement content)
        {
            // Check both transitions so a disappearing scrollbar cannot leave its gutter behind.
            foreach (int height in new[] { 2200, 160, 2200 })
            {
                Layout(host, 1100, height);
                bool overflow = height == 160;
                Assert.AreEqual(overflow ? Visibility.Visible : Visibility.Collapsed,
                    scroll.ComputedVerticalScrollBarVisibility, $"{theme} {scroll.Name} at {height}");
                AssertPageEdges(scroll, content, theme);
            }
        }
    }

    private static void ValidateTriggerLabStatus(TriggerLabControl lab, string theme)
    {
        var status = (TextBlock)lab.FindName("labStatusText");
        var explanation = (TextBlock)lab.FindName("labBehaviorText");
        status.Text = "Trigger Lab is paused. Choose an effect and arm L2 or R2, then turn Enabled on.";
        explanation.Text = "Armed effects are saved per trigger and do not override the game while paused.";
        lab.FontSize = 12;
        Layout(lab, 1100, 2200);
        var panel = (FrameworkElement)status.Parent;
        double line = status.ActualHeight;
        double fixedWidth = 1100 - status.ActualWidth;
        var reference = new TextBlock { Text = status.Text, FontFamily = status.FontFamily,
            FontSize = status.FontSize, FontWeight = status.FontWeight };
        reference.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double naturalWidth = reference.DesiredSize.Width;

        // Exercise both resize directions, including a translated hint wider than the row.
        foreach (double fraction in new[] { .70, .44, .70 })
        {
            Layout(lab, fixedWidth + naturalWidth * fraction, 2200);
            var offset = explanation.TranslatePoint(new Point(), status);
            if (fraction > .5)
            {
                Assert.AreEqual(2 * line, status.ActualHeight, 1, theme);
                Assert.IsTrue(offset.X >= status.ActualWidth, theme);
                Assert.AreEqual(status.ActualHeight / 2, offset.Y + explanation.ActualHeight / 2, 1, theme);
            }
            else
            {
                Assert.AreEqual(0, offset.X, .1, theme);
                Assert.IsTrue(offset.Y > status.ActualHeight, theme);
                Assert.AreEqual(panel.ActualWidth, status.ActualWidth, .1, theme);
            }
        }

        explanation.Text += " " + explanation.Text;
        Layout(lab, fixedWidth + naturalWidth * .70, 2200);
        Assert.IsTrue(explanation.TranslatePoint(new Point(), status).Y > status.ActualHeight, theme);
        Assert.IsTrue(explanation.ActualHeight > line, theme);
        Assert.AreEqual(panel.ActualWidth, explanation.ActualWidth, .1, theme);
    }

    internal static void AssertPageEdges(ScrollViewer scroll, FrameworkElement content = null, string theme = null)
    {
        double right = scroll.ActualWidth;
        if (scroll.ComputedVerticalScrollBarVisibility == Visibility.Visible)
        {
            var bar = (FrameworkElement)scroll.Template.FindName("PART_VerticalScrollBar", scroll);
            right = bar.TranslatePoint(new Point(), scroll).X - 8;
        }
        CheckEdges(scroll, content ?? (FrameworkElement)scroll.Content, right, theme);
    }

    private static void CheckEdges(FrameworkElement page, FrameworkElement content, double right, string theme)
    {
        string context = $"{theme} {page.GetType().Name} {page.Name} {content.Name} at {page.ActualHeight}";
        double left = content.TranslatePoint(new Point(), page).X;
        Assert.AreEqual(0, left, 0.1, context);
        Assert.AreEqual(right, left + content.ActualWidth, 0.1, context);
    }

    internal static void ValidateAudioHapticsTopEdge()
    {
        var page = new AudioHapticsControl();
        var host = new Border { Child = page, UseLayoutRounding = true, SnapsToDevicePixels = true };
        var response = (Border)page.FindName("secondaryCard");
        var mainCard = ((Grid)response.Parent).Children.OfType<Border>().First();
        var scroll = (ScrollViewer)page.FindName("audioHapticsScroll");

        VisualTreeHelper.SetRootDpi(host, new DpiScale(2, 2));
        Layout(host, ControllerPageLayout.SplitWidth, 714);
        Assert.AreEqual(Visibility.Collapsed, scroll.ComputedVerticalScrollBarVisibility);
        Assert.AreEqual(2, Grid.GetColumn(response));
        var gain = (Slider)page.FindName("gainSlider");
        double wideTop = mainCard.TranslatePoint(new Point(), host).Y;
        double wideGainTop = gain.TranslatePoint(new Point(), host).Y;
        Layout(host, ControllerPageLayout.SplitWidth - 1, 714);
        Assert.AreEqual(Visibility.Visible, scroll.ComputedVerticalScrollBarVisibility);
        Assert.AreEqual(1, Grid.GetRow(response));
        Assert.AreEqual(mainCard.ActualWidth, response.ActualWidth, 0.1);
        Assert.AreEqual(wideTop, mainCard.TranslatePoint(new Point(), host).Y, 0.01);
        Assert.AreEqual(wideGainTop, gain.TranslatePoint(new Point(), host).Y, 0.01);
        Layout(host, ControllerPageLayout.SplitWidth, 714);
        Assert.AreEqual(wideTop, mainCard.TranslatePoint(new Point(), host).Y, 0.01);
        Assert.AreEqual(wideGainTop, gain.TranslatePoint(new Point(), host).Y, 0.01);
    }

    private static ResourceDictionary Dictionary(string name) => new()
    {
        Source = new Uri($"/DS4Windows;component/DS4Forms/Themes/{name}.xaml", UriKind.Relative)
    };

    private static void ValidateRgb(string theme, string directory)
    {
        Grid root = ProfileAdvancedLayoutTests.Load(theme, "Lightbar");
        foreach (var tab in Logical(root).OfType<TabControl>()) tab.SelectedIndex = 0;
        Layout(root, 980, 1300);
        var surfaces = Visuals(root).OfType<Border>().Where(b => b.Height == 40 && b.Child is Slider).ToArray();
        Assert.AreEqual(6, surfaces.Length);
        string[] light = ["#FFFDE8E8", "#FFE7F5EB", "#FFE5EEFF"];
        string[] dark = ["#FF341C24", "#FF153329", "#FF18294B"];
        for (int i = 0; i < surfaces.Length; i++)
        {
            foreach (int alpha in new[] { 0, 96, 255 })
            {
                string colour = $"#{alpha:X2}" + (i % 3 == 0 ? "FF0000" : i % 3 == 1 ? "00FF00" : "0000FF");
                surfaces[i].Tag = colour;
                Color expected = (Color)ColorConverter.ConvertFromString(theme == "DarkTheme" ? dark[i % 3] : light[i % 3]);
                Assert.AreEqual(expected, ((SolidColorBrush)surfaces[i].Background).Color,
                    "Both normal and low-battery channels must keep stable themed fills even at zero or full intensity.");
            }
            surfaces[i].Tag = "#60" + (i % 3 == 0 ? "FF0000" : i % 3 == 1 ? "00FF00" : "0000FF");
        }
        Layout(root, 980, 1300);
        Save(root, Path.Combine(directory, "Lightbar-colours-" + theme + ".png"), 980, 1300);
    }

    private static IEnumerable<DependencyObject> Logical(DependencyObject parent)
    {
        yield return parent;
        foreach (object item in LogicalTreeHelper.GetChildren(parent))
            if (item is DependencyObject child)
                foreach (var descendant in Logical(child)) yield return descendant;
    }

    private static FrameworkElement Extract(string file, string name)
    {
        XNamespace wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var source = LocalizedSource.Load(Path.Combine(SourceDirectory(), file + ".xaml"));
        var element = new XElement(source.Descendants().Single(e => (string)e.Attribute(x + "Name") == name));
        foreach (var menu in element.Descendants(wpf + "Button.ContextMenu").ToArray()) menu.Remove();
        foreach (var attr in element.DescendantsAndSelf().Attributes().ToArray())
        {
            if (attr.Name.LocalName == "Click") attr.Remove();
            else if (attr.Value.StartsWith("{lex:Loc ")) attr.Value = LocalizedSource.Resolve(attr.Value);
        }
        // A toolbar button keeps its page-local style when rendered in isolation.
        if ((string)element.Attribute("Style") == "{StaticResource AutoProfileToolbarButtonStyle}")
        {
            var style = source.Descendants(wpf + "Style").Single(e => (string)e.Attribute(x + "Key") == "AutoProfileToolbarButtonStyle");
            var inlineStyle = new XElement(style);
            inlineStyle.Attribute(x + "Key")!.Remove();
            element.Attribute("Style")!.Remove();
            element.AddFirst(new XElement(wpf + "Button.Style", inlineStyle));
        }
        element.SetAttributeValue(XNamespace.Xmlns + "x", x.NamespaceName);
        return (FrameworkElement)XamlReader.Parse(LocalizedSource.Markup(element));
    }

    internal static void Layout(FrameworkElement element, double width, double height)
    {
        element.Measure(new Size(width, height));
        element.Arrange(new Rect(0, 0, width, height));
        element.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
        element.UpdateLayout();
    }

    internal static void Save(FrameworkElement element, string path, int width, int height, Brush background = null)
    {
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        if (background != null)
        {
            var backdrop = new DrawingVisual();
            using (DrawingContext drawing = backdrop.RenderOpen())
                drawing.DrawRectangle(background, null, new Rect(0, 0, width, height));
            bitmap.Render(backdrop);
        }
        bitmap.Render(element);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = File.Create(path);
        encoder.Save(output);
    }

    internal static IEnumerable<DependencyObject> Visuals(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var nested in Visuals(child)) yield return nested;
        }
    }

    private static string SourceDirectory([CallerFilePath] string source = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", "DS4Windows", "DS4Forms"));
}
