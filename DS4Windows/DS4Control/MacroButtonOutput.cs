using System;
using System.Linq;

namespace DS4Windows;

/// <summary>
/// Serializes real mapped reports and independently timed digital edges at the
/// last step before the virtual controller writer. The base always excludes
/// the timed buttons, so dropping a claim cannot erase a physical hold.
/// </summary>
internal sealed class MacroButtonOutput
{
    private static readonly MacroButtonOutput[] slots = Enumerable.Range(0, Global.MAX_DS4_CONTROLLER_COUNT)
        .Select(_ => new MacroButtonOutput()).ToArray();

    // Bits follow the existing macro button order, starting at 261. Leave
    // triggers, axes and touch on the ordinary mapping path.
    private const int DigitalButtons = 0x1fff | (1 << 15) | (1 << 16);
    private readonly DS4StateOwnedSnapshot mapped = new();
    private readonly DS4State merged = new();
    private Action<DS4State, MacroControllerReportProgress.Publication> send;
    private Func<bool> isCurrent;
    private int mask;

    // The writer must project the borrowed state before returning. Both
    // VIIPER paths enqueue synchronously and perform I/O on their own worker.
    internal static void Submit(int device, DS4State state,
        Action<DS4State, MacroControllerReportProgress.Publication> send,
        MacroControllerReportProgress.Publication publication = default, Func<bool> isCurrent = null)
    {
        var slot = slots[device];
        lock (slot)
        {
            if (isCurrent?.Invoke() == false) return;
            if (slot.send != send) slot.mask = 0;
            slot.send = send;
            slot.isCurrent = isCurrent;
            slot.mapped.Capture(state);
            if (slot.mask != 0) slot.Merge(slot.mask);
            slot.send(slot.mask == 0 ? slot.mapped.State : slot.merged, publication);
        }
    }

    internal static bool TrySetMask(int device, int mask, out MacroControllerReportProgress progress)
    {
        progress = null;
        if ((mask & ~DigitalButtons) != 0) return false;

        var slot = slots[device];
        lock (slot)
        {
            if (slot.send == null || slot.isCurrent?.Invoke() == false) return false;

            if (slot.mask == mask || !slot.Merge(mask)) return true;

            // Each edge has its own acknowledgement. Overlapping workers
            // must never start waiting for a later worker's publication.
            progress = new MacroControllerReportProgress();
            progress.Request();
            progress.Capture();
            slot.send(slot.merged, progress.GetMappedPublication());
            return true;
        }
    }

    internal static void Reset(int device) => Retire(device, null);

    internal static void Retire(int device, Action<DS4State, MacroControllerReportProgress.Publication> expected)
    {
        var slot = slots[device];
        lock (slot)
        {
            if (expected != null && slot.send != expected) return;
            slot.send = null;
            slot.isCurrent = null;
            slot.mask = 0;
        }
    }

    // A real button which is already held hides the corresponding macro
    // transition. Remember the claim, but do not wait for a nonexistent edge.
    private bool Merge(int nextMask)
    {
        int changed = mask ^ nextMask;
        mask = nextMask;
        mapped.State.CopyTo(merged);

        void Apply(ref bool button, int index)
        {
            int bit = 1 << index;
            if (button) changed &= ~bit;
            else button = (nextMask & bit) != 0;
        }

        Apply(ref merged.Cross, 0);
        Apply(ref merged.Circle, 1);
        Apply(ref merged.Square, 2);
        Apply(ref merged.Triangle, 3);
        Apply(ref merged.Options, 4);
        Apply(ref merged.Share, 5);
        Apply(ref merged.DpadUp, 6);
        Apply(ref merged.DpadDown, 7);
        Apply(ref merged.DpadLeft, 8);
        Apply(ref merged.DpadRight, 9);
        Apply(ref merged.PS, 10);
        Apply(ref merged.L1, 11);
        Apply(ref merged.R1, 12);
        Apply(ref merged.L3, 15);
        Apply(ref merged.R3, 16);
        return changed != 0;
    }
}
