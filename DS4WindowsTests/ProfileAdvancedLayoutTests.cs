using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml.Linq;

namespace DS4WindowsTests;

[TestClass]
public sealed class ProfileAdvancedLayoutTests
{
    [TestMethod]
    [DataRow("DarkTheme", 480d)]
    [DataRow("DefaultTheme", 480d)]
    [DataRow("DarkTheme", 980d)]
    [DataRow("DefaultTheme", 980d)]
    public void CategoriesKeepEditsAndControlsInsideTheAvailableWidth(string theme, double width)
    {
        Exception failure = null;
        Action thread = () =>
        {
            try
            {
                Grid root = Load(theme);
                Layout(root, width);
                var rumble = (Xceed.Wpf.Toolkit.IntegerUpDown)root.FindName("RumbleBoostIUD");
                rumble.Value = 135;
                var navigation = root.Children.OfType<WrapPanel>().Single().Children.OfType<RadioButton>().ToArray();
                Assert.AreEqual(5, navigation.Length);
                foreach (RadioButton category in navigation)
                {
                    category.IsChecked = true;
                    Layout(root, width);
                    Grid pages = root.Children.OfType<Grid>().Single();
                    var visible = pages.Children.OfType<ScrollViewer>().Where(page => page.Visibility == Visibility.Visible).ToArray();
                    Assert.AreEqual(1, visible.Length);
                    ScrollViewer page = visible[0];
                    ThemeConsistencyValidation.AssertPageEdges(page);
                    foreach (Expander expander in Visuals(page).OfType<Expander>().ToArray()) expander.IsExpanded = true;
                    Layout(root, width);
                    if (category.Name is "profileAdvancedInputNav" or "profileAdvancedAudioNav")
                        AssertFieldLabelColours(root, page);
                    if (category.Name == "profileAdvancedInputNav")
                    {
                        var mouseFields = (Grid)root.FindName("mouseInputFields");
                        var editors = new[] { "mouseSensitivityInput", "mouseVerticalScaleInput", "mouseOffsetInput" }
                            .Select(name => (Control)root.FindName(name)).ToArray();
                        double editorLeft = editors[0].TranslatePoint(new Point(), mouseFields).X;
                        foreach (Control editor in editors)
                        {
                            Assert.AreEqual(90d, editor.ActualWidth, 0.1);
                            Assert.AreEqual(editorLeft, editor.TranslatePoint(new Point(), mouseFields).X, 0.1);
                        }
                        var sensitivitySpeed = (TextBlock)root.FindName("mouseSensitivitySpeed");
                        double sensitivityRight = editors[0].TranslatePoint(new Point(editors[0].ActualWidth, 0), mouseFields).X;
                        Assert.AreEqual(3d, sensitivitySpeed.TranslatePoint(new Point(), mouseFields).X - sensitivityRight, 0.1);
                        var options = (Grid)Visuals(page).OfType<Expander>()
                            .Single(expander => expander.Content is Grid grid &&
                                grid.Children.OfType<Xceed.Wpf.Toolkit.DoubleUpDown>().Count() == 5).Content;
                        var fields = options.Children.OfType<Xceed.Wpf.Toolkit.DoubleUpDown>().ToArray();
                        foreach (var field in fields)
                        {
                            Assert.AreEqual(90d, field.ActualWidth, 0.1);
                            Assert.AreEqual(fields[0].TranslatePoint(new Point(), options).X,
                                field.TranslatePoint(new Point(), options).X, 0.1);
                        }
                        var suffix = options.Children.OfType<TextBlock>().Single(text => text.Text == "%");
                        var antiRadius = fields.Single(field => Grid.GetRow(field) == 4);
                        Assert.IsGreaterThanOrEqualTo(
                            antiRadius.TranslatePoint(new Point(antiRadius.ActualWidth, 0), options).X,
                            suffix.TranslatePoint(new Point(), options).X);
                    }
                    if (category.Name == "profileAdvancedAudioNav")
                    {
                        var source = (ComboBox)root.FindName("profileAdvancedAudioSource");
                        var output = (ComboBox)root.FindName("profileAdvancedAudioOutput");
                        var usbSpeaker = (ComboBox)root.FindName("profileAdvancedUsbSpeaker");
                        Assert.AreEqual(source.ActualWidth, output.ActualWidth, 0.1);
                        var form = Visuals(page).OfType<ContentControl>()
                            .Where(control => ReferenceEquals(control.Style, root.FindResource("ProfileAudioFormContent")))
                            .ToArray();
                        Assert.HasCount(4, form);
                        foreach (var group in form)
                        {
                            var card = (Border)group.Parent;
                            Assert.AreEqual(page.ViewportWidth, card.ActualWidth, 0.5);
                            Assert.AreEqual(Math.Min(card.ActualWidth - 38, 722), ((FrameworkElement)group.Content).ActualWidth, 0.5);
                        }
                        Assert.AreEqual(source.TranslatePoint(new Point(), root).X, usbSpeaker.TranslatePoint(new Point(), root).X, 0.1);
                        var processing = (ComboBox)root.FindName("profileAdvancedDynamicRange");
                        var suppression = (ComboBox)root.FindName("profileAdvancedNoiseSuppression");
                        Assert.AreEqual(3, processing.Items.Count);
                        Assert.AreEqual(4, suppression.Items.Count);
                        StringAssert.Contains(((ComboBoxItem)suppression.Items[3]).Content.ToString(), "NVIDIA");
                        var muteMaster = (CheckBox)root.FindName("MuteInputOutputCheck");
                        var speakerTarget = (CheckBox)root.FindName("profileAdvancedMuteSpeaker");
                        var microphoneTarget = (CheckBox)root.FindName("profileAdvancedMuteMic");
                        Assert.IsFalse(speakerTarget.IsEnabled);
                        Assert.IsFalse(microphoneTarget.IsEnabled);
                        muteMaster.IsChecked = true;
                        Assert.IsTrue(speakerTarget.IsEnabled);
                        Assert.IsTrue(microphoneTarget.IsEnabled);
                    }
                    foreach (Control control in Visuals(page).OfType<Control>().Where(c => c.IsVisible && c.ActualWidth > 0 && !string.IsNullOrEmpty(c.Name)))
                    {
                        Point point = control.TranslatePoint(new Point(), root);
                        Assert.IsTrue(point.X >= -2 && point.X + control.ActualWidth <= width + 2,
                            $"{theme}/{width}/{category.Content}: {control.Name} overflows the page.");
                    }
                    Assert.AreEqual(135, rumble.Value, "Changing categories must preserve unsaved edits.");
                    SaveLayout(root, $"{theme}-{width}-{category.Content}");
                }
            }
            catch (Exception error) { failure = error; }
        };
        HeadlessWpfDispatcher.Invoke(thread);
        if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
    }

