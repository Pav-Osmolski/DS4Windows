using Microsoft.VisualStudio.TestTools.UnitTesting;
using DS4WinWPF;
using DS4WinWPF.DS4Forms;
using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DS4WindowsTests
{
    [TestClass]
    [DoNotParallelize]
    public class ThemeResourceTests
    {
        public TestContext TestContext { get; set; }

        private static void ValidateSaveLocationDialog(Application application, string directory, List<string> files)
        {
            var palettes = application.Resources.MergedDictionaries;
            ResourceDictionary original = palettes[0];
            var temp = System.IO.Directory.CreateTempSubdirectory("ds4w-picker-");
            try
            {
                var storage = new DS4Windows.SettingsStorage(
                    System.IO.Path.Combine(temp.FullName, "Portable", new string('x', 100)),
                    System.IO.Path.Combine(temp.FullName, "Roaming", "DS4Windows"),
                    System.IO.Path.Combine(temp.FullName, "Preference"));
                foreach (var theme in Enum.GetValues<DS4Windows.AppThemeChoice>())
                {
                    palettes[0] = DS4WinWPF.DS4Forms.Themes.AppThemeCatalog.Create(theme, highContrast: false);
                    bool multiple = theme != DS4Windows.AppThemeChoice.Light;
                    var dialog = new SaveWhere(multiple, storage);
                    try
                    {
                        var scroll = (ScrollViewer)dialog.Content;
                        var account = (Button)dialog.FindName("appdataBtn");
                        var portable = (Button)dialog.FindName("progFolderBtn");
                        var help = (TextBlock)dialog.FindName("existingHelp");
                        Assert.AreEqual(SizeToContent.Height, dialog.SizeToContent);
                        Assert.AreEqual(multiple ? Visibility.Visible : Visibility.Collapsed, help.Visibility);
                        Assert.IsTrue(((Button)dialog.FindName("cancelBtn")).IsCancel);
                        ThemeConsistencyValidation.Layout(scroll, 540, 510);
                        Assert.AreEqual(0, scroll.ScrollableHeight, 0.1);
                        Assert.AreEqual(account.ActualWidth, portable.ActualWidth, 0.1);
                        Assert.AreEqual("AppData", System.Windows.Automation.AutomationProperties.GetName(account));
                        Assert.IsTrue(ThemeConsistencyValidation.Visuals(portable).OfType<TextBlock>()
                            .Any(text => text.Text == storage.Root(DS4Windows.SettingsFolder.Program) &&
                                         text.TextWrapping == TextWrapping.Wrap));
                        if (directory != null)
                        {
                            string path = System.IO.Path.Combine(directory, $"SaveLocation-{theme}.png");
                            ThemeConsistencyValidation.Save(scroll, path, 540, 510, dialog.Background);
                            files.Add(path);
                        }
                        ThemeConsistencyValidation.Layout(scroll, 320, 210);
                        Assert.IsTrue(scroll.ScrollableHeight > 0);
                        Assert.AreEqual(0, scroll.ScrollableWidth, 0.1);
                        Assert.IsFalse(dialog.ChoiceMade);
                    }
                    finally { dialog.Close(); }
                }
                Assert.IsFalse(temp.EnumerateFileSystemInfos().Any(), "Previewing choices must leave both folders untouched.");
            }
            finally
            {
                palettes[0] = original;
                temp.Delete();
            }
        }

        private static void ValidateDriverSetupDialog(Application application)
        {
            var palettes = application.Resources.MergedDictionaries;
            ResourceDictionary original = palettes[0];
            try
            {
                foreach (ResourceDictionary theme in new[]
                {
                    original,
                    new ResourceDictionary { Source = new Uri("/DS4Windows;component/DS4Forms/Themes/DarkTheme.xaml", UriKind.Relative) },
                    DS4WinWPF.DS4Forms.Themes.AppThemeCatalog.Create(DS4Windows.AppThemeChoice.HighContrast, highContrast: false),
                })
                {
                    palettes[0] = theme;
                    var dialog = new WelcomeDialog();
                    try
                    {
                        var content = (FrameworkElement)dialog.Content;
                        var repair = (Button)dialog.FindName("viiperInstallBtn");
                        var start = (Button)dialog.FindName("viiperStartBtn");
                        var usbipStatus = (TextBlock)dialog.FindName("usbipStatusText");
                        var pausedHelp = (TextBlock)dialog.FindName("pausedOutputHelp");
                        var hidHideInstall = (Button)dialog.FindName("hidHideInstallBtn");
                        var hidHideStatus = (TextBlock)dialog.FindName("hidHideStatusText");
                        var close = (Button)dialog.FindName("closeBtn");

                        var status = new DS4Windows.ViiperPrerequisiteStatus();
                        dialog.ApplyComponentStatus(status, false, false, false);
                        ThemeConsistencyValidation.Layout(content, 360, 320);
                        Assert.AreEqual(dialog.FindResource("SurfaceBackgroundColor"), dialog.Background);
                        Assert.AreEqual(dialog.FindResource("AccentColor"), repair.Background);
                        Assert.AreEqual(Visibility.Visible, repair.Visibility);
                        Assert.AreEqual(Visibility.Collapsed, start.Visibility);
                        Assert.AreEqual(Visibility.Visible, hidHideInstall.Visibility);
                        Assert.AreEqual(Visibility.Collapsed, hidHideStatus.Visibility);
                        Assert.IsTrue(close.IsCancel);
                        Assert.AreEqual("USB/IP · " + DS4Windows.UiText.Get("Not detected"), usbipStatus.Text);
                        double footerTop = close.TranslatePoint(new Point(), content).Y;

                        status.UsbipPauseState = "Removed";
                        dialog.ApplyComponentStatus(status, false, true, true);
                        ThemeConsistencyValidation.Layout(content, 360, 320);
                        Assert.AreEqual(Visibility.Collapsed, repair.Visibility);
                        Assert.AreEqual(Visibility.Visible, pausedHelp.Visibility);
                        Assert.AreEqual(Visibility.Collapsed, hidHideInstall.Visibility);
                        Assert.AreEqual(Visibility.Visible, hidHideStatus.Visibility);
                        Assert.AreEqual("USB/IP · " + DS4Windows.UiText.Get("Paused"), usbipStatus.Text);
                        Assert.AreEqual(footerTop, close.TranslatePoint(new Point(), content).Y, 0.1);

                        status.UsbipPauseState = null;
                        status.ViiperInstalled = status.ViiperPackageCurrent = status.ViiperStartupTaskReady = true;
                        status.UsbipVersion = "0.9.8.1";
                        status.UsbipInstalled = status.UsbipExecutableSafe = status.UsbipDriverFilesSafe = status.UsbipRuntimeReady = true;
                        dialog.ApplyComponentStatus(status, true, true, false);
                        Assert.AreEqual(Visibility.Visible, start.Visibility);
                        Assert.AreEqual("USB/IP · 0.9.8.1 · " + DS4Windows.UiText.Get("Ready"), usbipStatus.Text);
                        status.ServerRunning = true;
                        dialog.ApplyComponentStatus(status, false, true, false);
                        Assert.AreEqual(Visibility.Collapsed, repair.Visibility);
                        Assert.AreEqual(Visibility.Collapsed, start.Visibility);

                        status.UsbipDriverFilesSafe = false;
                        dialog.ApplyComponentStatus(status, false, true, false);
                        Assert.AreEqual("USB/IP · 0.9.8.1 · " + DS4Windows.UiText.Get("Needs attention"), usbipStatus.Text);

                        dialog.ApplyComponentStatus(null, false, null, null);
                        Assert.AreEqual("USB/IP · " + DS4Windows.UiText.Get("Status unavailable"), usbipStatus.Text);
                    }
                    finally { dialog.Close(); }
                }
            }
            finally { palettes[0] = original; }
        }

        private static void ValidatePresetDialog(Application application)
        {
            var palettes = application.Resources.MergedDictionaries;
            ResourceDictionary light = palettes[0];
            try
            {
                foreach (ResourceDictionary theme in new[]
                {
                    light,
                    new ResourceDictionary { Source = new Uri("/DS4Windows;component/DS4Forms/Themes/DarkTheme.xaml", UriKind.Relative) },
                    DS4WinWPF.DS4Forms.Themes.AppThemeCatalog.Create(DS4Windows.AppThemeChoice.HighContrast, highContrast: false),
                })
                {
                    palettes[0] = theme;
                    var dialog = new PresetOptionWindow { DelayPresetApply = true };
                    bool closed = false;
                    dialog.Closed += (_, _) => closed = true;
                    try
                    {
                        dialog.SetupData(DS4Windows.Global.TEST_PROFILE_INDEX);
                        var content = (FrameworkElement)dialog.Content;
                        var intro = (FrameworkElement)dialog.FindName("presetIntroPanel");
                        var options = (FrameworkElement)dialog.FindName("presetOptionsPanel");
                        var preset = (ComboBox)dialog.FindName("presetComboBox");
                        var output = (ComboBox)dialog.FindName("outputControllerComboBox");
                        var outputLabel = (FrameworkElement)dialog.FindName("outputControllerLabel");
                        var description = (TextBlock)dialog.FindName("presetDescriptionText");
                        var cancel = (Button)dialog.FindName("presetCancelBtn");
                        var apply = (Button)dialog.FindName("presetApplyBtn");

                        Assert.AreEqual(Visibility.Visible, intro.Visibility);
                        ((Button)dialog.FindName("yesPresetBtn")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        ThemeConsistencyValidation.Layout(content, 464, 360);
                        Assert.AreEqual(Visibility.Collapsed, intro.Visibility);
                        Assert.AreEqual(Visibility.Visible, options.Visibility);
                        Assert.AreEqual(dialog.FindResource("SurfaceBackgroundColor"), dialog.Background);
                        Assert.AreEqual(dialog.FindResource("AccentColor"), apply.Background);
                        Assert.AreEqual(dialog.FindResource("CardBackgroundColor"), cancel.Background);
                        Assert.AreEqual(36d, apply.ActualHeight, 0.1);
                        Assert.AreEqual(apply.ActualHeight, cancel.ActualHeight, 0.1);
                        Assert.AreEqual((double)dialog.FindResource("AppDropDownHeight"), preset.ActualHeight, 0.1);
                        Assert.AreEqual(preset.ActualWidth, output.ActualWidth, 0.1);
                        Assert.AreEqual(preset.TranslatePoint(new Point(), content).X,
                            output.TranslatePoint(new Point(), content).X, 0.1);
                        Assert.IsTrue(apply.IsDefault);
                        Assert.IsTrue(cancel.IsCancel);

                        string gamepadDescription = description.Text;
                        preset.SelectedIndex = 4; // Keyboard and mouse has no output controller.
                        Assert.AreEqual(Visibility.Collapsed, output.Visibility);
                        Assert.AreEqual(Visibility.Collapsed, outputLabel.Visibility);
                        Assert.AreNotEqual(gamepadDescription, description.Text);

                        apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        Assert.IsTrue(closed);
                        Assert.AreEqual(MessageBoxResult.OK, dialog.Result);
                    }
                    finally
                    {
                        if (!closed) dialog.Close();
                    }
                }
            }
            finally { palettes[0] = light; }
        }

        private static void ValidateViiperSetupWindows(Application application, ViiperSetupPrompt repair,
            ViiperSetupPrompt missing, ViiperSetupProgress progress)
        {
            string bundledVersion = DS4Windows.ViiperSetupManager.SupportedViiperReleaseTag.TrimStart('v');
            StringAssert.Contains(((TextBlock)repair.FindName("requirementsText")).Text, bundledVersion);
            StringAssert.Contains(((TextBlock)missing.FindName("requirementsText")).Text, bundledVersion);
            Assert.AreEqual("Virtual controller output",
                ((TextBlock)missing.FindName("requirementsHeadingText")).Text);
            StringAssert.Contains(((TextBlock)progress.FindName("viiperStepText")).Text, bundledVersion);

            var palettes = application.Resources.MergedDictionaries;
            ResourceDictionary light = palettes[0];
            try
            {
                foreach (ResourceDictionary theme in new[]
                {
                    light, new ResourceDictionary { Source = new Uri("/DS4Windows;component/DS4Forms/Themes/DarkTheme.xaml", UriKind.Relative) }
                })
                {
                    palettes[0] = theme;
                    AssertTransparentCorners(missing);
                    AssertTransparentCorners(progress);
                    var close = (Button)missing.FindName("closeButton");
                    var glyph = (System.Windows.Shapes.Path)missing.FindName("closeGlyph");
                    Assert.AreEqual(30d, close.ActualHeight);
                    Assert.AreEqual(close.ActualHeight, close.ActualWidth);
                    Rect bounds = glyph.RenderedGeometry.Bounds;
                    Point centre = glyph.TranslatePoint(new Point(bounds.Left + bounds.Width / 2,
                        bounds.Top + bounds.Height / 2), close);
                    Assert.AreEqual(close.ActualWidth / 2, centre.X, 0.5);
                    Assert.AreEqual(close.ActualHeight / 2, centre.Y, 0.5);
                }
            }
            finally { palettes[0] = light; }
        }

        private static void AssertTransparentCorners(Window window)
        {
            Assert.IsTrue(window.AllowsTransparency);
            Assert.AreEqual(0, ((SolidColorBrush)window.Background).Color.A);
            var frame = (FrameworkElement)window.Content;
            int width = (int)window.Width;
            frame.Measure(new Size(width, 720));
            int height = (int)Math.Ceiling(frame.DesiredSize.Height);
            frame.Arrange(new Rect(0, 0, width, height));
            frame.UpdateLayout();
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(frame);
            var pixel = new byte[4];
            foreach (var (x, y) in new[] { (0, 0), (width - 1, 0), (0, height - 1), (width - 1, height - 1) })
            {
                bitmap.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
                Assert.AreEqual(0, pixel[3], $"{window.GetType().Name} corner ({x}, {y})");
            }
        }

        private static void ValidateProfileEditorLightbarLifecycle(Application application,
            string resultsDirectory, System.Collections.Generic.ICollection<string> renderedFiles)
        {
            // App.xaml supplies this diagram-button style in the running app.
            var hitSurface = new FrameworkElementFactory(typeof(Border));
            hitSurface.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            var hitStyle = new Style(typeof(Button));
            hitStyle.Setters.Add(new Setter(Control.TemplateProperty,
                new ControlTemplate(typeof(Button)) { VisualTree = hitSurface }));
            application.Resources.Add("NoBGHoverBtn", hitStyle);
            try
            {
                foreach (bool visitLightbar in new[] { false, true })
                {
                    var editor = new ProfileEditor(DS4Windows.Global.TEST_PROFILE_INDEX);
                    try
                    {
                        var selector = (ComboBox)editor.FindName("controllerDiagramSelector");
                        var diagram = (Image)editor.FindName("controllerDiagram");
                        selector.SelectedIndex = 0;
                        Assert.IsNotNull(diagram.Source);
                        StringAssert.Contains(diagram.Source.ToString(), "Controllers/DualShock3/Front.png");
                        Assert.AreEqual(Visibility.Visible, ((Button)editor.FindName("r1ConBtn")).Visibility);
                        Assert.AreEqual(Visibility.Visible, ((Button)editor.FindName("r2ConBtn")).Visibility);
                        if (!visitLightbar)
                        {
                            // The selection presenter sits inside a one-DIP inset
                            // and the combo box's own padding.
                            double availableHeight = selector.Height -
                                selector.Padding.Top - selector.Padding.Bottom - 2;
                            foreach (ComboBoxItem item in selector.Items)
                            {
                                var thumbnail = (Image)((StackPanel)item.Content).Children[0];
                                Assert.IsGreaterThanOrEqualTo(thumbnail.Height, availableHeight,
                                    $"The selected thumbnail must fit: {thumbnail.Source}.");
                            }
                            selector.ApplyTemplate();
                            var popup = (System.Windows.Controls.Primitives.Popup)selector.Template.FindName("PART_Popup", selector);
                            ThemeConsistencyValidation.Layout((FrameworkElement)popup.Child, 240, 430);
                            foreach (ComboBoxItem item in selector.Items)
                                Assert.AreEqual(40d, item.ActualHeight, 0.01, "Controller map thumbnails retain their taller rows.");

                            ValidateDualShock3Hover(editor, resultsDirectory, renderedFiles);
                            ValidateMappingViews(editor, resultsDirectory, renderedFiles);
                        }
                        selector.SelectedIndex = 1;
                        StringAssert.Contains(diagram.Source.ToString(), "Controllers/DualShock4/Front.png");

                        var lightbar = (DeferredProfilePage)editor.FindName("lightbarPage");
                        Assert.IsFalse(lightbar.IsMaterialized);
                        if (visitLightbar)
                        {
                            lightbar.Ready = true;
                            lightbar.EnsureContent();
                            var lightbarContent = (FrameworkElement)lightbar.Content;
                            Assert.IsNotNull(lightbarContent.FindName("colorGB"));
                            ThemeConsistencyValidation.Layout(lightbarContent, 640, 600);
                            var batterySwatch = (Button)lightbarContent.FindName("flashColorBtn");
                            Assert.AreEqual(34d, batterySwatch.ActualHeight);
                            Assert.AreEqual(batterySwatch.ActualHeight, batterySwatch.ActualWidth);
                            var alert = (CheckBox)lightbarContent.FindName("lightbarBatteryAlertEnabled");
                            var effects = (ComboBox)lightbarContent.FindName("flashTypeCombo");
                            bool? previousAlert = alert.IsChecked;
                            try
                            {
                                alert.SetCurrentValue(CheckBox.IsCheckedProperty, false);
                                ThemeConsistencyValidation.Layout(lightbarContent, 640, 600);
                                Assert.IsFalse(batterySwatch.IsEnabled);
                                Assert.IsFalse(effects.IsEnabled);
                                alert.SetCurrentValue(CheckBox.IsCheckedProperty, true);
                                ThemeConsistencyValidation.Layout(lightbarContent, 640, 600);
                                Assert.IsTrue(batterySwatch.IsEnabled);
                                Assert.IsTrue(effects.IsEnabled);
                            }
                            finally { alert.SetCurrentValue(CheckBox.IsCheckedProperty, previousAlert); }
                            var touchpad = (DeferredProfilePage)editor.FindName("touchpadPage");
                            touchpad.Ready = true;
                            touchpad.EnsureContent();
                            var content = (FrameworkElement)touchpad.Content;
                            var mode = (ComboBox)content.FindName("touchpadOutModeCombo");
                            var distance = (Xceed.Wpf.Toolkit.IntegerUpDown)content.FindName("touchpadSwipeDistanceInput");
                            ThemeConsistencyValidation.Layout(content, 640, 600);
                            Assert.IsGreaterThan(0d, distance.ActualHeight);
                            Assert.IsFalse(distance.IsEnabled, "Mouse mode must show the field as unavailable.");
                            mode.SelectedIndex = 1;
                            ThemeConsistencyValidation.Layout(content, 640, 600);
                            Assert.IsTrue(distance.IsEnabled, "Controls mode must enable the distance field.");
                            ValidateGyroSettings(editor);
                            ValidateAxisReadingsPreference(editor);
                        }
                    }
                    finally { editor.RetireEditorSession(); }
                }
            }
            finally { application.Resources.Remove("NoBGHoverBtn"); }
        }

        private static void ValidateMappingViews(ProfileEditor editor, string resultsDirectory,
            System.Collections.Generic.ICollection<string> renderedFiles)
        {
            var list = (ListBox)editor.FindName("mappingListBox");
            var rows = (RadioButton)editor.FindName("mappingListButton");
            var tiles = (RadioButton)editor.FindName("mappingTilesButton");
            var preview = (Button)editor.FindName("liveInputPreviewButton");
            var heading = (StackPanel)editor.FindName("controllerMapHeading");
            var selector = (ComboBox)editor.FindName("controllerDiagramSelector");
            var actions = (WrapPanel)editor.FindName("profileActionBar");
            var previous = DS4Windows.Global.ShowMappingTiles;
            var original = list.DataContext;
            try
            {
                var mappings = new DS4WinWPF.DS4Forms.ViewModels.MappingListViewModel(
                    DS4Windows.Global.TEST_PROFILE_INDEX, DS4Windows.OutContType.X360);
                mappings.UpdateMappings();
                editor.SelectWorkspaceSection(0);
                list.DataContext = mappings;
                Assert.AreEqual(previous, tiles.IsChecked);
                rows.IsChecked = true;
                Layout(660);
                Assert.IsTrue(selector.TranslatePoint(new Point(), heading).Y >= heading.ActualHeight);
                var buttons = actions.Children.OfType<Button>().Where(b => b.Visibility == Visibility.Visible).ToArray();
                var first = buttons.First().TranslatePoint(new Point(), actions);
                var wrapped = buttons.First(b => b.TranslatePoint(new Point(), actions).Y > first.Y + 10);
                Assert.AreEqual(first.X, wrapped.TranslatePoint(new Point(), actions).X, 0.1);
                Save("list", 660);
                Layout(1550);
                Save("wide", 1550);

                mappings.SelectedIndex = 1;
                tiles.IsChecked = true;
                Assert.IsTrue(DS4Windows.Global.ShowMappingTiles);
                foreach (int width in new[] { 660, 850, 1030, 1190, 850 })
                {
                    Layout(width);
                    var panel = ThemeConsistencyValidation.Visuals(list).OfType<MappingTilePanel>().Single();
                    var cards = panel.Children.OfType<ListBoxItem>().ToArray();
                    int count = cards.TakeWhile(c => c.TranslatePoint(new Point(), panel).Y < 1).Count();
                    Assert.AreEqual(width switch { 660 => 1, 850 => 2, 1030 => 3, _ => 4 }, count, $"Width {width}");
                    Assert.AreEqual(cards[0].ActualWidth, cards.Last().ActualWidth, 0.1);
                    Assert.AreEqual(panel.ActualWidth, cards[count - 1].TranslatePoint(new Point(), panel).X + cards[count - 1].ActualWidth, 0.1);
                    Assert.AreSame(mappings.Mappings[1], list.SelectedItem);
                    if (width == 1030)
                    {
                        Assert.IsTrue(selector.TranslatePoint(new Point(), heading).X >= heading.ActualWidth);
                        Save("tiles", width);
                    }
                }
                // Attach to a hidden presentation source for WPF's asynchronous BringIntoView requests.
                using var source = new System.Windows.Interop.HwndSource(
                    new System.Windows.Interop.HwndSourceParameters("Mapping view selection")
                    { Width = 1000, Height = 800, WindowStyle = unchecked((int)0x80000000) });
                editor.Width = 850;
                editor.Height = 620;
                source.RootVisual = new Canvas { Children = { editor } };
                DisclosureAnimationTests.Pump(50);
                mappings.SelectedIndex = mappings.Mappings.Count - 1;
                rows.IsChecked = true;
                Layout(850);
                Assert.IsFalse(DS4Windows.Global.ShowMappingTiles);
                Assert.IsTrue(ThemeConsistencyValidation.Visuals(list).OfType<VirtualizingStackPanel>().Any());
                AssertSelectionInView();
                tiles.IsChecked = true;
                Layout(850);
                AssertSelectionInView();
            }
            finally
            {
                list.DataContext = original;
                DS4Windows.Global.ShowMappingTiles = previous;
            }

            void AssertSelectionInView()
            {
                DisclosureAnimationTests.Pump(50);
                Assert.AreSame(list.Items[^1], list.SelectedItem);
                var card = (ListBoxItem)list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem);
                Assert.IsNotNull(card);
                double top = card.TranslatePoint(new Point(), list).Y;
                Assert.IsTrue(top >= 0 && top + card.ActualHeight <= list.ActualHeight,
                    $"Selected mapping at {top} in a {list.ActualHeight} high viewport.");
            }

            void Layout(int width)
            {
                ThemeConsistencyValidation.Layout(editor, width, 620);
                Assert.IsTrue(preview.ActualHeight > 0, $"width {width} list {list.ActualWidth} actions {actions.ActualWidth}");
                Assert.AreEqual(preview.ActualHeight, rows.ActualHeight, 0.1);
                Assert.AreEqual(preview.ActualHeight, tiles.ActualHeight, 0.1);

                var header = (WrapPanel)((WrapPanel)preview.Parent).Parent;
                var title = (StackPanel)header.Children[0];
                double Centre(FrameworkElement item) =>
                    item.TranslatePoint(new Point(0, item.ActualHeight / 2), header).Y;
                Assert.AreEqual(Centre(rows), Centre(tiles), 0.5);
                if (width == 1550)
                {
                    Assert.AreEqual(Centre(title), Centre(preview), 0.5);
                    Assert.AreEqual(Centre(title), Centre(rows), 0.5);
                }
                if (width == 660)
                    Assert.IsTrue(preview.TranslatePoint(new Point(), title).Y >= title.ActualHeight);

                var bar = ThemeConsistencyValidation.Visuals(list).OfType<System.Windows.Controls.Primitives.ScrollBar>()
                    .Single(b => b.Orientation == Orientation.Vertical);
                Assert.AreEqual(16d, bar.ActualWidth, 0.1);
            }

            void Save(string view, int width)
            {
                string path = System.IO.Path.Combine(resultsDirectory, $"button-mapping-{view}.png");
                ThemeConsistencyValidation.Save(editor, path, width, 620, Brushes.White);
                renderedFiles.Add(path);
            }
        }

        private static void ValidateAxisReadingsPreference(ProfileEditor editor)
        {
            bool previous = DS4Windows.Global.ShowAxisReadings;
            try
            {
                DS4Windows.Global.ShowAxisReadings = true;
                var axis = (DeferredProfilePage)editor.FindName("axisPage");
                axis.Ready = true;
                editor.SelectWorkspaceSection(3); // Axis Config
                var page = (FrameworkElement)axis.Content;
                var toggle = (CheckBox)page.FindName("axisReadingsToggle");
                var dock = (ContentControl)page.FindName("axisReadingsHost");
                Assert.IsTrue(toggle.IsChecked == true);
                Assert.AreEqual(Visibility.Visible, dock.Visibility);
                toggle.IsChecked = false;
                Assert.IsFalse(DS4Windows.Global.ShowAxisReadings);
                Assert.AreEqual(Visibility.Collapsed, dock.Visibility);
                editor.SelectWorkspaceSection(0);
                editor.SelectWorkspaceSection(3);
                Assert.IsFalse(toggle.IsChecked == true);
                toggle.IsChecked = true;
                Assert.IsTrue(DS4Windows.Global.ShowAxisReadings);
                Assert.AreEqual(Visibility.Visible, dock.Visibility);
            }
            finally
            {
                editor.SelectWorkspaceSection(0);
                DS4Windows.Global.ShowAxisReadings = previous;
            }
        }

        private static void ValidateGyroSettings(ProfileEditor editor)
        {
            const int slot = DS4Windows.Global.TEST_PROFILE_INDEX;
            var gyro = (DeferredProfilePage)editor.FindName("gyroPage");
            // The headless editor never opens a profile, which normally supplies this context.
            gyro.DataContext = typeof(ProfileEditor).GetField("profileSettingsVM",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(editor);
            gyro.Ready = true;
            gyro.EnsureContent();
            var page = (FrameworkElement)gyro.Content;
            var firstRow = (StackPanel)((Button)page.FindName("gyroZNBtn")).Parent;
            var tiltContent = (StackPanel)firstRow.Parent;
            int first = tiltContent.Children.IndexOf(firstRow);
            Assert.IsTrue(first >= 2, "Tilt actions needs a heading and description.");
            var description = (TextBlock)tiltContent.Children[first - 1];
            Assert.AreEqual(TextWrapping.Wrap, description.TextWrapping);
            Assert.IsFalse(string.IsNullOrWhiteSpace(description.Text));
            Assert.IsFalse(description.Text.Contains("GyroTiltActionsDescription"));
            var estimate = (CheckBox)page.FindName("ds3EstimateMotion");
            var slider = (Slider)page.FindName("ds3SmoothingSlider");
            var adaptive = (CheckBox)page.FindName("ds3AdaptiveSmoothing");
            var reset = (Button)page.FindName("ds3ResetSmoothing");
            ThemeConsistencyValidation.Layout(page, 480, 620);
            Assert.IsFalse(slider.IsEnabled);
            estimate.IsChecked = true;
            Assert.IsTrue(slider.IsEnabled);
            Assert.AreEqual(120d, slider.Value);
            Assert.IsTrue(adaptive.IsChecked == true);
            slider.Value = 0;
            Assert.AreEqual(0, DS4Windows.Global.Ds3MotionSmoothingMs[slot]);
            Assert.IsFalse(adaptive.IsEnabled);
            slider.Value = 250;
            Assert.IsTrue(adaptive.IsEnabled);
            adaptive.IsChecked = false;
            Assert.IsFalse(DS4Windows.Global.Ds3AdaptiveSmoothing[slot]);
            reset.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.AreEqual(120d, slider.Value);
            Assert.AreEqual(120, DS4Windows.Global.Ds3MotionSmoothingMs[slot]);
            Assert.IsFalse(adaptive.IsChecked == true);
            adaptive.IsChecked = true;
            estimate.IsChecked = false;
        }

        private static void ValidateDualShock3Hover(ProfileEditor editor, string resultsDirectory,
            System.Collections.Generic.ICollection<string> renderedFiles)
        {
            var input = (Canvas)editor.FindName("conCanvas");
            ValidateDiagram(editor, "controllerVectorHighlight", input, 440, 220, useOutput: false);

            const int slot = DS4Windows.Global.TEST_PROFILE_INDEX;
            var previousType = DS4Windows.Global.outDevTypeTemp[slot];
            DS4Windows.Global.outDevTypeTemp[slot] = DS4Windows.OutContType.ViiperDS3;
            try
            {
                var binding = new BindingWindow(slot,
                    new DS4Windows.DS4ControlSettings(DS4Windows.DS4Controls.Cross), BindingWindow.ExposeMode.Full);
                try
                {
                    var output = (Canvas)binding.FindName("outputControllerCanvas");
                    ValidateDiagram(binding, "outputControllerHighlight", output, 630, 247, useOutput: true);
                }
                finally { binding.Close(); }
            }
            finally { DS4Windows.Global.outDevTypeTemp[slot] = previousType; }

            void ValidateDiagram(FrameworkElement view, string highlightName, Canvas canvas,
                int width, int height, bool useOutput)
            {
                var highlight = (System.Windows.Shapes.Path)view.FindName(highlightName);
                var expectedTargets = new[]
                {
                    ("crossConBtn", "aBtn", 1227, 514), ("circleConBtn", "bBtn", 1345, 398),
                    ("squareConBtn", "xBtn", 1113, 398), ("triangleConBtn", "yBtn", 1227, 286),
                    ("l1ConBtn", "lbBtn", 313, 120), ("r1ConBtn", "rbBtn", 1223, 120),
                    ("l2ConBtn", "ltBtn", 315, 48), ("r2ConBtn", "rtBtn", 1221, 48),
                    ("shareConBtn", "backBtn", 635, 408), ("optionsConBtn", "startBtn", 894, 407),
                    ("guideConBtn", "guideBtn", 767, 484),
                    ("upConBtn", "dpadUBtn", 312, 305), ("rightConBtn", "dpadRBtn", 397, 396),
                    ("downConBtn", "dpadDBtn", 312, 493), ("leftConBtn", "dpadLBtn", 227, 396),
                    ("l3ConBtn", "lsbBtn", 536, 647), ("r3ConBtn", "rsbBtn", 997, 647),
                    ("lsuConBtn", "lsuBtn", 536, 562), ("lsrConBtn", "lsrBtn", 621, 647),
                    ("lsdConBtn", "lsdBtn", 536, 732), ("lslConBtn", "lslBtn", 451, 647),
                    ("rsuConBtn", "rsuBtn", 997, 562), ("rsdConBtn", "rsdBtn", 997, 732),
                    ("rslConBtn", "rslBtn", 912, 647), ("rsrConBtn", "rsrBtn", 1082, 647),
                };

                double scale = height / 1024d;
                double offset = (width - 1536d * scale) / 2d;
                FrameworkElement layoutRoot = view is BindingWindow window
                    ? (FrameworkElement)window.Content : canvas;
                int layoutWidth = useOutput ? 1240 : width;
                double layoutHeight = useOutput ? 620 : canvas.Height;
                ThemeConsistencyValidation.Layout(layoutRoot, layoutWidth, layoutHeight);
                foreach (var (inputName, outputName, x, y) in expectedTargets)
                {
                    string name = useOutput ? outputName : inputName;
                    var button = (Button)view.FindName(name);
                    button.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent });
                    Assert.AreEqual(Visibility.Visible, highlight.Visibility, name);
                    var point = new Point(offset + x * scale, y * scale);
                    Assert.IsTrue(highlight.Data.FillContains(point), $"Hover missed the artwork for {name}.");
                    Assert.AreSame(highlight.Data, highlight.Clip, $"Stroke can extend past {name}.");

                    double left = Canvas.GetLeft(button);
                    double top = Canvas.GetTop(button);
                    Rect hitBounds = button.Clip.Bounds;
                    hitBounds.Offset(left, top);
                    Rect hoverBounds = highlight.Data.Bounds;
                    Assert.AreEqual(hoverBounds.Left, left, 0.01, name);
                    Assert.AreEqual(hoverBounds.Top, top, 0.01, name);
                    Assert.AreEqual(hoverBounds.Width, button.Width, 0.01, name);
                    Assert.AreEqual(hoverBounds.Height, button.Height, 0.01, name);
                    Assert.AreEqual(hoverBounds.Left, hitBounds.Left, 0.01, name);
                    Assert.AreEqual(hoverBounds.Top, hitBounds.Top, 0.01, name);
                    Assert.AreEqual(hoverBounds.Right, hitBounds.Right, 0.01, name);
                    Assert.AreEqual(hoverBounds.Bottom, hitBounds.Bottom, 0.01, name);
                    Assert.IsTrue(button.Clip.FillContains(new Point(point.X - left, point.Y - top)), name);
                    var hit = (Visual)VisualTreeHelper.HitTest(canvas, point)?.VisualHit;
                    Assert.IsTrue(hit == button || hit?.IsDescendantOf(button) == true,
                        $"The pointer on the artwork should hit {name}.");
                }
                // The last hover is the right stick's right direction, as in the original report.
                Assert.IsFalse(highlight.Data.FillContains(new Point(offset + 997 * scale, 647 * scale)));
                Assert.IsFalse(highlight.Data.FillContains(new Point(offset + 1120 * scale, 647 * scale)));
                ThemeConsistencyValidation.Layout(layoutRoot, layoutWidth, layoutHeight);
                var bitmap = new RenderTargetBitmap(width * 2, (int)canvas.Height * 2, 192, 192,
                    PixelFormats.Pbgra32);
                var backdrop = new DrawingVisual();
                using (DrawingContext drawing = backdrop.RenderOpen())
                    drawing.DrawRectangle(new SolidColorBrush(Color.FromRgb(12, 21, 32)), null,
                        new Rect(0, 0, width, canvas.Height));
                bitmap.Render(backdrop);
                bitmap.Render(canvas);
                var pixel = new byte[4];
                bitmap.CopyPixels(new Int32Rect((int)((offset + 1082 * scale) * 2),
                    (int)(647 * scale * 2), 1, 1), pixel, 4, 0);
                Assert.IsTrue(pixel[0] - pixel[2] > 50, "The stick hover must paint over the artwork.");
                string path = System.IO.Path.Combine(resultsDirectory,
                    useOutput ? "DualShock3-button-editor-hover.png" : "DualShock3-controller-map-hover.png");
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var stream = System.IO.File.Create(path);
                encoder.Save(stream);
                renderedFiles.Add(path);
            }
        }

        private sealed class DeviceOptionsTestController : DS4Windows.DS4Device
        {
            internal DeviceOptionsTestController(DS4Windows.InputDevices.InputDeviceType type = DS4Windows.InputDevices.InputDeviceType.DualSense)
                : base(type.ToString(), type, DS4Windows.ConnectionType.USB)
            {
                optionsStore = type == DS4Windows.InputDevices.InputDeviceType.DS4
                    ? new DS4Windows.DS4ControllerOptions(type)
                    : new DS4Windows.DualSenseControllerOptions(type);
            }
        }

        private static void ValidateControllerSettingsDialogs(Application application, string resultsDirectory,
            System.Collections.Generic.ICollection<string> renderedFiles)
        {
            var service = (DS4Windows.ControlService)System.Runtime.CompilerServices.RuntimeHelpers
                .GetUninitializedObject(typeof(DS4Windows.ControlService));
            service.DS4Controllers = System.Array.Empty<DS4Windows.DS4Device>();
            var dark = new ResourceDictionary
            {
                Source = new Uri("/DS4Windows;component/DS4Forms/Themes/DarkTheme.xaml", UriKind.Relative),
            };
            try
            {
                foreach (bool useDarkTheme in new[] { false, true })
                {
                    if (useDarkTheme) application.Resources.MergedDictionaries.Add(dark);
                    var loggingSettings = (DS4WinWPF.DS4Forms.ViewModels.SettingsViewModel)System.Runtime.CompilerServices.RuntimeHelpers
                        .GetUninitializedObject(typeof(DS4WinWPF.DS4Forms.ViewModels.SettingsViewModel));
                    var options = new DS4Windows.ControlServiceDeviceOptions();
                    var devices = new ControllerRegisterOptionsWindow(options, service, loggingSettings);
                    var detectedDevice = new DeviceOptionsTestController();
                    var pads = Enumerable.Range(0, 8).Select(_ =>
                        new DeviceOptionsTestController(DS4Windows.InputDevices.InputDeviceType.DS4)).ToArray();
                    try
                    {
                        Color expected = ((SolidColorBrush)devices.FindResource("SurfaceBackgroundColor")).Color;
                        var windowHandle = new System.Windows.Interop.WindowInteropHelper(devices).EnsureHandle();
                        Assert.IsFalse(devices.IsVisible);
                        Assert.AreEqual(expected, System.Windows.Interop.HwndSource.FromHwnd(windowHandle).CompositionTarget.BackgroundColor);
                        AboutLayoutTests.AssertNativeEraseUsesTheme(devices, expected);

                        var logging = (CheckBox)devices.FindName("viiperDebugLoggingCheckBox");
                        var autoSupport = (CheckBox)devices.FindName("autoEnableControllerSupportCheckBox");
                        var timing = (CheckBox)devices.FindName("controllerTimingCaptureCheckBox");
                        Assert.AreSame(loggingSettings, logging.DataContext, "Both entry points must share the existing logging preference.");
                        Assert.AreSame(loggingSettings, autoSupport.DataContext);
                        Assert.AreEqual(loggingSettings.AutomaticallyEnableControllerSupport, autoSupport.IsChecked);
                        Assert.AreEqual(DS4Windows.ViiperLatencyHistogram.Enabled, timing.IsChecked);
                        bool wasCapturing = DS4Windows.ViiperLatencyHistogram.Enabled;
                        try
                        {
                            DS4Windows.ViiperLatencyHistogram.SetEnabled(!wasCapturing);
                            var reopened = new ControllerRegisterOptionsWindow(new DS4Windows.ControlServiceDeviceOptions(), service, loggingSettings);
                            try
                            {
                                Assert.AreEqual(!wasCapturing, ((CheckBox)reopened.FindName("controllerTimingCaptureCheckBox")).IsChecked);
                            }
                            finally { reopened.Close(); }
                        }
                        finally { DS4Windows.ViiperLatencyHistogram.SetEnabled(wasCapturing); }
                        var supportOptions = (StackPanel)autoSupport.Parent;
                        Assert.IsInstanceOfType<TextBlock>(supportOptions.Children[supportOptions.Children.IndexOf(autoSupport) - 1]);
                        var dsHidMiniHelp = (TextBlock)devices.FindName("dsHidMiniHelp");
                        Assert.AreEqual(Visibility.Visible, dsHidMiniHelp.Visibility);
                        var initialStore = new DS4Windows.BackingStore();
                        var firstLaunchOptions = initialStore.deviceOptions;
                        var firstLaunch = new ControllerRegisterOptionsWindow(firstLaunchOptions, service, firstLaunch: true);
                        bool previousMoonlight = DS4Windows.Global.UseMoonlight;
                        try
                        {
                            var firstLaunchContent = (FrameworkElement)firstLaunch.Content;
                            firstLaunchContent.Measure(new Size(firstLaunch.Width, double.PositiveInfinity));
                            double firstLaunchHeight = firstLaunchContent.DesiredSize.Height;
                            ThemeConsistencyValidation.Layout(firstLaunchContent, firstLaunch.Width, firstLaunchHeight);
                            var firstLaunchCard = (Border)firstLaunch.FindName("controllerSupportCard");
                            var firstLaunchChoices = ((StackPanel)firstLaunchCard.Child).Children.OfType<CheckBox>()
                                .Select(box => box.Content).ToArray();
                            CollectionAssert.AreEqual(supportOptions.Children.OfType<CheckBox>()
                                .Select(box => box.Content).ToArray(), firstLaunchChoices);
                            Assert.AreEqual(2, Grid.GetColumnSpan(firstLaunchCard));
                            Assert.AreEqual(Visibility.Collapsed, ((FrameworkElement)firstLaunch.FindName("deviceOptionsSecondary")).Visibility);
                            Assert.AreEqual(Visibility.Visible, ((FrameworkElement)firstLaunch.FindName("dsHidMiniHelp")).Visibility);
                            string firstLaunchImage = System.IO.Path.Combine(resultsDirectory,
                                useDarkTheme ? "first-launch-dark.png" : "first-launch-light.png");
                            ThemeConsistencyValidation.Save(firstLaunchContent, firstLaunchImage,
                                (int)firstLaunch.Width, (int)Math.Ceiling(firstLaunchHeight),
                                (Brush)firstLaunch.FindResource("SurfaceBackgroundColor"));
                            renderedFiles.Add(firstLaunchImage);
                            var firstLaunchMoonlight = (CheckBox)firstLaunch.FindName("moonlightSupportCheckBox");
                            firstLaunchMoonlight.SetCurrentValue(CheckBox.IsCheckedProperty, (bool?)!previousMoonlight);
                            firstLaunchMoonlight.GetBindingExpression(CheckBox.IsCheckedProperty).UpdateSource();
                            Assert.AreEqual(!previousMoonlight, DS4Windows.Global.UseMoonlight);
                            var firstLaunchDiscovery = ((StackPanel)firstLaunchCard.Child).Children.OfType<CheckBox>()
                                .Single(box => box.GetBindingExpression(CheckBox.IsCheckedProperty)?.ParentBinding.Path.Path ==
                                    "EnableSwitch2BluetoothDiscovery");
                            Assert.AreEqual(Visibility.Visible, firstLaunchDiscovery.Visibility);
                            Assert.AreEqual(false, firstLaunchDiscovery.IsChecked);
                            firstLaunchDiscovery.SetCurrentValue(CheckBox.IsCheckedProperty, (bool?)true);
                            firstLaunchDiscovery.GetBindingExpression(CheckBox.IsCheckedProperty).UpdateSource();
                            Assert.IsTrue(firstLaunchOptions.Switch2BluetoothDiscoveryEnabled);
                            var firstLaunchAutoSupport = (CheckBox)firstLaunch.FindName("autoEnableControllerSupportCheckBox");
                            firstLaunchAutoSupport.IsChecked = true;
                            firstLaunchAutoSupport.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                            Assert.IsTrue(firstLaunchOptions.AutomaticallyEnableControllerSupport);
                            Assert.IsTrue(firstLaunchOptions.Switch2BluetoothDiscoveryEnabled);

                            // The first-run prompt is saved before the normal Device Options
                            // window exists. Rebind from a fresh store just as on next launch.
                            var saved = new DS4WinWPF.DS4Control.DTOXml.AppSettingsDTO();
                            saved.MapFrom(initialStore);
                            var restored = new DS4Windows.BackingStore();
                            saved.MapTo(restored);
                            Assert.IsTrue(restored.deviceOptions.Switch2BluetoothDiscoveryEnabled);
                            var reopenedOptions = new ControllerRegisterOptionsWindow(restored.deviceOptions, service, loggingSettings);
                            try
                            {
                                // Allow the inherited view model to reach the two-way
                                // bindings before checking the reloaded opt-in value.
                                ThemeConsistencyValidation.Layout((FrameworkElement)reopenedOptions.Content,
                                    reopenedOptions.Width, reopenedOptions.Height);
                                var card = (Border)reopenedOptions.FindName("controllerSupportCard");
                                var restoredDiscovery = ((StackPanel)card.Child).Children.OfType<CheckBox>()
                                    .Single(box => Equals(box.Content, firstLaunchDiscovery.Content));
                                Assert.AreEqual(true, restoredDiscovery.IsChecked);
                            }
                            finally { reopenedOptions.Close(); }
                        }
                        finally
                        {
                            DS4Windows.Global.UseMoonlight = previousMoonlight;
                            firstLaunch.Close();
                        }
                        Assert.AreEqual("ViiperDebugLogging", logging.GetBindingExpression(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty).ParentBinding.Path.Path);
                        Assert.IsFalse(string.IsNullOrWhiteSpace(logging.ToolTip?.ToString()));
                        var controllerList = (ListBox)devices.FindName("controllerListBox");
                        Assert.AreEqual(Visibility.Collapsed, controllerList.Visibility);
                        var emptyGuidance = (TextBlock)devices.FindName("noDetectedControllers");
                        var selectGuidance = (TextBlock)devices.FindName("selectDetectedController");
                        Assert.AreEqual(Visibility.Visible, emptyGuidance.Visibility);
                        Assert.AreEqual(Visibility.Collapsed, selectGuidance.Visibility);
                        StringAssert.Contains(emptyGuidance.Text, DS4WinWPF.Translations.Strings.StartText);
                        service.running = true;
                        devices.RefreshDetectedControllers();
                        StringAssert.Contains(emptyGuidance.Text, "USB or Bluetooth");

                        var detectedController = new { IdText = "DualSense (01:23:45:67:89:AB)", Name = "DualSense",
                            Identity = "01:23:45:67:89:AB", Artwork = (ImageSource)null };
                        controllerList.ItemsSource = new[] { detectedController };
                        ThemeConsistencyValidation.Layout((FrameworkElement)devices.Content, devices.Width,
                            devices.Height - SystemParameters.WindowCaptionHeight - 2 * SystemParameters.ResizeFrameHorizontalBorderHeight);
                        var moonlight = (CheckBox)devices.FindName("moonlightSupportCheckBox");
                        const string moonlightLabel = "Moonlight / Sunshine Virtual Controller Support";
                        Assert.AreEqual(moonlightLabel, moonlight.Content);
                        Assert.IsTrue(ThemeConsistencyValidation.Visuals(moonlight).OfType<TextBlock>()
                            .Any(label => label.Text == moonlightLabel && label.TextWrapping == TextWrapping.Wrap),
                            "The themed checkbox must render the label and allow it to wrap at smaller widths.");
                        Assert.AreEqual(0d, ((ScrollViewer)devices.FindName("deviceOptionsScroll")).ScrollableHeight, 0.1,
                            "The default window size must include the controller and diagnostics options without scrolling.");
                        var optionCheckBoxes = ThemeConsistencyValidation.Visuals((FrameworkElement)devices.Content)
                            .OfType<CheckBox>().Where(checkBox => checkBox.Visibility == Visibility.Visible).ToArray();
                        Assert.HasCount(12, optionCheckBoxes);
                        var discovery = optionCheckBoxes.Single(box =>
                            box.GetBindingExpression(CheckBox.IsCheckedProperty)?.ParentBinding.Path.Path == "EnableSwitch2BluetoothDiscovery");
                        Assert.AreEqual("Switch 2 Bluetooth discovery", discovery.Content);
                        Assert.AreEqual(false, discovery.IsChecked);
                        foreach (bool enabled in new[] { false, true })
                        {
                            discovery.SetCurrentValue(CheckBox.IsCheckedProperty, (bool?)enabled);
                            discovery.GetBindingExpression(CheckBox.IsCheckedProperty).UpdateSource();
                            Assert.AreEqual(enabled, options.Switch2BluetoothDiscoveryEnabled);
                        }
                        foreach (var checkBox in optionCheckBoxes)
                            Assert.IsFalse(string.IsNullOrWhiteSpace(checkBox.ToolTip?.ToString()),
                                $"Device Options checkbox '{checkBox.Content}' must have a tooltip.");
                        Assert.AreEqual(Visibility.Visible, controllerList.Visibility);
                        Assert.AreEqual(Visibility.Collapsed, emptyGuidance.Visibility);
                        Assert.AreEqual(Visibility.Visible, selectGuidance.Visibility);
                        controllerList.SelectedIndex = 0;
                        Assert.AreEqual(Visibility.Collapsed, selectGuidance.Visibility);
                        controllerList.SelectedIndex = -1;
                        Assert.AreEqual(SizeToContent.Height, devices.SizeToContent);
                        var dialogContent = (FrameworkElement)devices.Content;
                        dialogContent.Measure(new Size(devices.Width, double.PositiveInfinity));
                        double compactHeight = dialogContent.DesiredSize.Height;
                        ThemeConsistencyValidation.Layout(dialogContent, devices.Width, compactHeight);
                        var closeBtn = (Button)devices.FindName("closeBtn");
                        var supportCard = (FrameworkElement)devices.FindName("controllerSupportCard");
                        double supportBottom = supportCard.TranslatePoint(new Point(0, supportCard.ActualHeight), dialogContent).Y;
                        Assert.AreEqual(14d, closeBtn.TranslatePoint(new Point(), dialogContent).Y - supportBottom, 0.1);
                        var row = (ListBoxItem)controllerList.ItemContainerGenerator.ContainerFromIndex(0);
                        var inset = row.TranslatePoint(new Point(), controllerList);
                        Assert.AreEqual(inset.Y, controllerList.ActualHeight - inset.Y - row.ActualHeight, 1d,
                            "A single detected controller must have equal space above and below its row.");
                        Assert.AreEqual(inset.X, controllerList.ActualWidth - inset.X - row.ActualWidth, 1d,
                            "A single detected controller must have equal space to the left and right.");

                        service.DS4Controllers = new[] { detectedDevice };
                        devices.RefreshDetectedControllers();
                        controllerList.SelectedIndex = 0;
                        var details = (TabControl)devices.FindName("deviceSettingsTabControl");
                        ThemeConsistencyValidation.Layout(dialogContent, devices.Width, devices.Height - SystemParameters.WindowCaptionHeight -
                            2 * SystemParameters.ResizeFrameHorizontalBorderHeight);
                        dialogContent.Measure(new Size(devices.Width, double.PositiveInfinity));
                        double contentHeight = dialogContent.DesiredSize.Height;
                        Assert.IsGreaterThan(compactHeight, contentHeight);
                        ThemeConsistencyValidation.Layout(dialogContent, devices.Width, contentHeight);
                        Assert.IsNotNull(((DS4WinWPF.DS4Forms.ViewModels.DeviceListItem)controllerList.SelectedItem).Artwork);
                        Assert.AreEqual(2, details.SelectedIndex);
                        Assert.IsNotNull(details.Template.FindName("PART_SelectedContentHost", details));
                        var ledChoices = ThemeConsistencyValidation.Visuals(details).OfType<ComboBox>().ToArray();
                        Assert.HasCount(2, ledChoices);
                        Assert.IsTrue(ledChoices.All(choice => choice.Items.Count > 0));
                        Assert.AreEqual(0d, ((ScrollViewer)devices.FindName("deviceOptionsScroll")).ScrollableHeight, 0.1,
                            "One detected controller and its options should fit at the default window size.");
                        string imagePath = System.IO.Path.Combine(resultsDirectory, useDarkTheme ? "device-options-dark.png" : "device-options-light.png");
                        ThemeConsistencyValidation.Save(dialogContent, imagePath, (int)devices.Width, (int)contentHeight,
                            (Brush)devices.FindResource("SurfaceBackgroundColor"));
                        renderedFiles.Add(imagePath);
                        var selectedRow = (ListBoxItem)controllerList.ItemContainerGenerator.ContainerFromIndex(0);
                        var secondClick = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
                        {
                            RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent,
                        };
                        selectedRow.RaiseEvent(secondClick);
                        Assert.IsTrue(secondClick.Handled);
                        Assert.AreEqual(-1, controllerList.SelectedIndex);
                        Assert.AreEqual(0, details.SelectedIndex);
                        Assert.AreEqual(Visibility.Visible, selectGuidance.Visibility);
                        controllerList.SetCurrentValue(ListBox.SelectedIndexProperty, 0);
                        Assert.AreEqual(2, details.SelectedIndex, "Selecting the controller again must restore its options.");
                        controllerList.SetCurrentValue(ListBox.SelectedIndexProperty, -1);

                        service.DS4Controllers = pads;
                        devices.RefreshDetectedControllers();
                        ThemeConsistencyValidation.Layout((FrameworkElement)devices.Content, devices.Width,
                            devices.Height - SystemParameters.WindowCaptionHeight - 2 * SystemParameters.ResizeFrameHorizontalBorderHeight);
                        var controllerScroll = ThemeConsistencyValidation.Visuals(controllerList).OfType<ScrollViewer>().First();
                        Assert.AreEqual(4d, controllerScroll.ViewportHeight, "Four complete cards must fit before scrolling.");
                        Assert.AreEqual(4d, controllerScroll.ScrollableHeight);
                        var bar = (System.Windows.Controls.Primitives.ScrollBar)controllerScroll.Template.FindName("PART_VerticalScrollBar", controllerScroll);
                        Assert.AreEqual(16d, bar.ActualWidth, 0.1);
                        ListBoxItem Card(int index) => (ListBoxItem)controllerList.ItemContainerGenerator.ContainerFromIndex(index);
                        double gap = Card(1).TranslatePoint(new Point(), controllerScroll).Y -
                            Card(0).TranslatePoint(new Point(0, Card(0).ActualHeight), controllerScroll).Y;
                        Assert.AreEqual(gap, bar.TranslatePoint(new Point(), controllerScroll).X -
                            Card(0).TranslatePoint(new Point(Card(0).ActualWidth, 0), controllerScroll).X, 0.1,
                            "The scrollbar gap must match the gap between detected controllers.");

                        void CheckVisibleCards()
                        {
                            ThemeConsistencyValidation.Layout(dialogContent, devices.Width, contentHeight);
                            int first = (int)controllerScroll.VerticalOffset;
                            Assert.AreEqual((double)first, controllerScroll.VerticalOffset, "Scroll by whole cards.");
                            Assert.AreEqual(Card(first).Margin.Top, Card(first).TranslatePoint(new Point(), controllerScroll).Y, 0.1);
                            var last = Card(first + 3);
                            Assert.AreEqual(last.Margin.Bottom, controllerScroll.ActualHeight -
                                last.TranslatePoint(new Point(0, last.ActualHeight), controllerScroll).Y, 0.1);
                        }

                        controllerScroll.LineDown();
                        CheckVisibleCards();
                        Assert.AreEqual(1d, controllerScroll.VerticalOffset);
                        var panel = ThemeConsistencyValidation.Visuals(controllerList).OfType<ControllerCardPanel>().Single();
                        panel.MouseWheelDown();
                        CheckVisibleCards();
                        controllerScroll.ScrollToEnd();
                        CheckVisibleCards();
                        Assert.AreEqual(4d, controllerScroll.VerticalOffset);
                        controllerScroll.ScrollToHome();
                        CheckVisibleCards();
                        Assert.AreEqual(0d, controllerScroll.VerticalOffset);
                        controllerList.SetCurrentValue(ListBox.SelectedIndexProperty, 0);
                        ThemeConsistencyValidation.Layout(dialogContent, devices.Width, contentHeight);
                        var compatibility = (CheckBox)devices.FindName("ds4CompatibilityToggle");
                        Assert.AreEqual(DS4WinWPF.Translations.Strings.Copycat, compatibility.Content);
                        Assert.AreEqual(DS4WinWPF.Translations.Strings.CopycatTip, System.Windows.Automation.AutomationProperties.GetHelpText(compatibility));
                        Assert.IsFalse(compatibility.IsChecked == true);
                        compatibility.SetCurrentValue(CheckBox.IsCheckedProperty, true);
                        Assert.IsTrue(((DS4Windows.DS4ControllerOptions)pads[0].optionsStore).IsCopyCat);
                        controllerList.SetCurrentValue(ListBox.SelectedIndexProperty, 7);
                        ThemeConsistencyValidation.Layout(dialogContent, devices.Width, contentHeight);
                        Assert.AreEqual(false, compatibility.IsChecked, "Compatibility belongs to the selected controller.");
                        controllerList.SetCurrentValue(ListBox.SelectedIndexProperty, -1);
                        controllerList.ItemsSource = Array.Empty<object>();
                        Assert.AreEqual(Visibility.Visible, emptyGuidance.Visibility);
                        Assert.AreEqual(Visibility.Collapsed, selectGuidance.Visibility);
                        var secondary = (FrameworkElement)devices.FindName("deviceOptionsSecondary");
                        Assert.AreEqual(1, Grid.GetColumn(secondary));
                        ThemeConsistencyValidation.Layout((FrameworkElement)devices.Content, devices.MinWidth, 420);
                        Assert.AreEqual(1, Grid.GetRow(secondary));
                        Assert.AreEqual(2, Grid.GetColumnSpan(secondary));
                        Assert.IsGreaterThan(0d, ((ScrollViewer)devices.FindName("deviceOptionsScroll")).ScrollableHeight);
                    }
                    finally
                    {
                        // The dialog saves every controller it has seen on close, including disconnected ones.
                        detectedDevice.optionsStore = null;
                        foreach (var pad in pads)
                            pad.optionsStore = null;
                        service.DS4Controllers = Array.Empty<DS4Windows.DS4Device>();
                        service.running = false;
                        devices.Close();
                    }
                }
            }
            finally { application.Resources.MergedDictionaries.Remove(dark); }

            var profiles = new ProfileList();
            profiles.ProfileListCol.Add(new ProfileEntity { Name = "Default" });
            profiles.ProfileListCol.Add(new ProfileEntity { Name = "Testing" });
            var swipe = new SwipeProfilesEditor(profiles, new[] { "Testing" });
            try
            {
                ThemeConsistencyValidation.Layout((FrameworkElement)swipe.Content, 500, 460);
                var rows = (ItemsControl)swipe.FindName("profilesListBox");
                Assert.AreEqual(2, rows.Items.Count);
                Assert.IsTrue(((SwipeProfileItem)rows.Items[1]).IsAllowed);
                ((Button)swipe.FindName("clearAllBtn")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.IsFalse(((SwipeProfileItem)rows.Items[1]).IsAllowed);
                ((Button)swipe.FindName("selectAllBtn")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.IsTrue(((SwipeProfileItem)rows.Items[0]).IsAllowed);
            }
            finally { swipe.Close(); }
        }

        [TestMethod]
        public void DefaultThemeLoadsBridgeShellStylesOnFreshConfiguration()
        {
            Exception failure = null;
            var renderedFiles = new System.Collections.Generic.List<string>();
            string resultsDirectory = TestContext.TestResultsDirectory;
            Action thread = () =>
            {
                try
                {
                    var application = new Application();
                    var defaultTheme = new ResourceDictionary();
                    application.Resources.MergedDictionaries.Add(defaultTheme);
                    defaultTheme.Source = new Uri(
                        "/DS4Windows;component/DS4Forms/Themes/DefaultTheme.xaml",
                        UriKind.Relative);

                    var bridgeStyles = new ResourceDictionary();
                    application.Resources.MergedDictionaries.Add(bridgeStyles);
                    bridgeStyles.Source = new Uri(
                        "/DS4Windows;component/DS4Forms/Themes/BridgeShellStyles.xaml",
                        UriKind.Relative);

                    Assert.IsNotNull(application.TryFindResource(
                        "BridgePrimaryButtonStyle"));
                    Assert.IsNotNull(application.TryFindResource(
                        "BridgeSecondaryButtonStyle"));
                    Assert.IsNotNull(application.TryFindResource(
                        "BridgeProfileComboBoxStyle"));
                    Assert.IsNotNull(application.TryFindResource(
                        "BridgeDescribedCheckBoxStyle"));

                    // This is the same construction path used by MainWindow
                    // on a clean install. It must not depend on a converter
                    // that exists only in DarkTheme or in a parent window.
                    var overview = new ControllerOverviewControl();
                    Assert.IsNotNull(overview.Resources[
                        "InverseBoolConverter"]);
                    ControllerOverviewAudioTests.ValidateRenderedOverview(overview, resultsDirectory, renderedFiles);
                    ValidatePresetDialog(application);
                    ValidateSaveLocationDialog(application, resultsDirectory, renderedFiles);
                    ValidateDriverSetupDialog(application);
                    new ContextualHeaderTests { TestContext = TestContext }.ValidateControllerCardHeight();
                    var banner = new ActionConfirmationBanner();
                    Assert.AreEqual(Visibility.Collapsed, banner.Visibility);
                    banner.Show("Gyro calibration started.", ActionConfirmationKind.Status);
                    Assert.AreEqual(Visibility.Visible, banner.Visibility);
                    Assert.IsFalse(banner.IsHitTestVisible);
                    banner.Show("Gyro calibration completed.", ActionConfirmationKind.Success);
                    Assert.AreEqual("Gyro calibration completed.", ((TextBlock)banner.FindName("messageText")).Text);
                    banner.Dismiss();
                    Assert.AreEqual(Visibility.Collapsed, banner.Visibility);

                    var repairPrompt = new ViiperSetupPrompt(
                        "usbip-win2 0.9.7.8 must be replaced with supported 0.9.8.1",
                        null, verifiedUpdateRequired: true,
                        usbipReplacementRequired: true,
                        mandatoryRepairRequired: true);
                    Assert.AreEqual("USB-IP version must be replaced",
                        ((TextBlock)repairPrompt.FindName(
                            "headingText")).Text);
                    Assert.AreEqual("Repair VIIPER + USB-IP",
                        ((Button)repairPrompt.FindName(
                            "installButton")).Content);
                    Assert.AreEqual(Visibility.Collapsed,
                        ((CheckBox)repairPrompt.FindName(
                            "suppressPromptCheck")).Visibility);
                    Assert.IsFalse(repairPrompt.ExitApplicationRequested,
                        "The settings UI must remain available in degraded mode while virtual output fails closed.");

                    var missingPrompt = new ViiperSetupPrompt(
                        "VIIPER and usbip-win2 need setup", null,
                        mandatoryRepairRequired: true);
                    Assert.AreEqual("VIIPER setup required",
                        ((TextBlock)missingPrompt.FindName(
                            "headingText")).Text);
                    Assert.AreEqual("Continue without virtual output",
                        ((Button)missingPrompt.FindName(
                            "notNowButton")).Content);
                    Assert.IsFalse(missingPrompt.ExitApplicationRequested,
                        "Missing prerequisites must leave repair and diagnostics accessible.");

                    // The repair progress surface is created before the
                    // elevated setup host runs. Its clean-install XAML must
                    // therefore resolve using only application theme assets.
                    var setupProgress = new ViiperSetupProgress(
                        System.IO.Path.Combine(
                            System.IO.Path.GetTempPath(),
                            "ds4windows-missing-setup-log.txt"));
                    Assert.AreEqual("Setting up VIIPER",
                        ((TextBlock)setupProgress.FindName(
                            "headingText")).Text);
                    Assert.AreEqual("Preparing verified package...",
                        ((TextBlock)setupProgress.FindName(
                            "phaseText")).Text);
                    ValidateViiperSetupWindows(application, repairPrompt, missingPrompt, setupProgress);
                    ValidateProfileEditorLightbarLifecycle(application, resultsDirectory, renderedFiles);
                    ValidateControllerSettingsDialogs(application, resultsDirectory, renderedFiles);
                    Switch2StickCalibrationEditorTests.ValidateStickCalibrationWindow(application);
                    BindingWindowLiveInputLayoutTests.ValidateRenderedBindingWindows(
                        application, resultsDirectory, renderedFiles);
                    FinalUiConsistencyValidation.Validate(application, resultsDirectory, renderedFiles);
                    SharedMenuLayoutTests.ValidateDetachedThemeSwitch(application);
                    ThemeConsistencyValidation.Validate(application, resultsDirectory, renderedFiles);
                    AutoProfileLayoutValidation.Validate(application, resultsDirectory, renderedFiles);
                    BatteryAlertsLayoutValidation.Validate(application, resultsDirectory, renderedFiles);
                    DS3PressureEditorValidation.Validate(resultsDirectory, renderedFiles);
                    ProfileAudioSelectionValidation.Validate();
                    AppThemeValidation.Validate(application, resultsDirectory, renderedFiles);
                    ControllerInfoWindowValidation.Validate(application, resultsDirectory, renderedFiles);
                    SettingsStorageLayoutValidation.Validate(application, resultsDirectory, renderedFiles);
                    UpdateStorageLayoutValidation.Validate(application, renderedFiles);
                    new ContextualHeaderTests { TestContext = TestContext }.ValidateProfileActions();
                    HidHideRecoveryWindowTests.ValidateExplicitSelection();
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
            };
            // This matrix constructs many editor pages and exports their previews.
            // Keep a bounded deadline without imposing a single-interaction
            // budget on the entire render/export workload.
            HeadlessWpfDispatcher.Invoke(thread, timeout: TimeSpan.FromSeconds(90));
            if (failure != null)
            {
                Assert.Fail(failure.ToString());
            }
            HeadlessWpfDispatcher.Invoke(ThemeConsistencyValidation.ValidateAudioHapticsTopEdge);
            // Main themes, six DirectInput views, both DualShock 3 hover surfaces and the wide mapping header.
            // Includes microphone, connection and audio description previews for all six palettes.
            // The startup picker adds a preview for each theme, including Follow Windows.
            // Each palette includes three header widths plus compact spacing, with and without the picker.
            // Five representative Bluetooth names at two single-row widths.
            const int overviewHeaders = 6 * 4 * 2 + 5 * 2;
            Assert.AreEqual(348 + overviewHeaders + Enum.GetValues<DS4Windows.AppThemeChoice>().Length, renderedFiles.Count);
            foreach (string path in renderedFiles)
            {
                Assert.IsTrue(System.IO.File.Exists(path), path);
                TestContext.AddResultFile(path);
            }
        }
    }
}
