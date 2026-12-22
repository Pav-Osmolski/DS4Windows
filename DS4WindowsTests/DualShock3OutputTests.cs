using System.Buffers.Binary;
using System.Xml;
using DS4Windows;

namespace DS4WindowsTests;

[TestClass]
public sealed class DualShock3OutputTests
{
    [TestMethod]
    public void ReportsKeepPressureAndButtonBitsInSync()
    {
        var state = new DS4State
        {
            Cross = true, Square = true, DpadUp = true, R1 = true,
            Share = true, PS = true, L2 = 105, Battery = 75,
            DS3MappedPressure = new(true, 42, 0, 0, 0, 0, 91, 0, 0, 0, 162),
        };
        byte[] report = DualShock3OutputReport.Build(state, 0);
        Assert.HasCount(49, report);
        Assert.AreEqual((byte)0x11, report[2]); // Select and D-pad up
        Assert.AreEqual((byte)0x89, report[3]); // L2, R1, and Square
        Assert.AreEqual((byte)1, report[4]);
        Assert.AreEqual((byte)42, report[14]);
        Assert.AreEqual((byte)105, report[18]);
        Assert.AreEqual((byte)91, report[21]);
        Assert.AreEqual((byte)0, report[24]);
        Assert.AreEqual((byte)162, report[25]);

        Assert.IsTrue(DS3InputReportParser.TryReadControls(report, 0, new DS4State()));
        byte[] neutral = ViiperStatePacketBuilder.BuildNeutral(ViiperVirtualDeviceType.DualShock3);
        CollectionAssert.AreEqual(new byte[12], neutral[14..26]);
        CollectionAssert.AreEqual(new byte[] { 128, 128, 128, 128 }, neutral[6..10]);
    }

    [TestMethod]
    public void SxsMotionSurvivesMappedStateCopiesAndUsesNativeUsbByteOrder()
    {
        byte[] sxs = [0x12, 0x01, 0x34, 0x02, 0x56, 0x03, 0x78, 0x00];
        var source = new DS4State { DS3Motion = DS3MotionSample.ReadSxs(sxs) };
        var mapped = new DS4State { LX = 91 };
        source.Clone().CopyExtrasTo(mapped);
        var output = new DS4State();
        mapped.CopyTo(output);

        byte[] report = ViiperStatePacketBuilder.Build(ViiperVirtualDeviceType.DualShock3, output, -1);
        CollectionAssert.AreEqual(new byte[] { 1, 0x12, 2, 0x34, 3, 0x56, 0, 0x78 }, report[41..49]);
        Assert.AreEqual((byte)91, report[6]);
        sxs[1] = byte.MaxValue;
        source.DS3Motion = DS3MotionSample.ReadSxs(sxs);
        source.CopyExtrasTo(mapped);
        Assert.IsNull(mapped.DS3Motion);
        CollectionAssert.AreEqual(new byte[] { 2, 0, 2, 0, 2, 113, 2, 0 },
            DualShock3OutputReport.Build(mapped, -1)[41..49]);
    }

    [TestMethod]
    [DataRow("Nefarius Software Solutions e.U.", "3.28.0.0", 623, 594, 400, 430)]
    [DataRow("Nefarius Software Solutions e.U.", "3.15.0", 400, 430, 623, 594)]
    [DataRow("Nefarius Software Solutions e.U.", "3.5.1.0", 623, 430, 400, 430)]
    [DataRow("Nefarius Software Solutions e.U.", "3.28.0", 512, 512, 511, 512)]
    [DataRow("Nefarius Software Solutions e.U.", "3.28.0", 1023, 0, 0, 1023)]
    [DataRow("Sony", "3.28.0", 623, 594, 623, 594)]
    [DataRow("Nefarius Software Solutions e.U.", "", 623, 594, 623, 594)]
    public void VirtualUsbReportsUseTheCorrectMotionSignsForTheInputDriver(
        string provider, string version, int x, int yaw, int expectedX, int expectedYaw)
    {
        const ushort y = 470, z = 399;
        byte[] sxs = new byte[8];
        BinaryPrimitives.WriteUInt16LittleEndian(sxs, (ushort)x);
        BinaryPrimitives.WriteUInt16LittleEndian(sxs.AsSpan(2), y);
        BinaryPrimitives.WriteUInt16LittleEndian(sxs.AsSpan(4), z);
        BinaryPrimitives.WriteUInt16LittleEndian(sxs.AsSpan(6), (ushort)yaw);
        var input = new DS4State
        {
            DS3Motion = DS3MotionSample.ReadSxs(sxs, DS3MotionSample.GetInputFormat(provider, version)),
        };
        var output = new DS4State();
        input.CopyExtrasTo(output);

        byte[] report = ViiperStatePacketBuilder.Build(ViiperVirtualDeviceType.DualShock3, output, -1);
        ReadOnlySpan<byte> motion = report.AsSpan(41);
        Assert.AreEqual((ushort)expectedX, BinaryPrimitives.ReadUInt16BigEndian(motion));
        Assert.AreEqual(y, BinaryPrimitives.ReadUInt16BigEndian(motion[2..]));
        Assert.AreEqual(z, BinaryPrimitives.ReadUInt16BigEndian(motion[4..]));
        Assert.AreEqual((ushort)expectedYaw, BinaryPrimitives.ReadUInt16BigEndian(motion[6..]));
    }

