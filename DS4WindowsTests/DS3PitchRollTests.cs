using System.IO;
using System.Xml.Serialization;
using DS4Windows;
using DS4WinWPF.DS4Control.DTOXml;

namespace DS4WindowsTests;

[TestClass]
public sealed class DS3PitchRollTests
{
    private const int Gravity = SixAxis.ACC_RES_PER_G;

    [TestMethod]
    public void OldProfileSettingRoundTripsAndRemainsIndependentAcrossSlots()
    {
        var serializer = new XmlSerializer(typeof(ProfileDTO), ProfileDTO.GetAttributeOverrides());
        using var reader = new StringReader(
            "<DS4Windows><UseDs3PitchRollSim>true</UseDs3PitchRollSim></DS4Windows>");
        var enabled = (ProfileDTO)serializer.Deserialize(reader);
        var store = new BackingStore();
        enabled.DeviceIndex = 0;
        enabled.MapTo(store);

        using var missingSetting = new StringReader("<DS4Windows />");
        var disabled = (ProfileDTO)serializer.Deserialize(missingSetting);
        disabled.DeviceIndex = 1;
        disabled.MapTo(store);
        Assert.IsTrue(store.useDs3PitchRollSim[0]);
        Assert.AreEqual(120, store.ds3MotionSmoothingMs[0]);
        Assert.IsFalse(store.useDs3PitchRollSim[1]);

        var saved = new ProfileDTO { DeviceIndex = 0 };
        saved.MapFrom(store);
        using var writer = new StringWriter();
        serializer.Serialize(writer, saved);
        using var savedXml = new StringReader(writer.ToString());
        Assert.IsTrue(((ProfileDTO)serializer.Deserialize(savedXml)).UseDs3PitchRollSim);
    }

    [TestMethod]
    [DataRow(false, 1)]
    [DataRow(true, 1)]
    [DataRow(false, -1)]
    [DataRow(true, -1)]
    public void SlowTiltProducesTheExpectedAxisAndSign(bool roll, int gravityDirection)
    {
        const double speed = 90;
        var estimator = new DS3PitchRollEstimator();
        ulong[] timestamps = [1000, 6000, 15000, 21000, 32000];
        (int Pitch, int Roll) result = default;
        foreach (ulong timestamp in timestamps)
        {
            double radians = speed * Math.PI / 180 * timestamp / 1_000_000;
            int y = (int)Math.Round(Math.Cos(radians) * Gravity) * gravityDirection;
            int tilt = (int)Math.Round(Math.Sin(radians) * Gravity);
            result = estimator.Update(roll ? tilt : 0, y, roll ? 0 : tilt, timestamp, 1);
        }

        int expected = (int)(speed * SixAxis.GYRO_RES_IN_DEG_SEC * gravityDirection);
        Assert.AreEqual(0, roll ? result.Pitch : result.Roll);
        Assert.AreEqual(roll ? expected : -expected, roll ? result.Roll : result.Pitch, 25);
    }

    [TestMethod]
    [DataRow(20_000, 1, 2_000, 0)] // Sudden acceleration near 1 g
    [DataRow(20_000, 1, 0, 2)] // Acceleration outside the gravity band
    [DataRow(16_000, 1, 50, 0)] // Duplicate timestamp
    [DataRow(12_000, 1, 50, 0)] // Backward timestamp
    [DataRow(80_000, 1, 50, 0)] // Report gap
    [DataRow(20_000, 2, 50, 0)] // New profile
    public void DiscontinuityDoesNotCarryAnEstimateIntoTheNextReport(
        int timestamp, int revision, int x, int extraGravity)
    {
        var estimator = new DS3PitchRollEstimator();
        for (ulong time = 4000; time <= 16000; time += 4000)
            Assert.AreEqual((0, 0), estimator.Update(0, Gravity, 0, time, 1));

        Assert.AreEqual((0, 0), estimator.Update(x, Gravity * (1 + extraGravity), 0,
            (ulong)timestamp, revision));
        Assert.AreEqual((0, 0), estimator.Update(x, Gravity, 0,
            (ulong)timestamp + 4000, revision));
    }

