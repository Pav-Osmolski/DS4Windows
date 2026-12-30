using System.Diagnostics;
using DS4Windows;

namespace DS4WindowsTests;

[TestClass]
public sealed class ViiperWindowsSessionTests
{
    [TestMethod]
    public void SessionEndRetiresLocalOwnershipWithoutCommandsOrBrokerCalls()
    {
        var session = new ViiperWindowsSession();
        var calls = new List<string>();
        var device = Device(session, calls);
        session.End();
        device.Dispose();
        device.Dispose();

        Assert.IsTrue(device.IsDisposed);
        CollectionAssert.AreEqual(new[] { "unregister 23" }, calls);
    }

    [TestMethod]
    public void OrdinaryDisposalAndNextSessionStillRunFullCleanup()
    {
        var previous = new ViiperWindowsSession();
        previous.End();
        var calls = new List<string>();
        var device = Device(new ViiperWindowsSession(), calls);
        device.Dispose();
        device.Dispose();

        CollectionAssert.AreEqual(new[] { "detach 23", "unregister 23", "remove 5-4", "scan" }, calls);
    }

    [TestMethod]
    public void EndDuringDetachStillUnregistersAndSkipsLaterWork()
    {
        var session = new ViiperWindowsSession();
        var calls = new List<string>();
        var device = Device(session, calls, () =>
        {
            session.End();
            throw new IOException("USB/IP is no longer available");
        });
        device.Dispose();

        CollectionAssert.AreEqual(new[] { "detach 23", "unregister 23" }, calls);
    }

    [TestMethod]
    public void EndDuringRemovalSkipsTheLastPortScan()
    {
        var session = new ViiperWindowsSession();
        var calls = new List<string>();
        Device(session, calls, onRemove: session.End).Dispose();
        CollectionAssert.AreEqual(new[] { "detach 23", "unregister 23", "remove 5-4" }, calls);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void EndRejectsLaunchBeforeWindowsCanResolveAnExecutable(bool shell)
    {
        var session = new ViiperWindowsSession();
        session.End();
        session.End();
        // An empty filename would throw if this reached Process.Start.
        Assert.IsNull(session.StartIfRunning(new ProcessStartInfo { UseShellExecute = shell }));
    }

    [TestMethod]
    public async Task PendingWaitIsCancelledWithoutWaitingForTheChildTimeout()
    {
        var session = new ViiperWindowsSession();
        // A handle to the test process supplies a live wait without launching
        // any utility. No process is killed by the wait helper.
        using var running = Process.GetCurrentProcess();
        using var entered = new ManualResetEventSlim();
        var wait = Task.Run(() =>
        {
            entered.Set();
            return session.WaitForUsbipExit(running, 30000);
        });
        Assert.IsTrue(entered.Wait(TimeSpan.FromSeconds(5)));
        session.End();
        Assert.IsFalse(await wait.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.IsFalse(running.HasExited);
    }

    private static ViiperVirtualDeviceLifetime Device(ViiperWindowsSession session,
        List<string> calls, Action onDetach = null, Action onRemove = null) =>
        new(5, "4", 23,
            (bus, id) => { calls.Add($"remove {bus}-{id}"); onRemove?.Invoke(); },
            (port, _) => { calls.Add($"detach {port}"); onDetach?.Invoke(); },
            port => calls.Add($"unregister {port}"),
            () => calls.Add("scan"), session);
}
