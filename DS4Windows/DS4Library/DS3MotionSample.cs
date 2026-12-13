using System;
using System.Buffers.Binary;

namespace DS4Windows;

internal enum DS3MotionInputFormat
{
    Unknown,
    DsHidMiniLegacy,
    DsHidMiniCalibrated,
}

// SXS input carries sensor values in host order. Some drivers have already
// converted their signs for Windows consumers of the SXS interface.
internal readonly record struct DS3MotionSample(ushort X, ushort Y, ushort Z, ushort Yaw,
    DS3MotionInputFormat InputFormat = DS3MotionInputFormat.Unknown)
{
    internal const int ReportOffset = 41;
    private const int SensorMaximum = 1023;
    private const int SensorCenter = 512;
    private static readonly Version DsHidMiniCalibrationVersion = new(3, 15, 0);
    internal static readonly DS3MotionSample Neutral = new(512, 512, 625, 512);

    internal static DS3MotionInputFormat GetInputFormat(string provider, string driverVersion)
    {
        if (!string.Equals(provider, "Nefarius Software Solutions e.U.", StringComparison.OrdinalIgnoreCase) ||
            !Version.TryParse(driverVersion, out Version version))
            return DS3MotionInputFormat.Unknown;

        return version >= DsHidMiniCalibrationVersion
            ? DS3MotionInputFormat.DsHidMiniCalibrated
            : DS3MotionInputFormat.DsHidMiniLegacy;
    }

    internal static DS3MotionSample? ReadSxs(ReadOnlySpan<byte> report,
        DS3MotionInputFormat inputFormat = DS3MotionInputFormat.Unknown)
    {
        var sample = new DS3MotionSample(
            BinaryPrimitives.ReadUInt16LittleEndian(report),
            BinaryPrimitives.ReadUInt16LittleEndian(report[2..]),
            BinaryPrimitives.ReadUInt16LittleEndian(report[4..]),
            BinaryPrimitives.ReadUInt16LittleEndian(report[6..]), inputFormat);
        return sample.X <= SensorMaximum && sample.Y <= SensorMaximum && sample.Z <= SensorMaximum &&
            sample.Yaw <= SensorMaximum ? sample : null;
    }

    internal void WriteUsb(Span<byte> report)
    {
        // Emit the USB signs that a DS3 receiver expects. DsHidMini mirrors X
        // even in its legacy SXS path; 3.15 also introduced calibrated yaw.
        ushort usbX = InputFormat == DS3MotionInputFormat.Unknown ? X : (ushort)(SensorMaximum - X);
        ushort usbYaw = InputFormat == DS3MotionInputFormat.DsHidMiniCalibrated
            ? (ushort)Math.Min(SensorMaximum, 2 * SensorCenter - Yaw)
            : Yaw;
        BinaryPrimitives.WriteUInt16BigEndian(report, usbX);
        BinaryPrimitives.WriteUInt16BigEndian(report[2..], Y);
        BinaryPrimitives.WriteUInt16BigEndian(report[4..], Z);
        BinaryPrimitives.WriteUInt16BigEndian(report[6..], usbYaw);
    }
}
