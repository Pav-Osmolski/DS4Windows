using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DS4Windows.Tests;

[TestClass]
public sealed class HapticsInputWindowTests
{
    private static long At(int milliseconds) => Stopwatch.Frequency + Stopwatch.Frequency * milliseconds / 1000;

    private static string[] Read(HapticsTimingTrace trace)
    {
        using var text = new StringWriter();
        trace.Write(text);
        return text.ToString().Split(Environment.NewLine).Where(s => s.Length > 0 && char.IsDigit(s[0])).ToArray();
    }

    [TestMethod]
    public void RepeatedNeutralSamplesCanReachTheWriterWithoutAnyControlChanges()
    {
        var trace = new HapticsTimingTrace(At(0), capacity: 2);
        var queue = new ViiperInputScheduler();
        for (int i = 0; i < 40; i++)
        {
            Assert.IsTrue(queue.Publish(ViiperMappedInputState.Neutral, At(i)).Accepted);
            Assert.IsTrue(queue.TryClaim(out var claim));
            Assert.IsFalse(claim.IsTransition);
            trace.ObserveVirtualPad(At(i), 0, claim.State);
            queue.CompleteSuccess(claim, At(i));
        }
        trace.Stop(At(40));
        var rows = Read(trace);
        Assert.AreEqual(2, rows.Length);
        StringAssert.StartsWith(rows[0], "0.000,VirtualPadWritten,1,20,0,0,0,-1,19.000,");
        StringAssert.StartsWith(rows[1], "20.000,VirtualPadWritten,1,20,0,0,0,-1,39.000,");
    }

    [TestMethod]
    public void DriftIsVisibleSeparatelyFromStickAndTriggerActivity()
    {
        var trace = new HapticsTimingTrace(At(0), capacity: 4);
        var state = ViiperMappedInputState.Neutral;
        trace.ObserveVirtualPad(At(1), 0, state);
        state.LX = 116;
        state.RY = 140;
        state.L2 = 7;
        state.Buttons |= ViiperMappedInputState.L2ButtonMask;
        trace.ObserveVirtualPad(At(2), 0, state);
        state.GyroX = 500;
        state.AccelY = -200;
        trace.ObserveVirtualPad(At(3), 0, state);
        state.LX = 115;
        state.RY = 128;
        state.L2 = 8;
        trace.ObserveVirtualPad(At(24), 0, state);
        trace.ObserveVirtualPad(At(25), 0, state);
        trace.Stop(At(26));
        var rows = Read(trace);
        Assert.AreEqual(2, rows.Length);
        StringAssert.Contains(rows[0], ",VirtualPadWritten,1,3,1,0,16,-1,");
        StringAssert.Contains(rows[1], ",VirtualPadWritten,1,2,1,1,6,-1,");
    }

    [TestMethod]
    public void TouchModeAndMouseDispatchAreIndependentOfVirtualContacts()
    {
        var trace = new HapticsTimingTrace(At(0), capacity: 8);
        var state = new DS4State { OutputTouchButton = true };
        trace.ObservePhysicalPad(At(1), 1, state, TouchpadOutMode.Mouse);
        state.Touch1 = true;
        trace.ObservePhysicalPad(At(2), 1, state, TouchpadOutMode.Mouse);
        trace.ObserveTouchMouse(At(3), 1, absolute: false);
        trace.ObserveTouchMouse(At(4), 1, absolute: false);
        trace.ObservePhysicalPad(At(5), 1, state, TouchpadOutMode.Passthru);
        var output = ViiperMappedInputState.Neutral;
        output.Touch0.IsActive = true;
        trace.ObserveVirtualPad(At(6), 1, output);
        output.Touch0.X = 1732;
        output.Touch0.Y = 916;
        trace.ObserveVirtualPad(At(7), 1, output);
        state.TouchButton = true;
        trace.ObservePhysicalPad(At(8), 1, state, TouchpadOutMode.Passthru);
        trace.ObserveTouchMouse(At(22), 0, absolute: true);
        trace.Stop(At(25));
        var rows = Read(trace);
        Assert.AreEqual(5, rows.Length);
        StringAssert.StartsWith(rows[0], "1.000,PhysicalPad,2,2,1,1,8,1,2.000,");
        StringAssert.StartsWith(rows[1], "3.000,TouchMouse,2,2,0,0,0,0,4.000,");
        StringAssert.StartsWith(rows[2], "5.000,PhysicalPad,2,2,1,1,9,5,8.000,");
        StringAssert.StartsWith(rows[3], "6.000,VirtualPadWritten,2,2,0,0,8,-1,7.000,");
        StringAssert.StartsWith(rows[4], "22.000,TouchMouse,1,0,1,0,0,0,22.000,");
    }

    [TestMethod]
    public void ExpiryInvalidSlotsAndLateCallbacksDoNotAddRows()
    {
        var trace = new HapticsTimingTrace(At(0), capacity: 1);
        trace.ObserveTouchMouse(At(-1), 0, false);
        trace.ObserveTouchMouse(At(1), -1, false);
        trace.ObserveVirtualPad(At(2), ControlService.MAX_DS4_CONTROLLER_COUNT, ViiperMappedInputState.Neutral);
        trace.ObserveTouchMouse(At(59999), 0, false);
        trace.ObserveTouchMouse(At(60000), 0, false);
        trace.Stop(At(61000));
        trace.ObserveTouchMouse(At(59999), 0, false);
        trace.Stop(At(62000));
        StringAssert.StartsWith(Read(trace).Single(), "59999.000,TouchMouse,1,1,0,0,0,0,59999.000,");
    }
}
