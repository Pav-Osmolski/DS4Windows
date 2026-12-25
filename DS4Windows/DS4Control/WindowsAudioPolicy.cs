using System;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;

namespace DS4Windows;

// Undocumented Windows 10/11 Core Audio compatibility interface shared by
// endpoint naming, playback protection and user-initiated endpoint repair.
internal static class WindowsAudioPolicy
{
    internal static void Rename(string endpointId, string name)
    {
        // Windows' audio-policy client supports the same endpoint-label edit
        // as Sound settings for standard users. IMMDevice's writable store
        // alone requires elevation. Isolate this Windows compatibility API:
        // errors are reported by the worker without affecting audio.
        // DeviceDesc is the editable label. FriendlyName (property 14) is
        // synthesized by Windows with the adapter suffix and is protected.
        object client = new PolicyConfigClient();
        IntPtr text = Marshal.StringToCoTaskMemUni(name);
        try
        {
            var key = PropertyKeys.PKEY_Device_DeviceDesc;
            var value = new StringVariant { Type = 31, Text = text }; // VT_LPWSTR
            Marshal.ThrowExceptionForHR(((IPolicyConfig)client).SetPropertyValue(
                endpointId, false, ref key, ref value));
        }
        finally
        {
            Marshal.FreeCoTaskMem(text);
            if (Marshal.IsComObject(client)) Marshal.ReleaseComObject(client);
        }
    }

    internal static void EnableEndpoint(string id) =>
        Apply(policy => policy.SetEndpointVisibility(id, true));

    internal static void RestoreDefault(string id, Role role) =>
        Apply(policy => policy.SetDefaultEndpoint(id, role));

    private static void Apply(Func<IPolicyConfig, int> action)
    {
        object client = new PolicyConfigClient();
        try { Marshal.ThrowExceptionForHR(action((IPolicyConfig)client)); }
        finally { if (Marshal.IsComObject(client)) Marshal.ReleaseComObject(client); }
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct StringVariant
    {
        [FieldOffset(0)] internal ushort Type;
        [FieldOffset(8)] internal IntPtr Text;
    }

    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    private class PolicyConfigClient { }

    // Windows 10/11 IPolicyConfig ABI (with the FX-store selector), as
    // used by SoundSwitch. Do not use the older three-argument ABI.
    // Preserve COM method order, including unused slots.
    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"),
        InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        void Unused1();
        void Unused2();
        void Unused3();
        void Unused4();
        void Unused5();
        void Unused6();
        void Unused7();
        void Unused8();
        void Unused9();
        [PreserveSig] int SetPropertyValue(
            [MarshalAs(UnmanagedType.LPWStr)] string endpointId,
            [MarshalAs(UnmanagedType.Bool)] bool fxStore, ref PropertyKey key, ref StringVariant value);
        [PreserveSig] int SetDefaultEndpoint(
            [MarshalAs(UnmanagedType.LPWStr)] string endpointId, Role role);
        [PreserveSig] int SetEndpointVisibility(
            [MarshalAs(UnmanagedType.LPWStr)] string endpointId, [MarshalAs(UnmanagedType.Bool)] bool visible);
    }
}
