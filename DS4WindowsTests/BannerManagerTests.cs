using System.Windows;
using System.Windows.Controls;
using DS4Windows;
using DS4WinWPF.DS4Forms;

namespace DS4WindowsTests;

[TestClass]
[DoNotParallelize]
public sealed class BannerManagerTests
{
    private static void Click(ActionConfirmationBanner view, string name) =>
        ((Button)view.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private static string Text(ActionConfirmationBanner view) => ((TextBlock)view.FindName("messageText")).Text;

    [TestMethod]
    public void FaultPreemptsAdvisoryAndActionsCannotDismissTheirReplacement()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var view = new ActionConfirmationBanner();
            var queue = new BannerManager(view);
            int clicks = 0;
            var key = new BannerKey(BannerTopic.Output, 4);
            var incident = new object();
            queue.Set(new(BannerTopic.Capacity), 1, new("Xbox", ActionConfirmationKind.Status, "Slots", () => clicks++));
            queue.Refresh(true);
            Assert.AreEqual("Xbox", Text(view));
            queue.Set(key, incident, new("Fault", ActionConfirmationKind.Failure, "Components",
                () => queue.Notify(BannerTopic.Component, new("Ready", ActionConfirmationKind.Success))));
            queue.Refresh(true);
            Assert.AreEqual("Fault", Text(view));
            Click(view, "actionButton");
            Assert.AreEqual("Ready", Text(view));
            Assert.AreEqual(Visibility.Visible, view.Visibility);
            view.CloseRequested();
            Assert.AreEqual("Xbox", Text(view));
            Click(view, "actionButton");
            Assert.AreEqual(1, clicks);
            Assert.AreEqual(Visibility.Collapsed, view.Visibility);
            queue.Set(key, incident, new("Duplicate", ActionConfirmationKind.Failure));
            queue.Refresh(true);
            Assert.AreEqual(Visibility.Collapsed, view.Visibility);
            queue.Set(key, new object(), new("Reconnected", ActionConfirmationKind.Failure));
            queue.Refresh(true);
            Assert.AreEqual("Reconnected", Text(view));
            queue.Clear(key);
            queue.Refresh(true);
            Assert.AreEqual(Visibility.Collapsed, view.Visibility);
        });
    }

    [TestMethod]
    public void PlaybackDisconnectWaitsForAClickAndAllowsRetryAfterAFailedCheck()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            long now = 0;
            int clicks = 0;
            var view = new ActionConfirmationBanner();
            var queue = new BannerManager(view, () => now);
            var key = new BannerKey(BannerTopic.Playback, 0);
            var incident = new object();
            var notice = MainWindow.DuplicateControllerNotice(0, true, () => clicks++, () => Assert.Fail());
            queue.Set(key, incident, notice, 500);
            now = 500;
            queue.Refresh(true);
            now += 120_000;
            queue.Refresh(true);
            Assert.AreEqual(Visibility.Visible, view.Visibility);
            Assert.AreEqual("Disconnect controller", ((Button)view.FindName("actionButton")).Content);
            Assert.AreEqual(0, clicks);
            Click(view, "actionButton");
            Assert.AreEqual(1, clicks);
            Assert.AreEqual(Visibility.Collapsed, view.Visibility);

            queue.Notify(BannerTopic.Confirmation, new("Check failed", ActionConfirmationKind.Failure));
            queue.Retry(key, incident);
            Assert.AreEqual("Check failed", Text(view));
            view.CloseRequested();
            Assert.AreEqual(Visibility.Visible, view.Visibility);
            Assert.AreEqual(notice.Message, Text(view));
            Assert.AreEqual(1, clicks);
            Click(view, "actionButton");
            Assert.AreEqual(2, clicks);
            queue.Refresh(false);
            queue.Retry(key, incident);
            Assert.AreEqual(Visibility.Collapsed, view.Visibility);
            queue.Refresh(true);
            Assert.AreEqual(Visibility.Visible, view.Visibility);
            Click(view, "dismissButton");
            queue.Set(key, incident, notice);
            queue.Refresh(true);
            Assert.AreEqual(Visibility.Collapsed, view.Visibility);
            Assert.AreEqual(2, clicks);
        });
    }

    [TestMethod]
    public void LateDisconnectRetryCannotReplaceOrReopenANewerPlaybackNotice()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var view = new ActionConfirmationBanner();
            var queue = new BannerManager(view);
            var key = new BannerKey(BannerTopic.Playback, 0);
            var previous = new object();
            var current = new object();
            queue.Set(key, previous, MainWindow.DuplicateControllerNotice(0, true, () => { }, () => Assert.Fail()));
            queue.Refresh(true);
            Click(view, "actionButton");
            queue.Set(key, current, new("Playback interrupted", ActionConfirmationKind.Status,
                "Recovery options", () => Assert.Fail()));
            queue.Refresh(true);
            queue.Retry(key, previous);
            Assert.IsTrue(queue.Matches(key, current));
            Assert.AreEqual("Playback interrupted", Text(view));
            Click(view, "dismissButton");
            queue.Retry(key, previous);
            queue.Refresh(true);
            Assert.AreEqual(Visibility.Collapsed, view.Visibility);
        });
    }

    [TestMethod]
    public void ShortFaultsDisappearAndDelayedNoticesRespectEditorNavigation()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            long now = 0;
            var view = new ActionConfirmationBanner();
            var queue = new BannerManager(view, () => now);
            var key = new BannerKey(BannerTopic.Hiding, 1);
            var fault = new BannerContent("Hiding", ActionConfirmationKind.Failure, "Settings", () => { });
            queue.Set(key, "first", fault, 2500);
            now = 2400;
            queue.Refresh(true);
            Assert.AreEqual(Visibility.Collapsed, view.Visibility);
            queue.Clear(key);
            now = 3000;
            queue.Refresh(true);
            Assert.AreEqual(Visibility.Collapsed, view.Visibility);
            queue.Set(key, "second", fault, 2500);
            now = 5500;
            queue.Refresh(false);
            Assert.AreEqual(Visibility.Collapsed, view.Visibility);
            queue.Refresh(true);
            Assert.AreEqual("Hiding", Text(view));
            queue.Notify(BannerTopic.Component, new("Old result", ActionConfirmationKind.Success));
            now += 6000;
            queue.Refresh(true);
            Assert.AreEqual("Hiding", Text(view));
            Click(view, "dismissButton");
            Assert.AreEqual(Visibility.Collapsed, view.Visibility);
            queue.Clear(key);
            queue.Set(key, "second", fault);
            queue.Refresh(true);
            Assert.AreEqual(Visibility.Visible, view.Visibility);
            Click(view, "dismissButton");
        });
    }

    [TestMethod]
    public void StaleCalibrationAndResolvedFailuresNeverReappear()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var view = new ActionConfirmationBanner();
            var queue = new BannerManager(view);
            queue.Notify(BannerTopic.Calibration, new("Hold still", ActionConfirmationKind.Status));
            queue.Set(new(BannerTopic.Recovery), 1, new("Recover", ActionConfirmationKind.Failure, "Review", () => { }));
            queue.Set(new(BannerTopic.AutoProfile, 7), "Bad", new("Bad", ActionConfirmationKind.Failure));
            queue.Refresh(true);
            Assert.AreEqual("Recover", Text(view));
            queue.Clear(new(BannerTopic.Calibration));
            queue.Clear(new(BannerTopic.AutoProfile, 7));
            queue.Notify(BannerTopic.Confirmation, new("Finished", ActionConfirmationKind.Success));
            Assert.AreEqual("Recover", Text(view));
            Click(view, "dismissButton");
            Assert.AreEqual("Finished", Text(view));
            view.CloseRequested();
            Assert.AreEqual(Visibility.Collapsed, view.Visibility);
        });
    }

    [TestMethod]
    public void VerifiedComponentResultTimesOutAndReturnsToPendingAdvisory()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var view = new ActionConfirmationBanner();
            var queue = new BannerManager(view);
            queue.Notify(BannerTopic.Capacity, new("Xbox", ActionConfirmationKind.Status, "Slots", () => { }));
            queue.Notify(BannerTopic.Component, new("Verified", ActionConfirmationKind.Success, "Components", () => { }));
            Assert.AreEqual("Verified", Text(view));
            DisclosureAnimationTests.Pump(5350);
            Assert.AreEqual("Xbox", Text(view));
            Click(view, "dismissButton");
            Assert.AreEqual(Visibility.Collapsed, view.Visibility);
        });
    }

    [TestMethod]
    public void OnlyRequiredFailedOutputsOrLiveUnhiddenPadsNeedAttention()
    {
        static bool Warn(bool failed = false, bool hiding = false, bool connected = true,
            bool required = true, bool alive = true, bool selected = true, bool cleanup = false) =>
            ControlService.NeedsOutputWarning(new ControllerRuntimeSignals(true, true, alive,
                required, connected, true, default, default, default, default, "Test",
                failed, cleanup, selected), hiding);

        Assert.IsTrue(Warn(failed: true, connected: false));
        Assert.IsTrue(Warn(hiding: true));
        Assert.IsFalse(Warn(connected: false));
        Assert.IsFalse(Warn(hiding: true, connected: false));
        Assert.IsFalse(Warn(failed: true, required: false));
        Assert.IsFalse(Warn(failed: true, alive: false));
        Assert.IsFalse(Warn(failed: true, selected: false));
        Assert.IsFalse(Warn(failed: true, cleanup: true));
    }
}
