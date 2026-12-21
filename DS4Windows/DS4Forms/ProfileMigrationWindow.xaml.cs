using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using DS4Windows;
using DS4Windows.DS4Control;
using DS4WinWPF.Translations;
using Microsoft.Win32;

namespace DS4WinWPF.DS4Forms;

public partial class ProfileMigrationWindow : Window
{
    private readonly AutoProfileHolder autoProfiles;
    private ProfileMigrationPlan plan;
    private int revision;
    private static string Text(string key) => Strings.ResourceManager.GetString("Migration" + key);

    internal ProfileMigrationWindow(AutoProfileHolder autoProfiles)
    {
        this.autoProfiles = autoProfiles;
        InitializeComponent();
        summary.Text = Text("Preview");
        review.Text = "→ " + Global.appdatapath;
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFolderDialog { Title = Text("Title"), Multiselect = false };
        if (picker.ShowDialog(this) == true) folder.Text = picker.FolderName;
    }

    private void Changed(object sender, RoutedEventArgs e)
    {
        if (review == null) return;
        revision++;
        plan = null;
        apply.IsEnabled = false;
        review.Text = "→ " + Global.appdatapath;
        summary.Text = Text("Preview");
    }

    private async void Preview_Click(object sender, RoutedEventArgs e)
    {
        Changed(this, e);
        var id = revision;
        MigrationParts selected = 0;
        foreach (var (box, part) in new[] { (profiles, MigrationParts.Profiles), (actions, MigrationParts.Actions),
            (automatic, MigrationParts.Auto), (linked, MigrationParts.Links), (devices, MigrationParts.Devices),
            (preferences, MigrationParts.Preferences) })
            if (box.IsChecked == true) selected |= part;

        var source = folder.Text.Trim().Trim('"');
        if (!Path.IsPathFullyQualified(source) || !Directory.Exists(source))
        {
            summary.Text = Text("Hint");
            folder.Focus();
            return;
        }
        var target = Global.appdatapath;
        var existing = Global.GetActions().ToArray();
        var assigned = Global.ProfileActions.SelectMany(a => a).ToArray();
        summary.Text = "…";
        preview.IsEnabled = false;
        try
        {
            var candidate = await Task.Run(() => ProfileMigrationPlan.Build(source, target, selected, existing, assigned));
            if (revision != id || !IsVisible) return;
            plan = candidate;
            review.Text = "→ " + target + Environment.NewLine + string.Join(Environment.NewLine, plan.Preview);
            review.ScrollToHome();
            summary.Text = plan.Count == 0 ? Text("Empty") : Text("Review") + "  ·  " + plan.Count + "  ·  " + Text("Trust");
            apply.IsEnabled = plan.Count > 0;
            summary.BringIntoView();
        }
        catch (Exception ex)
        {
            if (revision == id) { summary.Text = Text("Skipped"); review.Text = ex.GetBaseException().Message; }
        }
        finally { preview.IsEnabled = true; }
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        if (plan == null || plan.Count == 0) return;
        if (MessageBox.Show(this, Text("Trust") + "\n\n" + Global.appdatapath, Title, MessageBoxButton.OKCancel,
            plan.HasPrograms ? MessageBoxImage.Warning : MessageBoxImage.Question, MessageBoxResult.Cancel) != MessageBoxResult.OK) return;
        try
        {
            plan.Commit();
            plan.Publish(autoProfiles);
            MessageBox.Show(this, Text("Done") + "\n\n" + plan.BackupFolder, Title, MessageBoxButton.OK, MessageBoxImage.Information);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            Changed(this, e);
            summary.Text = Text("Conflict");
            review.Text = ex.Message;
        }
    }
}
