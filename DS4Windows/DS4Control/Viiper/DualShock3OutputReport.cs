using System;
using System.Buffers.Binary;

namespace DS4Windows;

internal static class DualShock3OutputReport
{
    internal const int Size = 49;

    internal static readonly DS4Controls[] PressureControls =
    [
        DS4Controls.DpadUp, DS4Controls.DpadRight, DS4Controls.DpadDown, DS4Controls.DpadLeft,
        DS4Controls.L2, DS4Controls.R2, DS4Controls.L1, DS4Controls.R1,
        DS4Controls.Triangle, DS4Controls.Circle, DS4Controls.Cross, DS4Controls.Square,
    ];

    internal static byte[] Build(DS4State state, int device, DualShock3PressureEvaluator evaluator = null)
    {
        var report = new byte[Size];
        report[0] = 1;
        report[2] = (byte)((state.Share ? 1 : 0) | (state.L3 ? 2 : 0) |
            (state.R3 ? 4 : 0) | (state.Options ? 8 : 0));
        report[4] = state.PS ? (byte)1 : (byte)0;
        report[6] = state.LX;
        report[7] = state.LY;
        report[8] = state.RX;
        report[9] = state.RY;

        if (evaluator != null && device >= 0)
        {
            evaluator.Begin(Global.store.ds3PressureSettings[device].OutputRules,
                Global.ReadProfileSwitchRevision(device), state.DS3PressureSource);
        }

        for (int i = 0; i < PressureControls.Length; i++)
        {
            DS4Controls control = PressureControls[i];
            byte pressure = ReadPressure(state, control);
            if (evaluator != null && pressure != 0)
                pressure = evaluator.Resolve(control, pressure);
            report[14 + i] = pressure;
            if (pressure != 0 && i < 4)
                report[2] |= (byte)(1 << (i + 4));
            else if (pressure != 0)
                report[3] |= (byte)(1 << (i - 4));
        }

        report[29] = 2; // USB cable
        report[30] = device < 0 ? (byte)5 : (byte)Math.Clamp((state.Battery + 19) / 20, 1, 5);
        report[31] = 0x10;
        WriteSensor(report.AsSpan(41), 512);
        WriteSensor(report.AsSpan(43), 512);
        WriteSensor(report.AsSpan(45), 625);
        WriteSensor(report.AsSpan(47), 512);
        return report;
    }

    private static void WriteSensor(Span<byte> destination, int value) =>
        BinaryPrimitives.WriteUInt16BigEndian(destination, (ushort)value);

    internal static byte ReadPressure(DS4State state, DS4Controls control)
    {
        if (control == DS4Controls.L2) return state.L2;
        if (control == DS4Controls.R2) return state.R2;
        if (!DualShock3PressureSource.Pressed(state, control)) return 0;
        var pressures = state.DS3MappedPressure.IsAvailable ? state.DS3MappedPressure : state.DS3Pressure;
        return pressures.TryGetValue(control, out byte pressure) ? pressure : byte.MaxValue;
    }
}