    [TestMethod]
    [DataRow(1000, true)]
    [DataRow(4000, false)]
    [DataRow(8000, true)]
    public void QuantizedContinuousAimStaysSmoothAndPreservesTravel(int intervalUs, bool roll)
    {
        var estimator = new DS3PitchRollEstimator();
        const double speed = 24;
        double sum = 0, squaredError = 0;
        int samples = 0;
        // SXS can return the same physical sample over several host polls.
        for (int time = 0; time <= 2_000_000; time += intervalUs)
        {
            int sampleTime = time / 8000 * 8000;
            double angle = (sampleTime / 1_000_000d - 1) * speed * Math.PI / 180;
            int tilt = (int)Math.Round(113 * Math.Sin(angle)) * Gravity / 113;
            int y = (int)Math.Round(113 * Math.Cos(angle)) * Gravity / 113;
            var rate = estimator.Update(roll ? tilt : 0, y, roll ? 0 : tilt, (ulong)time, 1);
            if (time < 100_000) continue;
            double value = (roll ? rate.Roll : -rate.Pitch) / (double)SixAxis.GYRO_RES_IN_DEG_SEC;
            sum += value;
            squaredError += (value - speed) * (value - speed);
            samples++;
        }
        double rms = Math.Sqrt(squaredError / samples);
        Console.WriteLine($"Poll {intervalUs} us, mean {sum / samples:F2}, RMS error {rms:F2} deg/s");
        Assert.AreEqual(speed, sum / samples, 1.0);
        Assert.IsTrue(rms < 10, $"Uneven steady movement, RMS error {rms:F2} deg/s");
    }

    [TestMethod]
    public void StopAndProfileChangeClearSmoothedMotion()
    {
        var estimator = new DS3PitchRollEstimator();
        for (ulong time = 0; time < 100_000; time += 4000)
            estimator.Update((int)(time / 100), Gravity, 0, time, 1);
        Assert.IsGreaterThan(0, estimator.Update(1000, Gravity, 0, 100_000, 1).Roll);
        Assert.IsGreaterThan(0, estimator.Update(1000, Gravity, 0, 116_000, 1).Roll);
        Assert.AreEqual((0, 0), estimator.Update(1000, Gravity, 0, 120_000, 2));
        for (ulong time = 124_000; time < 200_000; time += 4000)
            estimator.Update((int)((time - 124_000) / 100), Gravity, 0, time, 2);
        for (ulong time = 200_000; time <= 400_000; time += 4000)
            estimator.Update(760, Gravity, 0, time, 2);
        Assert.AreEqual((0, 0), estimator.Update(760, Gravity, 0, 404_000, 2));
    }

    [TestMethod]
    [DataRow(-1, 0)]
    [DataRow(0, 0)]
    [DataRow(73, 73)]
    [DataRow(100, 100)]
    [DataRow(999, 250)]
    public void SmoothingSettingsRoundTripPerSlotAndClampAtTheProfileBoundary(int requested, int expected)
    {
        var store = new BackingStore();
        var serializer = ProfileDTO.Serializer;
        using var xml = new StringReader($"<DS4Windows><Ds3MotionSmoothingMs>{requested}</Ds3MotionSmoothingMs>" +
            "<Ds3AdaptiveSmoothing>false</Ds3AdaptiveSmoothing></DS4Windows>");
        var dto = (ProfileDTO)serializer.Deserialize(xml);
        dto.DeviceIndex = 0;
        dto.MapTo(store);
        Assert.AreEqual(expected, store.ds3MotionSmoothingMs[0]);
        Assert.IsFalse(store.ds3AdaptiveSmoothing[0]);
        Assert.AreEqual(120, store.ds3MotionSmoothingMs[1]);
        Assert.IsTrue(store.ds3AdaptiveSmoothing[1]);
        var copy = new ProfileDTO { DeviceIndex = 0 };
        copy.MapFrom(store);
        using var writer = new StringWriter();
        serializer.Serialize(writer, copy);
        using var reader = new StringReader(writer.ToString());
        var result = (ProfileDTO)serializer.Deserialize(reader);
        Assert.AreEqual(expected, result.Ds3MotionSmoothingMs);
        Assert.IsFalse(result.Ds3AdaptiveSmoothing);
        new ProfileDTO { DeviceIndex = 0 }.MapTo(store);
        Assert.AreEqual(120, store.ds3MotionSmoothingMs[0]);
        Assert.IsTrue(store.ds3AdaptiveSmoothing[0]);
    }

