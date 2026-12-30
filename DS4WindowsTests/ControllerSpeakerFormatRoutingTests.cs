using System.Reflection;
using System.Runtime.CompilerServices;
using Concentus;
using DS4Windows;
using DS4Windows.InputDevices;
using NAudio.Wave;

namespace DS4WindowsTests;

[TestClass]
[DoNotParallelize]
public class ControllerSpeakerFormatRoutingTests
{
    // Exercise the real managed routing, PCM callbacks, and codec entry points.
    // No Start(), endpoint activation, HID handle, broker, or helper is used.
    [TestMethod]
    public void SelectedAppWithVirtualDs4UsesFloat48ThroughPhysicalDualSenseOpus()
    {
        object[] arguments = { ProcessLoopbackWaveCapture.BuildEndpointId(1),
            ControllerAudioEndpointKind.DualShock4, null };
        using var capture = (IWaveIn)Method(typeof(DualSenseBluetoothSpeakerPassthrough),
            "CreateCapture", true).Invoke(null, arguments);
        Assert.IsInstanceOfType<ProcessLoopbackWaveCapture>(capture,
            "Chrome and other explicit app selections must win over the virtual pad's endpoint kind.");
        Assert.AreEqual(48000, capture.WaveFormat.SampleRate);
        Assert.AreEqual(2, capture.WaveFormat.Channels);
        Assert.AreEqual(WaveFormatEncoding.IeeeFloat, capture.WaveFormat.Encoding);

        using var fixture = new DualSenseFixture(null);
        var bridge = fixture.Bridge;
        Assert.IsNull(Get<object>(bridge, "directPcmRateConverter"),
            "Selected application audio must not inherit the virtual DS4's 32 kHz PCM converter.");
        var buffer = new BufferedWaveProvider(capture.WaveFormat) { ReadFully = false };
        Set(bridge, "capture", capture);
        Set(bridge, "captureBuffer", buffer);
        const int frames = 1024;
        float[] input = StereoFloat(frames);
        byte[] bytes = new byte[input.Length * sizeof(float)];
        Buffer.BlockCopy(input, 0, bytes, 0, bytes.Length);
        Method(bridge.GetType(), "Capture_DataAvailable").Invoke(bridge,
            new object[] { capture, new WaveInEventArgs(bytes, bytes.Length) });
        ISampleProvider decoded = buffer.ToSampleProvider();
        ISampleProvider stereo = (ISampleProvider)Method(bridge.GetType(), "ToStereo", true)
            .Invoke(null, new object[] { decoded });
        Assert.AreSame(decoded, stereo, "Stereo 48 kHz app PCM needs no channel or source-rate conversion.");
        Assert.AreEqual(48000, stereo.WaveFormat.SampleRate);
        float[] samples = new float[input.Length];
        Assert.AreEqual(samples.Length, stereo.Read(samples, 0, samples.Length));
        CollectionAssert.AreEqual(input, samples, "Float app samples were quantized or reinterpreted before encoding.");
        Method(bridge.GetType(), "AppendCaptureSamples").Invoke(bridge,
            new object[] { samples, samples.Length });
        Assert.AreEqual((long)frames, Get<long>(bridge, "captureInputFrames"));
        Assert.AreEqual(0L, Get<long>(bridge, "directPcmInputFrames"));
        AssertDecodableDualSenseFrame(bridge);
    }

