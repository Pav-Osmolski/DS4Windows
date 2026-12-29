using System.Diagnostics;
using System.Text.Json;
using DS4Windows;

namespace DS4WindowsTests;

[TestClass]
public class ViiperPlaybackHistoryTests
{
    [TestMethod]
    public void UsbRequestsAreWindowedIndependentlyFromMediaAndRetainHostIntent()
    {
        using var doc = JsonDocument.Parse("""
            {"speakerEvents":[], "speakerUsbRequestCount":1099,"speakerUsbReselections":8,
             "speakerUsbRequests":[[999999,1,0],[1000000,4,0],[1100000,1,2],[1100001,1,2],
                [1200000,2,3],[1400000,3,3],[2000000,5,3],[2000001,1,4],
                [1000001,1,"untrusted-usb-string"],[1000001,6,1],[1000001,1,-2],[9223372036854775807,1,1]]}
            """);
        long hz = Stopwatch.Frequency;
        var result = ViiperPlaybackHistory.Read(doc.RootElement, hz, 2 * hz);
        Assert.AreEqual(0, result.Events.Count);
        CollectionAssert.AreEqual(new[] { 4, 1, 1, 2, 3, 5 }, result.UsbRequests.Select(e => e.Kind).ToArray());
        StringAssert.Contains(result.Summary, "invalid=4");
        StringAssert.Contains(result.Summary, "UsbReselections=8");
        var trace = new HapticsTimingTrace(hz, 16);
        trace.Stop(2 * hz);
        trace.ImportPlayback(0, () => doc.RootElement);
        using var csv = new StringWriter();
        trace.Write(csv);
        StringAssert.Contains(csv.ToString(), ",ViiperUsbRequest,1,2,0,0,0,3,");
        Assert.IsFalse(csv.ToString().Contains("untrusted-usb-string"));
    }

    [TestMethod]
    public void TruncatedOrOversizedUsbHistoryDoesNotHidePlayback()
    {
        long hz = Stopwatch.Frequency;
        foreach (int count in new[] { 1024, 1025 })
        {
            var result = ViiperPlaybackHistory.Read(JsonSerializer.SerializeToElement(new
            {
                speakerEvents = new[] { new[] { 1000000, 1, 1, 0 } },
                speakerUsbRequests = Enumerable.Repeat(new[] { 1500000, 1, 1 }, count)
            }), hz, 2 * hz);
            Assert.AreEqual(1, result.Events.Count);
            Assert.AreEqual(count == 1024 ? 1024 : 0, result.UsbRequests.Count);
            StringAssert.Contains(result.Summary, count == 1024 ? "rolled off" : "Invalid USB");
        }
    }

    [TestMethod]
    public void ImportUsesOnlyCurrentWindowAndOnlyWhitelistedValues()
    {
        using var doc = JsonDocument.Parse("""
            {"speakerEvents":[[999999,1,2,0],[1000000,3,3,0],[1234567,5,3,40000],[2000001,2,4,0]],
             "speakerPipeResets":4,"speakerRecoveryRetired":5,"other":"private"}
            """);
        long hz = Stopwatch.Frequency;
        var result = ViiperPlaybackHistory.Read(doc.RootElement, hz, 2 * hz);
        Assert.AreEqual(2, result.Events.Count);
        Assert.AreEqual(new ViiperPlaybackHistory.Entry(hz, 3, 0, 3), result.Events[0]);
        Assert.AreEqual(new ViiperPlaybackHistory.Entry(hz + 234567 * hz / 1000000, 5, 40000, 3), result.Events[1]);
        StringAssert.Contains(result.Summary, "PipeResets=4");
        StringAssert.Contains(result.Summary, "RecoveryRetired=5");
        Assert.IsFalse(result.Summary.Contains("private"));
    }

    [TestMethod]
    public void ControlWindowsAreOptionalBoundedAndWhollyInsideTheSession()
    {
        using var doc = JsonDocument.Parse("""
            {"speakerEvents":[[1500000,1,42,0]],"speakerControlWindows":[
             [999999,1010000,1,0,90,120],[1100000,1350000,2,2,0,15],
             [1200000,1440000,53,49,128,372],[1500000,1700000,3,4,1,1],
             [1500000,1600000,1,1,-3,0],[1520000,1630000,2,1,1,"invalid"],
             [1600000,1790000,1,0,2147483648,0],[1800000,2000001,8,1,8,10]]}
            """);
        long hz = Stopwatch.Frequency;
        var history = ViiperPlaybackHistory.Read(doc.RootElement, hz, hz * 2);
        Assert.AreEqual(1, history.Events.Count);
        Assert.AreEqual(1, history.Controls.Count);
        Assert.AreEqual(new ViiperPlaybackHistory.ControlWindow(hz * 12 / 10, hz * 144 / 100,
            53, 49, 128, 372), history.Controls[0]);
        var trace = new HapticsTimingTrace(hz, 16);
        trace.Stop(2 * hz);
        trace.ImportPlayback(0, () => doc.RootElement);
        using var text = new StringWriter();
        trace.Write(text);
        StringAssert.Contains(text.ToString(), ",ViiperControlWindow,1,53,49,128,372,");
        Assert.AreEqual(0, ViiperPlaybackHistory.Read(JsonSerializer.SerializeToElement(new
        {
            speakerEvents = Array.Empty<int[]>(),
            speakerControlWindows = Enumerable.Repeat(new[] { 1200000, 1200010, 1, 1, 3, 4 }, 321)
        }), hz, hz * 2).Controls.Count);
    }

