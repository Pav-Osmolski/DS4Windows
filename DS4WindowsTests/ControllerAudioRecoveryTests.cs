using DS4Windows;
using DS4WinWPF.DS4Forms;
using NAudio.CoreAudioApi;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Controls;
using static DS4Windows.AudioDeviceRole;
using static DS4Windows.ControllerAudioDiagnostics;

namespace DS4WindowsTests;

[TestClass, DoNotParallelize]
public class ControllerAudioRecoveryTests
{
    private static AudioRoute Route(int slot = 0) => new(slot, null, 42, null, 3, slot + 1,
        new AudioRequirement(UsbPlayback, true));

    [TestMethod]
    public void DisabledRequiresExactLiveMatchAndNoFormatProbe()
    {
        var device = new Candidate("a", "USB", DeviceState.Disabled, null);
        var disabled = Evaluate(Route(), [device, device with { State = DeviceState.NotPresent }]);
        Assert.IsTrue(disabled.CanEnable);
        Assert.AreEqual("a", disabled.Id);
        Assert.AreEqual(AudioDeviceProblem.Missing, Evaluate(Route(), []).Problem);
        Assert.AreEqual(AudioDeviceProblem.Disconnected,
            Evaluate(Route(), [device with { State = DeviceState.Unplugged }]).Problem);
        Assert.IsFalse(Evaluate(Route(), [device with { State = DeviceState.Disabled | DeviceState.NotPresent }]).CanEnable);
        var active = new Candidate("b", "USB", DeviceState.Active);
        Assert.AreEqual(AudioDeviceProblem.Ambiguous, Evaluate(Route(), [device, active]).Problem);
        Assert.IsNull(Evaluate(Route(), [active]));
        Assert.AreEqual(AudioDeviceProblem.Format, Evaluate(Route(), [active with { Compatible = false }]).Problem);
        Assert.AreEqual(AudioDeviceProblem.Unavailable, Evaluate(Route(), [active with { Compatible = null }]).Problem);
        Assert.IsNull(Evaluate(Route() with { Requirement = new(UsbPlayback) }, [active with { Compatible = false }]));
    }

    [TestMethod]
    public void ExplicitSpeakerSourceMustMatchTheOwnedDevice()
    {
        var requirement = AudioRequirement.ForRoutes(false, false, true, false, false, false, false,
            OutContType.ViiperDS4, true, true, null, "chosen").Single();
        var route = Route() with { Requirement = requirement };
        var disabled = new Candidate("other", "Controller", DeviceState.Disabled);
        Assert.IsNull(Evaluate(route, [disabled]));
        Assert.IsTrue(Evaluate(route, [disabled with { Id = "chosen" }]).CanEnable);
    }

    [TestMethod]
    public void UsbDualSenseHapticsRequirePhysicalAudioAcrossEveryPersona()
    {
        foreach (var persona in Enum.GetValues<OutContType>())
        foreach (bool usb in new[] { true, false })
        foreach (bool sidecar in new[] { true, false })
        {
            var routes = AudioRequirement.ForRoutes(usb, true, false, false, false, true, false,
                persona, sidecar, true, "chosen").ToArray();
            Assert.AreEqual(usb, routes.Any(r => r.Role == UsbPlayback && r.FourChannels && r.SelectedId == "chosen"));
            Assert.AreEqual(!sidecar && persona is OutContType.ViiperDualSense or OutContType.ViiperDualSenseEdge,
                routes.Any(r => r.Role == VirtualPlayback && r.FourChannels));
            Assert.IsFalse(routes.Any(r => r.Flow == DataFlow.Capture));
        }
    }

