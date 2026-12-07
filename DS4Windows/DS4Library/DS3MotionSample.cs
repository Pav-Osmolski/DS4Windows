using System;
using System.Buffers.Binary;

namespace DS4Windows;

// Keep the four native DS3 sensor values in report order. The SXS input
// presents these in host order, while the virtual USB report uses big endian.
internal readonly record struct DS3MotionSample(ushort X, ushort Y, ushort Z, ushort Yaw)
{
    internal const int ReportOffset = 41;
    internal static readonly DS3MotionSample Neutral = new(512, 512, 625, 512);

    internal static DS3MotionSample? ReadSxs(ReadOnlySpan<byte> report)
    {
        var sample = new DS3MotionSample(
            BinaryPrimitives.ReadUInt16LittleEndian(report),
            BinaryPrimitives.ReadUInt16LittleEndian(report[2..]),
            BinaryPrimitives.ReadUInt16LittleEndian(report[4..]),
            BinaryPrimitives.ReadUInt16LittleEndian(report[6..]));
        return sample.X <= 1023 && sample.Y <= 1023 && sample.Z <= 1023 &&
            sample.Yaw <= 1023 ? sample : null;
    }

    internal void WriteUsb(Span<byte> report)
    {
        BinaryPrimitives.WriteUInt16BigEndian(report, X);
        BinaryPrimitives.WriteUInt16BigEndian(report[2..], Y);
        BinaryPrimitives.WriteUInt16BigEndian(report[4..], Z);
        BinaryPrimitives.WriteUInt16BigEndian(report[6..], Yaw);
    }
}
