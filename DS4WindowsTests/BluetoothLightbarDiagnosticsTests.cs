using System.IO;
using DS4Windows;

namespace DS4WindowsTests;

[TestClass]
public sealed class BluetoothLightbarDiagnosticsTests
{
    public TestContext TestContext { get; set; }

    [TestMethod]
    [DataRow(0x31, 78, 4, 47)]
    [DataRow(0x36, 398, 14, 57)]
    public void ReadsFinalDualSenseLightbarFields(int reportId, int length,
        int flagsOffset, int rgbOffset)
    {
        byte[] packet = CreateReport(reportId, length, flagsOffset, rgbOffset);
        Assert.IsTrue(BluetoothLightbarDiagnostics.TryReadDualSense(packet, out var report));
        Assert.AreEqual(0x37A2CE, report.Rgb);
        Assert.AreEqual((byte)reportId, report.Id);
        Assert.IsTrue(report.UpdateEnabled);

        packet[flagsOffset] = 0;
        Assert.IsTrue(BluetoothLightbarDiagnostics.TryReadDualSense(packet, out report));
        Assert.AreEqual(0x37A2CE, report.Rgb);
        Assert.IsFalse(report.UpdateEnabled);
    }

    [TestMethod]
    public void SkipsAudioPacketsWithoutControllerState()
    {
        Assert.IsFalse(BluetoothLightbarDiagnostics.TryReadDualSense(new byte[] { 0x31 }, out _));
        var packet = new byte[547];
        packet[0] = 0x39;
        Assert.IsFalse(BluetoothLightbarDiagnostics.TryReadDualSense(packet, out _));
        packet[0] = 0x36;
        Assert.IsFalse(BluetoothLightbarDiagnostics.TryReadDualSense(packet, out _));
    }

    [TestMethod]
    [DataRow(0x11, 78, 3, 8)]
    [DataRow(0x05, 32, 1, 6)]
    public void ReadsDualShock4BluetoothEffectLayouts(int reportId, int length,
        int flagsOffset, int rgbOffset)
    {
        byte[] packet = CreateReport(reportId, length, flagsOffset, rgbOffset);
        packet[flagsOffset] = 2;
        Assert.IsTrue(BluetoothLightbarDiagnostics.TryReadDualShock4(packet, out var report));
        Assert.AreEqual(0x37A2CE, report.Rgb);
        Assert.IsTrue(report.UpdateEnabled);
    }

    [TestMethod]
    public void TraceRecordsPendingWriteAndCompletionWithoutRepeatingIdenticalReports()
    {
        string path = Path.Combine(TestContext.TestRunDirectory,
            "issue216-lightbar-test.log");
        byte[] packet = CreateReport(0x36, 398, 14, 57);
        using (var trace = new BluetoothLightbarDiagnostics.WriterTrace(path))
        {
            Assert.IsTrue(trace.RecordSubmission(packet, "hid-submitted-pending"));
            Assert.IsFalse(trace.RecordSubmission(packet, "hid-submitted-pending"));
            trace.RecordCompletion(packet, "hid-sent");
        }

        string[] lines = File.ReadAllLines(path);
        Assert.HasCount(3, lines);
        StringAssert.Contains(lines[1], "hid-submitted-pending report=0x36 rgb=#37A2CE lightbarUpdate=True");
        StringAssert.Contains(lines[2], "hid-sent report=0x36 rgb=#37A2CE lightbarUpdate=True");
    }

    private static byte[] CreateReport(int reportId, int length, int flagsOffset,
        int rgbOffset)
    {
        var packet = new byte[length];
        packet[0] = (byte)reportId;
        if (reportId == 0x36)
            packet[11] = 0x90;
        packet[flagsOffset] = 4;
        packet[rgbOffset] = 0x37;
        packet[rgbOffset + 1] = 0xA2;
        packet[rgbOffset + 2] = 0xCE;
        return packet;
    }
}
