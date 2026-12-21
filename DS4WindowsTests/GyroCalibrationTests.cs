using System.Runtime.CompilerServices;
using DS4Windows;
using DS4Windows.InputDevices;

namespace DS4WindowsTests;

[TestClass]
public sealed class GyroCalibrationTests
{
    [TestMethod]
    public async Task ManualCalibrationWaitsForNewBiasFromEachGyro()
    {
        var device = new TestDevice();
        var service = CreateService(device);
        var clock = new ManualPollClock();
        Task<GyroCalibrationResult> result = service.RestartGyroCalibrationAsync(0, device, default, clock);
        Assert.IsFalse(result.IsCompleted);
        device.AdvanceBoth(); // A bias published before the manual reset is not the result.
        device.StartQueuedCalibration();
        Assert.AreEqual(1, device.Resets);
        device.AdvanceFirst();
        await clock.AdvanceAsync();
        await clock.WaitForPollAsync();
        Assert.IsFalse(result.IsCompleted);
        device.AdvanceSecond();
        await clock.AdvanceAsync();
        Assert.AreEqual(GyroCalibrationResult.Completed, await result.WaitAsync(TimeSpan.FromSeconds(3)));
    }

    [TestMethod]
    public async Task ReusedSlotDiscardsThePendingRequest()
    {
        var device = new TestDevice();
        var service = CreateService(device);
        Task<GyroCalibrationResult> result = service.RestartGyroCalibrationAsync(0, device, default);
        var replacement = new TestDevice();
        service.DS4Controllers[0] = replacement;
        device.StartQueuedCalibration();
        Assert.AreEqual(GyroCalibrationResult.Disconnected, await result.WaitAsync(TimeSpan.FromSeconds(3)));
        Assert.AreEqual(0, device.Resets);
        Assert.AreEqual(0, replacement.Resets);
        Assert.AreEqual(GyroCalibrationResult.NoController,
            await service.RestartGyroCalibrationAsync(0, device, default));
    }

    [TestMethod]
    public async Task NoNewBiasReportsIncompleteCalibration()
    {
        var device = new TestDevice();
        var service = CreateService(device);
        var clock = new ManualPollClock();
        var result = service.RestartGyroCalibrationAsync(0, device, default, clock);
        device.StartQueuedCalibration();
        await clock.AdvanceAsync(TimeSpan.FromMilliseconds(14900));
        await clock.WaitForPollAsync();
        Assert.IsFalse(result.IsCompleted);
        await clock.AdvanceAsync(TimeSpan.FromMilliseconds(100));
        Assert.AreEqual(GyroCalibrationResult.TimedOut, await result.WaitAsync(TimeSpan.FromSeconds(3)));
    }

    [TestMethod]
    public async Task ExpiredOrCancelledRequestCannotResetAControllerLater()
    {
        foreach (bool cancel in new[] { false, true })
        {
            var device = new TestDevice();
            var clock = new ManualPollClock();
            using var cancellation = new CancellationTokenSource();
            var result = CreateService(device).RestartGyroCalibrationAsync(0, device, cancellation.Token, clock);
            if (cancel)
            {
                cancellation.Cancel();
                await Assert.ThrowsAsync<OperationCanceledException>(
                    () => result.WaitAsync(TimeSpan.FromSeconds(3)));
            }
            else
            {
                await clock.AdvanceAsync(TimeSpan.FromSeconds(15));
                Assert.AreEqual(GyroCalibrationResult.TimedOut, await result.WaitAsync(TimeSpan.FromSeconds(3)));
            }
            device.StartQueuedCalibration();
            Assert.AreEqual(0, device.Resets);
        }
    }

    private static ControlService CreateService(DS4Device device)
    {
        var service = (ControlService)RuntimeHelpers.GetUninitializedObject(typeof(ControlService));
        service.DS4Controllers = [device];
        service.running = true;
        return service;
    }

    private sealed class TestDevice() : DS4Device("Gyro test controller", InputDeviceType.DS4, ConnectionType.USB)
    {
        private Action queuedCalibration;
        private ulong firstRevision = 1;
        private ulong secondRevision = 1;
        internal int Resets { get; private set; }
        internal override (ulong Primary, ulong Secondary) GyroCalibrationRevisions =>
            (Volatile.Read(ref firstRevision), Volatile.Read(ref secondRevision));
        public override void queueEvent(Action action) => queuedCalibration = action;
        public override void ResetContinuousGyroCalibration() => Resets++;
        internal void StartQueuedCalibration() => queuedCalibration();
        internal void AdvanceFirst() => Interlocked.Increment(ref firstRevision);
        internal void AdvanceSecond() => Interlocked.Increment(ref secondRevision);
        internal void AdvanceBoth() { AdvanceFirst(); AdvanceSecond(); }
    }
}
