using System;
using DS4Windows;
using DS4WinWPF.Translations;

namespace DS4WinWPF.DS4Forms;

public partial class MainWindow
{
    private readonly BannerManager banners;

    // Use the existing UI refresh. Never open drivers or enumerate audio endpoints here.
    private void RefreshBanners()
    {
        var service = App.rootHub;
        if (service == null || controllerSupportNoticesClosed) return;
        RefreshAudioBanner();

        bool running = service.running && !service.inServiceTask;
        var recovery = new BannerKey(BannerTopic.Recovery);
        if (!service.running && service.HidHideReleaseFailed && Global.hidHideInstalled)
        {
            if (!banners.Matches(recovery, service))
                banners.Set(recovery, service, new(UiText.Get("HidHide could not release all controllers. Some may still be hidden."),
                    ActionConfirmationKind.Failure, UiText.Get("Recover hidden controllers"), () =>
                    {
                        OpenComponents();
                        if (!service.running && service.HidHideReleaseFailed)
                            RecoverHiddenControllers_Click(this, null);
                    }));
        }
        else banners.Clear(recovery);

        var capacity = new BannerKey(BannerTopic.Capacity);
        if (running && service.XboxCapacityExceeded)
        {
            if (!banners.Matches(capacity, service))
                banners.Set(capacity, service, new(Strings.ResourceManager.GetString("XboxSlotWarning"),
                    ActionConfirmationKind.Status, Strings.OutputSlots, () => mainTabCon.SelectedItem = outputSlotsTab), 1500);
        }
        else banners.Clear(capacity);

        for (int slot = 0; slot < ControlService.CURRENT_DS4_CONTROLLER_LIMIT; slot++)
        {
            var device = running ? service.DS4Controllers[slot] : null;
            if (device?.IsRemoving == true) device = null;
            RefreshPlaybackWarning(slot, device == null ? null : service.outputDevices[slot] as ViiperOutDevice);
            var output = new BannerKey(BannerTopic.Output, slot);
            var hiding = new BannerKey(BannerTopic.Hiding, slot);
            var problem = device == null ? null : service.OutputProblem(slot, device);
            if (problem == null || !problem.Value.VirtualFailed) banners.Clear(output);
            else
            {
                var identity = (device, problem.Value.VirtualControllerName);
                if (!banners.Matches(output, identity))
                    banners.Set(output, identity, new(UiText.Format("Controller {0} is connected, but the virtual {1} is unavailable.",
                        slot + 1, problem.Value.VirtualControllerName), ActionConfirmationKind.Failure,
                        UiText.Get("Components"), OpenComponents), 2500);
            }

            if (problem == null || problem.Value.VirtualFailed) banners.Clear(hiding);
            else if (!banners.Matches(hiding, device))
                banners.Set(hiding, device, new(UiText.Format("HidHide could not hide controller {0}. Games may receive double input.", slot + 1),
                    ActionConfirmationKind.Failure, UiText.Get("Prevent double input"), () =>
                    {
                        mainTabCon.SelectedItem = settingsTab;
                        settingsSearchTextBox.Clear();
                        ComponentHidingSettings_Click(this, null);
                    }), 2500);

            var profile = new BannerKey(BannerTopic.AutoProfile, slot);
            var failure = autoprofileChecker?.Failure(slot);
            if (failure == null || !autoprofileChecker.Running || !ReferenceEquals(failure.Source, device))
            {
                if (failure != null && (!autoprofileChecker.Running || failure.Source.IsRemoving ||
                    !ReferenceEquals(failure.Source, service.DS4Controllers[slot])))
                    autoprofileChecker.ForgetFailure(slot, failure);
                banners.Clear(profile);
            }
            else if (!banners.Matches(profile, failure))
                banners.Set(profile, failure, new(UiText.Format("Auto Profiles could not load '{0}' for controller {1}.", failure.Name, slot + 1),
                    ActionConfirmationKind.Failure, Strings.AutoProfiles, () => mainTabCon.SelectedItem = autoProfilesTab), 1500);
        }

        // A profile being edited locks navigation. Keep unresolved requests queued.
        banners.Refresh(mainWinVM.ProfileEditorMode != true);
    }

