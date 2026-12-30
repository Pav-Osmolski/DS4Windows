using DS4Windows;
using DS4WinWPF.DS4Forms;

namespace DS4WindowsTests;

[TestClass]
public class BluetoothPlaybackCheckTests
{
    [TestMethod]
    public void WithoutAnInterruptionOnlyKnownOrCapturedExternalClientsAreEligible()
    {
        int pid = Environment.ProcessId + 1;
        Assert.IsFalse(BluetoothPlaybackCheck.Eligible(0, true, true));
        Assert.IsFalse(BluetoothPlaybackCheck.Eligible(Environment.ProcessId, true, true));
        Assert.IsFalse(BluetoothPlaybackCheck.Eligible(pid, false, false));
        Assert.IsTrue(BluetoothPlaybackCheck.Eligible(pid, true, false));
        Assert.IsTrue(BluetoothPlaybackCheck.Eligible(pid, false, true));
    }

    [TestMethod]
    public void ConfirmedInterruptionRetriesAnUnknownClientOnceAfterAnIneligibleBurst()
    {
        int pid = Environment.ProcessId + 1;
        const long start = 123, now = 10_000_000;
        using var check = new BluetoothPlaybackCheck(null, 0, 1);
        Assert.IsTrue(check.TryBeginCheck(pid, now, null, pid, _ => true, out var burst));
        Assert.IsFalse(BluetoothPlaybackCheck.Eligible(pid, false, false, burst, start, now));

        // A confirmation arrives inside the request throttle. Neither the
        // earlier check nor a recent Active event authorises a handle query.
        check.ConfirmInterruption(pid, start, now + 100_000);
        check.Observe(new(11 * System.Diagnostics.Stopwatch.Frequency, 1, pid, PlaybackSessions.Kind.Active));
        Assert.IsFalse(check.TryBeginCheck(pid, now + 900_000, null, pid, _ => true, out _));
        Assert.IsFalse(check.TryBeginCheck(pid, now + 1_000_000, null, pid, _ => false, out _));
        Assert.IsTrue(check.TryBeginCheck(pid, now + 1_100_000, null, 0, id => id == pid, out var confirmed));
        Assert.IsTrue(BluetoothPlaybackCheck.Eligible(pid, false, false, confirmed, start, now + 1_100_000));
        Assert.IsFalse(BluetoothPlaybackCheck.Eligible(pid, false, false, confirmed, start + 1, now + 1_100_000));
        Assert.IsFalse(BluetoothPlaybackCheck.Eligible(pid + 1, false, false, confirmed, start, now + 1_100_000));
        Assert.IsFalse(BluetoothPlaybackCheck.Eligible(pid, false, false, confirmed, start, now));
        Assert.IsFalse(BluetoothPlaybackCheck.Eligible(pid, false, false, confirmed, start, now + 1_600_000));
        Assert.IsFalse(check.TryBeginCheck(pid, now + 2_200_000, null, pid, _ => true, out _));
        Assert.IsNull(check.Duplicate);
    }

    [TestMethod]
    public void InterruptionCannotCrossEndpointsOrSurviveChangesInOwnership()
    {
        int pid = Environment.ProcessId + 1;
        const long start = 123, now = 10_000_000;
        foreach (var kind in new[] { PlaybackSessions.Kind.Disconnected, PlaybackSessions.Kind.Expired,
                     PlaybackSessions.Kind.Exclusive, PlaybackSessions.Kind.Removed, PlaybackSessions.Kind.Error,
                     PlaybackSessions.Kind.Active })
        {
            using var check = new BluetoothPlaybackCheck(null, 0, 1);
            using var other = new BluetoothPlaybackCheck(null, 1, 2);
            check.ConfirmInterruption(pid, start, now);
            Assert.IsTrue(other.TryBeginCheck(pid, now, null, 0, _ => true, out var unrelated));
            Assert.IsFalse(BluetoothPlaybackCheck.Eligible(pid, false, false, unrelated, start, now));
            check.Observe(new(10 * System.Diagnostics.Stopwatch.Frequency, 1,
                kind == PlaybackSessions.Kind.Active ? pid + 1 : pid, kind));
            Assert.IsTrue(check.TryBeginCheck(pid, now + 100_000, null, 0, _ => true, out var cancelled));
            Assert.IsFalse(BluetoothPlaybackCheck.Eligible(pid, false, false, cancelled, start, now + 100_000),
                kind.ToString());
        }
    }

