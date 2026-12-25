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
