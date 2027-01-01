using DS4Windows;

namespace DS4WindowsTests;

[TestClass]
[DoNotParallelize]
public class MacroPlaybackSlotTests
{
    private const int Device = 6;
    private static SpecialAction Action(string options) =>
        new("Private name", "L1", "Macro", "263/750/263", extras: options);

    [TestMethod]
    public async Task IgnoreIsPerActionAndSlotAndRearmsOnlyAcceptedRepeats()
    {
        var slot = new MacroPlaybackSlot();
        var otherSlot = new MacroPlaybackSlot();
        var action = Action("IgnoreWhileRunning");
        using var release = new ManualResetEventSlim();
        int accepted = 0, rearmed = 0;
        Task Queue(MacroPlaybackSlot target, SpecialAction macro, bool block = false) =>
            target.Schedule(macro, _ =>
            {
                if (block) Assert.IsTrue(release.Wait(TimeSpan.FromSeconds(5)));
                Interlocked.Increment(ref accepted);
            }, () => Interlocked.Increment(ref rearmed), Device, false);

        var first = Queue(slot, action, true);
        try
        {
            await Queue(slot, action);
            await Queue(slot, Action("IgnoreWhileRunning"));
            await Queue(otherSlot, action);
            Assert.AreEqual(2, accepted);
            Assert.AreEqual(2, rearmed);
        }
        finally { release.Set(); }
        await first;
        await Queue(slot, action);
        Assert.AreEqual(4, accepted);
        Assert.AreEqual(4, rearmed);
    }

    [TestMethod]
    public async Task SynchronizedActionsOnOneTriggerUseOneQueueAndRetireQueuedWork()
    {
        var slot = new MacroPlaybackSlot();
        List<int> order = [];
        Task Queue(int index) => slot.Schedule(Action("Sync"),
            _ => order.Add(index), null, Device, false);
        await Task.WhenAll(Enumerable.Range(0, 12).Select(Queue));
        CollectionAssert.AreEqual(Enumerable.Range(0, 12).ToArray(), order);

        using var release = new ManualResetEventSlim();
        using var started = new ManualResetEventSlim();
        bool repeated = false;
        var running = slot.Schedule(Action("Sync"), _ =>
        {
            started.Set();
            Assert.IsTrue(release.Wait(TimeSpan.FromSeconds(5)));
        }, () => repeated = true, Device, false);
        Assert.IsTrue(started.Wait(TimeSpan.FromSeconds(5)));
        var queued = Queue(99);
        lock (slot.Gate) slot.Retire(Device);
        await Queue(12);
        release.Set();
        await Task.WhenAll(running, queued);
        Assert.IsFalse(repeated);
        CollectionAssert.AreEqual(Enumerable.Range(0, 13).ToArray(), order);
    }

    [TestMethod]
    public async Task FailedActionDoesNotStayBusy()
    {
        var slot = new MacroPlaybackSlot();
        var action = Action("IgnoreWhileRunning");
        bool next = false;
        try
        {
            await slot.Schedule(action, _ => throw new InvalidOperationException(), null, Device, false);
            Assert.Fail();
        }
        catch (InvalidOperationException) { }
        await slot.Schedule(action, _ => next = true, null, Device, false);
        Assert.IsTrue(next);
    }

    [TestMethod]
    public void BothPathsReleaseOnlyTheLastOwner()
    {
        var slot = new MacroPlaybackSlot();
        bool[] mapped = new bool[26];
        var progress = new MacroControllerReportProgress();
        int first = 0, second = 0;
        List<bool> reports = [];
        try
        {
            MacroButtonOutput.Submit(Device, new DS4State(), (state, ack) =>
            {
                reports.Add(state.Square);
                ack.Complete();
            });
            foreach (bool timed in new[] { false, true })
            {
                slot.Button(Device, 2, true, timed, ref first, mapped, progress);
                slot.Button(Device, 2, true, timed, ref second, mapped, progress);
                slot.Button(Device, 2, false, timed, ref first, mapped, progress);
                Assert.IsTrue(timed ? reports.Last() : mapped[2]);
                slot.Button(Device, 2, false, timed, ref second, mapped, progress);
                Assert.IsFalse(timed ? reports.Last() : mapped[2]);
                Assert.AreEqual(0, first | second);
            }
            CollectionAssert.AreEqual(new[] { false, true, false }, reports);
        }
        finally { slot.Retire(Device); }
    }

