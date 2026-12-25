using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using DS4Windows;

namespace DS4WinWPF.DS4Forms;

public partial class MainWindow
{
    private readonly Queue<(ControllerSupportFamily Family, string Name)> pendingControllerSupport = new();
    private ControllerSupportFamily displayedControllerSupport;
    private bool controllerSupportNoticesClosed;

    private void ControllerSupport_Detected(ControllerSupportFamily family, string name, bool automaticallyEnabled)
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (controllerSupportNoticesClosed)
                return;
            if (automaticallyEnabled)
            {
                if (Global.DeviceOptions.IsSupportEnabled(family))
                    SaveControllerSupportChoice();
                if (family == ControllerSupportFamily.GameCube)
                    App.rootHub.RefreshGameCubeBluetoothSupport();
                if (displayedControllerSupport == family)
                    ClearControllerSupportNotice();
                return;
            }

            if (displayedControllerSupport == family || pendingControllerSupport.Any(item => item.Family == family))
                return;
            if (!App.rootHub.running && App.rootHub.ControllerDiscovery?.Phase is not
                    (ControllerDiscoveryPhase.Searching or ControllerDiscoveryPhase.Initialising))
                return;
            pendingControllerSupport.Enqueue((family, name));
            ShowNextControllerSupportNotice();
        });
    }

    private void ShowNextControllerSupportNotice()
    {
        if (controllerSupportNoticesClosed || !App.rootHub.running ||
            displayedControllerSupport != ControllerSupportFamily.None)
            return;

        while (pendingControllerSupport.TryDequeue(out var candidate))
        {
            if (Global.DeviceOptions.IsSupportEnabled(candidate.Family))
                continue;
            displayedControllerSupport = candidate.Family;
            banners.Notify(BannerTopic.Support, new(
                UiText.Format("{0} detected. Enable support in Device Options to use it with DS4Windows.", candidate.Name),
                ActionConfirmationKind.Status, UiText.Get("Enable support"),
                () => EnableDetectedControllerSupport(candidate.Family)));
            return;
        }
    }

    private void ControllerSupportBanner_Dismissed(BannerKey key)
    {
        if (key.Topic == BannerTopic.Support) ClearControllerSupportNotice();
    }

    private void ClearControllerSupportNotice()
    {
        banners.Clear(new(BannerTopic.Support));
        displayedControllerSupport = ControllerSupportFamily.None;
        ShowNextControllerSupportNotice();
    }

    private void EnableDetectedControllerSupport(ControllerSupportFamily family)
    {
        Global.DeviceOptions.SetManualSupport(family, enabled: true);
        SaveControllerSupportChoice();
        RefreshControllerSupportDetection();
    }

    private void AutomaticallyEnableControllerSupport_Click(object sender, RoutedEventArgs e)
    {
        var checkBox = (CheckBox)sender;
        var options = Global.DeviceOptions;
        bool previous = options.AutomaticallyEnableControllerSupport;
        options.AutomaticallyEnableControllerSupport = checkBox.IsChecked == true;
        if (!SaveControllerSupportChoice())
        {
            options.AutomaticallyEnableControllerSupport = previous;
            checkBox.GetBindingExpression(CheckBox.IsCheckedProperty)?.UpdateTarget();
            return;
        }
        automaticallyEnableControllerSupportCk.GetBindingExpression(CheckBox.IsCheckedProperty)?.UpdateTarget();
        if (options.AutomaticallyEnableControllerSupport)
            RefreshControllerSupportDetection();
    }

    private bool SaveControllerSupportChoice()
    {
        if (Global.Save())
            return true;
        ShowActionMessage(UiText.Get("Controller support settings could not be saved."), ActionConfirmationKind.Failure);
        return false;
    }

    private void RefreshControllerSupportDetection()
    {
        if (!App.rootHub.running)
            return;
        App.rootHub.RefreshGameCubeBluetoothSupport();
        QueueHotplugScan(queueBehindActiveScan: true);
        RefreshSwitch2AssociationCandidates();
    }
}
