using System;

namespace DS4Windows.Switch2;

internal static class Switch2GameCubeRumble
{
    internal const int BluetoothReportLength = 42;
    internal static readonly Guid BluetoothCharacteristicUuid =
        new("3f8fb670-ab25-45bf-b540-38c72834d064");

    internal static void WriteBluetooth(byte counter, bool stop, Span<byte> destination)
    {
        // The dedicated BLE channel uses a 0x50 sequence byte for both motor
        // states and carries the on/off flag at byte 2.
        destination.Clear();
        destination[1] = (byte)(0x50 | (counter & 0x0F));
        destination[2] = stop ? (byte)0 : (byte)1;
    }

    internal static void WriteUsb(byte counter, bool stop, Span<byte> destination)
    {
        destination.Clear();
        destination[0] = 0x03;
        // USB console capture rumble-procon-gccon: 03 61 00 01 00
        // starts the motor, and 03 5b 00 00 00 is its final stop.
        destination[1] = (byte)((stop ? 0x50 : 0x60) | (counter & 0x0F));
        destination[3] = stop ? (byte)0 : (byte)1;
    }

    internal static bool IsValidUsbReport(Switch2ControllerModel model, ReadOnlySpan<byte> report) =>
        model == Switch2ControllerModel.GameCube ?
            report.Length == Switch2UsbHdRumbleCodec.ReportLength &&
            report[0] == 0x03 && report[2] == 0 &&
            ((report[1] & 0xF0, report[3]) is (0x50, 0) or (0x60, 1)) &&
            report[4..].IndexOfAnyExcept((byte)0) < 0 :
            Switch2UsbHdRumbleCodec.TryDecodeProController(report, out _, out _, out _, out _);
}