    private static double Tilt(DS3PitchRollEstimator estimator, int ms, double angle,
        int smoothing = DS3PitchRollEstimator.DefaultSmoothingMs, bool adaptive = true, double magnitude = 1)
    {
        double radians = angle * Math.PI / 180;
        int rawX = (int)Math.Round(113 * magnitude * Math.Sin(radians));
        int rawY = (int)Math.Round(113 * magnitude * Math.Cos(radians));
        return estimator.Update(rawX * Gravity / 113, rawY * Gravity / 113, 0, (ulong)ms * 1000,
            1, smoothing, adaptive).Roll / (double)SixAxis.GYRO_RES_IN_DEG_SEC;
    }

    [TestMethod]
    [DataRow(5, 1)]
    [DataRow(-5, 4)]
    [DataRow(5, 8)]
    [DataRow(24, 4)]
    [DataRow(24, 8)]
    public void SlowQuantizedAimIsSteadierWithoutLosingTravel(int speed, int interval)
    {
        double Rms(int window)
        {
            var estimator = new DS3PitchRollEstimator();
            double error = 0, sum = 0;
            int n = 0;
            for (int time = 0; time < 2500; time += interval)
            {
                double rate = Tilt(estimator, time, speed * (time / 8 * 8 - 1200) / 1000.0, window);
                if (time < 500) continue;
                error += Math.Pow(rate - speed, 2);
                sum += rate;
                n++;
            }
            Assert.AreEqual(speed, sum / n, 0.5);
            return Math.Sqrt(error / n);
        }

        double off = Rms(0), medium = Rms(80), standard = Rms(DS3PitchRollEstimator.DefaultSmoothingMs), max = Rms(250);
        Console.WriteLine($"{speed} deg/s at {interval} ms, RMS for 0/80/{DS3PitchRollEstimator.DefaultSmoothingMs}/250 ms = {off:F2}/{medium:F2}/{standard:F2}/{max:F2}");
        Assert.IsTrue(standard < 2.5 && standard < off / 2);
        Assert.IsTrue(max < 1.5);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(4)]
    [DataRow(8)]
    public void AdaptiveFlickSpeedsUpAndStopsWithoutLosingOrReplayingAngle(int poll)
    {
        (double Speed, double Travel, double AfterStop) Run(bool adaptive)
        {
            var estimator = new DS3PitchRollEstimator();
            double speed = 0, distance = 0, tail = 0;
            for (int time = 0; time <= 1000; time += poll)
            {
                // 200 ms at 180 degrees/s, starting and ending at rest.
                double angle = 0.18 * Math.Clamp(time / 8 * 8 - 400, 0, 200);
                double rate = Tilt(estimator, time, angle, adaptive: adaptive);
                if (time == 440) speed = rate;
                distance += rate * poll / 1000;
                if (time >= 640) tail += Math.Abs(rate) * poll / 1000;
                if (time >= 736) Assert.AreEqual(0.0, rate);
            }
            return (speed, distance, tail);
        }
        var fixedWindow = Run(false);
        var fast = Run(true);
        Console.WriteLine($"Poll {poll} ms, speed at 40 ms {fixedWindow.Speed:F2} fixed, {fast.Speed:F2} adaptive. Travel {fast.Travel:F2}, tail {fast.AfterStop:F2}");
        Assert.IsTrue(fast.Speed > 140 && fast.Speed > 1.8 * fixedWindow.Speed);
        Assert.AreEqual(36, fast.Travel, 0.6);
        Assert.AreEqual(fixedWindow.Travel, fast.Travel, 0.2);
        Assert.IsTrue(fast.AfterStop < fixedWindow.AfterStop / 2);
    }

