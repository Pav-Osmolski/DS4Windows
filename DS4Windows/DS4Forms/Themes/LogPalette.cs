using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using DS4Windows;
using DS4WinWPF.Translations;

namespace DS4WinWPF.DS4Forms.Themes;

internal sealed record LogPalette(string Id, string Name, string Background, string Hover,
    string Selection, string Text, string Time, string Status, string Advisory, string Attention,
    string[] Syntax)
{
    private const string StandardId = "Standard";
    // LogSyntaxKind order: parameter, value, comment, constant, entity, keyword, storage, string, variable.
    private static readonly LogPalette TokyoNight = new("TokyoNight", "Tokyo Night", "#1A1B26", "#24283B", "#33467C",
        "#C0CAF5", "#7AA2F7", "#7DCFFF", "#E0AF68", "#F7768E",
        ["#7DCFFF", "#FF9E64", "#737AA2", "#F7768E", "#7AA2F7", "#BB9AF7", "#2AC3DE", "#9ECE6A", "#E0AF68"]);
    private static readonly LogPalette Dracula = new("Dracula", "Dracula", "#282A36", "#323443", "#44475A",
        "#F8F8F2", "#BD93F9", "#8BE9FD", "#FFB86C", "#FF5555",
        ["#FFB86C", "#BD93F9", "#6272A4", "#FF5555", "#50FA7B", "#FF79C6", "#8BE9FD", "#F1FA8C", "#F8F8F2"]);
    private static readonly LogPalette Mocha = new("Mocha", "Catppuccin Mocha", "#1E1E2E", "#29293D", "#45475A",
        "#CDD6F4", "#B4BEFE", "#94E2D5", "#F9E2AF", "#F38BA8",
        ["#89DCEB", "#FAB387", "#7F849C", "#F38BA8", "#89B4FA", "#CBA6F7", "#94E2D5", "#A6E3A1", "#F5C2E7"]);
    private static readonly LogPalette Latte = new("Latte", "Catppuccin Latte", "#EFF1F5", "#E6E9EF", "#CCD0DA",
        "#4C4F69", "#7287FD", "#179299", "#DF8E1D", "#D20F39",
        ["#04A5E5", "#FE640B", "#7C7F93", "#D20F39", "#1E66F5", "#8839EF", "#179299", "#40A02B", "#EA76CB"]);
    private static readonly LogPalette RosePineDawn = new("RosePineDawn", "Rosé Pine Dawn", "#FAF4ED", "#F2E9E1", "#DFDAD9",
        "#575279", "#907AA9", "#286983", "#EA9D34", "#B4637A",
        ["#286983", "#EA9D34", "#9893A5", "#B4637A", "#56949F", "#907AA9", "#D7827E", "#397D78", "#73508D"]);
    private static readonly LogPalette SolarizedLight = new("SolarizedLight", "Solarized Light", "#FDF6E3", "#EEE8D5", "#DDD6C1",
        "#586E75", "#268BD2", "#2AA198", "#B58900", "#DC322F",
        ["#268BD2", "#D33682", "#93A1A1", "#CB4B16", "#6C71C4", "#859900", "#B58900", "#2AA198", "#DC322F"]);

    private static readonly LogPalette[] Dark = { TokyoNight, Dracula, Mocha };
    private static readonly LogPalette[] Light = { Latte, RosePineDawn, SolarizedLight };

    internal static IReadOnlyList<LogPalette> Choices(AppThemeChoice theme) => theme switch
    {
        AppThemeChoice.Light or AppThemeChoice.Paper => Light,
        AppThemeChoice.Dark or AppThemeChoice.Graphite or AppThemeChoice.Midnight => Dark,
        _ => Array.Empty<LogPalette>()
    };

    // Scope the resources to the list. Existing rows, virtualized rows and
    // future messages all update without resetting the selection or scroll.
    internal static void Configure(ListView list, MenuItem menu, AppThemeChoice theme,
        LogPaletteSettings settings, Action save)
    {
        var options = Choices(theme);
        menu.Items.Clear();
        menu.IsEnabled = options.Count > 0;
        if (!menu.IsEnabled)
        {
            ApplyTheme(list, FontWeights.SemiBold);
            return;
        }

        var savedId = settings.Get(theme);
        var selected = options.FirstOrDefault(p => p.Id == savedId) ?? (theme switch
        {
            AppThemeChoice.Graphite => Dracula,
            AppThemeChoice.Paper => RosePineDawn,
            AppThemeChoice.Light => Latte,
            AppThemeChoice.Dark or AppThemeChoice.Midnight => TokyoNight,
            _ => options[0]
        });
        string selectedId = savedId == StandardId ? StandardId : selected.Id;
        foreach (var palette in options)
            AddChoice(palette.Id, palette.Name, palette.Preview(), () => palette.Apply(list));

        // An explicit Standard choice must survive a theme change. An absent
        // preference still means the theme's recommended colour palette.
        string standard = Strings.ResourceManager.GetString("LogStandardPalette");
        AddChoice(StandardId, standard, standard, () => ApplyTheme(list, FontWeights.Normal));

        void AddChoice(string id, string name, object header, Action apply)
        {
            var item = new MenuItem
            {
                Header = header, Tag = id, IsCheckable = true,
                IsChecked = selectedId == id, StaysOpenOnClick = true
            };
            AutomationProperties.SetName(item, name);
            item.Click += (_, _) =>
            {
                foreach (MenuItem other in menu.Items) other.IsChecked = other == item;
                if (settings.Get(theme) == id) return;
                settings.Set(theme, id);
                apply();
                save();
            };
            menu.Items.Add(item);
            if (item.IsChecked) apply();
        }
    }

    private static readonly string[] TextKeys =
        { "LogTextBrush", "LogTimeBrush", "LogStatusBrush", "LogAdvisoryBrush", "LogAttentionBrush" };

    private static void ApplyTheme(ListView list, FontWeight attentionWeight)
    {
        list.Resources["LogSyntaxBrushes"] = Array.Empty<Brush>();
        list.Resources["LogBackgroundBrush"] = list.FindResource("BackgroundColor");
        list.Resources["LogHoverBrush"] = list.FindResource("RaisedBackgroundColor");
        list.Resources["LogSelectionBrush"] = list.FindResource("NavigationSelectionColor");
        list.Resources["LogAttentionWeight"] = attentionWeight;
        foreach (string key in TextKeys) list.Resources[key] = list.FindResource("ForegroundColor");
    }

    private void Apply(ListView list)
    {
        list.Resources["LogAttentionWeight"] = FontWeights.SemiBold;
        var background = AppThemeCatalog.Brush(Background);
        var hover = AppThemeCatalog.Brush(Hover);
        var selection = AppThemeCatalog.Brush(Selection);
        list.Resources["LogBackgroundBrush"] = background;
        list.Resources["LogHoverBrush"] = hover;
        list.Resources["LogSelectionBrush"] = selection;
        Brush Readable(string colour)
        {
            var brush = new SolidColorBrush(AppThemeCatalog.ReadableAccent(
                AppThemeCatalog.Brush(colour).Color, background.Color, hover.Color, selection.Color));
            brush.Freeze();
            return brush;
        }
        string[] colours = { Text, Time, Status, Advisory, Attention };
        for (int i = 0; i < TextKeys.Length; i++)
            list.Resources[TextKeys[i]] = Readable(colours[i]);
        list.Resources["LogSyntaxBrushes"] = Syntax.Select(Readable).ToArray();
    }

    private DockPanel Preview()
    {
        var panel = new DockPanel();
        var swatches = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 4, 5, 4) };
        foreach (string colour in new[] { Time, Status, Advisory, Attention })
            swatches.Children.Add(new Border
            {
                Background = AppThemeCatalog.Brush(colour), Width = 9, Height = 9,
                CornerRadius = new CornerRadius(2), Margin = new Thickness(2, 0, 2, 0)
            });
        var strip = new Border
        {
            Background = AppThemeCatalog.Brush(Background), Child = swatches,
            CornerRadius = new CornerRadius(4), Margin = new Thickness(14, 0, 0, 0)
        };
        DockPanel.SetDock(strip, Dock.Right);
        panel.Children.Add(strip);
        panel.Children.Add(new TextBlock { Text = Name, VerticalAlignment = VerticalAlignment.Center });
        return panel;
    }
}
