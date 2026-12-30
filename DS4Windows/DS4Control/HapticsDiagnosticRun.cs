using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using DS4Windows.InputDevices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace DS4Windows;

internal sealed class HapticsDiagnosticRun
{
    private readonly CancellationTokenSource cancellation = new();
    private readonly Task observations;
    private readonly int slot;
    private readonly int virtualPort;
    private readonly string model;
    private readonly string connection;
    private readonly int initialBattery;
    private string endpointStatus = "Virtual audio endpoint unavailable.";
    internal HapticsTimingTrace Trace { get; }
    private enum ProbeStep { None, Locate, Format, Initialize, Prime, Start, Stream, Drain, Stop, Finished }
    private ProbeStep probeStep;
    private string probeStatus = "Game capture";
    private string probeFormat = "Unavailable";

    private readonly string discoveryAtStart;
    private readonly DualSenseDevice controller;
    private readonly bool bluetooth;
    private readonly byte requestedDepth;
    private readonly HapticsCounters before;
    private readonly Func<System.Text.Json.JsonElement> readPlayback;
    internal HapticsResult Result { get; private set; }

    internal static bool NeedsEndpointLoopback(bool pulse, bool gamepadOnly) => pulse && !gamepadOnly;

    internal HapticsDiagnosticRun(int slot, DualSenseDevice device, int virtualPort, bool experiment, bool pulse,
        byte? depth = null, bool viiperRecovery = false, ViiperOutDevice output = null,
        bool observeReturn = false, string discovery = "unknown")
    {
        if (depth is byte forced && !DualSenseBluetoothPlayout.Valid(forced)) throw new ArgumentOutOfRangeException(nameof(depth));
        controller = device;
        bool gamepadOnly = output?.IsGamepadOnly == true;
        readPlayback = gamepadOnly ? null : output?.BindPlaybackDiagnostics();
        bluetooth = device.getConnectionType() == ConnectionType.BT;
        requestedDepth = bluetooth ? depth ?? Global.BluetoothPlaybackDepth : DualSenseBluetoothPlayout.Safe;
        before = HapticsCounters.Read(device, bluetooth);
        this.slot = slot;
        // A gamepad still has a USB/IP port, but there is no audio interface
        // to probe there. Keep input and system timing available for comparison.
        this.virtualPort = gamepadOnly ? -1 : virtualPort;
        model = device.HapticsDiagnosticIdentity;
        connection = device.getConnectionType().ToString();
        initialBattery = device.Battery;
        discoveryAtStart = discovery;
        Trace = HapticsTimingTrace.Start(experiment && bluetooth ? slot : -1,
            viiperRecovery && bluetooth && Global.SkipDelayedControllerMedia ? slot : -1,
            observeReturn && bluetooth && depth.HasValue);
        if (bluetooth && depth.HasValue)
            device.SelectDiagnosticPlayout(Trace.Window, requestedDepth);
        Trace.Record(Stopwatch.GetTimestamp(), HapticsTimingTrace.Stage.ControllerMode, slot,
            initialBattery, this.virtualPort >= 0 ? 1 : 0, gamepadOnly ? 1 : 0);
        // When troubleshooting real playback, a second loopback client can
        // change the Windows mix. Only a timed pulse needs that loopback
        // as its reference for the motion-onset calculation.
        if (!NeedsEndpointLoopback(pulse, gamepadOnly))
        {
            endpointStatus = gamepadOnly
                ? "Gamepad-only test. No virtual playback, microphone or audio-based vibration."
                : "Passive playback. Extra virtual endpoint loopback disabled.";
            observations = Task.Run(ObserveSystemAsync);
        }
        else observations = Task.WhenAll(Task.Run(ObserveSystemAsync), Task.Run(ObserveEndpointAsync));
    }