    [TestMethod]
    [DataRow(480)]
    [DataRow(506)]
    [DataRow(508)]
    [DataRow(510)]
    [DataRow(511)]
    public void PacedLoopbackKeepsLiveStereoOnShortCallback(int available)
    {
        using var fixture = new DualSenseFixture(null);
        var bridge = fixture.Bridge;
        float[] ring = Get<float[]>(bridge, "captureRing");
        Set(bridge, "captureRingBufferedFrames", 1024);
        Assert.IsTrue(bridge.TryFillOutputFrame(true, out _, out int initialStretch));
        Assert.AreEqual(0, initialStretch);
        Set(bridge, "audioSegmentActive", true);
        int capacity = ring.Length / 2;
        int start = capacity - 73;
        Array.Fill(ring, float.NaN);
        for (int i = 0; i < available; i++)
        {
            int index = ((start + i) % capacity) * 2;
            ring[index] = (i + 1f) / available;
            ring[index + 1] = -ring[index];
        }
        Set(bridge, "captureRingReadIndex", start);
        Set(bridge, "captureRingBufferedFrames", available);
        Set(bridge, "lastSourcePcmTimestamp", System.Diagnostics.Stopwatch.GetTimestamp());
        Assert.IsTrue(bridge.TryFillOutputFrame(true, out int read, out int added));
        // WDL keeps look-ahead from the initial pull. The subsequent request
        // can be smaller than 512 even when the nominal clock is unchanged.
        int request = read + added;
        Assert.IsTrue(request >= 510 && request <= DualSenseSpeakerFrameResampler.MaximumInputFrames);
        Assert.AreEqual(Math.Min(request, available), read);
        Assert.AreEqual(Math.Max(0, request - available), added);
        Assert.AreEqual(available - read, Get<int>(bridge, "captureRingBufferedFrames"));
        Assert.AreEqual(read - 73, Get<int>(bridge, "captureRingReadIndex"));
        var input = Get<float[]>(bridge, "speakerResampleInput");
        for (int i = 0; i < read + added; i++)
        {
            float expected = (1f + (read - 1f) * i / (request - 1)) / available;
            Assert.AreEqual(expected, input[2 * i], 0.000001f);
            Assert.AreEqual(-expected, input[2 * i + 1], 0.000001f);
        }
        var output = Get<float[]>(bridge, "frame");
        Assert.IsTrue(output.All(float.IsFinite));
        Assert.IsTrue(output[^2] > 0.95f && output[^1] < -0.95f);
        Assert.IsFalse(bridge.TryFillOutputFrame(true, out _, out _));
    }

    [TestMethod]
    public void LoopbackReserveSlewsOnlyDuringLivePressureAndReleases()
    {
        var reserve = new DualSenseBluetoothSpeakerPassthrough.LoopbackReserve();
        const double step = 1.0 / (8 * 512);
        Assert.AreEqual(0d, reserve.Advance(656, true));
        Assert.AreEqual(step, reserve.Advance(655, true));
        for (int i = 2; i <= 10; i++)
            Assert.AreEqual(Math.Min(i, 8) * step, reserve.Advance(952, true));
        for (int i = 7; i >= 0; i--)
            Assert.AreEqual(i * step, reserve.Advance(952, true));
        for (int i = 1; i <= 1000; i++)
            Assert.AreEqual(Math.Min(i, 8) * step, reserve.Advance(520, true));
        Assert.AreEqual(7 * step, reserve.Advance(1440, true));
        Assert.AreEqual(0d, reserve.Advance(600, false));
        Assert.AreEqual(step, reserve.Advance(600, true));
        Assert.AreEqual(0d, reserve.Advance(479, true));
        Assert.AreEqual(0d, reserve.Advance(952, true));
    }

