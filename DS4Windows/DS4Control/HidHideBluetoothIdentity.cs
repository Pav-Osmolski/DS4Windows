using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DS4Windows;

// The cache is only a hint. Re-derive the collection, parent, Bluetooth address,
// product and container from PnP and verify pairing before every early claim.
internal sealed record HidHideBluetoothIdentity(string HidId, string ParentId, Guid ContainerId)
{
    private const string Service = @"{00001124-0000-1000-8000-00805F9B34FB}_VID&0002054C_PID&";
    private static readonly Regex Parent = new(
        @"\ABTHENUM\\" + Regex.Escape(Service) +
        @"(0CE6|0DF2|05C4|09CC)\\[A-F0-9&]+&([A-F0-9]{12})_C[0-9A-F]{8}\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    internal bool TryKey(out string address, out ControllerSupportFamily family)
    {
        address = null;
        family = ControllerSupportFamily.None;
        if (ContainerId == Guid.Empty || ContainerId == HidHideDeviceIdentity.SystemContainerId ||
            HidId is not { Length: > 0 and < 200 } || ParentId is not { Length: > 0 and < 200 })
            return false;
        var match = Parent.Match(ParentId);
        if (!match.Success) return false;
        string pid = match.Groups[1].Value;
        string prefix = @"HID\" + Service + pid + @"\";
        if (!HidId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || HidId.Length <= prefix.Length ||
            HidId.Skip(prefix.Length).Any(c => !char.IsAsciiHexDigit(c) && c != '&')) return false;
        address = match.Groups[2].Value.ToUpperInvariant();
        family = pid.ToUpperInvariant() is "0CE6" or "0DF2" ?
            ControllerSupportFamily.DualSense : ControllerSupportFamily.DualShock4;
        return address is not ("000000000000" or "FFFFFFFFFFFF");
    }

    internal static HidHideBluetoothIdentity Resolve(string hidId, IHidHideDeviceNodeTree tree,
        Func<string, bool> gamepad)
    {
        if (hidId == null || !hidId.StartsWith(@"HID\" + Service, StringComparison.OrdinalIgnoreCase) ||
            !tree.TryGetNode(hidId, out var hid) || hid.ClassGuid != HidHideDeviceIdentity.HidClassGuid)
            return null;
        var pair = new HidHideBluetoothIdentity(hidId, hid.ParentInstanceId, hid.ContainerId);
        if (!pair.TryKey(out _, out _) || !tree.TryGetNode(pair.ParentId, out var parent) ||
            parent.ClassGuid != HidHideDeviceIdentity.HidClassGuid ||
            parent.ContainerId != hid.ContainerId || !gamepad(hidId)) return null;
        // Disconnected nodes can have no live children. If there are live
        // children only the exact, single gamepad collection is acceptable.
        return tree.GetChildren(pair.ParentId).All(child =>
            string.Equals(hidId, child, StringComparison.OrdinalIgnoreCase)) ? pair : null;
    }

    internal static HidHideBluetoothIdentity Resolve(string hidId) =>
        Resolve(hidId, ConfigurationManagerHidHideDeviceNodeTree.Instance, id =>
            Global.GetStringArrayDeviceProperty(id, NativeMethods.DEVPKEY_Device_HardwareIds)?
                .Contains("HID_DEVICE_UP:0001_U:0005", StringComparer.OrdinalIgnoreCase) == true);

    internal bool Matches(HidHideBluetoothIdentity candidate) =>
        candidate != null && candidate.ContainerId == ContainerId &&
        string.Equals(ParentId, candidate.ParentId, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(HidId, candidate.HidId, StringComparison.OrdinalIgnoreCase);

    // A phantom HID path may already be protected when Windows assigns a
    // different live child. Don't skip validation merely because we own it.
    internal bool NeedsCheck(Func<string, bool> uncovered, Func<string, IReadOnlyList<string>> children) =>
        uncovered(HidId) || (children(ParentId) is [var child] &&
            !string.Equals(HidId, child, StringComparison.OrdinalIgnoreCase) && uncovered(child));

    // A new HID child index is acceptable only under the same exact paired
    // service node. Never infer an identity from a matching product alone.
    internal HidHideBluetoothIdentity Validate(IReadOnlySet<string> paired, Func<ControllerSupportFamily, bool> enabled,
        Func<string, HidHideBluetoothIdentity> resolve, Func<string, IReadOnlyList<string>> children)
    {
        if (!TryKey(out string address, out var family) || !paired.Contains(address) || !enabled(family))
            return null;
        var current = resolve(HidId);
        if (current != null) return Matches(current) ? current : null;
        var candidates = children(ParentId);
        if (candidates.Count != 1) return null;
        var replacement = resolve(candidates[0]);
        return replacement != null && replacement.TryKey(out _, out _) &&
            replacement.ContainerId == ContainerId &&
            string.Equals(ParentId, replacement.ParentId, StringComparison.OrdinalIgnoreCase)
            ? replacement : null;
    }
}

internal static class HidHideBluetoothCache
{
    internal const string FileName = "HidHideBluetooth.json";
    internal const int Limit = 16;

    internal static HidHideBluetoothIdentity[] Read(string path)
    {
        if (!File.Exists(path)) return [];
        using var file = File.OpenRead(path);
        if (file.Length is 0 or > 32768) return [];
        var rows = JsonSerializer.Deserialize<HidHideBluetoothIdentity[]>(file);
        return rows is { Length: <= Limit } ?
            rows.Where(x => x != null && x.TryKey(out _, out _)).Distinct().ToArray() : [];
    }

    internal static void Remember(string path, HidHideBluetoothIdentity[] previous, HidHideBluetoothIdentity pair)
    {
        if (!pair.TryKey(out _, out _) || previous.Any(pair.Matches)) return;
        var next = previous.Where(x => x.ContainerId != pair.ContainerId).Prepend(pair).Take(Limit);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                JsonSerializer.Serialize(file, next.ToArray());
            File.Move(temporary, path, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}

// Classic Bluetooth's remembered, authenticated devices only. The OS lookup
// runs without an inquiry, without opening controller handles and without BLE.
internal static class PairedBluetoothControllers
{
    internal static HashSet<string> Read()
    {
        HashSet<string> result = new(StringComparer.OrdinalIgnoreCase);
        Search search = new() { Size = Marshal.SizeOf<Search>(), Authenticated = 1 };
        Device device = new() { Size = Marshal.SizeOf<Device>() };
        IntPtr find = BluetoothFindFirstDevice(ref search, ref device);
        if (find == IntPtr.Zero) return result;
        try
        {
            do
            {
                if (device.Authenticated != 0 && device.Remembered != 0)
                    result.Add(device.Address.ToString("X12"));
            } while (BluetoothFindNextDevice(find, ref device));
        }
        finally { BluetoothFindDeviceClose(find); }
        return result;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Search
    {
        internal int Size, Authenticated, Remembered, Unknown, Connected, IssueInquiry;
        internal byte Timeout;
        internal IntPtr Radio;
    }

    [StructLayout(LayoutKind.Sequential, Size = 16)]
    private struct SystemTime { }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Device
    {
        internal int Size;
        internal ulong Address;
        internal int DeviceClass, Connected, Remembered, Authenticated;
        internal SystemTime LastSeen, LastUsed;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)] internal string Name;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("bthprops.cpl", ExactSpelling = true)]
    private static extern IntPtr BluetoothFindFirstDevice(ref Search search, ref Device device);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("bthprops.cpl", ExactSpelling = true)]
    private static extern bool BluetoothFindNextDevice(IntPtr find, ref Device device);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("bthprops.cpl", ExactSpelling = true)]
    private static extern bool BluetoothFindDeviceClose(IntPtr find);
}
