using DS4Windows;

namespace DS4WindowsTests;

[TestClass]
public sealed class ControllerInputPowerRequestTests
{
    [TestMethod]
    public void NeutralReportsAndSmallAnalogNoiseDoNotKeepWindowsAwake()
    {
        var acquireCount = 0;
        var lease = new ControllerInputPowerRequest(() =>
        {
            acquireCount++;
            return new Request();
        });
        try
        {
            lease.Start();
            lease.ObserveInput(new DS4State(), 0);
            lease.ObserveInput(new DS4State { LX = 132, RY = 117, L2 = 3 }, 100);
            lease.Update(100);
            Assert.AreEqual(0, acquireCount);
        }
        finally { lease.Stop(); }
    }

    [TestMethod]
    public void HeldControllerInputRenewsTheSameRequestAndIdleReleasesIt()
    {
        var request = new Request();
        var acquireCount = 0;
        var lease = new ControllerInputPowerRequest(() =>
        {
            acquireCount++;
            return request;
        });
        try
        {
            lease.Start();
            lease.ObserveInput(new DS4State { Cross = true }, 0);
            Assert.AreEqual(0, acquireCount, "The physical input path must not call Windows.");
            lease.Update(100);
            lease.ObserveInput(new DS4State { RY = 200 }, 4_900);
            lease.Update(5_000);
            lease.ObserveInput(new DS4State(), 9_800);
            lease.Update(9_899);
            Assert.AreEqual(1, acquireCount);
            Assert.IsFalse(request.IsDisposed);

            lease.Update(9_900);
            Assert.IsTrue(request.IsDisposed);
        }
        finally { lease.Stop(); }
    }

    [TestMethod]
    public void ControllerServiceStopReleasesTheRequestAndDiscardsOldActivity()
    {
        var request = new Request();
        var acquireCount = 0;
        var lease = new ControllerInputPowerRequest(() =>
        {
            acquireCount++;
            return request;
        });
        try
        {
            lease.Start();
            lease.ObserveInput(new DS4State { L2Btn = true }, 100);
            lease.Update(100);
            lease.Stop();
            Assert.IsTrue(request.IsDisposed);

            lease.ObserveInput(new DS4State { Capture = true }, 150);
            lease.Start();
            lease.Update(200);
            Assert.AreEqual(1, acquireCount);
        }
        finally { lease.Stop(); }
    }

    [TestMethod]
    public void TemporaryWindowsFailureIsRetriedWithNewActivity()
    {
        var request = new Request();
        var acquireCount = 0;
        var lease = new ControllerInputPowerRequest(() =>
            ++acquireCount == 1 ? null : request);
        try
        {
            lease.Start();
            lease.ObserveInput(new DS4State { Touch1 = true }, 100);
            lease.Update(100);
            lease.Update(200);
            Assert.AreEqual(1, acquireCount);

            lease.ObserveInput(new DS4State { R2 = 30 }, 1_100);
            lease.Update(1_100);
            Assert.AreEqual(2, acquireCount);
            Assert.IsFalse(request.IsDisposed);
        }
        finally { lease.Stop(); }
    }

    private sealed class Request : IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }
}