    [TestMethod]
    public void MissingOutputFallsBackAndRetainedHoldTransfersToNextOwner()
    {
        var slot = new MacroPlaybackSlot();
        var progress = new MacroControllerReportProgress();
        bool[] mapped = new bool[26];
        int first = 0, second = 0;
        try
        {
            Assert.AreSame(progress, slot.Button(Device, 2, true, true, ref first, mapped, progress));
            slot.Retain(2);
            MacroButtonOutput.Submit(Device, new DS4State(), (_, ack) => ack.Complete());
            Assert.AreSame(progress, slot.Button(Device, 2, true, true, ref second, mapped, progress));
            Assert.IsTrue(mapped[2]);
            slot.Button(Device, 2, false, true, ref second, mapped, progress);
            Assert.IsFalse(mapped[2]);
        }
        finally { slot.Retire(Device); }
    }

    [TestMethod]
    public async Task RealPlaybackUsesLogPageSettingAndReleasesAnUnpairedButtonWithoutInputReports()
    {
        var action = new SpecialAction("Private name", "L1", "Macro", "263/310", extras: "IndependentTiming");
        bool saved = Global.VerboseStartupLogging;
        var messages = new List<string>();
        var states = new List<bool>();
        void Observe(object sender, DebugEventArgs e)
        {
            if (e.Data.StartsWith("Macro timing")) messages.Add(e.Data);
        }
        Task Play() => Mapping.PlayMacro(Device, new bool[26], "", action.macro, null,
            DS4Controls.None, action.keyType, action);

        Mapping.RetireMacros(Device);
        AppLogger.GuiLog += Observe;
        try
        {
            MacroButtonOutput.Submit(Device, new DS4State(), (state, ack) =>
            {
                states.Add(state.Square);
                ack.Complete();
            });
            Global.VerboseStartupLogging = false;
            await Play();
            Assert.AreEqual(0, messages.Count);
            Global.VerboseStartupLogging = true;
            await Play();
            Assert.AreEqual(1, messages.Count);
            StringAssert.Contains(messages[0], "independentSteps=2 mappedSteps=0");
            StringAssert.Contains(messages[0], "requestedWaitMs=10 ");
            CollectionAssert.AreEqual(new[] { false, true, false, true, false }, states);
        }
        finally
        {
            Global.VerboseStartupLogging = saved;
            AppLogger.GuiLog -= Observe;
            Mapping.RetireMacros(Device);
        }
    }

    [TestMethod]
    public async Task LogsAreOptInAndContainOnlyTimingAndCounts()
    {
        var slot = new MacroPlaybackSlot();
        var action = Action("IndependentTiming");
        var lines = new List<string>();
        void Observe(object sender, DebugEventArgs e) => lines.Add(e.Data);
        AppLogger.GuiLog += Observe;
        try
        {
            await slot.Schedule(action, _ => { }, null, Device, false);
            Assert.AreEqual(0, lines.Count);
            await slot.Schedule(action, sample => sample.RequestedMs = 450, null, Device, true);
            Assert.AreEqual(1, lines.Count);
            StringAssert.Contains(lines[0], "requestedWaitMs=450");
            StringAssert.Contains(lines[0], "elapsedMs=");
            Assert.IsFalse(lines[0].Contains(action.name) || lines[0].Contains(action.details));
        }
        finally { AppLogger.GuiLog -= Observe; }
    }
}