    [TestMethod]
    public void ConfirmedInterruptionIsConsumedOnceEvenWithinItsFreshnessWindow()
    {
        int pid = Environment.ProcessId + 1;
        const long now = 10_000_000;
        using var check = new BluetoothPlaybackCheck(null, 0, 1);
        check.ConfirmInterruption(pid, 123, now);
        Assert.IsTrue(check.TryBeginCheck(pid, now, null, 0, _ => true, out var active));
        Assert.IsTrue(BluetoothPlaybackCheck.Eligible(pid, false, false, active, 123, now));
        Assert.IsFalse(check.TryBeginCheck(pid, now + 1_100_000, null, 0, _ => true, out _));
    }

    [TestMethod]
    public void PausingKeepsTheSameIncidentUntilTheClientOrEndpointChanges()
    {
        using var check = new BluetoothPlaybackCheck(null, 0, 1);
        var seen = new BluetoothPlaybackCheck.Evidence(4, "pad", BluetoothPadOpenState.Open, true, true, 123);
        check.UpdateObservation(seen with { State = BluetoothPadOpenState.Unknown });
        Assert.IsNull(check.Duplicate);
        check.UpdateObservation(seen);
        check.Observe(new(120 * System.Diagnostics.Stopwatch.Frequency, 1, 4, PlaybackSessions.Kind.Inactive));
        check.UpdateObservation(seen with { });
        check.UpdateObservation(seen with { State = BluetoothPadOpenState.Unknown });
        Assert.AreSame(seen, check.Duplicate);
        check.UpdateObservation(seen with { State = BluetoothPadOpenState.NotObserved });
        Assert.IsNull(check.Duplicate);
        foreach (var kind in new[] { PlaybackSessions.Kind.Removed, PlaybackSessions.Kind.Error, PlaybackSessions.Kind.Exclusive })
        {
            check.UpdateObservation(seen);
            check.Observe(new(0, 1, 4, kind));
            Assert.IsNull(check.Duplicate);
        }
        check.UpdateObservation(seen);
        check.Dispose();
        Assert.IsNull(check.Duplicate);
    }

    [TestMethod]
    public void DisconnectRequiresSameClientReadyDeviceAndRetainedHidingAtBothChecks()
    {
        var seen = new BluetoothPlaybackCheck.Evidence(4, "pad", BluetoothPadOpenState.Open, false, true, 123);
        Assert.IsTrue(BluetoothPlaybackCheck.CanDisconnect(seen, seen, true, true));
        Assert.IsFalse(BluetoothPlaybackCheck.CanDisconnect(seen, seen with { }, true, true));
        Assert.IsFalse(BluetoothPlaybackCheck.CanDisconnect(seen, seen with { HidId = "other" }, true, true));
        Assert.IsFalse(BluetoothPlaybackCheck.CanDisconnect(seen, seen with { ProcessStart = 456 }, true, true));
        Assert.IsFalse(BluetoothPlaybackCheck.CanDisconnect(null, seen, true, true));
        Assert.IsFalse(BluetoothPlaybackCheck.CanDisconnect(seen, seen with { Pid = 5 }, true, true));
        Assert.IsFalse(BluetoothPlaybackCheck.CanDisconnect(seen, seen, false, true));
        Assert.IsFalse(BluetoothPlaybackCheck.CanDisconnect(seen, seen, true, false));
        Assert.IsFalse(BluetoothPlaybackCheck.CanDisconnect(seen with { Retained = false }, seen, true, true));
        Assert.IsFalse(BluetoothPlaybackCheck.CanDisconnect(seen with { State = BluetoothPadOpenState.Unknown }, seen, true, true));
    }

