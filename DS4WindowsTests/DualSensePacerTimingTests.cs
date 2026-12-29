using System.Diagnostics;
using System.Reflection;
using DS4Windows.InputDevices;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Phase = DS4Windows.InputDevices.DualSensePacerTiming.Phase;

namespace DS4Windows.Tests;

[TestClass]
[DoNotParallelize]
public class DualSensePacerTimingTests
{
    [TestMethod]
    public void IsolatedWriterLoopBypassesTieredCompilation()
    {
        // A wall-clock assertion would also fail on a descheduled CI runner.
        // Guard the runtime policy that prevents recompilation during playback.
        var helper = typeof(DualSenseBluetoothAudioPacer).GetNestedType("HelperHost", BindingFlags.NonPublic);
        var loop = helper.GetMethod("PacerLoop", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsTrue(loop.MethodImplementationFlags.HasFlag(MethodImplAttributes.AggressiveOptimization));
    }

    [TestMethod]
    public void ParentChecksUseOneWaitHandleAndFailClosed()
    {
        using var parent = DualSenseBluetoothAudioPacer.OpenParentForWait(Environment.ProcessId);
        using var invalid = DualSenseBluetoothAudioPacer.OpenParentForWait(0);
        Assert.IsFalse(DualSenseBluetoothAudioPacer.ParentIsRunning(invalid));
        Assert.IsTrue(DualSenseBluetoothAudioPacer.ParentIsRunning(parent));
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10000; i++)
            if (!DualSenseBluetoothAudioPacer.ParentIsRunning(parent))
                Assert.Fail("A live parent was reported as exited.");
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.IsTrue(bytes < 1024, $"Parent checks allocated {bytes} bytes.");
    }

