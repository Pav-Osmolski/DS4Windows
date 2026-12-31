using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Xml.Linq;
using System.Xml.Serialization;
using DS4Windows;
using DS4WinWPF.DS4Control.DTOXml;
using DS4WinWPF.DS4Forms;
using DS4WinWPF.DS4Forms.Themes;
using DS4WinWPF.DS4Forms.ViewModels;

namespace DS4WindowsTests;

[TestClass]
[DoNotParallelize]
public sealed class SidebarIconTests
{
    [TestMethod]
    [DataRow(SidebarIconChoice.BlueTile)]
    [DataRow(SidebarIconChoice.MidnightCircle)]
    [DataRow(SidebarIconChoice.BlueFrame)]
    [DataRow(SidebarIconChoice.Controller)]
    [DataRow(SidebarIconChoice.AngularBadge)]
    public void SelectionRoundTripsWithoutChangingTrayChoice(SidebarIconChoice choice)
    {
        var dto = new AppSettingsDTO();
        dto.MapFrom(new BackingStore { sidebarIcon = choice, useIconChoice = TrayIconChoice.White });
        var serializer = new XmlSerializer(typeof(AppSettingsDTO));
        using var writer = new StringWriter();
        serializer.Serialize(writer, dto);
        StringAssert.Contains(writer.ToString(), $"<SidebarIcon>{choice}</SidebarIcon>");
        using var reader = new StringReader(writer.ToString());
        var destination = new BackingStore();
        ((AppSettingsDTO)serializer.Deserialize(reader)).MapTo(destination);
        Assert.AreEqual(choice, destination.sidebarIcon);
        Assert.AreEqual(TrayIconChoice.White, destination.useIconChoice);
    }

    [TestMethod]
    [DataRow("<Profile />")]
    [DataRow("<Profile><SidebarIcon /></Profile>")]
    [DataRow("<Profile><SidebarIcon>removed-icon</SidebarIcon></Profile>")]
    [DataRow("<Profile><SidebarIcon>999</SidebarIcon></Profile>")]
    [DataRow("<Profile><SidebarIcon>-1</SidebarIcon></Profile>")]
    public void OldAndInvalidSettingsFallBackToBlueTile(string xml)
    {
        using var reader = new StringReader(xml);
        var dto = (AppSettingsDTO)new XmlSerializer(typeof(AppSettingsDTO)).Deserialize(reader);
        var destination = new BackingStore { sidebarIcon = SidebarIconChoice.Controller };
        dto.MapTo(destination);
        Assert.AreEqual(SidebarIconChoice.BlueTile, destination.sidebarIcon);
    }

    [TestMethod]
    public void ChoicesHaveRequestedOrderNamesAndNotifyOnlyForValidChanges()
    {
        var previous = Global.UseSidebarIcon;
        try
        {
            Global.UseSidebarIcon = SidebarIconChoice.BlueTile;
            var model = (SettingsViewModel)RuntimeHelpers.GetUninitializedObject(typeof(SettingsViewModel));
            CollectionAssert.AreEqual(new[] { "Blue Tile", "Midnight Circle", "Blue Frame", "Controller", "Angular Badge" },
                model.SidebarIconChoices.Select(choice => choice.Name).ToArray());
            int changed = 0;
            model.SidebarIconIndexChanged += (_, _) => changed++;
            model.SidebarIconIndex = -1;
            model.SidebarIconIndex = 999;
            model.SidebarIconIndex = 0;
            Assert.AreEqual(0, changed);
            model.SidebarIconIndex = 4;
            Assert.AreEqual(SidebarIconChoice.AngularBadge, Global.UseSidebarIcon);
            Assert.AreEqual(1, changed);
        }
        finally { Global.UseSidebarIcon = previous; }
    }

