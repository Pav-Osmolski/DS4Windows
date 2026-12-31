using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Input;
using Mouse = System.Windows.Input.Mouse;
using System.Windows.Media;
using System.Xml.Linq;
using DS4Windows;
using DS4WinWPF;
using DS4WinWPF.DS4Forms.Themes;
using DS4WinWPF.DS4Forms;

namespace DS4WindowsTests;

internal static class SettingsStorageLayoutValidation
{
    internal static void Validate(Application application, string directory, List<string> files)
    {
        var originalResources = application.Resources.MergedDictionaries.ToArray();
        string originalRoot = Global.appdatapath, originalProgram = Global.exedirpath, originalAppData = Global.appDataPpath;
        string temporary = Directory.CreateTempSubdirectory("ds4w-storage-render-").FullName;
        directory = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(SourcePath()), "..", "artifacts", "profile-storage-renders"));
        Directory.CreateDirectory(directory);
        Global.exedirpath = Path.Combine(temporary, "Program");
        Global.appdatapath = Global.appDataPpath = Path.Combine(temporary, "AppData");
        Directory.CreateDirectory(Path.Combine(Global.appdatapath, "Profiles"));
        foreach (string name in new[] { "Default", "MAME", "Windows Control" })
            File.WriteAllText(Path.Combine(Global.appdatapath, "Profiles", name + ".xml"), "<DS4Windows><OutputContDevice>DualSense</OutputContDevice></DS4Windows>");
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var source = LocalizedSource.Load(Path.Combine(Path.GetDirectoryName(SourcePath()), "..", "DS4Windows", "DS4Forms", "MainWindow.xaml"));
        var markup = new XElement(source.Descendants().Single(element => (string)element.Attribute(x + "Name") == "profilesBrowserScrollViewer"));
        markup.SetAttributeValue(XNamespace.Xmlns + "local", "clr-namespace:DS4WinWPF.DS4Forms");
        markup.SetAttributeValue(XNamespace.Xmlns + "localConverters", "clr-namespace:DS4WinWPF.DS4Forms.Converters");
        markup.SetAttributeValue(XNamespace.Xmlns + "x", x.NamespaceName);
        markup.SetAttributeValue("xmlns", "http://schemas.microsoft.com/winfx/2006/xaml/presentation");
        foreach (var attribute in markup.DescendantsAndSelf().Attributes().ToArray())
        {
            if (attribute.Name.LocalName is "Click" or "SelectionChanged" or "MouseDoubleClick" or "TextChanged" or "Loaded") attribute.Remove();
            else if (attribute.Value.StartsWith("{lex:Loc ")) attribute.Value = LocalizedSource.Resolve(attribute.Value);
        }
        try
        {
            foreach (var choice in new[] { AppThemeChoice.Light, AppThemeChoice.Dark, AppThemeChoice.Graphite, AppThemeChoice.Paper, AppThemeChoice.Midnight, AppThemeChoice.HighContrast })
            {
                application.Resources.MergedDictionaries.Clear();
                application.Resources.MergedDictionaries.Add(AppThemeCatalog.Create(choice, highContrast: false));
                application.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/DS4Windows;component/DS4Forms/Themes/BridgeShellStyles.xaml", UriKind.Relative) });
                string isolated = LocalizedSource.Markup(markup)
                    .Replace("clr-namespace:DS4WinWPF.DS4Forms\"", "clr-namespace:DS4WinWPF.DS4Forms;assembly=DS4Windows\"")
                    .Replace("clr-namespace:DS4WinWPF.DS4Forms.Converters\"", "clr-namespace:DS4WinWPF.DS4Forms.Converters;assembly=DS4Windows\"");
                var content = (ScrollViewer)XamlReader.Parse(isolated);
                ((SettingsStorageControl)content.FindName("settingsStorageControl")).Refresh();
                var list = (ListBox)content.FindName("profilesListBox");
                list.ItemsSource = new[] { "Default", "MAME", "Windows Control" }.Select(name => new ProfileEntity { Name = name }).ToArray();
                list.SelectedIndex = 0;
                foreach (string name in new[] { "editProfBtn", "dupProfBtn", "compareProfBtn", "renameProfBtn", "deleteProfBtn", "exportProfBtn" })
                    ((Button)content.FindName(name)).IsEnabled = true;
                var sort = (ComboBox)content.FindName("profileSortCombo");
                sort.Items.Add("Name: A–Z"); sort.SelectedIndex = 0;
                var host = new Border { Padding = new Thickness(18), Child = content };
                host.SetResourceReference(Border.BackgroundProperty, "SurfaceBackgroundColor");
                host.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "ForegroundColor");
                ((TextBlock)content.FindName("profileNameHeader")).Text = "Name";
                ((TextBlock)content.FindName("profileOutputHeader")).Text = "Emulated controller";
                ((TextBlock)content.FindName("profileModifiedHeader")).Text = "Last modified";
                ((Button)content.FindName("profileIconBtn")).Content = "Profile icon…";
                var header = (Grid)content.FindName("profileDetailsHeader");
                var browser = new ProfileBrowserViews(list, header);
                ((Button)content.FindName("profileIconBtn")).IsEnabled = true;
                ProfileBrowserViews.CreatePicker((WrapPanel)content.FindName("profileViewChoices"), ProfileViewChoice.Tiles, browser.Apply);
                ThemeConsistencyValidation.ValidatePageWidths(choice.ToString(), host, content);
                ThemeConsistencyValidation.Layout(host, 1200, 820);
                foreach (var button in ThemeConsistencyValidation.Visuals(content).OfType<Button>().Where(button => button.IsEnabled && button.Visibility == Visibility.Visible && button.ActualWidth > 0))
                    Assert.IsTrue(button.ActualHeight >= 20, button.Name + " must have a usable height.");
                var searchFrame = (Border)content.FindName("profilesSearchFrame");
                Assert.AreEqual(sort.ActualHeight, searchFrame.ActualHeight, 0.5,
                    "The profile search frame must match the neighbouring dropdown height.");
                double searchTop = searchFrame.TranslatePoint(new Point(), host).Y;
                Assert.AreEqual(searchTop, sort.TranslatePoint(new Point(), host).Y, 0.5,
                    "The search field and dropdown must share their top edge.");
                foreach (var viewButton in ((WrapPanel)content.FindName("profileViewChoices")).Children.OfType<RadioButton>())
                {
                    Assert.AreEqual(viewButton.ActualHeight, searchFrame.ActualHeight, 0.5,
                        "The search field must match the view button heights.");
                    Assert.AreEqual(searchTop, viewButton.TranslatePoint(new Point(), host).Y, 0.5,
                        "The search field and view buttons must share their top edge.");
                }
                string path = Path.Combine(directory, "profiles-" + choice + ".png");
                ThemeConsistencyValidation.Save(host, path, 1200, 820);
                files.Add(path);
                var selected = list.SelectedItem;
                var tileItem = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(0);
                Point tileInset = tileItem.TranslatePoint(new Point(), list);
                Assert.AreEqual(7d, tileInset.X, 0.5, "Tiles must use the same left inset in every theme.");
                Assert.AreEqual(7d, tileInset.Y, 0.5, "Tiles must use the same top inset in every theme.");
                foreach (var view in new[] { ProfileViewChoice.List, ProfileViewChoice.Details })
                {
                    browser.Apply(view);
                    ThemeConsistencyValidation.Layout(host, 1200, 820);
                    browser.AlignHeader();
                    ThemeConsistencyValidation.Layout(host, 1200, 820);
                    Assert.AreSame(selected, list.SelectedItem, "Changing view must preserve selection and actions.");
                    Assert.AreEqual(view == ProfileViewChoice.Details ? Visibility.Visible : Visibility.Collapsed, header.Visibility);
                    foreach (var item in list.Items.Cast<ProfileEntity>()) Assert.AreNotEqual("P", item.IconLetter);
                    var firstRow = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(0);
                    Point rowInset = firstRow.TranslatePoint(new Point(), list);
                    Assert.AreEqual(tileInset.X, rowInset.X, 0.5, "Rows and tiles must have the same left inset.");
                    Assert.AreEqual(tileInset.Y, rowInset.Y, 0.5, "Rows and tiles must have the same top inset below their header.");
                    foreach (var badge in ThemeConsistencyValidation.Visuals(list).OfType<ProfileIconBadge>())
                    {
                        double expectedSize = view == ProfileViewChoice.List ? 30 : 28;
                        Assert.AreEqual(expectedSize, badge.ActualWidth, 0.1, "The row must use the requested reduced icon width.");
                        Assert.AreEqual(expectedSize, badge.ActualHeight, 0.1, "The row must use the requested reduced icon height.");
                        var fill = ThemeConsistencyValidation.Visuals(badge).OfType<Border>().First();
                        Rect drawing = fill.TransformToAncestor(badge).TransformBounds(new Rect(fill.RenderSize));
                        Assert.IsTrue(drawing.Left >= -0.5 && drawing.Top >= -0.5 &&
                            drawing.Right <= badge.ActualWidth + 0.5 && drawing.Bottom <= badge.ActualHeight + 0.5,
                            "The complete rounded badge must fit inside the reduced row icon, without clipping.");
                    }
                    if (view == ProfileViewChoice.Details)
                    {
                        var parent = (FrameworkElement)list.Parent;
                        Rect labels = header.TransformToAncestor(parent).TransformBounds(new Rect(header.RenderSize));
                        double rowTop = firstRow.TranslatePoint(new Point(), parent).Y;
                        Assert.AreEqual(labels.Top, rowTop - labels.Bottom, 0.5,
                            "Details headings need equal space above and below their text.");
                    }

                    path = Path.Combine(directory, "profiles-" + view + "-" + choice + ".png");
                    ThemeConsistencyValidation.Save(host, path, 1200, 820); files.Add(path);
                    if (choice == AppThemeChoice.Dark)
                    {
                        var scaled = new System.Windows.Media.Imaging.RenderTargetBitmap(2400, 1640, 192, 192, PixelFormats.Pbgra32);
                        scaled.Render(host);
                        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(scaled));
                        path = Path.Combine(directory, "profiles-" + view + "-Dark-200pct.png");
                        using (var stream = File.Create(path)) encoder.Save(stream);
                        files.Add(path);
                    }
                }
                if (choice == AppThemeChoice.Dark)
                {
                    // Exercise the actual routed event above a card, with more content than fits.
                    list.ItemsSource = Enumerable.Range(1, 24).Select(i => new ProfileEntity { Name = $"Pad {i}" }).ToArray();
                    list.SelectedIndex = 0;
                    host.UpdateLayout();
                    foreach (var view in new[] { ProfileViewChoice.Tiles, ProfileViewChoice.List, ProfileViewChoice.Details })
                    {
                        browser.Apply(view);
                        content.ScrollToTop();
                        ThemeConsistencyValidation.Layout(host, 900, 560);
                        var row = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(0);
                        void Wheel(int delta)
                        {
                            row.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, delta)
                                { RoutedEvent = Mouse.MouseWheelEvent });
                            ThemeConsistencyValidation.Layout(host, 900, 560);
                        }
                        Wheel(-120);
                        Assert.IsTrue(content.VerticalOffset > 0, view + " must scroll down over a profile.");
                        Wheel(120);
                        Assert.AreEqual(0d, content.VerticalOffset, 0.5, view + " must scroll back up.");
                        Assert.AreEqual(0, list.SelectedIndex);
                    }
                }
                var iconWindow = new ProfileIconWindow((ProfileEntity)selected);
                var dialogHost = (FrameworkElement)iconWindow.Content;
                iconWindow.Content = null;
                var dialogSurface = new Border { Child = dialogHost };
                dialogSurface.SetResourceReference(Border.BackgroundProperty, "SurfaceBackgroundColor");
                ThemeConsistencyValidation.Layout(dialogSurface, 480, 480);
                path = Path.Combine(directory, "profile-icon-" + choice + ".png");
                ThemeConsistencyValidation.Save(dialogSurface, path, 480, 480); files.Add(path);
                browser.Apply(ProfileViewChoice.Tiles);
                if (choice is AppThemeChoice.Light or AppThemeChoice.Dark)
                {
                    ThemeConsistencyValidation.Layout(host, 620, 500);
                    Assert.IsTrue(content.ScrollableHeight > 0, "The complete page must scroll when its cards exceed the viewport.");
                    path = Path.Combine(directory, "profiles-" + choice + "-narrow.png");
                    ThemeConsistencyValidation.Save(host, path, 620, 500);
                    files.Add(path);
                }
                ValidateProfileTiles(host, list, browser, choice);
            }
        }
        finally
        {
            Global.appdatapath = originalRoot; Global.exedirpath = originalProgram; Global.appDataPpath = originalAppData;
            application.Resources.MergedDictionaries.Clear();
            foreach (var resource in originalResources) application.Resources.MergedDictionaries.Add(resource);
            Assert.IsTrue(Path.GetFileName(Path.GetFullPath(temporary)).StartsWith("ds4w-storage-render-"));
            Directory.Delete(temporary, true);
        }
    }

    private static void ValidateProfileTiles(FrameworkElement host, ListBox list, ProfileBrowserViews browser, AppThemeChoice theme)
    {
        // Five profiles leave an incomplete final row in every multi-column layout.
        list.ItemsSource = Enumerable.Range(1, 5).Select(i => new ProfileEntity { Name = $"Pad {i}" }).ToArray();
        list.SelectedIndex = 4;
        var selected = list.SelectedItem;
        browser.Apply(ProfileViewChoice.Details);
        ThemeConsistencyValidation.Layout(host, 950, 820);
        browser.Apply(ProfileViewChoice.Tiles);
        Check(950, 3);
        Check(1250, 4);
        Check(670, 2);
        Check(540, 1);
        Check(1250, 4);
        list.Items.Filter = item => item == selected;
        Assert.AreEqual(1, list.Items.Count);
        Check(1250, 1);
        list.Items.Filter = null;
        Check(1250, 4);

        void Check(int width, int columns)
        {
            ThemeConsistencyValidation.Layout(host, width, 820);
            string context = $"{theme} profile tiles at {width} with {list.Items.Count} results";
            Assert.AreSame(selected, list.SelectedItem, context);
            const double inset = 7, gap = 12, height = 100;
            double tileWidth = (list.ActualWidth - 2 * inset - (columns - 1) * gap) / columns;
            Assert.IsTrue(tileWidth >= 270, context);
            for (int i = 0; i < list.Items.Count; i++)
            {
                var card = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(i);
                Point origin = card.TranslatePoint(new Point(), list);
                Assert.AreEqual(tileWidth, card.ActualWidth, 0.5, $"{context}, card {i} width");
                Assert.AreEqual(height, card.ActualHeight, 0.5, $"{context}, card {i} height");
                Assert.AreEqual(inset + i % columns * (tileWidth + gap), origin.X, 0.5, $"{context}, card {i} left");
                Assert.AreEqual(inset + i / columns * (height + gap), origin.Y, 0.5, $"{context}, card {i} top");
            }
        }
    }

    private static string SourcePath([CallerFilePath] string source = "") => source;
}