    private async Task ObserveSystemAsync()
    {
        try
        {
            using var monitor = new HapticsSystemTelemetry();
            await monitor.CaptureAsync(Trace, slot, cancellation.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
    }

    private async Task ObserveEndpointAsync()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            using var endpoint = DualSenseUsbHapticsPassthrough.FindVirtualEndpoint(enumerator, virtualPort);
            if (endpoint == null) return;
            using var capture = new EndpointLoopback(endpoint);
            if (capture.WaveFormat.Channels != 4) { endpointStatus = "Virtual endpoint is not four-channel."; return; }
            long frame = 0;
            capture.DataAvailable += (_, data) =>
            {
                Trace.ObserveUsb(HapticsTimingTrace.Stage.VirtualEndpoint, slot, Stopwatch.GetTimestamp(),
                    data.Buffer.AsSpan(0, data.BytesRecorded), capture.WaveFormat, 0, frame);
                frame += data.BytesRecorded / capture.WaveFormat.BlockAlign;
            };
            var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            capture.RecordingStopped += (_, args) =>
            {
                if (args.Exception != null)
                    endpointStatus = $"Loopback stopped with {args.Exception.GetType().Name}.";
                ended.TrySetResult();
            };
            capture.StartRecording();
            endpointStatus = $"Capturing virtual endpoint levels ({capture.WaveFormat.SampleRate} Hz).";
            try
            {
                await ended.Task.WaitAsync(TimeSpan.FromSeconds(HapticsTimingTrace.DurationSeconds), cancellation.Token).ConfigureAwait(false);
            }
            catch (TimeoutException) { }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
            finally
            {
                capture.StopRecording();
                try { await ended.Task.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false); }
                catch (TimeoutException) { }
            }
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException or System.Runtime.InteropServices.COMException)
        { endpointStatus = $"Virtual endpoint capture unavailable ({error.GetType().Name})."; }
    }

    // Render the actual endpoint mix format. WasapiOut can ask Windows to
    // resample/remap the plain four-channel float provider before playback.
    // Never fall back to system speakers or change a Windows audio setting.
    internal Task<string> PlayProbeAsync() => Task.Run(() =>
    {
        try
        {
            PlayProbe();
            probeStep = ProbeStep.Finished;
            probeStatus = "Playback completed";
            return null;
        }
        catch (Exception error)
        {
            probeStatus = Failure(probeStep.ToString(), error);
            Trace.Record(Stopwatch.GetTimestamp(), HapticsTimingTrace.Stage.ProbeFailure,
                slot, (int)probeStep, error.HResult);
            return probeStatus;
        }
    });

    // Avoid putting exception text containing paths or endpoint IDs in exports.
    internal static string Failure(string step, Exception error) =>
        $"{step} failed ({error.GetType().Name}, 0x{error.HResult:X8})";

    private void PlayProbe()
    {
        probeStep = ProbeStep.Locate;
        using var enumerator = new MMDeviceEnumerator();
        using var endpoint = DualSenseUsbHapticsPassthrough.FindVirtualEndpoint(enumerator, virtualPort);
        if (endpoint == null) throw new InvalidOperationException("No matching virtual audio device.");
        probeStep = ProbeStep.Format;
        using var client = endpoint.AudioClient;
        var mix = client.MixFormat;
        var format = DualSenseUsbHapticsPlayback.Standard(mix);
        probeFormat = $"{format.Channels} channels, {format.SampleRate} Hz, {format.Encoding} {format.BitsPerSample} bit";
        DualSenseUsbHapticsPlayback.Validate(format);
        if (mix.BlockAlign != format.BlockAlign) throw new NotSupportedException();
        probeStep = ProbeStep.Initialize;
        client.Initialize(AudioClientShareMode.Shared, AudioClientStreamFlags.None,
            TimeSpan.FromMilliseconds(40).Ticks, 0, mix, Guid.Empty);
        using var render = client.AudioRenderClient;
        int capacity = client.BufferSize;
        var source = new PulseSource(format, Trace, slot);
        var samples = new float[capacity * 4];
        var bytes = new byte[capacity * format.BlockAlign];
        int remaining = 8 * format.SampleRate;
        void Fill(int requested)
        {
            int frames = source.Render(samples, bytes, format, Math.Min(requested, remaining));
            if (frames <= 0) throw new InvalidOperationException("Empty output buffer.");
            IntPtr dest = render.GetBuffer(frames);
            try { Marshal.Copy(bytes, 0, dest, frames * format.BlockAlign); }
            catch { render.ReleaseBuffer(0, AudioClientBufferFlags.Silent); throw; }
            render.ReleaseBuffer(frames, AudioClientBufferFlags.None);
            remaining -= frames;
        }

        probeStep = ProbeStep.Prime;
        Fill(capacity);
        probeStep = ProbeStep.Start;
        client.Start();
        try
        {
            var elapsed = Stopwatch.StartNew();
            while (true)
            {
                probeStep = remaining == 0 ? ProbeStep.Drain : ProbeStep.Stream;
                cancellation.Token.ThrowIfCancellationRequested();
                if (elapsed.Elapsed > TimeSpan.FromSeconds(15)) throw new TimeoutException();
                int pending = client.CurrentPadding;
                if (remaining == 0 && pending == 0) break;
                if (remaining > 0 && pending < capacity) Fill(capacity - pending);
                Thread.Sleep(2);
            }
            probeStep = ProbeStep.Stop;
        }
        finally { client.Stop(); }
    }

    internal async Task SaveAsync(string path)
    {
        Trace.Stop(Stopwatch.GetTimestamp());
        cancellation.Cancel();
        try { await observations.ConfigureAwait(false); }
        catch (Exception error) { endpointStatus += " " + Failure("Observation", error); }
        await Task.Run(() =>
        {
            string playback = Trace.ImportPlayback(slot, readPlayback);
            Trace.Save(path);
            Result = Trace.Analyze(Path.GetFileNameWithoutExtension(path), bluetooth, requestedDepth,
                HapticsCounters.Read(controller, bluetooth).Since(before),
                probeStep is not (ProbeStep.None or ProbeStep.Finished));
            File.WriteAllText(Path.ChangeExtension(path, ".txt"),
                $"DS4Windows {typeof(HapticsDiagnosticRun).Assembly.GetName().Version}; preview issue #164\n" +
                $"Windows {Environment.OSVersion.Version}; logical processors {Environment.ProcessorCount}\n" +
                $"Physical controller {model}; transport {connection}; controller slot {slot + 1}; initial battery {initialBattery}%\n" +
                $"Switch 2 discovery at start {discoveryAtStart}, suppressed for session {BluetoothDeliveryDiagnostics.SuppressDiscovery}. " +
                $"Media priority {BluetoothDeliveryDiagnostics.ReserveMedia}. Startup reserve {BluetoothDeliveryDiagnostics.StartupReserve}. Observing return to settings {Trace.ObservingReturn}.\n" +
                $"Virtual endpoint: {endpointStatus}\n" +
                $"Rear mode: {(Trace.ExperimentEnabled ? "Experimental low latency" : "Standard")}\n" +
                $"Probe: {probeStatus}. Format: {probeFormat}.\n" +
                playback + "\n" + Trace.PlaybackSessionSummary(slot) + "\n" + Result.Details +
                $"Bundled VIIPER {ViiperSetupManager.SupportedViiperReleaseTag}\n" +
                $"Bluetooth adapters (model | driver | date):\n{HapticsSystemTelemetry.DescribeBluetoothDrivers()}\n" +
                "Game process sampling covers Phantom Blade Zero, DEATHLOOP and Returnal in the foreground. Negative metrics are unavailable.\n" +
                "HID completion is the observed Windows completion, not physical vibration or a radio acknowledgment.\n" +
                "Numeric signal levels, motion and timing only. The optional external phone recording is separate.\n");
        }).ConfigureAwait(false);
    }

    internal static string Export(string directory)
    {
        string path = directory + ".zip";
        string staging = path + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            using (var zip = ZipFile.Open(staging, ZipArchiveMode.Create))
            {
                string report = Path.Combine(directory, "comparison.csv");
                if (File.Exists(report)) zip.CreateEntryFromFile(report, "comparison.csv");
                foreach (string file in Directory.EnumerateFiles(directory, "run-*"))
                {
                    if (Path.GetExtension(file) is ".csv" or ".txt")
                        zip.CreateEntryFromFile(file, Path.GetFileName(file), CompressionLevel.Fastest);
                }
            }
            File.Move(staging, path, overwrite: true);
            return path;
        }
        finally { File.Delete(staging); }
    }

    private sealed class EndpointLoopback : WasapiCapture
    {
        internal EndpointLoopback(MMDevice endpoint) : base(endpoint, true, 15) { }
        protected override AudioClientStreamFlags GetAudioClientStreamFlags() =>
            AudioClientStreamFlags.Loopback | base.GetAudioClientStreamFlags();
    }

    internal sealed class PulseSource : WaveProvider32
    {
        private readonly HapticsTimingTrace trace;
        private readonly int slot;
        private int frame;
        private int lastBurst = -1;

        internal PulseSource(WaveFormat endpoint, HapticsTimingTrace trace, int slot)
            : base(endpoint.SampleRate, 4)
        {
            if (endpoint.Channels != 4)
                throw new InvalidOperationException("The virtual DualSense endpoint must expose four channels.");
            this.trace = trace;
            this.slot = slot;
        }

        internal int Render(float[] samples, byte[] bytes, WaveFormat format, int frames)
        {
            int count = Read(samples, 0, frames * 4);
            int stride = format.BitsPerSample / 8;
            for (int i = 0; i < count; i++)
                DualSenseUsbHapticsPlayback.StoreSample(bytes, i * stride, samples[i], format);
            return count / 4;
        }

        public override int Read(float[] buffer, int offset, int count)
        {
            int rate = WaveFormat.SampleRate;
            int frames = Math.Min(count / 4, 8 * rate - frame);
            Array.Clear(buffer, offset, frames * 4);
            for (int i = 0; i < frames; i++, frame++)
            {
                if (frame < rate) continue;
                int burst = (frame - rate) / (2 * rate);
                int position = (frame - rate) % (2 * rate);
                if (burst >= 3 || position >= rate / 4) continue;
                if (burst != lastBurst)
                {
                    lastBurst = burst;
                    trace.Record(Stopwatch.GetTimestamp(), HapticsTimingTrace.Stage.ProbeSource,
                        slot, burst + 1, rate, frames, sequence: frame);
                }
                double ramp = Math.Min(Math.Min(position / (rate * 0.01),
                    (rate / 4 - position) / (rate * 0.01)), 1);
                float sample = (float)(0.30 * ramp * Math.Sin(2 * Math.PI * 150 * position / rate));
                buffer[offset + i * 4 + 2] = sample;
                buffer[offset + i * 4 + 3] = sample;
            }
            return frames * 4;
        }
    }
}
