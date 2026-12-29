using System.Runtime.InteropServices;
using System.Text;
using NAudio.CoreAudioApi;

// Follow the MMDevice devnode to the USB function, then the host controller.
// The two pads share a VID/PID, and users can rename both endpoints.
internal static class Routes
{
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    static extern uint CM_Locate_DevNodeW(out uint node, string id, uint flags);
    [DllImport("cfgmgr32.dll")]
    static extern uint CM_Get_Parent(out uint parent, uint node, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    static extern uint CM_Get_Device_IDW(uint node, StringBuilder id, int size, uint flags);
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    static extern uint CM_Get_DevNode_Registry_PropertyW(uint node, uint key, out uint type,
        [Out] byte[] buffer, ref uint size, uint flags);

    static bool Sony(string id) => id.StartsWith(@"USB\VID_054C&PID_0CE6", StringComparison.OrdinalIgnoreCase) ||
        id.StartsWith(@"USB\VID_054C&PID_0DF2", StringComparison.OrdinalIgnoreCase);

    static string Controller(string endpoint)
    {
        if (CM_Locate_DevNodeW(out uint node, @"SWD\MMDEVAPI\" + endpoint, 0) != 0)
            throw new InvalidOperationException("Playback device is no longer present.");
        bool pad = false;
        var id = new StringBuilder(260);
        for (int i = 0; i < 24; i++)
        {
            if (CM_Get_Device_IDW(node, id, id.Capacity, 0) != 0) break;
            string key = id.ToString();
            pad |= Sony(key);
            if (key.Equals(@"HTREE\ROOT\0", StringComparison.OrdinalIgnoreCase))
            {
                if (!pad) return null;
                break;
            }
            if (pad)
            {
                if (key.StartsWith(@"PCI\", StringComparison.OrdinalIgnoreCase)) return "physical";
                var bytes = new byte[4096];
                uint size = (uint)bytes.Length;
                // CM_DRP_HARDWAREID is a UTF-16 REG_MULTI_SZ.
                if (CM_Get_DevNode_Registry_PropertyW(node, 2, out uint type, bytes, ref size, 0) == 0 &&
                    type == 7 && Encoding.Unicode.GetString(bytes, 0, (int)size).Split('\0')
                        .Contains(@"ROOT\USBIP_WIN2\UDE", StringComparer.OrdinalIgnoreCase)) return "virtual";
            }
            if (CM_Get_Parent(out uint parent, node, 0) != 0) break;
            node = parent;
        }
        throw new InvalidOperationException("Could not confirm the playback device's USB ancestry.");
    }

    internal static bool Matches(string mode, int physical, int usbip) => mode switch
    {
        "native" => physical == 1 && usbip == 0,
        "virtual" => physical <= 1 && usbip == 1,
        "gamepad" => physical <= 1 && usbip == 0,
        _ => false
    };

    internal static Dictionary<string, string> Identify(MMDeviceEnumerator devices, string mode)
    {
        var ids = new Dictionary<string, string>();
        if (mode == "test" && !devices.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)) return ids;
        using var main = devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        ids.Add("main", main.ID);
        if (mode == "test") return ids;
        int physical = 0, usbip = 0;
        foreach (var device in devices.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
        {
            using (device)
            {
                string role = Controller(device.ID);
                if (role == null) continue;
                if (main.ID == device.ID) throw new InvalidOperationException("Select a separate main playback device.");
                if (role == "physical") physical++;
                else usbip++;
                ids[role] = device.ID;
            }
        }
        if (!Matches(mode, physical, usbip))
            throw new InvalidOperationException($"Unexpected DualSense playback routes for {mode}. Physical {physical}, USB/IP {usbip}.");
        return ids;
    }
}