    [TestMethod]
    public async Task ReconnectRechecksOffThreadAndQueuesOnlyOnePhysicalDisconnect()
    {
        int probes = 0, disconnects = 0;
        var result = await ControlService.VerifyAndDisconnectAsync(() => true, () =>
        {
            Assert.IsTrue(Thread.CurrentThread.IsThreadPoolThread);
            probes++;
            return BluetoothPadOpenState.Open;
        }, action => { action(); action(); }, () => { disconnects++; return true; });
        Assert.AreEqual(1, probes);
        Assert.AreEqual(1, disconnects);
        Assert.AreEqual(PlaybackReconnectResult.Accepted, result);
        StringAssert.Contains(MainWindow.ReconnectConfirmation(result).Message, "five seconds");
    }

    [TestMethod]
    public async Task UnconfirmedOrChangedAccessCannotDisconnect()
    {
        int enqueued = 0, disconnects = 0;
        bool Disconnect() { disconnects++; return true; }
        void Queue(Action action) { enqueued++; action(); }
        foreach (var state in new[] { BluetoothPadOpenState.Unknown, BluetoothPadOpenState.NotObserved })
        {
            var result = await ControlService.VerifyAndDisconnectAsync(() => true, () => state, Queue, Disconnect);
            Assert.AreEqual(state == BluetoothPadOpenState.Unknown
                ? PlaybackReconnectResult.Unverified : PlaybackReconnectResult.NotObserved, result);
            StringAssert.Contains(MainWindow.ReconnectConfirmation(result).Message, "stayed connected");
        }
        Assert.AreEqual(PlaybackReconnectResult.Unverified,
            await ControlService.VerifyAndDisconnectAsync(() => true, () => throw new UnauthorizedAccessException(), Queue, Disconnect));
        Assert.AreEqual(0, enqueued);

        // Slot, monitor, lifetime and hiding eligibility must still match at
        // admission, after probing and on the physical device queue.
        for (int failAt = 1; failAt <= 3; failAt++)
        {
            int checks = 0;
            var result = await ControlService.VerifyAndDisconnectAsync(() => ++checks != failAt,
                () => BluetoothPadOpenState.Open, Queue, Disconnect);
            Assert.AreEqual(PlaybackReconnectResult.Changed, result);
            Assert.AreEqual(failAt, checks);
        }
        Assert.AreEqual(1, enqueued);
        Assert.AreEqual(0, disconnects);
    }

    [TestMethod]
    public async Task LateDeviceQueueCallbackCannotDisconnectAfterTimeout()
    {
        int disconnects = 0;
        Action queued = null;
        var result = await ControlService.VerifyAndDisconnectAsync(() => true,
            () => BluetoothPadOpenState.Open, action => queued = action, () => { disconnects++; return true; });
        Assert.AreEqual(PlaybackReconnectResult.Unverified, result);
        Assert.IsNotNull(queued);
        queued();
        Assert.AreEqual(0, disconnects);
    }

    [TestMethod]
    public async Task FailedPhysicalRequestDoesNotReportSuccess()
    {
        var result = await ControlService.VerifyAndDisconnectAsync(() => true, () => BluetoothPadOpenState.Open,
            action => action(), () => false);
        Assert.AreEqual(PlaybackReconnectResult.Failed, result);
        Assert.AreEqual(ActionConfirmationKind.Failure, MainWindow.ReconnectConfirmation(result).Kind);
    }

    [TestMethod]
    public void BannerNeverActsWithoutAClickAndProvidesSafeFallback()
    {
        int disconnects = 0, options = 0;
        var action = MainWindow.DuplicateControllerNotice(1, true, () => disconnects++, () => options++);
        var help = MainWindow.DuplicateControllerNotice(0, false, () => disconnects++, () => options++);
        Assert.AreEqual(0, disconnects);
        Assert.AreEqual(0, options);
        StringAssert.Contains(action.Message, "controller 2");
        StringAssert.Contains(action.Message, "five seconds");
        StringAssert.Contains(action.Message, "press PS");
        Assert.AreEqual("Disconnect controller", action.Label);
        help.Action();
        Assert.AreEqual(0, disconnects);
        Assert.AreEqual(1, options);
        action.Action();
        Assert.AreEqual(1, disconnects);
    }
}
