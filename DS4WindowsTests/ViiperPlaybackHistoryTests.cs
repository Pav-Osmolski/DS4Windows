using System.Diagnostics;
using System.Text.Json;
using DS4Windows;

namespace DS4WindowsTests;

[TestClass]
public class ViiperPlaybackHistoryTests
{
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
