using DS4Windows;
using DS4WinWPF.DS4Control.DTOXml;

namespace DS4WindowsTests;

[TestClass]
[DoNotParallelize]
public sealed class StickAndRumbleResponseTests
{
    [TestMethod]
    public void LinearBezierPreservesBothSticksAcrossEveryBytePairAndPacketFormat()
    {
        var line = new BezierCurve();
        Assert.IsTrue(line.InitBezierCurve(0, 0, 1, 1, BezierCurve.AxisType.LSRS));
        var types = Enum.GetValues<ViiperVirtualDeviceType>();
        var mod = new StickDeadZoneInfo { antiDeadZone = 0 };
        var raw = new DS4State();
        var mapped = new DS4State();
        for (int x = 0; x < 256; x++)
        for (int y = 0; y < 256; y++)
        {
            raw.LX = raw.RX = (byte)x;
            raw.LY = raw.RY = (byte)y;
            raw.CopyTo(mapped);
            DS4StickProfileTransform.ApplyOutputCurve(mod, 6, line, ref mapped.LXAxis, ref mapped.LYAxis);
            DS4StickProfileTransform.ApplyOutputCurve(mod, 6, line, ref mapped.RXAxis, ref mapped.RYAxis);
            if (mapped.LX != x || mapped.LY != y || mapped.RX != x || mapped.RY != y)
                Assert.Fail($"Changed input at {x},{y}");
            foreach (var type in types)
            {
                var before = ViiperStatePacketBuilder.Build(type, raw, -1);
                var after = ViiperStatePacketBuilder.Build(type, mapped, -1);
                if (!before.AsSpan().SequenceEqual(after))
                    Assert.Fail($"Changed {type} packet at {x},{y}");
            }
        }
    }

    [TestMethod]
    [DataRow(0.0, 0.0)]
    [DataRow(0.25, 0.75)]
    [DataRow(1.0, 0.0)]
    public void OtherDiagonalDefinitionsPreserveMixedResolution(double first, double second)
    {
        var curve = new BezierCurve();
        Assert.IsTrue(curve.InitBezierCurve(first, first, second, second, BezierCurve.AxisType.LSRS));
        foreach (var type in Enum.GetValues<StickDeadZoneInfo.DeadZoneType>())
        foreach (bool precision in new[] { false, true })
        {
            var mod = new StickDeadZoneInfo { deadzoneType = type, highPrecisionCustomCurve = precision };
            var x = DS4MappedStickAxis.FromSigned(-103);
            var y = DS4MappedStickAxis.FromLegacy(129);
            var a = x;
            var b = y;
            DS4StickProfileTransform.ApplyOutputCurve(mod, 6, curve, ref x, ref y);
            Assert.AreEqual(a, x);
            Assert.AreEqual(b, y);
        }
    }

    [TestMethod]
    [DataRow(6, false, 72, 159)]
    // Continuous projection gives (72.6247, 160.6363), rounded only at the end.
    [DataRow(6, true, 73, 161)]
    [DataRow(1, true, 61, 166)]
    public void PrecisionIsOptInAndDoesNotReplaceEnhancedPrecision(int mode, bool precise, int expectedX, int expectedY)
    {
        var curve = new BezierCurve();
        Assert.IsTrue(curve.InitBezierCurve(.7, .28, 1, 1, BezierCurve.AxisType.LSRS));
        var mod = new StickDeadZoneInfo { antiDeadZone = 0, highPrecisionCustomCurve = precise };
        var x = DS4MappedStickAxis.FromLegacy(53);
        var y = DS4MappedStickAxis.FromLegacy(172);
        DS4StickProfileTransform.ApplyOutputCurve(mod, mode, curve, ref x, ref y);
        Assert.AreEqual((byte)expectedX, x.LegacyValue);
        Assert.AreEqual((byte)expectedY, y.LegacyValue);
        Assert.IsFalse(x.IsHighResolution || y.IsHighResolution);
    }