    [TestMethod]
    [DataRow(460)]
    [DataRow(472)]
    public void LoopbackBuildsReserveBeforeLateCallback(int lowPoint)
    {
        // On the recorded game and idle traces the next pull found only 460
        // and 472 frames. Start with the same nominal supply and a low-water
        // warning once per 15 packets, as 480-frame callbacks slip in phase.
        using var fixture = new DualSenseFixture(null);
        var bridge = fixture.Bridge;
        Array.Fill(Get<float[]>(bridge, "captureRing"), 0.25f);
        // Prime WDL's look-ahead before measuring steady-state demand.
        Set(bridge, "captureRingBufferedFrames", 1024);
        Assert.IsTrue(bridge.TryFillOutputFrame(true, out _, out _));
        Set(bridge, "audioSegmentActive", true);
        int saved = 0;
        for (int i = 0; i < 120; i++)
        {
            int buffered = 512 + (14 - i % 15) * 32 + saved;
            Set(bridge, "captureRingBufferedFrames", buffered);
            Set(bridge, "lastSourcePcmTimestamp", System.Diagnostics.Stopwatch.GetTimestamp());
            Assert.IsTrue(bridge.TryFillOutputFrame(true, out int read, out int added));
            Assert.AreEqual(0, added);
            saved += 512 - read;
        }
        // Include the independent drift correction (up to 0.512 frames per
        // packet) and one frame for fractional phase in the upper bound.
        double maxSaved = 120 * (1 + 512 * DualSenseBluetoothSpeakerPassthrough.CaptureClockMaximumCorrection);
        Assert.IsTrue(saved >= 53 && saved <= Math.Ceiling(maxSaved), $"Saved {saved} frames");
        Set(bridge, "captureRingBufferedFrames", lowPoint + saved);
        Set(bridge, "lastSourcePcmTimestamp", System.Diagnostics.Stopwatch.GetTimestamp());
        Assert.IsTrue(bridge.TryFillOutputFrame(true, out _, out int extra));
        Assert.AreEqual(0, extra);
        Assert.IsTrue(Get<float[]>(bridge, "frame").All(value => Math.Abs(value - 0.25f) < 0.0001f));
        Method(bridge.GetType(), "ResetCapturePipelineAtSegmentBoundary").Invoke(bridge, null);
        Assert.AreEqual(0d, Get<DualSenseBluetoothSpeakerPassthrough.LoopbackReserve>(bridge, "loopbackReserve").Trim);
    }

    [TestMethod]
    [DataRow(438)]
    [DataRow(465)]
    [DataRow(406)]
    [DataRow(278)]
    [DataRow(388)]
    [DataRow(363)]
    public void LiveShortageAcceptsOneLateCallbackWithoutReplacingThePartialSamples(int partial)
    {
        using var fixture = new DualSenseFixture(null);
        var bridge = fixture.Bridge;
        var append = (Action<float[], int>)Method(bridge.GetType(), "AppendCaptureSamples")
            .CreateDelegate(typeof(Action<float[], int>), bridge);
        float[] first = Enumerable.Repeat(0.25f, partial * 2).ToArray();
        float[] next = Enumerable.Repeat(-0.25f, 480 * 2).ToArray();
        Set(bridge, "capturePrimed", true);
        Set(bridge, "audioSegmentActive", true);
        Set(bridge, "lastRawAudibleTimestamp", System.Diagnostics.Stopwatch.GetTimestamp());
        append(first, first.Length);
        // DEATHLOOP: 438 frames, then 480 more just 86 us after the
        // whole-ms wait ended. Recheck a stale signal on the same deadline.
        const long deadline = 19_500;
        Assert.AreEqual(3_000, DualSenseBluetoothSpeakerPassthrough.LoopbackWaitMicroseconds(
            partial, 10_625, deadline, 1_000_000, precise: true));
        Assert.AreEqual(848, DualSenseBluetoothSpeakerPassthrough.LoopbackWaitMicroseconds(
            partial, 13_652, deadline, 1_000_000, precise: true));
        Assert.AreEqual(762, DualSenseBluetoothSpeakerPassthrough.LoopbackWaitMicroseconds(
            partial, 13_738, deadline, 1_000_000, precise: true));
        append(next, next.Length);
        Assert.AreEqual(0, DualSenseBluetoothSpeakerPassthrough.LoopbackWaitMicroseconds(
            partial + 480, 13_738, deadline, 1_000_000, precise: true));
        Assert.IsTrue(bridge.TryFillOutputFrame(true, out int used, out int interpolated));
        Assert.AreEqual(0, interpolated);
        Assert.AreEqual(partial + 480 - used, Get<int>(bridge, "captureRingBufferedFrames"));
        float[] frame = Get<float[]>(bridge, "frame");
        Assert.IsTrue(frame[48] > .2f && frame[^10] < -.2f);
        Assert.IsTrue(frame.All(float.IsFinite));
    }

