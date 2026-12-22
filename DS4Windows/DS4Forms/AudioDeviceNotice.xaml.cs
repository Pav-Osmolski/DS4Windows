using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using DS4Windows;
using NAudio.CoreAudioApi;

namespace DS4WinWPF.DS4Forms;

internal sealed record AudioNoticeRow(AudioFinding Finding)
{
    private AudioRequirement Requirement => Finding.Route.Requirement;
    private bool Microphone => Requirement.Flow == DataFlow.Capture;
    private string Device => Finding.Name ?? (Requirement.Physical ?
        Microphone ? UiText.Get("USB microphone") : UiText.Get("USB controller audio") :
        ViiperAudioEndpointNames.NameFor(Finding.Route.Slot, Requirement.Flow));

    public string Title => UiText.Format("Controller {0}", Finding.Route.Slot + 1) + " · " + Device;
    public string EnableLabel => Microphone ? UiText.Get("Enable microphone") : UiText.Get("Enable audio device");
    public string SettingsLabel => UiText.Get("Open Windows Sound settings");
    public Visibility EnableVisibility => Finding.CanEnable ? Visibility.Visible : Visibility.Collapsed;
    public string Detail => Finding.Problem switch
    {
        AudioDeviceProblem.Disabled when Microphone =>
            UiText.Get("This recording device is disabled. Enable it to forward the controller microphone."),
        AudioDeviceProblem.Disabled when Requirement.FourChannels =>
            UiText.Get("This playback device is disabled. Haptics need it, even when you use headphones."),
        AudioDeviceProblem.Disabled =>
            UiText.Get("This playback device is disabled. Enable it for controller audio."),
        AudioDeviceProblem.Format =>
            UiText.Get("Haptics need four channels. Check the playback format in Windows Sound."),
        AudioDeviceProblem.Disconnected => UiText.Get("Audio device disconnected. Reconnect it to try again."),
        AudioDeviceProblem.Missing => UiText.Get("Audio device missing. Reconnect the controller and check Windows Sound."),
        AudioDeviceProblem.Ambiguous => UiText.Get("Multiple devices match. Check the device in Windows Sound."),
        _ => UiText.Get("Check this device in Windows Sound.")
    };
}

public partial class AudioDeviceNotice : UserControl
{
    public static readonly DependencyProperty SlotProperty = DependencyProperty.Register(
        nameof(Slot), typeof(int), typeof(AudioDeviceNotice),
        new PropertyMetadata(-1, (sender, _) => ((AudioDeviceNotice)sender).Refresh()));
    public int Slot { get => (int)GetValue(SlotProperty); set => SetValue(SlotProperty, value); }
    private ControlService service;

    public AudioDeviceNotice()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            service = App.rootHub;
            if (service != null) service.AudioDevicesChanged += OnChanged;
            Refresh();
        };
        Unloaded += (_, _) =>
        {
            if (service != null) service.AudioDevicesChanged -= OnChanged;
            service = null;
        };
    }

    private void OnChanged(int index) => Dispatcher.BeginInvoke(new Action(() =>
    {
        if (index != Slot || service == null) return;
        Refresh();
        if (DataContext is ViewModels.ProfileSettingsViewModel profile && Name == "advancedAudioNotice")
            profile.RefreshEditorAudioDevices();
        if (DataContext is ViewModels.MainWindowsViewModel main)
            _ = main.ForceRefreshControllerAudioChoicesAsync();
    }));

    private void Refresh()
    {
        if (service == null) return;
        var issues = service.AudioIssues(Slot);
        notices.ItemsSource = issues.Select(f => new AudioNoticeRow(f)).ToArray();
        Visibility = issues.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Enable_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is MainWindow window &&
            sender is Button { DataContext: AudioNoticeRow row })
            window.EnableAudioDevice(row);
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: AudioNoticeRow row }) return;
        string tab = row.Finding.Route.Requirement.Flow == DataFlow.Capture ? "1" : "0";
        try
        {
            Process.Start(new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory,
                "control.exe"), "mmsys.cpl,," + tab) { UseShellExecute = true });
        }
        catch (Exception)
        {
            MessageBox.Show(Window.GetWindow(this), UiText.Get("Open Windows Sound settings") +
                " (mmsys.cpl)", "DS4Windows", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}

public partial class MainWindow
{
    private readonly AudioFinding[] audioNotices = new AudioFinding[ControlService.MAX_DS4_CONTROLLER_COUNT];
    private AudioFinding lastAudioNotice;
    private bool repairingAudio;

    private void RefreshAudioBanner()
    {
        for (int i = 0; i < audioNotices.Length; i++)
            if (audioNotices[i] != null && App.rootHub?.AudioIssues(i).Contains(audioNotices[i]) != true)
                audioNotices[i] = null;
        var selected = mainWinVM.SelectedController;
        var issue = App.rootHub?.AudioIssues(selected?.DevIndex ?? -1)
            .FirstOrDefault(f => f.CanEnable && ReferenceEquals(f.Route.Source, selected?.Device));
        if (issue == lastAudioNotice) return;
        lastAudioNotice = issue;
        banners.Clear(new(BannerTopic.Audio));
        if (issue == null || audioNotices[issue.Route.Slot] == issue) return;
        audioNotices[issue.Route.Slot] = issue;
        var row = new AudioNoticeRow(issue);
        banners.Set(new(BannerTopic.Audio), issue, new(row.Title + Environment.NewLine + row.Detail,
            ActionConfirmationKind.Failure, row.EnableLabel, () => EnableAudioDevice(row)));
    }

    internal async void EnableAudioDevice(AudioNoticeRow row)
    {
        if (repairingAudio || !row.Finding.CanEnable) return;
        repairingAudio = true;
        try
        {
            if (row.Finding.Route.Requirement.Flow == DataFlow.Capture &&
                MessageBox.Show(this, row.Title + Environment.NewLine + row.Detail +
                    Environment.NewLine + row.EnableLabel + "?", "DS4Windows",
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                return;
            bool enabled = await App.rootHub.EnableControllerAudio(row.Finding);
            if (!IsLoaded) return;
            if (lastAudioNotice == row.Finding) banners.Clear(new(BannerTopic.Audio));
            ShowActionMessage(row.Title + Environment.NewLine + (enabled
                ? UiText.Get("Audio device enabled. Retrying controller audio.")
                : UiText.Get("Could not enable this device. Check Windows Sound.")),
                enabled ? ActionConfirmationKind.Success : ActionConfirmationKind.Failure);
        }
        finally { repairingAudio = false; }
    }
}
