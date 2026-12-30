using System;
using System.Diagnostics;

namespace DS4Windows;

internal sealed partial class HapticsTimingTrace
{
    // Compare the controls offered to the mapper with those written to VIIPER.
    // Changing motion samples, report counters and touch coordinates would
    // otherwise make a stationary pad look continuously active. The thresholds
    // below apply only to diagnostics, never to the profile or outgoing reports.
    private readonly record struct PadControls(uint Digital, byte LX, byte LY, byte RX, byte RY,
        byte L2, byte R2, bool Touch0, bool Touch1)
    {
        private static byte Stick(byte axis) => Math.Abs(axis - 128) <= 12 ? (byte)128 : axis;
        private static byte Trigger(byte axis) => axis < 8 ? (byte)0 : axis;

        internal PadControls WithoutDrift() => new(Digital, Stick(LX), Stick(LY), Stick(RX),
            Stick(RY), Trigger(L2), Trigger(R2), Touch0, Touch1);

        internal int Flags =>
            (Digital != 0 ? 1 : 0) |
            (LX != 128 || LY != 128 || RX != 128 || RY != 128 ? 2 : 0) |
            (L2 != 0 || R2 != 0 ? 4 : 0) |
            (Touch0 || Touch1 ? 8 : 0);
    }

    // Trigger button bits are synthesized from the analog values. Count each
    // trigger once to avoid reporting a digital press from one unit of noise.
    private const uint ButtonMask = ~(ViiperMappedInputState.L2ButtonMask | ViiperMappedInputState.R2ButtonMask);

    internal void ObservePhysicalPad(long timestamp, int slot, DS4State state, TouchpadOutMode mode) =>
        ObservePad(timestamp, slot, false, (int)mode, new PadControls(
            ViiperStatePacketBuilder.PhysicalDualSenseControls(state) & ButtonMask,
            state.LX, state.LY, state.RX, state.RY, state.L2, state.R2, state.Touch1, state.Touch2));

    internal void ObserveVirtualPad(long timestamp, int slot, in ViiperMappedInputState state) =>
        ObservePad(timestamp, slot, true, -1, new PadControls(
            (state.Buttons & ButtonMask) | state.DPad,
            state.LX, state.LY, state.RX, state.RY, state.L2, state.R2, state.Touch0.IsActive, state.Touch1.IsActive));

    private struct InputWindow
    {
        internal long First, Last;
        internal int A, B, C, D, Mode;
    }

    private struct InputLane
    {
        internal InputWindow Window;
        internal bool Known;
        internal PadControls Previous, PreviousFiltered;
    }

    private readonly InputLane[] physicalPad = new InputLane[ControlService.MAX_DS4_CONTROLLER_COUNT];
    private readonly InputLane[] virtualPad = new InputLane[ControlService.MAX_DS4_CONTROLLER_COUNT];
    private readonly InputWindow[] touchMouse = new InputWindow[ControlService.MAX_DS4_CONTROLLER_COUNT];

    private void ObservePad(long timestamp, int slot, bool written, int mode, PadControls state)
    {
        if ((uint)slot >= physicalPad.Length) return;
        PadControls filtered = state.WithoutDrift();
        lock (gate)
        {
            if (!IsInWindow(timestamp)) return;
            ref InputLane lane = ref (written ? virtualPad : physicalPad)[slot];
            ref InputWindow window = ref lane.Window;
            Advance(ref window, timestamp, slot, written ? Stage.VirtualPadWritten : Stage.PhysicalPad, mode);
            window.A++;
            if (lane.Known && state != lane.Previous) window.B++;
            if (lane.Known && filtered != lane.PreviousFiltered) window.C++;
            window.D |= filtered.Flags | (state != filtered ? 16 : 0);
            lane.Previous = state;
            lane.PreviousFiltered = filtered;
            lane.Known = true;
        }
    }

    internal void ObserveTouchMouse(long timestamp, int slot, bool absolute)
    {
        if ((uint)slot >= touchMouse.Length) return;
        lock (gate)
        {
            if (!IsInWindow(timestamp)) return;
            ref InputWindow window = ref touchMouse[slot];
            Advance(ref window, timestamp, slot, Stage.TouchMouse, 0);
            if (absolute) window.B++;
            else window.A++;
        }
    }

    private long InputBucket(long timestamp) => (timestamp - startedAt) * 50 / Stopwatch.Frequency;

    // These windows have a common QPC origin. Keep the first and last observed
    // times rather than filling gaps where no report was actually written.
    private void Advance(ref InputWindow window, long timestamp, int slot, Stage stage, int mode)
    {
        if ((window.A | window.B) != 0 &&
            (InputBucket(window.First) != InputBucket(timestamp) || mode != window.Mode))
            Flush(ref window, slot, stage);
        if ((window.A | window.B) == 0)
        {
            window.First = timestamp;
            window.Mode = mode;
        }
        window.Last = timestamp;
    }

    private void Flush(ref InputWindow window, int slot, Stage stage)
    {
        if ((window.A | window.B) == 0) return;
        Append(new Row(window.First, stage, slot + 1, window.A, window.B, window.C, window.D,
            window.Mode, window.Last));
        window = default;
    }

    private void FlushInputWindows()
    {
        for (int slot = 0; slot < physicalPad.Length; slot++)
        {
            Flush(ref physicalPad[slot].Window, slot, Stage.PhysicalPad);
            Flush(ref virtualPad[slot].Window, slot, Stage.VirtualPadWritten);
            Flush(ref touchMouse[slot], slot, Stage.TouchMouse);
        }
    }
}