    [TestMethod]
    [DataRow("Nefarius Software Solutions e.U.", "3.28.0.2524", 625, 635, -8192, -1440)]
    [DataRow("Nefarius Software Solutions e.U.", "3.28.0.2524", 512, 389, 0, 1440)]
    [DataRow("Nefarius Software Solutions e.U.", "3.28.0.2524", 399, 512, 8192, 0)]
    [DataRow("Nefarius Software Solutions e.U.", "3.15.0", 399, 389, 8192, 1440)]
    [DataRow("Nefarius Software Solutions e.U.", "3.28.0.2524", 512, 512, 0, 0)]
    [DataRow("Nefarius Software Solutions e.U.", "3.14.0", 625, 635, -8192, 1440)]
    [DataRow("Sony", "3.28.0", 399, 389, 8192, -1440)]
    public void SxsMotionUsesTheDriverYawConventionBeforeMapping(
        string provider, string version, int x, int yaw, int expectedX, int expectedYaw)
    {
        // DsHidMini 3.28 DsMotionHid_ToDeviceFrame maps (-X, -Z, -Y) and -yaw.
        // Keep DS4Windows' existing sensitivity of 90 degrees/s per 123 counts.
        byte[] sxs = [0, 0, 0, 2, 0x8F, 1, 0, 0];
        BinaryPrimitives.WriteUInt16LittleEndian(sxs, (ushort)x);
        BinaryPrimitives.WriteUInt16LittleEndian(sxs.AsSpan(6), (ushort)yaw);
        var sample = DS3MotionSample.ReadSxs(sxs, DS3MotionSample.GetInputFormat(provider, version));
        var state = new DS4State { DS3Motion = sample };
        byte[] native = DualShock3OutputReport.Build(state, -1);
        var sixAxis = new DS4SixAxis();
        sixAxis.SixAccelMoved += (_, _) => { };
        sixAxis.HandleDS3Sixaxis(state, 0.01, -1);

        CollectionAssert.AreEqual(native, DualShock3OutputReport.Build(state, -1));
        Assert.AreEqual(-expectedX, state.Motion.accelXFull);
        Assert.AreEqual(-expectedYaw, state.Motion.gyroYawFull);
        foreach (var (type, offset) in new[]
        {
            (ViiperVirtualDeviceType.DualShock4, 19),
            (ViiperVirtualDeviceType.DualSense, 21),
            (ViiperVirtualDeviceType.DualSenseEdge, 21),
        })
        {
            byte[] packet = ViiperStatePacketBuilder.Build(type, state, -1);
            Assert.AreEqual((short)expectedYaw, BinaryPrimitives.ReadInt16LittleEndian(packet.AsSpan(offset + 2)));
            Assert.AreEqual((short)expectedX, BinaryPrimitives.ReadInt16LittleEndian(packet.AsSpan(offset + 6)));
            Assert.AreEqual((short)8192, BinaryPrimitives.ReadInt16LittleEndian(packet.AsSpan(offset + 8)));
        }
    }

