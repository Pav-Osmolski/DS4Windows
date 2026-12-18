using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace DS4Windows;

// Temporary diagnostics for issue #216. Capture RGB and the LED update bit,
// never whole HID reports, controller addresses, or audio data.
internal static class BluetoothLightbarDiagnostics
{
    internal const string WriterTracePath = "DS4WINDOWS_LIGHTBAR_WRITER_TRACE";
    internal const string Prefix = "Bluetooth lightbar #216";
    internal static bool Enabled => Global.DeviceOptions.VerboseLogMessages;

    internal readonly record struct Report(byte Id, int Rgb, bool UpdateEnabled)
    {
        internal long Key => (uint)Rgb | (long)Id << 24 | (UpdateEnabled ? 1L << 32 : 0);
        public override string ToString() =>
            $"report=0x{Id:X2} rgb=#{Rgb:X6} lightbarUpdate={UpdateEnabled}";
    }

    internal static int Pack(byte red, byte green, byte blue) =>
        red << 16 | green << 8 | blue;

    internal static bool TryReadDualSense(ReadOnlySpan<byte> report, out Report result)
    {
        int stateOffset = report.IsEmpty ? -1 : report[0] switch
        {
            0x31 => 3,
            0x36 when report.Length > 13 && report[11] == 0x90 => 13,
            _ => -1,
        };
        return TryRead(report, stateOffset + 1, stateOffset + 44, 0x04,
            stateOffset >= 0, out result);
    }

    internal static bool TryReadDualShock4(ReadOnlySpan<byte> report, out Report result)
    {
        bool usbFormat = !report.IsEmpty && report[0] == 0x05;
        bool knownReport = usbFormat || !report.IsEmpty && report[0] is >= 0x11 and <= 0x19;
        return TryRead(report, usbFormat ? 1 : 3, usbFormat ? 6 : 8, 0x02,
            knownReport, out result);
    }

    private static bool TryRead(ReadOnlySpan<byte> report, int flags, int rgb,
        byte mask, bool knownReport, out Report result)
    {
        result = default;
        if (!knownReport || report.Length < rgb + 3)
            return false;

        result = new Report(report[0], Pack(report[rgb], report[rgb + 1], report[rgb + 2]),
            (report[flags] & mask) != 0);
        return true;
    }

    internal static void LogColor(DS4Device device, string stage, byte red, byte green, byte blue)
    {
        if (Enabled && device?.ConnectionType == ConnectionType.BT)
            AppLogger.LogToGui(
                $"{Prefix} {stage} slot={device.DeviceSlotNumber + 1} rgb=#{Pack(red, green, blue):X6}", false);
    }

    internal static void LogReport(DS4Device device, ref long previous,
        string stage, Report report, bool accepted)
    {
        long key = report.Key | (accepted ? 1L << 33 : 0);
        if (Interlocked.Exchange(ref previous, key) == key)
            return;
        AppLogger.LogToGui(
            $"{Prefix} {stage} slot={device.DeviceSlotNumber + 1} {report} accepted={accepted}", false);
    }

    // The Bluetooth helper has its own HID writer process. Keep a bounded
    // record in memory and flush once it has drained the native writer.
    internal sealed class WriterTrace(string path) : IDisposable
    {
        private const int Capacity = 1024;
        private readonly List<(DateTime Time, Report Report, string Result)> entries = new(Capacity);
        private (Report Report, string Result)? lastSubmission;

        internal bool RecordSubmission(ReadOnlySpan<byte> bytes, string result)
        {
            if (!TryReadDualSense(bytes, out var report) || lastSubmission == (report, result))
                return false;
            lastSubmission = (report, result);
            Record(report, result);
            return true;
        }

        internal void RecordCompletion(ReadOnlySpan<byte> bytes, string result)
        {
            if (TryReadDualSense(bytes, out var report))
                Record(report, result);
        }

        private void Record(Report report, string result)
        {
            if (entries.Count < Capacity)
                entries.Add((DateTime.UtcNow, report, result));
        }

        public void Dispose()
        {
            try
            {
                using var output = new StreamWriter(path);
                output.WriteLine($"{Prefix} physical Windows HID writes (UTC)");
                foreach (var entry in entries)
                    output.WriteLine($"{entry.Time:O} {entry.Result} {entry.Report}");
                if (entries.Count == Capacity)
                    output.WriteLine("Capture reached its 1024-entry limit.");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