    [TestMethod]
    [DataRow(1920, 480, true, false, false, 0)]
    [DataRow(1454, 480, true, false, false, 0)]
    [DataRow(1170, 960, true, false, false, 0)]
    [DataRow(1921, 480, true, false, false, 961)]
    [DataRow(1920, 481, true, false, false, 961)]
    [DataRow(1454, 480, false, false, false, 494)]
    [DataRow(1454, 480, true, true, false, 494)]
    [DataRow(1454, 480, true, false, true, 494)]
    [DataRow(1454, 2048, true, false, false, 2062)]
    public void OnlyOneImminentLivePullMayStraddleTheFortyMillisecondCeiling(
        int before, int incoming, bool paced, bool stalledBeforeAppend, bool stalledBeforeRead, int discarded)
    {
        using var fixture = new DualSenseFixture(null);
        var b = fixture.Bridge;
        var append = (Action<float[], int>)Method(b.GetType(), "AppendCaptureSamples")
            .CreateDelegate(typeof(Action<float[], int>), b);
        var samples = new float[incoming * 2];
        Set(b, "audioSegmentActive", true);
        Set(b, "capturePrimed", true);
        Set(b, "captureRingBufferedFrames", 1200);
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        Set(b, "lastSourcePcmTimestamp", now);
        Assert.IsTrue(b.TryFillOutputFrame(paced, out _, out _));
        Assert.AreEqual(paced, Get<long>(b, "lastLiveLoopbackPullQpc") > 0);
        Set(b, "captureRingBufferedFrames", before);
        if (stalledBeforeAppend) Set(b, "lastLiveLoopbackPullQpc", 1L);
        append(samples, samples.Length);
        Assert.IsTrue(Get<int>(b, "captureRingBufferedFrames") <= 2400);
        if (stalledBeforeRead) Set(b, "lastLiveLoopbackPullQpc", 1L);
        Assert.IsTrue(b.TryFillOutputFrame(paced, out int used, out int extra));
        Assert.AreEqual((long)discarded, Get<long>(b, "captureLatencyDiscardFrames"));
        Assert.AreEqual(0, extra);
        Assert.AreEqual(before + incoming - discarded - used, Get<int>(b, "captureRingBufferedFrames"));
        Assert.IsTrue(Get<int>(b, "captureRingBufferedFrames") <= 1920);
    }

    [TestMethod]
    public void PacedLoopbackPreservesTenMinutesOfContiguousCallbacksWithoutDrift()
    {
        using var fixture = new DualSenseFixture(null);
        var bridge = fixture.Bridge;
        Array.Fill(Get<float[]>(bridge, "captureRing"), 0.25f);
        Set(bridge, "capturePrimed", true);
        Set(bridge, "audioSegmentActive", true);
        int level = 960;
        int stretch = 0;
        var type = typeof(DualSenseBluetoothSpeakerPassthrough);
        var buffered = type.GetField("captureRingBufferedFrames", BindingFlags.NonPublic | BindingFlags.Instance);
        var recent = type.GetField("lastSourcePcmTimestamp", BindingFlags.NonPublic | BindingFlags.Instance);
        // 15 reports per 16 Windows callbacks. Sweep callback phasing
        // by withholding one callback periodically and releasing it next tick.
        const int pulls = 15 * 3750;
        int pending = 0;
        for (int i = 0; i < pulls; i++)
        {
            level += (i % 15 == 14 ? 960 : 480) + pending;
            pending = i % 997 == 0 ? 480 : 0;
            level -= pending;
            Assert.IsTrue(level <= 1920, $"Exceeded 40 ms at pull {i}");
            buffered.SetValue(bridge, level);
            recent.SetValue(bridge, System.Diagnostics.Stopwatch.GetTimestamp());
            Assert.IsTrue(bridge.TryFillOutputFrame(true, out int read, out int added), $"Fade at pull {i}");
            level -= read;
            stretch += added;
        }
        Assert.IsTrue(level >= 480 && level <= 1440, $"Ending reserve {level}");
        Assert.IsTrue(stretch < 480, $"Added {stretch} frames");
    }

