using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using DS4Windows;
using DS4WinWPF.Translations;

namespace DS4WinWPF.DS4Forms;

public partial class MainWindow
{
    private FileSystemWatcher profileWatcher;
    private DispatcherTimer profileRefresh;
    private string dismissedActions;

    private void StartProfileMonitoring()
    {
        UpdateMissingActions();
        try
        {
            profileRefresh = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(500) };
            profileRefresh.Tick += ProfileRefresh_Tick;
            profileWatcher = new FileSystemWatcher(Path.Combine(Global.appdatapath, "Profiles"), "*.xml")
            {
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size
            };
            profileWatcher.Created += ProfilesChanged;
            profileWatcher.Changed += ProfilesChanged;
            profileWatcher.Renamed += ProfilesChanged;
            profileWatcher.Deleted += ProfilesChanged;
            profileWatcher.Error += ProfilesChanged;
            profileWatcher.EnableRaisingEvents = true;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            StopProfileMonitoring();
            NLog.LogManager.GetLogger("Profiles").Warn(ex, "Cannot monitor profiles. Refreshing on tab selection.");
        }
    }

    private void StopProfileMonitoring()
    {
        profileWatcher?.Dispose();
        profileWatcher = null;
        profileRefresh?.Stop();
        profileRefresh = null;
    }

    private void ProfilesChanged(object sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (profileRefresh == null) return;
            profileRefresh.Stop();
            profileRefresh.Start();
        });
    }

    private void ProfileRefresh_Tick(object sender, EventArgs e)
    {
        if (profileEditorLoading || mainWinVM?.ProfileEditorMode == true || dupBoxBar.IsVisible) return;
        profileRefresh.Stop();
        RefreshProfileDirectory();
    }

    private void RefreshProfileDirectory()
    {
        try
        {
            var files = Directory.GetFiles(Path.Combine(Global.appdatapath, "Profiles"), "*.xml");
            // Preserve object identity and never fire Saved for external edits.
            // Reloading an active profile here could run an imported program.
            if (profileListHolder.Reconcile(files) && conLvViewModel != null)
                foreach (var controller in conLvViewModel.ControllerCol)
                    controller.SynchronizeRuntimeProfile();
            profilesCollectionView?.Refresh();
            UpdateMissingActions();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            NLog.LogManager.GetLogger("Profiles").Warn(ex, "Cannot refresh profiles.");
        }
    }

    private void UpdateMissingActions()
    {
        var known = Global.GetActions().Select(a => a.name).ToHashSet(StringComparer.Ordinal);
        var missing = profileListHolder.ProfileListCol
            .Select(p => (p.Name, Actions: p.AssignedActions.Except(known, StringComparer.Ordinal).ToArray()))
            .Where(p => p.Actions.Length > 0).OrderBy(p => p.Name).ToArray();
        var details = string.Join(Environment.NewLine, missing.Select(p => p.Name + " → " + string.Join(", ", p.Actions)));
        if (details != dismissedActions) dismissedActions = null;
        missingActionsNotice.Visibility = details.Length > 0 && details != dismissedActions ? Visibility.Visible : Visibility.Collapsed;
        missingActionsSummary.Text = Strings.ResourceManager.GetString("MigrationMissing") + "  ·  " +
            missing.SelectMany(p => p.Actions).Distinct(StringComparer.Ordinal).Count() + "  ·  Actions.xml";
        missingActionsList.Text = details;
    }

    private void ImportMissing_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireWritableProfiles()) return;
        ProfileEditor.ImportActions();
        RefreshProfileDirectory();
    }

    private void MissingDetails_Click(object sender, RoutedEventArgs e) =>
        missingActionsList.Visibility = missingActionsList.IsVisible ? Visibility.Collapsed : Visibility.Visible;

    private void DismissMissing_Click(object sender, RoutedEventArgs e)
    {
        dismissedActions = missingActionsList.Text;
        missingActionsNotice.Visibility = Visibility.Collapsed;
    }

    private void MigrateProfiles_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireWritableProfiles() || !CanChangeProfileFiles()) return;
        if (new ProfileMigrationWindow(autoProfileHolder) { Owner = this }.ShowDialog() == true)
            RefreshProfileDirectory();
    }
}