    [TestMethod]
    public void IrregularReportsAndDirectionChangesStayBoundedAndSettle()
    {
        var estimator = new DS3PitchRollEstimator();
        int[] steps = [1, 3, 5, 2, 7, 6, 8, 4, 3];
        double total = 0, last = 0;
        int i = 0, previous = 0;
        for (int t = 0; t <= 1500; t += steps[i++ % steps.Length])
        {
            int physical = t / 8 * 8;
            double angle = 0.12 * Math.Clamp(physical - 400, 0, 300) - 0.12 * Math.Clamp(physical - 700, 0, 300);
            total += last * (t - previous) / 1000;
            last = Tilt(estimator, t, angle);
            Assert.IsTrue(Math.Abs(last) < 250);
            if (t > 1140) Assert.AreEqual(0d, last);
            previous = t;
        }
        Console.WriteLine($"Reversal residual {total:F2} degrees");
        Assert.AreEqual(0d, total, 2.0);
    }

    [TestMethod]
    public void RestingMagnitudeTracksSlowChangesButRejectsJoltsAndRecovers()
    {
        var estimator = new DS3PitchRollEstimator();
        double travel = 0;
        for (int t = 0; t < 6000; t += 4)
        {
            double value = Tilt(estimator, t, t * 0.005, magnitude: 0.78 + t * 0.000075);
            // A slow turn can leave the same raw count for more than 100 ms.
            // Check net movement over each second, including the extremes of the range.
            travel += value * 0.004;
            if (t % 1000 == 996)
            {
                Assert.AreEqual(5d, travel, 1d);
                travel = 0;
            }
        }
        // Both lengths are plausible in isolation. The abrupt change is not tilt.
        Assert.AreEqual(0d, Tilt(estimator, 6000, 34, magnitude: 1.04));
        Assert.AreEqual(0d, Tilt(estimator, 6004, 30, magnitude: 1.23));
        for (int t = 6008; t < 6400; t += 4)
            Assert.AreEqual(0d, Tilt(estimator, t, 30, magnitude: 1.23));
        double final = 0;
        for (int t = 6400; t <= 6800; t += 4)
            final = Tilt(estimator, t, 30 + (t - 6400) * 0.02, magnitude: 1.23);
        Assert.IsTrue(final > 10);
    }

    [TestMethod]
    public void OneCountNoiseDoesNotTriggerFastSmoothingAtRest()
    {
        var adaptive = new DS3PitchRollEstimator();
        var fixedWindow = new DS3PitchRollEstimator();
        var random = new Random(937);
        int x = 0, y = 0;
        for (int time = 0; time < 4000; time++)
        {
            if (time % 8 == 0 && time > 200)
            {
                x = random.Next(-1, 2) * Gravity / 113;
                y = random.Next(-1, 2) * Gravity / 113;
            }
            ulong us = (ulong)time * 1000;
            var expected = fixedWindow.Update(x, Gravity + y, 0, us, 1, 100, false);
            Assert.AreEqual(expected, adaptive.Update(x, Gravity + y, 0, us, 1, 100, true));
        }
    }

    [TestMethod]
    public void ChangingSmoothingClearsPreviousMotionImmediately()
    {
        var estimator = new DS3PitchRollEstimator();
        for (int t = 0; t <= 400; t += 4) Tilt(estimator, t, t * 0.05, 250);
        Assert.AreEqual(0d, Tilt(estimator, 404, 20, 250, false));
        for (int t = 408; t <= 800; t += 4) Tilt(estimator, t, t * 0.05, 250, false);
        Assert.AreEqual(0d, Tilt(estimator, 804, 40, 0, false));
    }

    [TestMethod]
    public void DisablingEstimationClearsTheSamplingWindow()
    {
        var estimator = new DS3PitchRollEstimator();
        for (ulong time = 4000; time <= 16000; time += 4000)
            estimator.Update((int)(time / 200), Gravity, 0, time, 1);

        estimator.Reset();
        Assert.AreEqual((0, 0), estimator.Update(120, Gravity, 0, 20_000, 1));
    }
}