    private void RefreshPlaybackWarning(int slot, ViiperOutDevice pad)
    {
        var key = new BannerKey(BannerTopic.Playback, slot);
        if (pad?.PlaybackCheck is { Duplicate: { } evidence } check)
        {
            var service = App.rootHub;
            var source = service.DS4Controllers[slot];
            bool canDisconnect = service.CanReconnectForPlayback(slot, source, pad, evidence);
            var conflict = (pad, source, check, evidence, canDisconnect);
            if (banners.Matches(key, conflict)) return;
            var content = DuplicateControllerNotice(slot, canDisconnect,
                async () =>
                {
                    var result = await service.RequestPlaybackReconnectAsync(slot, source, pad, evidence);
                    if (Dispatcher.HasShutdownStarted) return;
                    if (result != PlaybackReconnectResult.Accepted && !banners.Matches(key, conflict)) return;
                    banners.Notify(BannerTopic.Confirmation, ReconnectConfirmation(result));
                    if (result is PlaybackReconnectResult.Failed or PlaybackReconnectResult.Unverified)
                        banners.Retry(key, conflict);
                }, () =>
                {
                    mainTabCon.SelectedItem = settingsTab;
                    settingsSearchTextBox.Clear();
                    ComponentHidingSettings_Click(this, null);
                });
            banners.Set(key, conflict, content, 500);
            return;
        }
        int pid = pad?.PlaybackInterruptedPid ?? 0;
        if (pid <= 0 && pad?.IsGamepadOnly != true) { banners.Clear(key); return; }
        var identity = (pad, pid);
        if (banners.Matches(key, identity)) return;
        if (pad.IsGamepadOnly)
        {
            string message = pad.IsGamepadOnlySession
                ? $"Controller {slot + 1} is testing gamepad input without virtual audio. Exit and use the regular launcher to restore it."
                : $"Controller {slot + 1} is in an input-only test. Stop and start again to restore virtual audio.";
            banners.Set(key, identity, new(message, ActionConfirmationKind.Status));
            return;
        }
        banners.Set(key, identity, new($"Controller {slot + 1} audio keeps restarting. Pause the game and reconnect the physical controller with DS4Windows running.",
            ActionConfirmationKind.Status, "Recovery options", () =>
            {
                if (pad.PlaybackInterruptedPid != pid) return;
                if (System.Windows.MessageBox.Show(this,
                    "Keep DS4Windows running. Stop can expose the physical pad to the game. Restart only replaces the virtual controller.\n\n" +
                    "With HidHide and Keep controllers hidden between reconnects enabled, pause and reconnect the physical controller once. On Bluetooth, hold PS until the controller turns off, wait five seconds, then press PS. On USB, unplug and reconnect the cable. This keeps native haptics available.\n\n" +
                    "If hiding is off or the game still stalls, save your progress and reopen the game after DS4Windows has connected.\n\n" +
                    "If the problem keeps happening, you can try one connection without virtual audio, microphone or audio-based vibration. Your profile and Windows audio settings stay unchanged.\n\n" +
                    "Queue this input-only test? Close the game, then press Stop and Start within five minutes with the same controller connected. Reopen the game after the test banner appears.",
                    "Controller playback", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Information,
                    System.Windows.MessageBoxResult.No) != System.Windows.MessageBoxResult.Yes) return;
                bool queued = App.rootHub.QueuePlaybackTrial(slot, pad, pid);
                banners.Notify(BannerTopic.Confirmation, new(queued ?
                    "Test queued. Close the game, then press Stop and Start." :
                    "The controller or game changed. No test was queued.", ActionConfirmationKind.Status));
            }));
    }

    internal static BannerContent ReconnectConfirmation(PlaybackReconnectResult result) => result switch
    {
        PlaybackReconnectResult.Accepted => new(
            "Once the controller turns off, wait five seconds and press PS. Leave DS4Windows running.",
            ActionConfirmationKind.Success),
        PlaybackReconnectResult.NotObserved => new(
            "The game’s connection to the physical controller was no longer detected. The controller stayed connected.",
            ActionConfirmationKind.Success),
        PlaybackReconnectResult.Changed => new(
            "The game or controller changed. DS4Windows cancelled the disconnect.", ActionConfirmationKind.Failure),
        PlaybackReconnectResult.Unverified => new(
            "Could not verify the game’s controller access. The controller stayed connected. You can try again.",
            ActionConfirmationKind.Failure),
        _ => new("Could not disconnect the controller. Check its connection and try again.", ActionConfirmationKind.Failure)
    };

    internal static BannerContent DuplicateControllerNotice(int slot, bool canDisconnect,
        Action disconnect, Action options) => canDisconnect
        ? new($"The game opened physical controller {slot + 1}. Pause and disconnect here. Once the controller turns off, wait five seconds and press PS. Keep DS4Windows running.",
            ActionConfirmationKind.Status, "Disconnect controller", disconnect)
        : new($"The game still has physical controller {slot + 1} open. Check your HidHide settings before reconnecting.",
            ActionConfirmationKind.Status, "Prevent double input", options);

    private void OpenComponents()
    {
        mainTabCon.SelectedItem = settingsTab;
        settingsSearchTextBox.Clear();
        settingsComponentsNav.IsChecked = true;
        settingsScrollViewer.ScrollToTop();
    }

    private void ComponentCompleted(string message) =>
        banners.Notify(BannerTopic.Component, new(message, ActionConfirmationKind.Success,
            UiText.Get("Components"), OpenComponents));
}
