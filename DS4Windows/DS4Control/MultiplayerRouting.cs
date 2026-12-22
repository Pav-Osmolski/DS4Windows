using System;
using DS4WinWPF.DS4Control;
using System.Threading;

namespace DS4Windows;

// Capture once per service run. Profile loads and hotplug use the same policy,
// even if the user edits the next run's preferences while playing.
internal sealed record MultiplayerRouting(bool Enabled = false,
    OutContType First = OutContType.None, OutContType Second = OutContType.None)
{
    internal static OutContType Parse(string value) =>
        Enum.TryParse(value, true, out OutContType type) &&
        string.Equals(type.ToString(), value.Trim(), StringComparison.OrdinalIgnoreCase) &&
        ViiperOutDevice.IsViiperType(type.Normalize())
            ? type.Normalize() : OutContType.None;

    internal OutContType Override(int slot, bool disabled)
    {
        if (!Enabled || disabled || (uint)slot >= Global.MAX_DS4_CONTROLLER_COUNT)
            return OutContType.None;
        var type = (slot < 4 ? First : Second).Normalize();
        return ViiperOutDevice.IsViiperType(type) ? type : OutContType.None;
    }

    internal OutContType Resolve(int slot, OutContType profile, bool disabled)
    {
        var type = Override(slot, disabled);
        return type == OutContType.None || profile == OutContType.None ? profile.Normalize() : type;
    }
}

internal sealed class XInputCapacityWarning
{
    private int exceeded;

    internal bool Exceeded => Volatile.Read(ref exceeded) != 0;

    internal static bool IsXbox(OutContType type) =>
        type.Normalize() is OutContType.ViiperX360 or OutContType.ViiperXboxOne;

    internal bool Update(int count) =>
        Interlocked.Exchange(ref exceeded, count > 4 ? 1 : 0) == 0 && count > 4;
}

public partial class ControlService
{
    private volatile MultiplayerRouting routing;
    private readonly XInputCapacityWarning xboxCapacity = new();

    internal bool XboxCapacityExceeded => xboxCapacity.Exceeded;

    internal bool HasMultiplayerOverride(int slot) =>
        routing?.Override(slot, Global.getDInputOnly(slot)) is > OutContType.None;

    internal OutContType ResolveOutput(int slot, OutContType profile) =>
        routing?.Resolve(slot, profile, Global.getDInputOnly(slot)) ?? profile.Normalize();

    private void CheckXboxCapacity(OutputSlotManager sender, int slot, OutSlotDevice changed)
    {
        // Count published virtual slots, including permanent ones. Joined
        // Joy-Cons can share an output, and input order can contain holes.
        int count = 0;
        foreach (var output in sender.OutputSlots)
            if (output?.OutputDevice != null && XInputCapacityWarning.IsXbox(output.CurrentType))
                count++;

        if (xboxCapacity.Update(count))
        {
            var warning = DS4WinWPF.Translations.Strings.ResourceManager.GetString("XboxSlotWarning");
            LogDebug(warning, true);
            AppLogger.LogToTray(warning, true, true);
        }
    }
}