    [TestMethod]
    public void InvalidSxsMotionDoesNotKeepTurningAfterAValidSample()
    {
        var sixAxis = new DS4SixAxis();
        sixAxis.SixAccelMoved += (_, _) => { };
        var state = new DS4State { DS3Motion = new DS3MotionSample(512, 512, 399, 635, DS3MotionInputFormat.DsHidMiniCalibrated) };
        sixAxis.HandleDS3Sixaxis(state, 0.01, -1);
        Assert.AreEqual(1440, state.Motion.gyroYawFull);

        state.DS3Motion = null;
        sixAxis.HandleDS3Sixaxis(state, 0.01, -1);
        Assert.AreEqual(0, state.Motion.gyroYawFull);
        Assert.AreEqual(0, state.Motion.accelYFull);
    }

    [TestMethod]
    public void TwoButtonChordWinsAndAxisUsesTheCurrentInput()
    {
        var layers = new[]
        {
            Rule(DS4Controls.Cross, DualShock3PressureMode.Fixed, DS4Controls.L1, 30),
            Rule(DS4Controls.Cross, DualShock3PressureMode.Fixed, DS4Controls.R1, 70),
            Rule(DS4Controls.Cross, DualShock3PressureMode.Fixed, DS4Controls.L1, 50, DS4Controls.R1),
            Rule(DS4Controls.Square, DualShock3PressureMode.Axis, DS4Controls.None, 100, axis: DS4Controls.L2),
        };
        var evaluator = new DualShock3PressureEvaluator();
        void Check(DS4State input, byte cross, byte square)
        {
            evaluator.Begin(layers, 1, DualShock3PressureSource.Capture(input));
            Assert.AreEqual(cross, evaluator.Resolve(DS4Controls.Cross, 255));
            Assert.AreEqual(square, evaluator.Resolve(DS4Controls.Square, 255));
        }
        Check(new DS4State(), 255, 0);
        Check(new DS4State { L1 = true, L2 = 30 }, 77, 30);
        Check(new DS4State { R1 = true, L2 = 180 }, 179, 180);
        Check(new DS4State { R1 = true, L1 = true, L2 = 255 }, 128, 255);
    }

    [TestMethod]
    public void IncrementalAdjustmentRunsOncePerPressAndResetsWithProfile()
    {
        var layers = new[]
        {
            Rule(DS4Controls.Cross, DualShock3PressureMode.Fixed, DS4Controls.None, 50),
            Rule(DS4Controls.Cross, DualShock3PressureMode.Adjust, DS4Controls.BLP, 10),
            Rule(DS4Controls.Cross, DualShock3PressureMode.Adjust, DS4Controls.BRP, -10),
        };
        var evaluator = new DualShock3PressureEvaluator();
        void Check(long revision, DS4State input, byte pressure)
        {
            evaluator.Begin(layers, revision, DualShock3PressureSource.Capture(input));
            Assert.AreEqual(pressure, evaluator.Resolve(DS4Controls.Cross, 255));
        }
        Check(1, new DS4State(), 128);
        Check(1, new DS4State { BLP = true }, 154);
        Check(1, new DS4State { BLP = true }, 154);
        Check(1, new DS4State(), 154);
        Check(1, new DS4State { BRP = true }, 128);
        Check(1, new DS4State { BLP = true }, 154);
        Check(2, new DS4State { BLP = true }, 128);
    }

    [TestMethod]
    public void ProfileXmlRoundTripsRulesAndSkipsInvalidEntries()
    {
        var rules = new[]
        {
            Rule(DS4Controls.Cross, DualShock3PressureMode.Fixed, DS4Controls.R1, 50, DS4Controls.L1),
            Rule(DS4Controls.None, DualShock3PressureMode.Adjust, DS4Controls.BLP, -10),
            Rule(DS4Controls.Square, DualShock3PressureMode.Axis, DS4Controls.None, 100, axis: DS4Controls.R2),
        };
        var document = new XmlDocument();
        XmlElement element = DualShock3PressureXml.Write(document, rules);
        element.InnerXml += "<Rule Target='Cross' Mode='Fixed' Modifier='None' SecondModifier='None' Axis='None' Percent='101'/>";
        CollectionAssert.AreEqual(rules, DualShock3PressureXml.Read(element));
        Assert.HasCount(0, DualShock3PressureXml.Read(null));
    }

    private static DualShock3PressureRule Rule(DS4Controls target, DualShock3PressureMode mode,
        DS4Controls modifier, int percent, DS4Controls second = DS4Controls.None,
        DS4Controls axis = DS4Controls.None) => new(target, mode, modifier, second, axis, percent);
}