    internal static void SaveLayout(FrameworkElement root, string name)
    {
        string directory = Environment.GetEnvironmentVariable("DS4W_PROFILE_LAYOUT_ARTIFACTS");
        if (string.IsNullOrEmpty(directory)) return;
        Directory.CreateDirectory(directory);
        var bitmap = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(directory, $"{name}.png"));
        encoder.Save(file);
    }

    [TestMethod]
    public void EmbeddedFeaturePagesFollowTheirHostInsteadOfTheWindowWidth()
    {
        var source = LocalizedSource.Load(SourcePath());
        foreach (string name in new[] { "AudioHapticsControl", "TriggerLabControl" })
        {
            var control = source.Descendants().Single(e => e.Name.LocalName == name);
            Assert.IsNull(control.Attribute("Width"), name);
            Assert.AreEqual("Stretch", (string)control.Attribute("HorizontalAlignment") ?? "Stretch", name);
        }
    }

    private static void AssertFieldLabelColours(Grid root, ScrollViewer page)
    {
        object labelStyle = root.FindResource("ProfileAdvancedFieldLabel");
        var labels = Visuals(page).OfType<TextBlock>()
            .Where(label => ReferenceEquals(label.Style, labelStyle)).ToArray();
        Assert.IsNotEmpty(labels);
        var themeBrush = (SolidColorBrush)root.FindResource("ForegroundColor");
        foreach (TextBlock label in labels)
            Assert.AreEqual(themeBrush.Color, ((SolidColorBrush)label.Foreground).Color, label.Text);

        // A theme change must update labels in an already-materialized page.
        root.Resources["ForegroundColor"] = Brushes.MediumPurple;
        try
        {
            foreach (TextBlock label in labels)
                Assert.AreSame(Brushes.MediumPurple, label.Foreground, label.Text);
        }
        finally { root.Resources.Remove("ForegroundColor"); }
    }

    internal static Grid Load(string theme, string page = "Advanced")
    {
        // Render the actual layout without a window, controller discovery,
        // change handlers or writes to saved profiles. Reveal all conditional
        // hardware panels to exercise the largest possible geometry.
        System.Reflection.Assembly.Load("DotNetProjects.Wpf.Extended.Toolkit");
        XNamespace wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XDocument source = LocalizedSource.Load(SourcePath());
        XElement selected = page == "NintendoSetup"
            ? LocalizedSource.Load(Path.Combine(Path.GetDirectoryName(SourcePath())!, "MainWindow.xaml")).Descendants(wpf + "Expander").Single(e => LocalizedSource.Resolve((string)e.Attribute("Header")) == "Nintendo Switch 2 controllers")
            : page is "ControllerReadings" or "OutputSlots"
            ? LocalizedSource.Load(Path.Combine(Path.GetDirectoryName(SourcePath())!, page == "OutputSlots" ? "OutputSlotManagerControl.xaml" : "ControllerReadingsControl.xaml")).Root
            : source.Descendants(wpf + "TabItem")
                .Single(e => LocalizedSource.Resolve((string)e.Attribute("Header")) == (page == "AxisConfig" ? "Axis Config" : page));
        XElement content = selected.Elements().First(e => !e.Name.LocalName.EndsWith(".Resources"));
        // The production host defers construction, not the page's geometry.
        if (content.Name.LocalName == "DeferredProfilePage")
            content = content.Descendants(wpf + "DataTemplate").First().Elements().Single();
        var markup = content.Name == wpf + "Grid" ? new XElement(content) : new XElement(wpf + "Grid", new XElement(content));
        // Render the actual shared axial layout without its controller wiring.
        foreach (XElement axial in markup.Descendants().Where(e => e.Name.LocalName == "AxialStickUserControl").ToArray())
        {
            XElement axialGrid = new XElement(LocalizedSource.Load(Path.Combine(Path.GetDirectoryName(SourcePath())!, "AxialStickUserControl.xaml")).Root.Element(wpf + "Grid"));
            axialGrid.SetAttributeValue(x + "Name", (string)axial.Attribute(x + "Name"));
            axial.ReplaceWith(axialGrid);
        }
        if (page != "Advanced")
            markup.SetAttributeValue("TextElement.Foreground", "{DynamicResource ForegroundColor}");
        markup.SetAttributeValue(XNamespace.Xmlns + "x", x.NamespaceName);
        markup.SetAttributeValue(XNamespace.Xmlns + "xctk", "http://schemas.xceed.com/wpf/xaml/toolkit");
        XNamespace controls = "clr-namespace:DS4WinWPF.DS4Forms;assembly=DS4Windows";
        markup.SetAttributeValue(XNamespace.Xmlns + "local", controls.NamespaceName);
        XNamespace converters = "clr-namespace:DS4WinWPF.DS4Forms.Converters;assembly=DS4Windows";
        markup.SetAttributeValue(XNamespace.Xmlns + "localConvert", converters.NamespaceName);
        foreach (XElement converter in markup.Descendants().Where(e => e.Name.LocalName == "ControllerVolumePercentConverter"))
            converter.Name = converters + converter.Name.LocalName;
        foreach (XElement editor in markup.Descendants().Where(e => e.Name.LocalName is "DualShock3PressureEditor" or "AudioDeviceNotice"))
            editor.Name = controls + editor.Name.LocalName;
        var strings = LocalizedSource.Load(Path.Combine(Path.GetDirectoryName(SourcePath())!, "..", "Translations", "Strings.resx"))
            .Descendants("data").ToDictionary(e => (string)e.Attribute("name"), e => e.Element("value")?.Value ?? "");
        foreach (XElement element in markup.DescendantsAndSelf())
        foreach (XAttribute attribute in element.Attributes().ToArray())
        {
            if (attribute.Name.LocalName is "Click" or "SelectionChanged" or "ValueChanged" or "Loaded" or "Unloaded" or "SizeChanged" or "Checked" or "Unchecked" or "Sorting" or "MouseDoubleClick" || attribute.Name.NamespaceName == "http://schemas.microsoft.com/expression/blend/2008") attribute.Remove();
            else if (attribute.Value.StartsWith("{lex:Loc "))
            {
                attribute.Value = LocalizedSource.Resolve(attribute.Value);
            }
            else if (attribute.Value.StartsWith("{Binding ButtonPriority") ||
                     attribute.Value.StartsWith("{Binding ElementName=buttonPriority"))
                continue; // Exercise the real profile bindings in ButtonPriorityEditorTests.
            else if (page == "Special Actions" && ((string)element.Attribute("Property") == "ToolTip" ||
                attribute.Value.StartsWith("{Binding ShowEnabledOnly")))
                continue; // Keep the full cell tooltip and the enabled-only filter binding.
            else if (attribute.Value.StartsWith("{Binding") && element.Name.LocalName != "DataTrigger" && attribute.Value != "{Binding}" && !(page is "Nintendo Options" or "NintendoSetup" && attribute.Value is "{Binding Label}" or "{Binding IsSelected}" or "{Binding ActualWidth, ElementName=switch2SetupContent}") && !(page == "Nintendo Options" && attribute.Value is "{Binding Switch2DualGyroEditor.ModeDescription}" or "{Binding Switch2DualGyroEditor.ButtonActionDescription}" or "{Binding Switch2DualGyroEditor.ButtonSelectionHint}") && !attribute.Value.Contains("ElementName=profileAdvanced") && !attribute.Value.Contains("ElementName=MuteInputOutputCheck") && !attribute.Value.Contains("ElementName=profileAxis") && !((page == "OutputSlots" || page == "Special Actions") && (attribute.Name.LocalName == "Binding" || attribute.Value.Contains("BoundInput") || attribute.Value.Contains("Active"))) && !(page == "Special Actions" && element.Name.LocalName == "DataGrid" && attribute.Name.LocalName is "ItemsSource" or "SelectedIndex" or "SelectedItem") && !(page == "ControllerReadings" && (attribute.Value.Contains("ElementName=") || attribute.Value.Contains("Source={StaticResource ForegroundColor}"))))
            {
                if (attribute.Name.LocalName == "Text" && attribute.Value.Contains("ControllerAudioHeader")) attribute.Value = "Controller audio";
                else if (attribute.Name.LocalName == "Text" && attribute.Value.StartsWith("{Binding OutputMouseSpeed,")) attribute.Value = "1200 pps";
                else if (attribute.Name.LocalName == "Text" && attribute.Value.StartsWith("{Binding MouseOffsetSpeed,")) attribute.Value = "6.00 pps";
                else attribute.Remove();
            }
        }
        XElement bridge = LocalizedSource.Load(Path.Combine(Path.GetDirectoryName(SourcePath())!, "Themes", "BridgeShellStyles.xaml")).Root;
        bridge.AddFirst(new XElement(wpf + "ResourceDictionary.MergedDictionaries",
            new XElement(wpf + "ResourceDictionary", new XAttribute("Source", $"/DS4Windows;component/DS4Forms/Themes/{theme}.xaml"))));
        XElement existingResources = markup.Element(wpf + "Grid.Resources");
        XElement[] existingEntries = existingResources?.Elements().Select(e => new XElement(e)).ToArray() ?? [];
        XElement modeStyle = source.Root.Element(wpf + "UserControl.Resources").Elements().Single(e => (string)e.Attribute(x + "Key") == "ProfileModeTabControlStyle");
        existingResources?.Remove();
        markup.AddFirst(new XElement(wpf + "Grid.Resources", new XElement(wpf + "ResourceDictionary",
            new XElement(wpf + "ResourceDictionary.MergedDictionaries", bridge),
            new XElement(wpf + "BooleanToVisibilityConverter", new XAttribute(x + "Key", "BooleanToVisibilityConverter")),
            new XElement(wpf + "Thickness", new XAttribute(x + "Key", "spaceMargin"), "0,0,0,8"),
            new XElement("{http://schemas.xceed.com/wpf/xaml/toolkit}InverseBoolConverter", new XAttribute(x + "Key", "InverseBoolConverter")),
            new XElement(modeStyle),
            new XElement(source.Root.Element(wpf + "UserControl.Resources").Elements().Single(e => (string)e.Attribute(x + "Key") == "ProfileRgbSliderStyle")), existingEntries,
            selected.Elements().FirstOrDefault(e => e.Name.LocalName.EndsWith(".Resources"))?.Elements().Where(e => (string)e.Attribute(x + "Key") != "spaceMargin").Select(e => new XElement(e)))));
        string artifactDirectory = Environment.GetEnvironmentVariable("DS4W_PROFILE_LAYOUT_ARTIFACTS");
        if (!string.IsNullOrEmpty(artifactDirectory))
        {
            Directory.CreateDirectory(artifactDirectory);
            File.WriteAllText(Path.Combine(artifactDirectory, $"{page}-{theme}-markup.xaml"), markup.ToString());
        }
        var root = (Grid)XamlReader.Parse(LocalizedSource.Markup(markup));
        root.Background = (Brush)root.FindResource("SurfaceBackgroundColor");
        return root;
    }

    internal static void Layout(FrameworkElement root, double width)
    {
        root.Measure(new Size(width, 620));
        root.Arrange(new Rect(0, 0, width, 620));
        root.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
        root.UpdateLayout();
    }

    private static IEnumerable<DependencyObject> Visuals(DependencyObject parent)
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, index);
            yield return child;
            foreach (DependencyObject descendant in Visuals(child)) yield return descendant;
        }
    }

    private static string SourcePath([CallerFilePath] string source = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", "DS4Windows", "DS4Forms", "ProfileEditor.xaml"));
}