    [TestMethod]
    [DataRow(460, true, true, true, true, false)]
    [DataRow(472, true, true, true, true, false)]
    [DataRow(479, true, true, true, true, false)]
    [DataRow(508, false, true, true, true, false)]
    [DataRow(508, true, false, true, true, false)]
    [DataRow(508, true, true, false, true, false)]
    [DataRow(508, true, true, true, false, false)]
    [DataRow(508, true, true, true, true, true)]
    public void LoopbackLeavesPartialSamplesOnRealUnderrunOrTransition(int count, bool paced,
        bool primed, bool playing, bool recent, bool fading)
    {
        using var fixture = new DualSenseFixture(null);
        var bridge = fixture.Bridge;
        Set(bridge, "captureRingBufferedFrames", count);
        Set(bridge, "capturePrimed", primed);
        Set(bridge, "audioSegmentActive", playing);
        Set(bridge, "fadeInAfterCaptureUnderrun", fading);
        Set(bridge, "lastSourcePcmTimestamp", recent ? System.Diagnostics.Stopwatch.GetTimestamp() : 0L);
        Assert.IsFalse(bridge.TryFillOutputFrame(paced, out int read, out int added));
        Assert.AreEqual(0, read);
        Assert.AreEqual(0, added);
        Assert.AreEqual(count, Get<int>(bridge, "captureRingBufferedFrames"));
    }

    [TestMethod]
    public void VirtualDs4Headset320FrameCallbacksConvertOnceTo48WithoutPhaseLoss()
    {
        const int callbackFrames = 320;
        const int callbackCount = 1000;
        using var fixture = new DualSenseFixture(CreateDs4Source());
        AssertDs4ToDualSenseSourceFormat(fixture);
        byte[] pcm = StereoPcm16(callbackFrames * callbackCount);
        var receive = DirectReceiver(fixture.Bridge);
        for (int callback = 0; callback < callbackCount; callback++)
            receive(fixture.Output, pcm, callback * callbackFrames * 4,
                callbackFrames * 4, callback + 1L);

        Assert.AreEqual((long)callbackFrames * callbackCount,
            Get<long>(fixture.Bridge, "directPcmInputFrames"));
        Assert.AreEqual((long)callbackFrames * callbackCount * 3 / 2 - 1,
            Get<long>(fixture.Bridge, "directPcmOutputFrames"),
            "Continuous 320-frame callbacks must retain fractional phase, not lose 64 staged frames per callback.");
        Assert.AreEqual(0L, Get<long>(fixture.Bridge, "captureOverflowFrames"),
            "This is normal source conversion, not overflow/discontinuity recovery.");
        Assert.AreEqual(callbackCount, Get<long>(fixture.Bridge, "directPcmCallbacks"));
        AssertDecodableDualSenseFrame(fixture.Bridge);
    }

    [TestMethod]
    public void VirtualDs4CallbacksAtEveryStagingBoundaryMatchOneContinuousConversion()
    {
        const int frames = 256 * 256;
        byte[] pcm = StereoPcm16(frames);
        using var fixture = new DualSenseFixture(CreateDs4Source());
        var receive = DirectReceiver(fixture.Bridge);
        int offsetFrames = 0;
        int chunkFrames = 1;
        long callback = 0;
        // Covers every 1..257-frame callback length, including both sides of
        // the converter's 256-frame staging boundary, repeatedly without reset.
        while (offsetFrames < frames)
        {
            int count = Math.Min(chunkFrames, frames - offsetFrames);
            receive(fixture.Output, pcm, offsetFrames * 4, count * 4, ++callback);
            offsetFrames += count;
            chunkFrames = chunkFrames == 257 ? 1 : chunkFrames + 1;
        }

        var reference = new DualSensePcm16SourceRateConverter(32000, 48000);
        float[] expected = new float[reference.GetMaximumOutputFrames(frames) * 2];
        int produced = reference.Convert(pcm, 0, pcm.Length, expected);
        Assert.AreEqual(frames * 3 / 2 - 1, produced);
        Assert.AreEqual((long)produced, Get<long>(fixture.Bridge, "directPcmOutputFrames"));
        Assert.AreEqual(produced, Get<int>(fixture.Bridge, "captureRingBufferedFrames"));
        Assert.AreEqual(0L, Get<long>(fixture.Bridge, "captureOverflowFrames"));
        float[] actual = Get<float[]>(fixture.Bridge, "captureRing");
        for (int sample = 0; sample < produced * 2; sample++)
            Assert.AreEqual(expected[sample], actual[sample], 0.0f,
                "The real callback route reset, duplicated, or converted PCM twice at sample " + sample);
        AssertDecodableDualSenseFrame(fixture.Bridge);
    }

