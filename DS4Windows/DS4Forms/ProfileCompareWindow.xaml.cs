using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using DS4Windows;
using DS4Windows.DS4Control;
using DS4WinWPF.Translations;

namespace DS4WinWPF.DS4Forms;

public partial class ProfileCompareWindow : Window
{
    private readonly ComparisonSource[] saved;
    private readonly string[] actions;
    private readonly Dictionary<string, HashSet<string>> references = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource pending;
    private bool findingDuplicates;
    private ProfileComparisonRow[] rows = [];
    private ProfileComparisonRow[] visible = [];

    internal ProfileCompareWindow(IEnumerable<ProfileEntity> profiles, ProfileEntity selected,
        AutoProfileHolder autoProfiles)
    {
        InitializeComponent();
        saved = profiles.Select(item => new ComparisonSource(item.Name, item.FilePath))
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        // Angle brackets cannot occur in a saved Windows filename.
        var factory = new ComparisonSource("<" + Text("ProfileFactory") + ">", null);
        left.ItemsSource = right.ItemsSource = saved.Prepend(factory).ToArray();
        left.SelectedItem = saved.First(item => item.Name == selected.Name);
        right.SelectedItem = factory;

        // Snapshot UI-owned collections. The worker never changes the active profile.
        var definitions = Global.GetActions().ToArray();
        actions = definitions.Select(a => a.name).ToArray();
        foreach (var action in definitions.Where(a => a.typeID == SpecialAction.ActionTypeId.Profile))
            Reference(action.details, UiText.Get("Special Actions") + " · " + action.name);
        foreach (var rule in autoProfiles.AutoProfileColl)
            foreach (string name in rule.ProfileNames) Reference(name, Strings.AutoProfiles);
        for (int slot = 0; slot < Global.MAX_DS4_CONTROLLER_COUNT; slot++)
        {
            string controller = $"{UiText.Get("Controller")} {slot + 1}";
            Reference(Global.ProfilePath[slot], controller);
            Reference(Global.OlderProfilePath[slot], controller);
            if (Global.useTempProfile[slot]) Reference(Global.tempprofilename[slot], controller);
        }
        foreach (string name in Global.store.linkedProfiles.Values)
            Reference(name, Strings.Controllers);
        foreach (string name in Global.SwipeProfileList) Reference(name, Text("ProfileSwipe"));

        left.SelectionChanged += SelectionChanged;
        right.SelectionChanged += SelectionChanged;
        Loaded += (_, _) => Refresh();
        Closed += (_, _) => pending?.Cancel();
    }

    private static string Text(string key) => Strings.ResourceManager.GetString(key);