    [TestMethod]
    [DataRow("DarkTheme")]
    [DataRow("DefaultTheme")]
    public void ActualPickerShowsEachPreviewAndUpdatesTheSavedChoice(string theme)
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var previous = Global.UseSidebarIcon;
            try
            {
                Global.UseSidebarIcon = SidebarIconChoice.BlueTile;
                XNamespace wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
                XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
                var markup = new XElement(LocalizedSource.Load(SourcePath()).Descendants(wpf + "ComboBox")
                    .Single(element => (string)element.Attribute(x + "Name") == "sidebarIconCombo"));
                markup.SetAttributeValue(XNamespace.Xmlns + "x", x.NamespaceName);
                var combo = (ComboBox)XamlReader.Parse(LocalizedSource.Markup(markup));
                var bridge = LocalizedSource.Load(Path.Combine(Path.GetDirectoryName(SourcePath())!, "Themes", "BridgeShellStyles.xaml")).Root;
                bridge.AddFirst(new XElement(wpf + "ResourceDictionary.MergedDictionaries",
                    new XElement(wpf + "ResourceDictionary", new XAttribute("Source",
                        $"/DS4Windows;component/DS4Forms/Themes/{theme}.xaml"))));
                combo.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(LocalizedSource.Markup(bridge)));
                combo.DataContext = RuntimeHelpers.GetUninitializedObject(typeof(SettingsViewModel));
                foreach (var choice in SidebarIconCatalog.Choices)
                {
                    combo.SelectedIndex = (int)choice.Value;
                    combo.Measure(new Size(220, 60));
                    combo.Arrange(new Rect(0, 0, 220, combo.DesiredSize.Height));
                    combo.UpdateLayout();
                    Assert.AreEqual(choice.Value, Global.UseSidebarIcon);
                    Assert.AreSame(choice.Image, Visuals(combo).OfType<Image>().Single().Source);
                    Assert.IsTrue(Visuals(combo).OfType<TextBlock>().Any(text => text.Text == choice.Name));
                }
            }
            finally { Global.UseSidebarIcon = previous; }
        });
    }

    [TestMethod]
    [DataRow("DarkTheme")]
    [DataRow("DefaultTheme")]
    public void ActualSidebarUpdatesKeepsCompactLayoutAndSurvivesThemeChanges(string theme)
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var resources = new ResourceDictionary();
            resources.MergedDictionaries.Add(Theme(theme));
            resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri("/DS4Windows;component/DS4Forms/Themes/BridgeShellStyles.xaml", UriKind.Relative),
            });
            var tabs = new TabControl { Resources = resources, Style = (Style)resources["BridgeMainTabControlStyle"] };
            tabs.Items.Add(new TabItem { Header = "Overview", Content = new Grid() });
            Layout(tabs);
            var icon = (Image)tabs.Template.FindName("SidebarBrandIconImage", tabs);
            Assert.IsNotNull(icon);
            var button = (Button)tabs.Template.FindName("SidebarAboutButton", tabs);
            Assert.AreSame(icon, button.Content);
            var header = (Panel)button.Parent;
            foreach (var choice in SidebarIconCatalog.Choices)
            {
                var bitmap = (BitmapSource)choice.Image;
                Assert.IsTrue(bitmap.IsFrozen);
                Assert.AreEqual(1254, bitmap.PixelWidth);
                Assert.AreEqual(1254, bitmap.PixelHeight);
                var rgba = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
                byte[] corner = new byte[4];
                rgba.CopyPixels(new Int32Rect(0, 0, 1, 1), corner, 4, 0);
                Assert.AreEqual((byte)0, corner[3], "Transparent PNG corners must remain transparent.");
                SidebarIconCatalog.Apply(resources, choice.Value);
                Layout(tabs);
                Assert.AreSame(choice.Image, icon.Source, "Changing the resource must update the live template.");
                Assert.AreEqual(44d, icon.ActualWidth);
                Assert.AreEqual(44d, icon.ActualHeight);
                Assert.AreEqual(60d, header.ActualHeight, "Keep the header and content below it in place.");
                var title = header.Children.OfType<StackPanel>().Single();
                var headerArea = (FrameworkElement)header.Parent;
                Assert.AreEqual(headerArea.ActualWidth / 2, header.TranslatePoint(new Point(), headerArea).X + header.ActualWidth / 2, 0.5d,
                    "Center the logo and title as one group within the sidebar.");
                Assert.AreEqual(icon.TranslatePoint(new Point(), tabs).Y + icon.ActualHeight / 2, title.TranslatePoint(new Point(), tabs).Y + title.ActualHeight / 2, 0.01d, "Center the icon with both title lines.");
                Assert.IsTrue(title.TranslatePoint(new Point(), tabs).X + title.ActualWidth <= 238,
                    "The compact icon must leave room for the application name.");
                foreach (double scale in new[] { 1d, 1.5d, 2d, 3d }) Save(tabs, theme, choice.Value, scale);
                resources.MergedDictionaries[0] = Theme(theme == "DarkTheme" ? "DefaultTheme" : "DarkTheme");
                Layout(tabs);
                Assert.AreSame(choice.Image, icon.Source, "Theme changes must retain the selected image.");
                resources.MergedDictionaries[0] = Theme(theme);
            }
        });
    }

    [TestMethod]
    public void SidebarLogoOpensAboutAndKeepsKeyboardFocusOutsideTheArtwork()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            foreach (var theme in AppThemeCatalog.Choices.Where(c => c.Value > 0))
            {
                var tabs = new TabControl();
                tabs.Resources.MergedDictionaries.Add(AppThemeCatalog.Create((AppThemeChoice)theme.Value, highContrast: false));
                tabs.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("/DS4Windows;component/DS4Forms/Themes/BridgeShellStyles.xaml", UriKind.Relative)
                });
                int requests = 0;
                tabs.CommandBindings.Add(new CommandBinding(SidebarPanel.AboutCommand, (_, _) => requests++));
                tabs.Style = (Style)tabs.Resources["BridgeMainTabControlStyle"];
                tabs.Items.Add(new TabItem { Header = "Overview" });
                using var source = new HwndSource(new HwndSourceParameters("Sidebar logo test")
                    { Width = 1180, Height = 760, WindowStyle = unchecked((int)0x80000000) });
                source.RootVisual = tabs;
                Layout(tabs);
                var button = (Button)tabs.Template.FindName("SidebarAboutButton", tabs);
                Assert.IsTrue(button.Focusable && button.IsTabStop && button.IsEnabled);
                Assert.AreEqual(UiText.Get("_About").Replace("_", ""), AutomationProperties.GetName(button));
                Assert.AreEqual(AutomationProperties.GetName(button), button.ToolTip);
                var surface = (Border)button.Template.FindName("LogoSurface", button);
                foreach (bool hovering in new[] { true, false })
                {
                    DisclosureAnimationTests.SetMouseOver(button, hovering);
                    Assert.IsTrue(VisualStateManager.GoToState(button, hovering ? "MouseOver" : "Normal", true));
                    double target = hovering ? 0.88 : 1;
                    var timer = System.Diagnostics.Stopwatch.StartNew();
                    while (Math.Abs(surface.Opacity - target) > 0.01 && timer.Elapsed < TimeSpan.FromSeconds(2))
                        DisclosureAnimationTests.Pump(15);
                    Assert.AreEqual(target, surface.Opacity, 0.01, $"{theme.SourceName} hover={hovering}");
                }
                var focus = new Control { Style = button.FocusVisualStyle };
                focus.Measure(button.RenderSize);
                focus.Arrange(new Rect(button.RenderSize));
                var ring = Visuals(focus).OfType<System.Windows.Shapes.Rectangle>().Single();
                Rect bounds = ring.TransformToAncestor(focus).TransformBounds(new Rect(ring.RenderSize));
                Assert.IsTrue(bounds.Right < button.ActualWidth + button.Margin.Right, "Leave space before the title.");
                // The Controller artwork fills the image all the way to the left and right edges.
                bounds.Inflate(-ring.StrokeThickness - 1, -ring.StrokeThickness - 1);
                Assert.IsTrue(bounds.Contains(new Rect(button.RenderSize)), "Keep a clear gap around the logo.");
                ((IInvokeProvider)new ButtonAutomationPeer(button)).Invoke();
                DisclosureAnimationTests.Pump(20);
                Assert.AreEqual(1, requests);
                tabs.DataContext = new { ProfileEditorMode = true };
                Layout(tabs);
                Assert.IsFalse(button.IsEnabled, "A hidden logo must not receive keyboard focus.");
            }
        });
    }

    [TestMethod]
    [DataRow(0d)]
    [DataRow(137d)]
    [DataRow(360d)]
    public void HueRoundTripsWithIconAndTraySettings(double hue)
    {
        var dto = new AppSettingsDTO();
        dto.MapFrom(new BackingStore { sidebarIconHue = hue, sidebarIcon = SidebarIconChoice.AngularBadge, useIconChoice = TrayIconChoice.White });
        var serializer = new XmlSerializer(typeof(AppSettingsDTO));
        using var writer = new StringWriter();
        serializer.Serialize(writer, dto);
        using var reader = new StringReader(writer.ToString());
        var destination = new BackingStore();
        ((AppSettingsDTO)serializer.Deserialize(reader)).MapTo(destination);
        Assert.AreEqual(hue, destination.sidebarIconHue);
        Assert.AreEqual(SidebarIconChoice.AngularBadge, destination.sidebarIcon);
        Assert.AreEqual(TrayIconChoice.White, destination.useIconChoice);
    }

    [TestMethod]
    public void HueRotationPreservesTransparencyAndNeutralColours()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            byte[] pixels = [0, 0, 255, 128, 255, 255, 255, 255, 100, 100, 100, 255, 9, 8, 7, 0];
            var source = BitmapSource.Create(4, 1, 96, 96, PixelFormats.Bgra32, null, pixels, 16);
            byte[] shifted = new byte[16];
            SidebarIconCatalog.RotateHue(source, 120).CopyPixels(shifted, 16, 0);
            CollectionAssert.AreEqual(new byte[] { 0, 255, 0, 128, 255, 255, 255, 255, 100, 100, 100, 255, 9, 8, 7, 0 }, shifted);
            SidebarIconCatalog.RotateHue(source, 360).CopyPixels(shifted, 16, 0);
            CollectionAssert.AreEqual(pixels, shifted);
        });
    }

    [TestMethod]
    public void ActualHueSliderUpdatesSavedValueAndAllPreviewsThenResets()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            double previousHue = Global.SidebarIconHue;
            try
            {
                Global.SidebarIconHue = 0;
                var resources = new ResourceDictionary();
                resources.MergedDictionaries.Add(Theme("DarkTheme"));
                SidebarIconCatalog.Apply(resources, SidebarIconChoice.BlueTile);
                var original = SidebarIconCatalog.Choices.Select(c => c.Image).ToArray();
                XNamespace wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
                XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
                var markup = new XElement(LocalizedSource.Load(SourcePath()).Descendants(wpf + "Slider")
                    .Single(e => (string)e.Attribute(x + "Name") == "sidebarHueSlider"));
                markup.SetAttributeValue(XNamespace.Xmlns + "x", x.NamespaceName);
                var slider = (Slider)XamlReader.Parse(LocalizedSource.Markup(markup));
                var model = (SettingsViewModel)RuntimeHelpers.GetUninitializedObject(typeof(SettingsViewModel));
                model.SidebarIconHueChanged += (_, _) => SidebarIconCatalog.Apply(resources, SidebarIconChoice.BlueTile, model.SidebarIconHue);
                slider.DataContext = model;
                var combo = LayoutAppearanceCombo("sidebarIconCombo", model);
                var preview = Visuals(combo).OfType<Image>().Single();
                AssertPreviewFits(combo, preview, new Size(24, 24));

                slider.Measure(new Size(300, 40));
                System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background);
                slider.SetCurrentValue(Slider.ValueProperty, 120d);
                System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background);
                Assert.AreEqual(120d, slider.Value, $"binding={slider.GetBindingExpression(Slider.ValueProperty)?.Status}; error={slider.GetBindingExpression(Slider.ValueProperty)?.HasError}; max={slider.Maximum}");
                Assert.AreEqual(120d, Global.SidebarIconHue);
                for (int i = 0; i < original.Length; i++) Assert.AreNotSame(original[i], SidebarIconCatalog.Choices[i].Image);
                Assert.AreSame(SidebarIconCatalog.Choices[0].Image, resources[SidebarIconCatalog.ResourceKey]);
                Assert.AreSame(SidebarIconCatalog.Choices[model.SidebarIconIndex].Image, preview.Source, "The visible dropdown preview must update without changing selection.");
                model.SidebarIconHue = 0;
                slider.GetBindingExpression(Slider.ValueProperty)!.UpdateTarget();
                Assert.AreEqual(0d, slider.Value);
                for (int i = 0; i < original.Length; i++) Assert.AreSame(original[i], SidebarIconCatalog.Choices[i].Image);
                Assert.AreEqual(0d, SidebarIconPolicy.NormalizeHue(double.NaN));
                Assert.AreEqual(0d, SidebarIconPolicy.NormalizeHue(double.PositiveInfinity));
                Assert.AreEqual(0d, SidebarIconPolicy.NormalizeHue(-1));
                Assert.AreEqual(360d, SidebarIconPolicy.NormalizeHue(361));
            }
            finally
            {
                Global.SidebarIconHue = previousHue;
                SidebarIconCatalog.Apply(new ResourceDictionary(), Global.UseSidebarIcon, previousHue);
            }
        });
    }

    [TestMethod]
    public void AppearanceThemePreviewFitsAndIsCenteredAtStandardHeight()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var model = (SettingsViewModel)RuntimeHelpers.GetUninitializedObject(typeof(SettingsViewModel));
            var combo = LayoutAppearanceCombo("appThemeCom", model);
            combo.ClearValue(ComboBox.SelectedValueProperty);
            for (int index = 0; index < combo.Items.Count; index++)
            {
                combo.SetCurrentValue(ComboBox.SelectedIndexProperty, index);
                combo.UpdateLayout();
                var sampleText = Visuals(combo).OfType<TextBlock>().Single(block => block.Text == "Aa");
                var sample = (Border)VisualTreeHelper.GetParent(VisualTreeHelper.GetParent(sampleText));
                AssertPreviewFits(combo, sample, new Size(38, 24));
            }
        });
    }

    [TestMethod]
    public void TrayIconPreviewsAndLabelsAreCenteredAtStandardHeight()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var model = (SettingsViewModel)RuntimeHelpers.GetUninitializedObject(typeof(SettingsViewModel));
            var combo = LayoutAppearanceCombo("useIconChoiceCom", model);
            combo.ClearValue(ComboBox.SelectedIndexProperty);
            for (int index = 0; index < combo.Items.Count; index++)
            {
                // A ComboBoxItem with inline content projects a visual copy into the closed field.
                var content = (StackPanel)((ComboBoxItem)combo.Items[index]).Content;
                content.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                content.Arrange(new Rect(content.DesiredSize));
                combo.SelectedIndex = index;
                combo.UpdateLayout();

                var selection = (FrameworkElement)combo.SelectionBoxItem;
                AssertPreviewFits(combo, selection, content.RenderSize);
                var image = Visuals(content).OfType<Image>().Single();
                var label = Visuals(content).OfType<TextBlock>().Single();
                Assert.AreEqual(new Size(20, 20), image.RenderSize);
                AssertVerticallyCentered(content, image);
                AssertVerticallyCentered(content, label);
            }
        });
    }

    [TestMethod]
    [DataRow("appThemeCom", 38, 24)]
    [DataRow("sidebarIconCombo", 24, 24)]
    [DataRow("useIconChoiceCom", 20, 20)]
    public void AppearancePopupRowsFitOriginalArtworkAtStandardHeight(string name, int width, int height)
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var model = (SettingsViewModel)RuntimeHelpers.GetUninitializedObject(typeof(SettingsViewModel));
            var combo = LayoutAppearanceCombo(name, model);
            var popup = (Popup)combo.Template.FindName("PART_Popup", combo);
            ThemeConsistencyValidation.Layout((FrameworkElement)popup.Child, 300, 500);
            Assert.IsGreaterThan(0, combo.Items.Count);

            for (int index = 0; index < combo.Items.Count; index++)
            {
                var row = (ComboBoxItem)combo.ItemContainerGenerator.ContainerFromIndex(index);
                Assert.AreEqual(34d, row.ActualHeight, 0.01, $"{name} row {index}");

                var visuals = Visuals(row);
                FrameworkElement artwork = name == "appThemeCom"
                    ? (Border)VisualTreeHelper.GetParent(VisualTreeHelper.GetParent(
                        visuals.OfType<TextBlock>().Single(block => block.Text == "Aa")))
                    : visuals.OfType<Image>().Single();

                Rect bounds = artwork.TransformToAncestor(row).TransformBounds(new Rect(artwork.RenderSize));
                Assert.AreEqual(width, bounds.Width, 0.01);
                Assert.AreEqual(height, bounds.Height, 0.01);
                Assert.IsTrue(bounds.Top >= 0 && bounds.Bottom <= row.ActualHeight);
                AssertVerticallyCentered(row, artwork);
            }
        });
    }

    private static ComboBox LayoutAppearanceCombo(string name, SettingsViewModel model)
    {
        XNamespace wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var markup = new XElement(LocalizedSource.Load(SourcePath()).Descendants(wpf + "ComboBox")
            .Single(e => (string)e.Attribute(x + "Name") == name));
        markup.SetAttributeValue(XNamespace.Xmlns + "x", x.NamespaceName);
        var combo = (ComboBox)XamlReader.Parse(LocalizedSource.Markup(markup));
        var bridge = LocalizedSource.Load(Path.Combine(Path.GetDirectoryName(SourcePath())!, "Themes", "BridgeShellStyles.xaml")).Root;
        bridge.AddFirst(new XElement(wpf + "ResourceDictionary.MergedDictionaries",
            new XElement(wpf + "ResourceDictionary", new XAttribute("Source", "/DS4Windows;component/DS4Forms/Themes/DarkTheme.xaml"))));
        combo.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(LocalizedSource.Markup(bridge)));
        combo.DataContext = model;
        combo.Measure(new Size(300, 60));
        combo.Arrange(new Rect(0, 0, 300, 60));
        combo.UpdateLayout();
        return combo;
    }

    private static void AssertPreviewFits(ComboBox combo, FrameworkElement preview, Size expectedSize)
    {
        var site = (ContentPresenter)combo.Template.FindName("ContentSite", combo);
        Rect bounds = preview.TransformToAncestor(site).TransformBounds(new Rect(preview.RenderSize));
        Assert.AreEqual(34, combo.ActualHeight, 0.01);
        Assert.AreEqual(expectedSize.Width, bounds.Width, 0.01);
        Assert.AreEqual(expectedSize.Height, bounds.Height, 0.01);
        Assert.IsTrue(bounds.Top >= 0 && bounds.Bottom <= site.ActualHeight);
        AssertVerticallyCentered(combo, preview);
    }

    private static void AssertVerticallyCentered(FrameworkElement parent, FrameworkElement preview)
    {
        double center = preview.TransformToAncestor(parent).Transform(new Point(0, preview.ActualHeight / 2)).Y;
        Assert.AreEqual(parent.ActualHeight / 2, center, 0.5);
    }

    private static ResourceDictionary Theme(string name) => new()
    {
        Source = new Uri($"/DS4Windows;component/DS4Forms/Themes/{name}.xaml", UriKind.Relative),
    };

    private static string SourcePath([CallerFilePath] string caller = "") =>
        Path.Combine(Path.GetDirectoryName(caller)!, "..", "DS4Windows", "DS4Forms", "MainWindow.xaml");

    private static IEnumerable<DependencyObject> Visuals(DependencyObject root)
    {
        yield return root;
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            foreach (var child in Visuals(VisualTreeHelper.GetChild(root, index))) yield return child;
    }

    private static void Layout(FrameworkElement element)
    {
        element.Measure(new Size(1180, 760));
        element.Arrange(new Rect(0, 0, 1180, 760));
        element.UpdateLayout();
    }

    private static void Save(FrameworkElement element, string theme, SidebarIconChoice choice, double scale)
    {
        string directory = Environment.GetEnvironmentVariable("DS4W_SIDEBAR_ICON_ARTIFACTS");
        if (string.IsNullOrEmpty(directory)) return;
        Directory.CreateDirectory(directory);
        var bitmap = new RenderTargetBitmap((int)(238 * scale), (int)(100 * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(element);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(directory, $"{theme}-{choice}-{scale * 100:0}.png"));
        encoder.Save(file);
    }
}