    [TestMethod]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "MSTEST0032", Justification = "Intentional protocol/default contract assertion; changing the pinned constant must fail this test.")]
    public void PhysicalDs4Keeps32KhzVirtualSourceAndExisting16KhzBluetoothSbc()
    {
        ViiperOutDevice output = CreateDs4Source();
        Assert.AreEqual(32000, output.DirectSpeakerPcmSampleRate);
        Assert.AreEqual(32000, DualShock4BluetoothAudioProtocol.SpeakerSampleRate);
        var hid = (HidDevice)RuntimeHelpers.GetUninitializedObject(typeof(HidDevice));
        var device = new DS4Device(hid, "DS4 source-format regression");
        var bridge = new DualShock4BluetoothSpeakerPassthrough(device, 255,
            DualSenseSpeakerCompression.Off, 0, string.Empty,
            ControllerAudioEndpointKind.DualShock4, output);
        try
        {
            Assert.AreEqual(32000, Get<int>(bridge, "directSpeakerSampleRate"));
            byte[] pcm = StereoPcm16(320);
            Method(bridge.GetType(), "DirectSpeakerPcmReceived").Invoke(bridge,
                new object[] { output, pcm, pcm.Length });
            Assert.AreEqual(160L, Get<long>(bridge, "directDriftInputFrames"),
                "The established physical DS4 Bluetooth route downsamples the 32 kHz headset source by two.");
            var encoded = Get<Queue<byte[]>>(bridge, "encodedFrames");
            Assert.IsTrue(encoded.Count > 0, "The real DS4 callback must produce an SBC frame.");
            foreach (byte[] frame in encoded)
            {
                Assert.AreEqual(109, frame.Length);
                Assert.AreEqual((byte)0x9C, frame[0]);
                Assert.AreEqual(0, frame[1] >> 6,
                    "The existing DS4 realtime transport intentionally uses 16 kHz SBC; DS5 format work must not change it.");
            }
            Assert.IsNull(Get<object>(bridge, "worker"));
            Assert.IsNull(Get<object>(bridge, "speakerWriteHandle"));
        }
        finally
        {
            // Start was never called. Dispose's production retirement path may
            // attempt a final physical disable, so release only these two
            // constructor-owned managed wait handles in this hardware-free test.
            Get<AutoResetEvent>(bridge, "captureAvailable").Dispose();
            Get<ManualResetEvent>(bridge, "stoppingSignal").Dispose();
        }
    }

    private static void AssertDs4ToDualSenseSourceFormat(DualSenseFixture fixture)
    {
        Assert.AreEqual(32000, fixture.Output.DirectSpeakerPcmSampleRate);
        Assert.AreEqual(32000, Get<int>(fixture.Bridge, "directSpeakerSampleRate"));
        var converter = Get<DualSensePcm16SourceRateConverter>(fixture.Bridge, "directPcmRateConverter");
        Assert.AreEqual(32000, converter.SourceSampleRate);
        Assert.AreEqual(48000, converter.OutputSampleRate);
        Assert.IsFalse(Get<bool>(fixture.Bridge, "directSpeakerUsesV5Source"));
        Assert.IsNull(Get<object>(fixture.Bridge, "directV5FrameResampler"));
        Assert.IsNotNull(Get<object>(fixture.Bridge, "directSpeakerFrameResampler"),
            "The following stage reconciles speaker clocks, not another 32→48 kHz conversion.");
        Assert.IsNull(Get<object>(fixture.Bridge, "capture"), "Direct DS4 headset PCM must not open loopback capture.");
    }

    private static void AssertDecodableDualSenseFrame(DualSenseBluetoothSpeakerPassthrough bridge)
    {
        Assert.IsTrue(bridge.TryFillOutputFrame(false, out int consumed, out int interpolated));
        Assert.IsTrue(consumed > 0);
        Assert.AreEqual(0, interpolated);
        Assert.AreEqual(480 * 2, Get<float[]>(bridge, "frame").Length);
        using var encoder = DualSenseBluetoothSpeakerPassthrough.CreateSpeakerOpusEncoder();
        Set(bridge, "opusEncoder", encoder);
        Assert.IsTrue((bool)Method(bridge.GetType(), "EncodeCurrentFrame").Invoke(bridge, null));
        byte[] packet = Get<byte[]>(bridge, "opusFrame");
        Assert.AreEqual(200, packet.Length);
        using var decoder = OpusCodecFactory.CreateDecoder(48000, 2);
        float[] decoded = new float[480 * 2];
        Assert.AreEqual(480, decoder.Decode(packet.AsSpan(), decoded.AsSpan(), 480, false));
        Assert.IsTrue(decoded.Any(value => Math.Abs(value) > 0.0001f),
            "The format route must encode the supplied audio, not a silent carrier.");
        Set(bridge, "opusEncoder", null);
    }

    private static Action<ViiperOutDevice, byte[], int, int, long> DirectReceiver(object bridge) =>
        (Action<ViiperOutDevice, byte[], int, int, long>)Method(bridge.GetType(),
            "ProcessDirectSpeakerPcmLocked").CreateDelegate(
                typeof(Action<ViiperOutDevice, byte[], int, int, long>), bridge);

    private static ViiperOutDevice CreateDs4Source()
    {
        // Only the real format getters and safe event removal are needed.
        // A disconnected fixture must not allocate/start a broker or USB pad.
        var output = (ViiperOutDevice)RuntimeHelpers.GetUninitializedObject(typeof(ViiperOutDevice));
        Set(output, "viiperType", ViiperVirtualDeviceType.DualShock4);
        Set(output, "connected", true);
        Set(output, "activeStreamSupportsDirectSpeaker", true);
        Set(output, "virtualSpeakerSubscriberLock", new object());
        return output;
    }

    private static float[] StereoFloat(int frames)
    {
        float[] samples = new float[frames * 2];
        for (int frame = 0; frame < frames; frame++)
        {
            samples[frame * 2] = (float)(0.3 * Math.Sin(frame * 0.071));
            samples[frame * 2 + 1] = (float)(0.2 * Math.Sin(frame * 0.117));
        }
        return samples;
    }

    private static byte[] StereoPcm16(int frames)
    {
        byte[] bytes = new byte[frames * 4];
        for (int sample = 0; sample < frames * 2; sample++)
        {
            short value = (short)(Math.Sin(sample * 0.071) * 12000);
            bytes[sample * 2] = (byte)value;
            bytes[sample * 2 + 1] = (byte)(value >> 8);
        }
        return bytes;
    }

    private sealed class DualSenseFixture : IDisposable
    {
        public ViiperOutDevice Output { get; }
        public DualSenseBluetoothSpeakerPassthrough Bridge { get; }
        public DualSenseFixture(ViiperOutDevice output)
        {
            Output = output;
            var hid = (HidDevice)RuntimeHelpers.GetUninitializedObject(typeof(HidDevice));
            var device = new DualSenseDevice(hid, "Speaker format regression");
            const string traceVariable = "DS4WINDOWS_DUALSENSE_PCM_TRACE_DIRECTORY";
            string oldTrace = Environment.GetEnvironmentVariable(traceVariable);
            try
            {
                Environment.SetEnvironmentVariable(traceVariable, null);
                Bridge = new DualSenseBluetoothSpeakerPassthrough(device, 255,
                    DualSenseSpeakerCompression.Off, 0, string.Empty,
                    ControllerAudioEndpointKind.DualShock4, output);
            }
            finally { Environment.SetEnvironmentVariable(traceVariable, oldTrace); }
        }
        public void Dispose() => Bridge.Dispose();
    }

    private static MethodInfo Method(Type type, string name, bool isStatic = false) =>
        type.GetMethod(name, BindingFlags.NonPublic | (isStatic ? BindingFlags.Static : BindingFlags.Instance)) ??
        throw new InvalidOperationException("Missing managed route method " + name);
    private static void Set(object target, string name, object value) => Field(target, name).SetValue(target, value);
    private static T Get<T>(object target, string name) => (T)Field(target, name).GetValue(target);
    private static FieldInfo Field(object target, string name)
    {
        for (Type type = target.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            if (field != null) return field;
        }
        throw new InvalidOperationException("Missing managed route field " + name);
    }
}