    private void Reference(string name, string usage)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        if (!references.TryGetValue(name, out var uses)) references[name] = uses = new();
        uses.Add(usage);
    }

    private void SelectionChanged(object sender, SelectionChangedEventArgs e) => Refresh();

    private void Swap(object sender, RoutedEventArgs e)
    {
        left.SelectionChanged -= SelectionChanged;
        (left.SelectedItem, right.SelectedItem) = (right.SelectedItem, left.SelectedItem);
        left.SelectionChanged += SelectionChanged;
    }

    private void ToggleMode(object sender, RoutedEventArgs e)
    {
        findingDuplicates = !findingDuplicates;
        mode.Content = Text(findingDuplicates ? "ProfileCompare" : "ProfileFindDuplicates");
        heading.Text = Text(findingDuplicates ? "ProfileFindDuplicates" : "ProfileCompareTitle");
        filters.Visibility = copy.Visibility = findingDuplicates ? Visibility.Collapsed : Visibility.Visible;
        Refresh();
    }

    private async void Refresh()
    {
        pending?.Cancel();
        using var request = new CancellationTokenSource();
        pending = request;
        var token = request.Token;
        var first = (ComparisonSource)left.SelectedItem;
        var second = (ComparisonSource)right.SelectedItem;
        var sources = findingDuplicates ? saved : new[] { first, second }.Distinct().ToArray();
        rows = visible = [];
        sections.ItemsSource = null;
        duplicateGroups.Children.Clear();
        copy.IsEnabled = false;
        notice.Text = "";
        leftHeader.Visibility = rightHeader.Visibility = Visibility.Collapsed;
        Grid.SetColumnSpan(summary, 3);
        summary.Text = "…";
        results.ScrollToTop();
        try
        {
            var scan = await Task.Run(() => ProfileComparison.Scan(sources, actions, token), token);
            if (token.IsCancellationRequested) return;
            if (findingDuplicates)
                ShowDuplicates(scan);
            else if (scan.Skipped.Count == 0)
            {
                rows = scan.Loaded[first].Compare(scan.Loaded[second])
                    .Select(ProfileComparisonRow.Create).ToArray();
                FilterChanged(null, null);
            }
            else summary.Text = "";
            if (scan.Skipped.Count != 0)
                summary.Text += "  " + Text("ProfileSkipped") + " · " + string.Join(", ", scan.Skipped);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            if (pending == request) pending = null;
        }
    }

    private void FilterChanged(object sender, RoutedEventArgs e)
    {
        if (rows.Length == 0) return;
        string query = search.Text.Trim();
        visible = rows.Where(r => (r.Changed || onlyChanges.IsChecked != true) &&
            (query.Length == 0 || r.Matches(query))).ToArray();
        int total = rows.Count(r => r.Changed);
        int shown = visible.Count(r => r.Changed);
        copy.IsEnabled = shown > 0;
        Grid.SetColumnSpan(summary, visible.Length > 0 ? 1 : 3);
        leftHeader.Visibility = rightHeader.Visibility = visible.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        notice.Text = "";
        summary.Text = total == 0 ? Text("ProfileIdentical")
            : Text("ProfileChanges") + " · " + (total == shown ? $"{total}" : $"{shown} / {total}");
        if (visible.Length == 0 && query.Length != 0)
            summary.Text += "   ·   " + UiText.Get("No matching settings");
        sections.ItemsSource = visible.GroupBy(r => r.Section).Select(g =>
            new { Title = $"{g.Key}  ·  {g.Count()}", Rows = g.ToArray() }).ToArray();
        results.ScrollToTop();
    }

    private void ShowDuplicates(ComparisonScan scan)
    {
        summary.Text = scan.Duplicates.Length == 0
            ? (scan.Loaded.Count < 2 && scan.Skipped.Count > 0 ? "" : Text("ProfileNoDuplicates"))
            : $"{Text("ProfileIdentical")} · {scan.Duplicates.Length}";
        var profileLinks = scan.Loaded.SelectMany(pair => pair.Value.ReferencedProfiles
            .Select(name => (Name: name, Source: pair.Key.Name)))
            .ToLookup(link => link.Name, link => Strings.Profiles + " · " + link.Source, StringComparer.OrdinalIgnoreCase);
        foreach (var group in scan.Duplicates)
        {
            var stack = new StackPanel();
            foreach (var item in group)
            {
                var title = new TextBlock { Text = item.Name, TextWrapping = TextWrapping.Wrap };
                title.SetResourceReference(StyleProperty, "BridgeSectionTitleStyle");
                stack.Children.Add(title);
                var uses = profileLinks[item.Name].Union(references.GetValueOrDefault(item.Name) ?? []).ToArray();
                if (uses.Length == 0) continue;
                var detail = new TextBlock { Text = Text("ProfileUsedBy") + " · " + string.Join(", ", uses),
                    TextWrapping = TextWrapping.Wrap };
                detail.SetResourceReference(StyleProperty, "BridgeSectionDescriptionStyle");
                stack.Children.Add(detail);
            }
            var card = new Border { Child = stack };
            card.SetResourceReference(StyleProperty, "BridgeCardStyle");
            duplicateGroups.Children.Add(card);
        }
    }

    private void Copy(object sender, RoutedEventArgs e)
    {
        if (!copy.IsEnabled) return;
        string report = ProfileComparisonRow.Report(((ComparisonSource)left.SelectedItem).Name,
            ((ComparisonSource)right.SelectedItem).Name, visible);
        try
        {
            Clipboard.SetText(report);
            notice.Text = Text("ProfileCopied");
        }
        catch (ExternalException)
        {
            notice.Text = Text("ProfileCopyError");
        }
    }
}