    [TestMethod]
    public void OnlyActiveRoutesNeedControllerAudio()
    {
        foreach (var type in new[] { OutContType.ViiperDS4, OutContType.ViiperDualSense, OutContType.ViiperDualSenseEdge })
        {
            foreach (bool usb in new[] { true, false })
            {
                var mic = AudioRequirement.ForRoutes(usb, false, false, false, true, false, false, type, true, true, null);
                Assert.AreEqual(usb ? 2 : 1, mic.Count());
                Assert.IsTrue(mic.All(r => r.Flow == DataFlow.Capture));
                Assert.AreEqual(usb, mic.Any(r => r.Role == UsbMicrophone));
            }
            Assert.AreEqual(0, AudioRequirement.ForRoutes(false, false, true, false, false, false,
                false, type, true, true, null).Count(), "Bluetooth system audio goes directly to the controller.");
            Assert.AreEqual(VirtualPlayback, AudioRequirement.ForRoutes(false, false, true, true,
                false, false, false, type, true, true, null).Single().Role);
            Assert.AreEqual(VirtualPlayback, AudioRequirement.ForRoutes(false, false, false, false,
                false, true, true, type, true, true, null).Single().Role);
        }
        Assert.AreEqual(0, AudioRequirement.ForRoutes(false, false, false, false, false, true, false,
            OutContType.ViiperSwitch2Pro, false, true, null).Count());
        Assert.AreEqual(UsbPlayback, AudioRequirement.ForRoutes(true, true, true, false, false, false,
            false, OutContType.None, false, true, null).Single().Role);
    }

    [TestMethod]
    public void RepairCannotCrossSlotsReconnectionsOrProfileChanges()
    {
        for (int slot = 0; slot < ControlService.MAX_DS4_CONTROLLER_COUNT; slot++)
        {
            var route = Route(slot);
            var issue = new AudioFinding(route, AudioDeviceProblem.Disabled, "owned", "Speaker");
            Assert.IsTrue(AudioEndpointRepair.CanWrite(issue, issue, true));
            Assert.IsFalse(AudioEndpointRepair.CanWrite(issue, issue, false));
            Assert.IsFalse(AudioEndpointRepair.CanWrite(issue, null, true));
            Assert.IsFalse(AudioEndpointRepair.CanWrite(issue, issue with { Id = "other" }, true));
            foreach (var changed in new[] { route with { Port = 99 }, route with { Slot = slot + 1 },
                route with { Revision = 43 }, route with { Generation = 4 }, route with { Requirement = new(UsbMicrophone) } })
                Assert.IsFalse(AudioEndpointRepair.CanWrite(issue, issue with { Route = changed }, true));
            Assert.IsFalse(ControlService.Recovered([issue], [issue with { Problem = AudioDeviceProblem.Format }]));
            Assert.IsTrue(ControlService.Recovered([issue], []));
            Assert.IsFalse(ControlService.Recovered([], []));
        }
    }

    [TestMethod]
    public void RestoreOnlyWhenWindowsPromotedTheNewlyEnabledDevice()
    {
        Assert.IsTrue(AudioEndpointRepair.ShouldRestore("headphones", "controller", "controller"));
        Assert.IsFalse(AudioEndpointRepair.ShouldRestore(null, "controller", "controller"));
        Assert.IsFalse(AudioEndpointRepair.ShouldRestore("headphones", "other", "controller"));
        Assert.IsFalse(AudioEndpointRepair.ShouldRestore("headphones", "headphones", "controller"));
    }

    [TestMethod]
    public void NoticeShowsTheControllerAndOnlyOffersEnableForDisabledDevices()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            foreach (var theme in new[] { "DarkTheme", "DefaultTheme" })
            {
                var notice = new AudioDeviceNotice { Visibility = Visibility.Visible };
                var shell = AudioHapticsFilterLayoutTests.ShellMarkup(theme);
                notice.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(LocalizedSource.Markup(shell)));
                var items = (ItemsControl)notice.FindName("notices");
                foreach (var problem in Enum.GetValues<AudioDeviceProblem>())
                {
                    var row = new AudioNoticeRow(new AudioFinding(Route(7), problem, "id", "Test speakers"));
                    items.ItemsSource = new[] { row };
                    ThemeConsistencyValidation.Layout(notice, 410, 320);
                    StringAssert.Contains(row.Title, "8");
                    StringAssert.Contains(row.Title, "Test speakers");
                    var buttons = ThemeConsistencyValidation.Visuals(notice).OfType<Button>()
                        .Where(b => b.Visibility == Visibility.Visible).ToArray();
                    Assert.AreEqual(problem == AudioDeviceProblem.Disabled ? 2 : 1, buttons.Length);
                    Assert.IsTrue(buttons.All(b => b.ActualWidth > 0 && b.ActualWidth <= 380));
                }
            }
        });
    }
}
