using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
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
    internal HapticsTimingTrace Trace { get; } = HapticsTimingTrace.Start();

    internal HapticsDiagnosticRun(int slot, DualSenseDevice device, int virtualPort)
    {
        this.slot = slot;
        this.virtualPort = virtualPort;
        model = device.HapticsDiagnosticIdentity;
        connection = device.getConnectionType().ToString();
        initialBattery = device.Battery;
        Trace.Record(Stopwatch.GetTimestamp(), HapticsTimingTrace.Stage.ControllerMode, slot,
            initialBattery, virtualPort >= 0 ? 1 : 0);
        observations = Task.WhenAll(Task.Run(ObserveSystemAsync), Task.Run(ObserveEndpointAsync));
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

    internal Task PlayProbeAsync() => Task.Run(async () =>
    {
        using var enumerator = new MMDeviceEnumerator();
        using var endpoint = DualSenseUsbHapticsPassthrough.FindVirtualEndpoint(enumerator, virtualPort);
        if (endpoint == null) throw new InvalidOperationException("The virtual DualSense playback endpoint is unavailable.");
        using var client = endpoint.AudioClient;
        var format = client.MixFormat;
        using var output = new WasapiOut(endpoint, AudioClientShareMode.Shared, true, 20);
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        output.PlaybackStopped += (_, args) =>
        {
            if (args.Exception is { } error) finished.TrySetException(error);
            else finished.TrySetResult();
        };
        output.Init(new PulseSource(format, Trace, slot));
        output.Play();
        try { await finished.Task.WaitAsync(TimeSpan.FromSeconds(15), cancellation.Token).ConfigureAwait(false); }
        finally { output.Stop(); }
    });

    internal async Task SaveAsync(string path)
    {
        Trace.Stop(Stopwatch.GetTimestamp());
        cancellation.Cancel();
        await observations.ConfigureAwait(false);
        await Task.Run(() =>
        {
            File.WriteAllText(Path.ChangeExtension(path, ".txt"),
                $"DS4Windows {typeof(HapticsDiagnosticRun).Assembly.GetName().Version}; preview issue #164\n" +
                $"Windows {Environment.OSVersion.Version}; logical processors {Environment.ProcessorCount}\n" +
                $"Physical controller {model}; transport {connection}; controller slot {slot + 1}; initial battery {initialBattery}%\n" +
                $"Virtual endpoint: {endpointStatus}\n" +
                $"Bundled VIIPER {ViiperSetupManager.SupportedViiperReleaseTag}\n" +
                $"Bluetooth adapters (model | driver | date):\n{HapticsSystemTelemetry.DescribeBluetoothDrivers()}\n" +
                "Game process sampling covers the foreground Phantom Blade Zero and Returnal processes. Negative metrics are unavailable.\n" +
                "HID completion is the observed Windows completion, not physical vibration or a radio acknowledgment.\n" +
                "Numeric signal levels, motion and timing only. The optional external phone recording is separate.\n");
            Trace.Save(path);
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