    [TestMethod]
    [DataRow("[[9,9],[1200000,1345000]]", true)]
    [DataRow("[[9,9],[1100000,1345000]]", false)]
    [DataRow("[[9,9],[1200000,1440001]]", false)]
    [DataRow("[[9,9],[1200000,null]]", false)]
    [DataRow("[[1200000,1345000]]", false)]
    public void ControlPeakTimesMatchOriginalRowsWithoutInvalidatingLegacyData(string peaks, bool valid)
    {
        using var doc = JsonDocument.Parse($$"""
            {"speakerEvents":[],"speakerControlWindows":[[1,2,1,0,1,2],[1200000,1440000,3,2,145,272]],
             "speakerControlPeaks":{{peaks}}}
            """);
        long hz = Stopwatch.Frequency;
        var window = ViiperPlaybackHistory.Read(doc.RootElement, hz, hz * 2).Controls.Single();
        Assert.AreEqual(145, window.QueueUs);
        Assert.AreEqual(valid ? hz * 12 / 10 : 0, window.QueuePeakAt);
        Assert.AreEqual(valid ? hz * 1345 / 1000 : 0, window.WritePeakAt);
        var trace = new HapticsTimingTrace(hz, 16);
        trace.Stop(2 * hz);
        trace.ImportPlayback(0, () => doc.RootElement);
        using var text = new StringWriter();
        trace.Write(text);
        Assert.AreEqual(valid, text.ToString().Contains(",ViiperControlPeak,1,1,145,"));
        Assert.AreEqual(valid, text.ToString().Contains(",ViiperControlPeak,1,2,272,"));
    }

    [TestMethod]
    [DataRow("[[1,1],[1300000,5]]", 5)]
    [DataRow("[[1,1],[1300000,64]]", 64)]
    [DataRow("[[1,1],[1300000,65]]", 0)]
    [DataRow("[[1,1],[1199999,2]]", 0)]
    [DataRow("[[1,1],[1440001,2]]", 0)]
    [DataRow("[[1,1],[1300000,null]]", 0)]
    [DataRow("[[1300000,2]]", 0)]
    public void RollingBurstMatchesUnfilteredBrokerRowAndIsOptional(string bursts, int expected)
    {
        using var doc = JsonDocument.Parse($$"""
            {"speakerEvents":[],"speakerControlWindows":[[1,2,1,0,1,2],[1200000,1440000,3,2,145,272]],
             "speakerControlBursts":{{bursts}}}
            """);
        long hz = Stopwatch.Frequency;
        var window = ViiperPlaybackHistory.Read(doc.RootElement, hz, hz * 2).Controls.Single();
        Assert.AreEqual(145, window.QueueUs);
        Assert.AreEqual(expected, window.BurstCount);
        Assert.AreEqual(expected == 0 ? 0L : hz * 13 / 10, window.BurstAt);
        var trace = new HapticsTimingTrace(hz, 16);
        trace.Stop(2 * hz);
        trace.ImportPlayback(0, () => doc.RootElement);
        using var text = new StringWriter();
        trace.Write(text);
        Assert.AreEqual(expected > 0, text.ToString().Contains($",ViiperControlBurst,1,{expected},"));
    }

    [TestMethod]
    public void MissingOrMalformedBrokerDataDoesNotPreventSaving()
    {
        long now = Stopwatch.GetTimestamp();
        var trace = new HapticsTimingTrace(now, 16);
        trace.Stop(now + 1000);
        using var invalid = JsonDocument.Parse("""{"speakerEvents":[[1,3,1,0],[2,99,4,0]]}""");
        StringAssert.Contains(trace.ImportPlayback(0, () => invalid.RootElement), "unavailable");
        StringAssert.Contains(trace.ImportPlayback(0, () => throw new IOException()), "unavailable");
        StringAssert.Contains(trace.ImportPlayback(0, () => default), "unavailable");
        using var text = new StringWriter();
        trace.Write(text);
        StringAssert.Contains(text.ToString(), "rows=0");
    }
}