    [TestMethod]
    public void ParentExitSignalsTheSameHandle()
    {
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            Arguments = "/d /q",
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
            RedirectStandardOutput = true
        });
        using var parent = DualSenseBluetoothAudioPacer.OpenParentForWait(process.Id);
        bool running = DualSenseBluetoothAudioPacer.ParentIsRunning(parent);
        process.StandardInput.Close();
        Assert.IsTrue(process.WaitForExit(5000));
        Assert.IsTrue(running);
        Assert.IsFalse(DualSenseBluetoothAudioPacer.ParentIsRunning(parent));
    }

    [TestMethod]
    public void CommandThreadCanObserveSignalBeforePresenterConsumesIt()
    {
        Capture(rows =>
        {
            var io = new DualSenseBluetoothNativeIdleRetryTests.SyntheticNativeIo { HoldInitialSubmission = true };
            using var writer = new DualSenseBluetoothRealtimeWriter(398, 1, 1, io);
            var timing = new DualSensePacerTiming();
            timing.BeginIteration();
            var media = new byte[398];
            media[0] = 0x36;
            Assert.IsTrue(writer.TryWrite(media, out bool fault) && !fault);
            long window = HapticsTimingBridge.ActiveAt(Stopwatch.GetTimestamp());
            var pending = writer.SamplePendingMedia(window);
            try
            {
                Assert.AreEqual(0, pending.Signal);
                Assert.AreEqual(1, pending.Pending);
                Assert.IsTrue(pending.Operation > 0);
                Assert.AreEqual(-1, writer.SamplePendingMedia(window + 1).Signal);
                timing.Mark(Phase.ReservoirWait);
                Thread.Sleep(10);
                timing.ObserveCommand(writer, 1);
            }
            finally
            {
                io.ReturnCredit();
            }

            Thread.Sleep(10);
            timing.ObserveCommand(writer, 1);
            timing.Mark(Phase.ParentCheck);
            Assert.AreEqual((pending.Operation, 1, 1), writer.SamplePendingMedia(window));
            Assert.IsTrue(writer.WaitForNextWriteSlot(0, out fault) && !fault);
            Assert.AreEqual(-1, writer.SamplePendingMedia(window).Signal);
            writer.Dispose();
            Assert.AreEqual(-2, writer.SamplePendingMedia(window).Signal);
            rows.Add(csv =>
            {
                var samples = csv.Where(r => r[1] == "PacerWitness").ToArray();
                CollectionAssert.AreEqual(new[] { "0", "1" }, samples.Select(r => r[5]).ToArray());
                var submit = csv.Single(r => r[1] == "HidSubmit");
                var completion = csv.Single(r => r[1] == "HidComplete");
                Assert.IsTrue(samples.All(r => r[7] == submit[7] && r[7] == completion[7]));
                var span = csv.Single(r => r[1] == "PacerSpan" && int.Parse(r[3]) == (int)Phase.ReservoirWait);
                Assert.IsTrue(samples.All(r => r[8] == span[8]));
            });
        });
    }

    [TestMethod]
    public void DelayedSubmitIsDistinguishedFromAStallBeforeTheWrite()
    {
        Capture(checks =>
        {
            using var fixture = new DualSenseBluetoothNativeIdleRetryTests.Fixture();
            fixture.Native.DuringSubmit = () => Thread.Sleep(77);
            fixture.QueueSpeakerReports(8);
            fixture.StartIdle();
            Assert.IsTrue(SpinWait.SpinUntil(() => fixture.Native.Reports.Count >= 8, 5000));
            fixture.Stop();
            checks.Add(csv =>
            {
                var slow = csv.First(r => r[1] == "PacerSpan" && int.Parse(r[3]) == (int)Phase.Submit && int.Parse(r[4]) >= 70000);
                Assert.IsTrue(int.Parse(slow[4]) >= 70000);
                Assert.IsTrue(int.Parse(slow[6]) >= 0);
                Assert.AreEqual(8, csv.Count(r => r[1] == "HidSubmit"));
            });
        });
    }

    [TestMethod]
    public void PlannedDeadlineIsSeparateFromElapsedTimeAndDoesNotLeakAcrossCaptures()
    {
        var timing = new DualSensePacerTiming();
        timing.BeginIteration();
        timing.Mark(Phase.StateLock);
        Thread.Sleep(8);
        Capture(checks =>
        {
            timing.BeginIteration();
            long due = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 200;
            timing.Mark(Phase.MediaDeadline, due);
            Thread.Sleep(18);
            timing.Mark(Phase.Prepare);
            checks.Add(csv =>
            {
                var span = csv.Single(r => r[1] == "PacerSpan" && int.Parse(r[3]) == (int)Phase.MediaDeadline);
                Assert.IsTrue(int.Parse(span[4]) > int.Parse(span[5]));
                Assert.IsTrue(int.Parse(span[5]) <= 5000);
                Assert.IsFalse(csv.Any(r => r[1] == "PacerSpan" && int.Parse(r[3]) == (int)Phase.StateLock));
            });
        });
    }

    [TestMethod]
    public void ReportCorrelatesDelayedPresentationWithCommandSamplesAndSourceTrimming()
    {
        var trace = HapticsTimingTrace.Start();
        string path = Path.Combine(Path.GetTempPath(), $"writer-{Guid.NewGuid():N}.csv");
        try
        {
            long start = Stopwatch.GetTimestamp();
            long At(int us) => start + Stopwatch.Frequency * us / 1000000;
            long window = HapticsTimingBridge.ActiveAt(start);
            HapticsTimingBridge.Record(window, start, HapticsTimingTrace.Stage.SpeakerOutput, 1);
            HapticsTimingBridge.Record(window, At(6000), HapticsTimingTrace.Stage.PacerWitness,
                1, 1, 6000, 1, 1, start);
            trace.Record(At(9000), HapticsTimingTrace.Stage.ViiperAtomicMedia, 0);
            trace.Record(At(15000), HapticsTimingTrace.Stage.LoopbackArrival, 0, d: 589);
            trace.Record(At(35000), HapticsTimingTrace.Stage.LoopbackArrival, 0, d: 960);
            trace.Record(At(55000), HapticsTimingTrace.Stage.LoopbackArrival, 0, d: 960);
            HapticsTimingBridge.Record(window, At(76650), HapticsTimingTrace.Stage.PacerSpan,
                0, (int)Phase.CompletionProbe, 76650, -1, 0, start);
            HapticsTimingBridge.Record(window, At(76702), HapticsTimingTrace.Stage.SpeakerOutput, 2);
            trace.Record(At(78000), HapticsTimingTrace.Stage.LoopbackArrival, 0, d: 888);
            trace.Stop(At(81000));
            trace.Save(path);
            var text = trace.Analyze("stall", true, 0, default, false).Details;
            StringAssert.Contains(text, "CompletionProbe");
            StringAssert.Contains(text, "Command samples 1, including 1");
            StringAssert.Contains(text, "VIIPER supplied 1 combined");
            StringAssert.Contains(text, "discarded 2509 frames");
        }
        finally
        {
            if (HapticsTimingTrace.Active != null) trace.Save(path);
            File.Delete(path);
        }
    }

    private static void Capture(Action<List<Action<string[][]>>> run)
    {
        var checks = new List<Action<string[][]>>();
        string path = Path.Combine(Path.GetTempPath(), $"pacer-{Guid.NewGuid():N}.csv");
        var trace = HapticsTimingTrace.Start();
        try
        {
            run(checks);
            trace.Stop(Stopwatch.GetTimestamp());
            trace.Save(path);
            var rows = File.ReadLines(path).Where(s => s.Length > 0 && char.IsDigit(s[0]))
                .Select(s => s.Split(',')).ToArray();
            foreach (var check in checks) check(rows);
        }
        finally
        {
            if (HapticsTimingTrace.Active != null) trace.Save(path);
            File.Delete(path);
        }
    }
}