    [TestMethod]
    public void ResponsePreservesEndpointsAndOrderAcrossEveryInputAndBoost()
    {
        for (int lift = 0; lift <= 100; lift++)
        {
            var settings = new RumbleResponseSettings(lift, 0, 0);
            Assert.AreEqual((byte)0, settings.Shape(0));
            Assert.AreEqual((byte)255, settings.Shape(255));
            for (int i = 1; i <= 255; i++)
            {
                byte value = settings.Shape((byte)i);
                Assert.IsTrue(value >= i && value >= settings.Shape((byte)(i - 1)));
                if (lift == 0) Assert.AreEqual((byte)i, value);
            }
        }
        Assert.IsTrue(new RumbleResponseSettings(100, 0, 0).Shape(8) > 16);
    }

    [TestMethod]
    public void ReleaseIsMeasuredFromOnsetAndRepeatedStopsDoNotRestartIt()
    {
        var m = new RumbleMotor();
        var settings = new RumbleResponseSettings(0, 100, 40);
        m.Set(100, 10, settings);
        Assert.AreEqual((byte)100, m.Read(10, 40, 0));
        m.Set(80, 50, settings);
        m.Set(0, 60, settings);
        m.Set(0, 95, settings);
        Assert.AreEqual((byte)80, m.Read(109, 40, 0));
        m.Set(0, 130, settings);
        Assert.AreEqual((byte)40, m.Read(130, 40, 0));
        Assert.AreEqual((byte)0, m.Read(150, 40, 0));
        Assert.IsFalse(m.Releasing);
    }

    [TestMethod]
    public void SustainedPulseFadesAtStopAndNewHitInterruptsFadeWithinSafetyLimit()
    {
        var m = new RumbleMotor();
        var settings = new RumbleResponseSettings(0, 100, 40);
        m.Set(100, 0, settings);
        m.Set(0, 400, settings);
        Assert.AreEqual((byte)50, m.Read(420, 40, 0));
        m.Set(70, 425, settings);
        m.Set(0, 426, settings);
        Assert.AreEqual((byte)70, m.Read(440, 40, 50));
        Assert.AreEqual((byte)0, m.Read(475, 40, 50));
        Assert.IsFalse(m.Releasing);
    }

    [TestMethod]
    public void ProfileSettingsRoundTripIndependentlyAndOldProfilesAreNeutral()
    {
        var store = new BackingStore();
        store.rumbleResponse[0] = new RumbleResponseSettings(45, 75, 80);
        store.lsModInfo[0].highPrecisionCustomCurve = true;
        store.lsModInfo[0].VerticalAssist = 20;
        store.rsModInfo[0].VerticalAssist = 35;
        var dto = new ProfileDTO { DeviceIndex = 0 };
        dto.MapFrom(store);
        var restored = new BackingStore();
        dto.MapTo(restored);
        Assert.AreEqual(store.rumbleResponse[0], restored.rumbleResponse[0]);
        Assert.IsTrue(restored.lsModInfo[0].highPrecisionCustomCurve);
        Assert.IsFalse(restored.rsModInfo[0].highPrecisionCustomCurve);
        Assert.AreEqual(20, restored.lsModInfo[0].VerticalAssist);
        Assert.AreEqual(35, restored.rsModInfo[0].VerticalAssist);
        Assert.AreEqual(0, restored.lsModInfo[1].VerticalAssist);
        Assert.IsFalse(restored.rumbleResponse[1].Enabled);
        new ProfileDTO { DeviceIndex = 0 }.MapTo(restored);
        Assert.IsFalse(restored.rumbleResponse[0].Enabled);
        Assert.IsFalse(restored.lsModInfo[0].highPrecisionCustomCurve);
        Assert.AreEqual(0, restored.lsModInfo[0].VerticalAssist);
        Assert.AreEqual(0, restored.rsModInfo[0].VerticalAssist);
        restored.lsModInfo[0].VerticalAssist = 200;
        Assert.AreEqual(50, restored.lsModInfo[0].VerticalAssist);
        restored.lsModInfo[0].Reset();
        Assert.AreEqual(0, restored.lsModInfo[0].VerticalAssist);
        restored.rsModInfo[0].VerticalAssist = -5;
        Assert.AreEqual(0, restored.rsModInfo[0].VerticalAssist);
        Assert.AreEqual(new RumbleResponseSettings(100, 250, 0), new RumbleResponseSettings(999, 300, -1));
    }
}
