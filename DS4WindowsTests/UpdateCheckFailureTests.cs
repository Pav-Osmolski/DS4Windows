using System.Net;
using System.Net.Http;
using DS4WinWPF.DS4Forms;

namespace DS4WindowsTests;

[TestClass]
public sealed class UpdateCheckFailureTests
{
    [TestMethod]
    public void OfflineDnsFailureTellsTheUserHowToRetry()
    {
        var error = new HttpRequestException(HttpRequestError.NameResolutionError, "No such host is known.");
        Assert.AreEqual("DS4Windows could not reach GitHub to check for updates. Check your internet connection and try again.",
            MainWindow.DescribeUpdateCheckFailure(error));
    }

    [TestMethod]
    public void RateLimitingAndTimeoutsHaveDistinctMessages()
    {
        var rateLimit = new HttpRequestException("429", null, HttpStatusCode.TooManyRequests);
        StringAssert.Contains(MainWindow.DescribeUpdateCheckFailure(rateLimit), "too many update requests");
        StringAssert.Contains(MainWindow.DescribeUpdateCheckFailure(new TaskCanceledException()), "timed out");
    }
}
