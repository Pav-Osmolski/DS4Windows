using System;
using System.Globalization;
using Microsoft.Win32;

namespace DS4Windows.Installation;

// Shared by the app, setup health probe and uninstaller. The elevated setup
// transaction owns the single registry value in the 64-bit machine view.
internal readonly record struct ManagedViiperPorts(int Usb, int Api)
{
    internal const int DefaultUsb = 3241;
    internal const int DefaultApi = 3242;
    internal const string DefaultServerArguments =
        "server --usb.retained-import-authority-id=4923336367393615921";
    internal const string RegistryValue = "ViiperLoopbackPorts";
    private static readonly ManagedViiperPorts Default = new(DefaultUsb, DefaultApi);

    internal string UsbAddressArgument => FormattableString.Invariant($"--usb.addr=127.0.0.1:{Usb}");
    internal string ApiAddressArgument => FormattableString.Invariant($"--api.addr=127.0.0.1:{Api}");
    internal string ServerArguments => this == Default ? DefaultServerArguments :
        $"{DefaultServerArguments} {UsbAddressArgument} {ApiAddressArgument}";

    internal static ManagedViiperPorts Read()
    {
        try
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = machine.OpenSubKey(@"SOFTWARE\DS4Windows");
            return Parse(key?.GetValue(RegistryValue, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string);
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException)
        {
            return Default;
        }
    }

    internal static ManagedViiperPorts Parse(string value)
    {
        if (value == null || value.Length is < 9 or > 11) return Default;
        int separator = value.IndexOf(':');
        if (separator < 0 ||
            !int.TryParse(value.AsSpan(0, separator), NumberStyles.None, CultureInfo.InvariantCulture, out int usb) ||
            !int.TryParse(value.AsSpan(separator + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int api) ||
            usb is < 1024 or > 65535 || api is < 1024 or > 65535 || usb == api)
            return Default;
        return new(usb, api);
    }
}
