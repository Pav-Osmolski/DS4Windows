using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;
using DS4Windows;
using DS4WinWPF.DS4Forms;
using DS4WinWPF.DS4Forms.Themes;
using DS4WinWPF.DS4Forms.ViewModels;

namespace DS4WindowsTests;

[TestClass, DoNotParallelize]
public class ContextualHeaderTests
{
    public TestContext TestContext { get; set; }
    private static readonly AppThemeChoice[] Themes = [AppThemeChoice.Light, AppThemeChoice.Dark,
        AppThemeChoice.Graphite, AppThemeChoice.Paper, AppThemeChoice.Midnight, AppThemeChoice.HighContrast];

    [TestMethod]
    public void ContextualHeadersCentreRealContentAndGrowForWrappingAndLargerText()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            foreach (var theme in Themes)
            {
                var header = new PageHeaderControl { Title = "Overview", Description = "Your controller, active profile and output at a glance." };
                header.Resources.MergedDictionaries.Add(AppThemeCatalog.Create(theme, highContrast: false));
                foreach (double width in new[] { 800d, 320d })
                {
                    NaturalLayout(header, width);
                    Assert.IsTrue(header.ActualHeight >= 72);
                    AssertCentred(header);
                    var description = (TextBlock)header.FindName("headingDescription");
                    Assert.AreEqual(((SolidColorBrush)header.FindResource("MutedForegroundColor")).Color,
                        ((SolidColorBrush)description.Foreground).Color);
                    var border = (Border)header.FindName("headerSurface");
                    Assert.AreEqual(((SolidColorBrush)header.FindResource("BorderColor")).Color,
                        ((SolidColorBrush)border.BorderBrush).Color);
                    Save(header, $"header-{theme}-{width}", 2);
                }
                header.Description = null;
                NaturalLayout(header, 800);
                Assert.AreEqual(Visibility.Collapsed, ((TextBlock)header.FindName("headingDescription")).Visibility);
                AssertCentred(header);
                header.Description = "";
                NaturalLayout(header, 800);
                AssertCentred(header);
                header.Description = "Controller settings and profile configuration ".PadRight(170, 'W');
                ((TextBlock)header.FindName("headingDescription")).FontSize = 20;
                header.Title = "Long translated controller configuration heading";
                ((TextBlock)header.FindName("headingTitle")).FontSize = 30;
                header.FlowDirection = FlowDirection.RightToLeft;
                NaturalLayout(header, 320);
                Assert.IsTrue(header.ActualHeight > 72, "Larger or translated text must grow the header, not clip it.");
                AssertCentred(header);
                var group = (StackPanel)header.FindName("headingGroup");
                Assert.IsTrue(group.ActualHeight + 21 <= header.ActualHeight + 0.1);
            }
        });
    }

    internal void ValidateControllerCardHeight()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var footer = new AppFooterControl();
            var restart = (Button)footer.FindName("restartButton");
            int requests = 0, stops = 0;
            footer.RestartRequested += (_, _) => requests++;
            footer.ServiceToggleRequested += (_, _) => stops++;
            Assert.AreEqual(Visibility.Collapsed, restart.Visibility);
            footer.UpdateService(true);
            footer.UpdateRestart(1);
            ThemeConsistencyValidation.Layout(footer, 940, 38);
            Assert.AreEqual(Visibility.Visible, restart.Visibility);
            StringAssert.Contains(System.Windows.Automation.AutomationProperties.GetName(restart), "2");
            restart.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.AreEqual(1, requests);
            Assert.AreEqual(0, stops);
            footer.ServiceButton.IsEnabled = false;
            footer.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.DataBind);
            Assert.IsFalse(restart.IsEnabled);
            footer.UpdateService(false);
            Assert.AreEqual(Visibility.Collapsed, restart.Visibility);

            var source = LocalizedSource.Load(Path.Combine(SourceDirectory(), "MainWindow.xaml"));
            XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
            var markup = new XElement(source.Descendants().Single(n =>
                (string)n.Attribute(x + "Name") == "controllerCardInfoButton").Parent!);
            foreach (var click in markup.DescendantsAndSelf().Attributes("Click").ToArray()) click.Remove();
            markup.SetAttributeValue(XNamespace.Xmlns + "x", x.NamespaceName);
            var batteryElement = markup.Descendants().Single(n => n.Name.LocalName == "ControllerBattery");
            XNamespace local = "clr-namespace:DS4WinWPF.DS4Forms;assembly=DS4Windows";
            markup.SetAttributeValue(XNamespace.Xmlns + "local", local.NamespaceName);
            batteryElement.Name = local + "ControllerBattery";
            var card = (StackPanel)XamlReader.Parse(LocalizedSource.Markup(markup));
            card.DataContext = new { BatteryState = "100%+", BatteryIndicator = new OverviewBatteryIndicator(100, true) };
            var overview = new ControllerOverviewControl
            {
                Height = 600,
                DataContext = ControllerOverviewAudioTests.JoystickOverviewModel(),
            };
            var host = new StackPanel();
            host.Resources.MergedDictionaries.Add(AppThemeCatalog.Create(AppThemeChoice.Dark, highContrast: false));
            host.Resources.MergedDictionaries.Add(ShellStyles());
            // Preserve the right-aligned layout but give the rendered pair
            // its own origin when saving a standalone screenshot.
            host.Children.Add(new Border { Child = card, HorizontalAlignment = HorizontalAlignment.Left });
            host.Children.Add(overview);
            ThemeConsistencyValidation.Layout(host, 1100, 760);
            var overviewInfo = (Button)overview.FindName("overviewControllerInfoButton");
            var cardInfo = (Button)card.FindName("controllerCardInfoButton");
            var battery = (Border)card.FindName("controllerCardBattery");
            Assert.AreEqual(30d, overviewInfo.ActualHeight, .1);
            Assert.AreEqual(overviewInfo.ActualHeight, cardInfo.ActualHeight, .1);
            Assert.AreEqual(cardInfo.ActualHeight, battery.ActualHeight, .1);
            var value = (ControllerBattery)card.FindName("controllerCardBatteryValue");
            var label = (TextBlock)((StackPanel)((Viewbox)battery.Child).Child).Children[0];
            var icon = ThemeConsistencyValidation.Visuals(value).OfType<Viewbox>().Single();
            var percent = (TextBlock)value.FindName("batteryText");
            var fill = (Border)value.FindName("batteryFill");
            double Midpoint(FrameworkElement child) => child.TranslatePoint(new Point(0, child.ActualHeight / 2), battery).Y;
            foreach (var theme in Themes)
            {
                host.Resources.MergedDictionaries[0] = AppThemeCatalog.Create(theme, highContrast: false);
                foreach (string text in new[] { "0%", "8%", "20%", "62%", "100%", "0%+", "9%+", "50%+", "100%+" })
                {
                    int level = int.Parse(text.TrimEnd('+', '%'));
                    card.DataContext = new { BatteryState = text, BatteryIndicator = new OverviewBatteryIndicator(level, text.EndsWith('+')) };
                    card.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.DataBind);
                    ThemeConsistencyValidation.Layout(host, 1100, 760);
                    if (level == 62 && theme is AppThemeChoice.Light or AppThemeChoice.Dark)
                        Save(battery, $"controller-battery-{theme}", 2);
                    if (text == "100%+" && theme is AppThemeChoice.Light or AppThemeChoice.Dark)
                        Save(card, $"controller-card-{theme}", 2);
                    Assert.AreEqual(cardInfo.ActualWidth, battery.ActualWidth, .01);
                    Assert.AreEqual(cardInfo.TranslatePoint(new Point(), card).X,
                        battery.TranslatePoint(new Point(), card).X, .01);
                    Assert.IsTrue(label.TranslatePoint(new Point(), battery).X >= battery.Padding.Left);
                    Assert.IsTrue(percent.TranslatePoint(new Point(percent.ActualWidth, 0), battery).X
                        <= battery.ActualWidth - battery.Padding.Right);
                    Assert.AreEqual(text, percent.Text);
                    Assert.AreEqual(text.EndsWith('+') ? Visibility.Visible : Visibility.Collapsed,
                        ((Grid)value.FindName("chargingIndicator")).Visibility);
                    Assert.AreEqual(level / 100d, ((ScaleTransform)fill.RenderTransform).ScaleX, .001);
                    Assert.IsTrue(label.TranslatePoint(new Point(label.ActualWidth, 0), battery).X <
                        icon.TranslatePoint(new Point(), battery).X);
                    Assert.IsTrue(icon.TranslatePoint(new Point(icon.ActualWidth, 0), battery).X <
                        percent.TranslatePoint(new Point(), battery).X);
                    foreach (var child in new FrameworkElement[] { label, icon, percent })
                        Assert.AreEqual(battery.ActualHeight / 2, Midpoint(child), 1, $"{theme} {level}%");
                }
            }
        });
    }

    [TestMethod]
    public void ShellSwitchesSectionAndEditorHeadersAndKeepsSidebarInsetsEqual()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            foreach (var theme in Themes)
            {
                var shell = new TabControl();
                shell.Resources.MergedDictionaries.Add(AppThemeCatalog.Create(theme, highContrast: false));
                shell.Resources.MergedDictionaries.Add(ShellStyles());
                shell.Style = (Style)shell.FindResource("BridgeMainTabControlStyle");
                var actions = new OverviewHeaderActionsControl();
                shell.Tag = actions;
                var sound = (Button)actions.FindName("windowsSoundSettingsButton");
                var customize = (System.Windows.Controls.Primitives.ToggleButton)actions.FindName("customizeOverviewButton");
                var controllerOptions = (StackPanel)actions.FindName("controllerCustomizationOptions");
                var footerOptions = (CheckBox)actions.FindName("showQuickActions");
                var device = new { ControllerDisplayName = "DualSense", SelectedProfile = "Windows Control", BatteryState = "100%" };
                ShellState State(bool editor) => new() { ControllerCol = new object[] { device }, SelectedController = device,
                    ProfileEditorMode = editor, ProfileEditorSectionTitle = "Button mapping",
                    ProfileEditorSectionDescription = "Assign controller buttons and shortcuts." };
                shell.DataContext = State(false);
                var overview = new TabItem { Name = "overviewTab", Header = "Overview", Content = new Grid() };
                AppToolTips.SetHeaderHelp(overview, "Your controller, profile and output."); shell.Items.Add(overview);
                var profiles = new TabItem { Header = "Profiles", Content = new Grid() };
                AppToolTips.SetHeaderHelp(profiles, "Create and organise controller profiles."); shell.Items.Add(profiles);
                shell.SelectedIndex = 0;
                ThemeConsistencyValidation.Layout(shell, 1180, 680);
                var ordinary = (PageHeaderControl)shell.Template.FindName("sectionHeader", shell);
                var contentHost = (ContentPresenter)shell.Template.FindName("PART_SelectedContentHost", shell);
                Assert.AreEqual(new Thickness(28, 22, 28, 0), contentHost.Margin);
                Assert.AreEqual("Overview", ordinary.Title);
                Assert.AreEqual("Your controller, profile and output.", ordinary.Description);
                Assert.AreEqual(Visibility.Visible, ordinary.Visibility);
                AssertActions(ordinary, actions, sound, customize);
                shell.SelectedIndex = 1;
                ThemeConsistencyValidation.Layout(shell, 1180, 680);
                Assert.AreEqual("Profiles", ordinary.Title);
                Assert.AreEqual(new Thickness(28, 22, 28, 22), contentHost.Margin);
                Assert.AreEqual("Create and organise controller profiles.", ordinary.Description);
                AssertCentred(ordinary);
                AssertActions(ordinary, actions, sound, customize);
                var list = (ListBox)shell.Template.FindName("SidebarControllerList", shell);
                var item = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(0);
                Assert.IsNotNull(item);
                var card = (Border)item.Template.FindName("ControllerSelectorCard", item);
                double left = card.TranslatePoint(new Point(), list).X;
                double right = list.ActualWidth - card.TranslatePoint(new Point(card.ActualWidth, 0), list).X;
                Assert.AreEqual(left, right, 0.1, $"{theme}: sidebar controller card must have equal visible left/right insets.");
                shell.DataContext = State(true);
                ThemeConsistencyValidation.Layout(shell, 1180, 680);
                Assert.AreEqual("Button mapping", ordinary.Title);
                AssertCentred(ordinary);
                AssertActions(ordinary, actions, sound, customize);
                Assert.AreEqual(Visibility.Visible, controllerOptions.Visibility);
                var stopped = State(false);
                stopped.OverviewConnection = new OverviewConnectionStatus("Stopped", "", false, IsStopped: true);
                shell.DataContext = stopped;
                ThemeConsistencyValidation.Layout(shell, 940, 620);
                AssertActions(ordinary, actions, sound, customize);
                Assert.AreEqual(Visibility.Collapsed, controllerOptions.Visibility);
                Assert.AreEqual(Visibility.Visible, footerOptions.Visibility);
                Assert.AreSame(controllerOptions.Parent, footerOptions.Parent);
                shell.DataContext = new ShellState();
                ThemeConsistencyValidation.Layout(shell, 940, 620);
                Assert.AreEqual(Visibility.Collapsed, controllerOptions.Visibility);
                shell.DataContext = State(false);
                ThemeConsistencyValidation.Layout(shell, 1180, 680);
                Assert.AreEqual(Visibility.Visible, controllerOptions.Visibility);
                DisclosureAnimationTests.Pump(250);
                shell.UpdateLayout();
                Save(shell, $"shell-contextual-{theme}", 1);
                var many = (ShellState)State(false);
                many.ControllerCol = Enumerable.Range(0, 8).Select(i => (object)new
                    { ControllerDisplayName = "Controller " + (i + 1), SelectedProfile = "Default", BatteryState = "100%" }).ToArray();
                many.SelectedController = many.ControllerCol[0];
                shell.DataContext = many;
                ThemeConsistencyValidation.Layout(shell, 1180, 680);
                list.ScrollIntoView(many.ControllerCol[^1]);
                ThemeConsistencyValidation.Layout(shell, 1180, 680);
                var scroller = ThemeConsistencyValidation.Visuals(list).OfType<ScrollViewer>().First();
                Assert.IsTrue(scroller.ScrollableHeight > 0, "Additional controllers must retain a scrollable viewport.");
                Assert.AreEqual(Visibility.Visible, scroller.ComputedVerticalScrollBarVisibility);
                var last = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(7);
                Assert.IsNotNull(last);
                var bar = (System.Windows.Controls.Primitives.ScrollBar)scroller.Template.FindName("PART_VerticalScrollBar", scroller);
                var lastCard = (Border)last.Template.FindName("ControllerSelectorCard", last);
                var frame = (Border)VisualTreeHelper.GetParent(VisualTreeHelper.GetParent(list));
                double gap = bar.TranslatePoint(new Point(), frame).X - lastCard.TranslatePoint(new Point(lastCard.ActualWidth, 0), frame).X;
                Assert.AreEqual(lastCard.TranslatePoint(new Point(), frame).X, gap, 0.1, $"{theme}: gap before the scrollbar.");
                Assert.AreEqual(16d, bar.ActualWidth, 0.1, $"{theme}: sidebar scrollbar hit area.");
                var track = (System.Windows.Controls.Primitives.Track)bar.Template.FindName("PART_Track", bar);
                var grip = (Border)track.Thumb.Template.FindName("Grip", track.Thumb);
                Assert.AreEqual(bar.ActualWidth, track.Thumb.ActualWidth, .1, $"{theme}: full-width drag target.");
                Assert.AreEqual(8d, grip.ActualWidth, .1, $"{theme}: visible thumb.");
                Assert.IsGreaterThan(0d, grip.ActualHeight);
                foreach (string arrow in new[] { "PART_LineUpButton", "PART_LineDownButton" })
                {
                    var button = (System.Windows.Controls.Primitives.RepeatButton)bar.Template.FindName(arrow, bar);
                    Assert.IsTrue(button.ActualHeight >= 24);
                    var glyph = ThemeConsistencyValidation.Visuals(button).OfType<System.Windows.Shapes.Path>().Single();
                    Assert.IsTrue(glyph.ActualWidth >= 10 && glyph.ActualHeight >= 6);
                }

                // With just two tabs even a small window has room for four cards.
                ThemeConsistencyValidation.Layout(shell, 1180, 540);
                Assert.AreEqual(4d, scroller.ViewportHeight);
                shell.Items.Insert(1, new TabItem { Header = "Controllers" });
                shell.Items.Insert(2, new TabItem { Header = "Audio Haptics" });
                shell.Items.Insert(3, new TabItem { Header = "Trigger Lab", Tag = "TriggerPair" });
                foreach (string title in new[] { "Auto Profiles", "Output Slots", "Settings", "Log" })
                    shell.Items.Add(new TabItem { Header = title });
                shell.SelectedIndex = 7;
                var settings = (TabItem)shell.SelectedItem;
                var navigation = (ScrollViewer)shell.Template.FindName("SidebarNavigation", shell);
                foreach (var (height, count) in new[] { (540, 1), (610, 1), (652, 2), (710, 3), (800, 4), (1024, 4), (550, 1) })
                {
                    ThemeConsistencyValidation.Layout(shell, 1180, height);
                    scroller.ScrollToEnd();
                    ThemeConsistencyValidation.Layout(shell, 1180, height);
                    Assert.AreEqual((double)count, scroller.ViewportHeight, $"{theme}: whole rows at {height}.");
                    var highlight = (Border)settings.Template.FindName("NavItem", settings);
                    double rightEdge = highlight.TranslatePoint(new Point(highlight.ActualWidth, 0), navigation).X;
                    if (height is 540 or 550)
                    {
                        Assert.AreEqual(Visibility.Visible, navigation.ComputedVerticalScrollBarVisibility);
                        var navBar = (System.Windows.Controls.Primitives.ScrollBar)navigation.Template.FindName("PART_VerticalScrollBar", navigation);
                        Assert.AreEqual(16d, navBar.ActualWidth, .1);
                        Assert.AreEqual(8d, navBar.TranslatePoint(new Point(), navigation).X - rightEdge, .1,
                            $"{theme}: selected Settings must stay clear of the compact scrollbar.");
                        navigation.ScrollToEnd();
                        ThemeConsistencyValidation.Layout(shell, 1180, height);
                        Assert.IsGreaterThan(0d, navigation.VerticalOffset);
                    }
                    else
                    {
                        Assert.AreEqual(Visibility.Collapsed, navigation.ComputedVerticalScrollBarVisibility, $"{theme}: all tabs should fit at {height}.");
                        Assert.AreEqual(navigation.ActualWidth, rightEdge, .1);
                        Assert.AreEqual(0d, navigation.VerticalOffset);
                    }
                    if (height is 540 or 652 && theme is AppThemeChoice.Light or AppThemeChoice.Dark)
                    {
                        var sidebar = (SidebarPanel)VisualTreeHelper.GetParent(frame);
                        var surface = (Border)VisualTreeHelper.GetParent(sidebar);
                        string path = Path.Combine(TestContext.TestResultsDirectory, $"sidebar-{theme}-{height}.png");
                        ThemeConsistencyValidation.Save(sidebar, path, (int)surface.ActualWidth, height, surface.Background);
                        TestContext.AddResultFile(path);
                    }
                    Assert.AreEqual(8d - count, scroller.VerticalOffset, $"{theme}: scroll to last controller.");
                    var top = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(8 - count);
                    double firstY = top.TranslatePoint(new Point(), scroller).Y;
                    double lastY = last.TranslatePoint(new Point(0, last.ActualHeight), scroller).Y;
                    Assert.AreEqual(top.Margin.Top, firstY, 0.1, $"{theme}: complete first card.");
                    Assert.AreEqual(last.Margin.Bottom, scroller.ActualHeight - lastY, 0.1, $"{theme}: complete last card.");
                    scroller.LineUp();
                    ThemeConsistencyValidation.Layout(shell, 1180, height);
                    Assert.AreEqual(7d - count, scroller.VerticalOffset, $"{theme}: one card per arrow step.");
                }
            }
        });
    }

    // Called by ThemeResourceTests after App.xaml's shared style dependencies
    // have been loaded into the process-lifetime application fixture.
    internal void ValidateProfileActions()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            foreach (var theme in Themes)
            foreach (double width in new[] { 1400d, 650d })
            {
                var source = LocalizedSource.Load(Path.Combine(SourceDirectory(), "MainWindow.xaml"));
                XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
                var markup = new XElement(source.Descendants().Single(n => (string)n.Attribute(x + "Name") == "profOptsToolbar"));
                foreach (var attr in markup.DescendantsAndSelf().Attributes().Where(a => a.Name.LocalName == "Click").ToArray()) attr.Remove();
                markup.SetAttributeValue(XNamespace.Xmlns + "x", x.NamespaceName);
                var host = new StackPanel();
                host.Resources.MergedDictionaries.Add(AppThemeCatalog.Create(theme, highContrast: false));
                host.Resources.MergedDictionaries.Add(ShellStyles());
                host.SetResourceReference(Panel.BackgroundProperty, "SurfaceBackgroundColor");
                var toolbar = (Border)XamlReader.Parse(LocalizedSource.Markup(markup));
                var nextSection = new Border { Height = 74, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4) };
                nextSection.SetResourceReference(Border.BorderBrushProperty, "BorderColor");
                var page = new StackPanel { Margin = new Thickness(28, 22, 28, 22) };
                page.Children.Add(toolbar); page.Children.Add(nextSection); host.Children.Add(page);
                NaturalLayout(host, width);
                var buttons = ThemeConsistencyValidation.Visuals(toolbar).OfType<Button>().ToArray();
                Assert.AreEqual(9, buttons.Length);
                var migrate = buttons.Single(button => button.Name == "migrateProfiles");
                Assert.AreEqual("Migrate", ((StackPanel)migrate.Content).Children.OfType<TextBlock>().Last().Text);
                foreach (var button in buttons)
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(button.ToolTip?.ToString()), button.Name);
                    Assert.IsTrue(ToolTipService.GetShowOnDisabled(button), button.Name);
                }
                foreach (var button in buttons) Assert.AreEqual(buttons[0].ActualHeight, button.ActualHeight, 0.1);
                Assert.AreEqual(new Thickness(0), toolbar.BorderThickness);
                Assert.AreEqual(new Thickness(0), toolbar.Padding);
                Assert.AreEqual((byte)0, ((SolidColorBrush)toolbar.Background).Color.A);
                Assert.AreEqual(buttons[0].TranslatePoint(new Point(), host).X,
                    nextSection.TranslatePoint(new Point(), host).X, 0.1, "The first action must align with section outlines.");
                double top = buttons.Min(b => b.TranslatePoint(new Point(), host).Y);
                double bottom = buttons.Max(b => b.TranslatePoint(new Point(0, b.ActualHeight), host).Y);
                double gap = nextSection.TranslatePoint(new Point(), host).Y - bottom;
                Assert.AreEqual(22d, top, 0.1);
                Assert.AreEqual(top, gap, 0.1, "Space above and below visible actions must be equal.");
                if (width == 650) Assert.IsTrue(buttons.Select(b => b.TranslatePoint(new Point(), host).Y).Distinct().Count() > 1);
                Save(host, $"profile-actions-{theme}-{width}", 1);

                if (width == 1400)
                {
                    // Use measured widths so the two wrap points follow the font and theme.
                    foreach (int firstOnNextRow in new[] { 8, 7 })
                    {
                        double available = buttons.Take(firstOnNextRow).Sum(b => b.DesiredSize.Width);
                        NaturalLayout(host, available + page.Margin.Left + page.Margin.Right + 2);
                        var first = buttons[firstOnNextRow].TranslatePoint(new Point(), host);
                        Assert.IsTrue(first.Y > buttons[firstOnNextRow - 1].TranslatePoint(new Point(), host).Y);
                        Assert.AreEqual(nextSection.TranslatePoint(new Point(), host).X, first.X, 0.1,
                            "Wrapped actions must align with the section below.");
                        Assert.AreEqual(first.Y, migrate.TranslatePoint(new Point(), host).Y, 0.1);
                        Save(host, $"profile-actions-{theme}-wrap-{firstOnNextRow}", 1);
                    }
                }
            }
        });
    }

    private static ResourceDictionary ShellStyles() => new() { Source = new Uri(
        "/DS4Windows;component/DS4Forms/Themes/BridgeShellStyles.xaml", UriKind.Relative) };

    private sealed class ShellState
    {
        public object[] ControllerCol { get; set; }
        public object SelectedController { get; set; }
        public bool HasSelectedController => SelectedController != null;
        public OverviewConnectionStatus OverviewConnection { get; set; } = new("", "", false);
        public bool ProfileEditorMode { get; set; }
        public string ProfileEditorSectionTitle { get; set; }
        public string ProfileEditorSectionDescription { get; set; }
    }

    private static void NaturalLayout(FrameworkElement element, double width)
    {
        element.Measure(new Size(width, double.PositiveInfinity));
        element.Arrange(new Rect(0, 0, width, element.DesiredSize.Height));
        element.UpdateLayout();
    }

    private static void AssertCentred(PageHeaderControl header)
    {
        var group = (StackPanel)header.FindName("headingGroup");
        double centre = group.TranslatePoint(new Point(0, group.ActualHeight / 2), header).Y;
        Assert.AreEqual((header.ActualHeight - 1) / 2, centre, 0.6, "Centre the complete title/description group above the divider.");
    }

    private static void AssertActions(PageHeaderControl header, OverviewHeaderActionsControl actions,
        Button sound, System.Windows.Controls.Primitives.ToggleButton customize)
    {
        Assert.AreSame(actions, header.Actions);
        Assert.AreEqual("Customize Overview", ((TextBlock)actions.FindName("overviewCustomizationTitle")).Text);
        Assert.AreSame(customize,
            ((System.Windows.Controls.Primitives.Popup)actions.FindName("overviewCustomization")).PlacementTarget);
        Assert.AreEqual(Visibility.Visible, sound.Visibility);
        Assert.AreEqual(Visibility.Visible, customize.Visibility);
        Assert.IsTrue(sound.ActualWidth > 0 && customize.ActualWidth > 0);
        var soundCenter = sound.TranslatePoint(new Point(0, sound.ActualHeight / 2), header);
        var customizeRight = customize.TranslatePoint(new Point(customize.ActualWidth, customize.ActualHeight / 2), header);
        Assert.AreEqual((header.ActualHeight - 1) / 2, soundCenter.Y, .6);
        Assert.AreEqual(soundCenter.Y, customizeRight.Y, .6);
        Assert.AreEqual(32, (header.ActualWidth - customizeRight.X) * VisualTreeHelper.GetDpi(header).DpiScaleX, .6);
    }

    private void Save(FrameworkElement element, string name, int scale)
    {
        string path = Path.Combine(TestContext.TestResultsDirectory, name + ".png");
        Directory.CreateDirectory(TestContext.TestResultsDirectory);
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth * scale),
            (int)Math.Ceiling(element.ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(element);
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using (var output = File.Create(path)) encoder.Save(output);
        TestContext.AddResultFile(path);
    }

    private static string SourceDirectory([CallerFilePath] string source = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source), "..", "DS4Windows", "DS4Forms"));
}
