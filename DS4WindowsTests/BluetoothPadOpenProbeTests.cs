using System.Diagnostics;
using System.Runtime.InteropServices;
using DS4Windows;
using Microsoft.Win32.SafeHandles;

namespace DS4WindowsTests;

[TestClass]
public class BluetoothPadOpenProbeTests
{
    private const string BluetoothHid = @"HID\{00001124-0000-1000-8000-00805f9b34fb}_";
    private const string DualSense = BluetoothHid + @"VID&0002054C_PID&0CE6\TEST";
    private const string Edge = BluetoothHid + @"VID&0002054C_PID&0DF2\TEST";

    [TestMethod]
    public void RequiresAnExactBluetoothHidCollection()
    {
        Assert.IsTrue(BluetoothPadOpenProbe.IsBluetoothCollection(DualSense));
        Assert.IsTrue(BluetoothPadOpenProbe.IsBluetoothCollection(Edge.ToLowerInvariant()));
        foreach (var id in new[]
                 {
                     null, "", " ", "HID", @"HID\VID_054C&PID_0CE6\TEST",
                     @"BTHENUM\DEV_000000000000\TEST", BluetoothHid, BluetoothHid + @"\TEST",
                     BluetoothHid + @"VID&0002054C_PID&0CE6\", DualSense + @"\EXTRA",
                     DualSense + "\0OTHER", DualSense + new string('X', 200),
                     @"\\?\HID#{00001124-0000-1000-8000-00805f9b34fb}_VID&0002054C_PID&0CE6#TEST"
                 })
            Assert.IsFalse(BluetoothPadOpenProbe.IsBluetoothCollection(id), id);
    }

    [TestMethod]
    public void InvalidInputsAndOwnProcessAreUnknown()
    {
        foreach (int pid in new[] { -1, 0, Environment.ProcessId })
            Assert.AreEqual(BluetoothPadOpenState.Unknown, BluetoothPadOpenProbe.Observe(pid, DualSense, 123));
        Assert.AreEqual(BluetoothPadOpenState.Unknown, BluetoothPadOpenProbe.Observe(1, null, 123));
        Assert.AreEqual(BluetoothPadOpenState.Unknown, BluetoothPadOpenProbe.Observe(1, DualSense, 0));
        using var unavailable = new SafeProcessHandle(IntPtr.Zero, false);
        Assert.AreEqual(BluetoothPadOpenState.Unknown,
            BluetoothPadOpenProbe.ObserveHandles(unavailable, @"\Device\Null"));
    }

    [TestMethod]
    public void RecheckRequiresTheOriginalProcessesCreationTime()
    {
        using var client = Process.GetCurrentProcess();
        var started = client.StartTime.ToFileTimeUtc();
        Assert.IsTrue(BluetoothPadOpenProbe.SameProcess(client.SafeHandle, started));
        Assert.IsFalse(BluetoothPadOpenProbe.SameProcess(client.SafeHandle, started + 1));
        Assert.IsFalse(BluetoothPadOpenProbe.SameProcess(client.SafeHandle, 0));
        var evidence = new BluetoothPlaybackCheck.Evidence(client.Id, Edge, BluetoothPadOpenState.Open, true, true, started);
        Assert.AreEqual(BluetoothPadOpenState.Unknown, BluetoothPadOpenProbe.Recheck(evidence));
        Assert.AreEqual(BluetoothPadOpenState.Unknown, BluetoothPadOpenProbe.Recheck(null));
    }

    [TestMethod]
    public void OnlyNormalReadWriteMasksAreCandidates()
    {
        Assert.IsTrue(BluetoothPadOpenProbe.IsCandidate(0x120089));
        Assert.IsTrue(BluetoothPadOpenProbe.IsCandidate(0x120116));
        Assert.IsTrue(BluetoothPadOpenProbe.IsCandidate(0x12019f));
        Assert.IsFalse(BluetoothPadOpenProbe.IsCandidate(0x100080)); // attribute access only
        Assert.IsFalse(BluetoothPadOpenProbe.IsCandidate(0));
        Assert.IsFalse(BluetoothPadOpenProbe.IsCandidate(uint.MaxValue));
    }

    [TestMethod]
    public void WindowsPositiveControlMatchesOnlyExactDeviceAndPreservesOriginalHandle()
    {
        // No game, controller or elevation. NUL is a named Windows character
        // device and exercises the same metadata path in the test process.
        using var target = Process.GetCurrentProcess();
        using var device = CreateFileW(@"\\.\NUL", 0xC0000000, 3, 0, 3, 0, 0);
        Assert.IsFalse(device.IsInvalid);
        Assert.AreEqual(BluetoothPadOpenState.Open,
            BluetoothPadOpenProbe.ObserveHandles(target.SafeHandle, @"\device\NULL"));
        Assert.AreNotEqual(BluetoothPadOpenState.Open,
            BluetoothPadOpenProbe.ObserveHandles(target.SafeHandle, @"\Device\NullExtra"));
        Assert.AreNotEqual(BluetoothPadOpenState.Open,
            BluetoothPadOpenProbe.ObserveHandles(target.SafeHandle, @"\Device\Nul"));
        Assert.AreEqual(2u, GetFileType(device));
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, uint share,
        nint security, uint disposition, uint flags, nint template);
    [DllImport("kernel32.dll")]
    private static extern uint GetFileType(SafeFileHandle file);
}
