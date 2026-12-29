using System.Diagnostics;
using DS4Windows;
using NAudio.CoreAudioApi;

// No capture or render client. Only export state changes and per-process peak levels.
if (args is ["--self-test"])
{
    return Routes.Matches("native", 1, 0) && Routes.Matches("virtual", 1, 1) &&
        Routes.Matches("virtual", 0, 1) && Routes.Matches("gamepad", 0, 0) &&
        !Routes.Matches("native", 0, 0) && !Routes.Matches("native", 1, 1) &&
        !Routes.Matches("gamepad", 0, 1) && !Routes.Matches("virtual", 0, 2) &&
        !Routes.Matches("virtual", 0, 0) && !Routes.Matches("native", 2, 0) ? 0 : 1;
}
if (args.Length != 4 || !int.TryParse(args[0], out int pid) || pid <= 0 ||
    !int.TryParse(args[1], out int seconds) || seconds is < 2 or > 180 ||
    args[2].Length is < 1 or > 45 || args[2].Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-') ||
    args[3] is not ("test" or "native" or "gamepad" or "virtual")) return 2;

string tag = args[2], mode = args[3];
var watchers = new List<(string Role, MMDevice Device, PlaybackSessions Sessions)>();
try
{
    using var game = Process.GetProcessById(pid);
    string path = game.MainModule?.FileName;
    string expected = (mode, Path.GetFileName(path)?.ToLowerInvariant()) switch
    {
        ("test", "testwindow.exe") => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "TestWindow.exe")),
        ("native" or "gamepad" or "virtual", "pbz.exe") => Environment.GetEnvironmentVariable("DS4W_PBZ_PATH"),
        ("native" or "gamepad" or "virtual", "deathloop.exe") => Environment.GetEnvironmentVariable("DS4W_DEATHLOOP_PATH"),
        _ => null
    };
    if (string.IsNullOrEmpty(expected) || !expected.Equals(path, StringComparison.OrdinalIgnoreCase)) return 3;
    using var en = new MMDeviceEnumerator();
    var ids = Routes.Identify(en, mode);
    using var output = new StreamWriter(new FileStream(tag + "-sessions.csv", FileMode.CreateNew,
        FileAccess.Write, FileShare.Read));
    output.WriteLine("qpc,qpcHz,endpoint,event,state,session,peak");
    void Write(long time, string role, string name, int state = -1, int session = 0, int peak = -1) =>
        output.WriteLine(FormattableString.Invariant($"{time},{Stopwatch.Frequency},{role},{name},{state},{session},{peak}"));
    foreach (var (role, id) in ids)
    {
        var device = en.GetDevice(id);
        try { watchers.Add((role, device, new PlaybackSessions(device))); }
        catch { device.Dispose(); throw; }
        Write(Stopwatch.GetTimestamp(), role, "attached");
    }
    if (watchers.Count == 0) Write(Stopwatch.GetTimestamp(), "main", "missing");
    output.Flush();
    Console.WriteLine($"ready mode={mode} routes={string.Join(',', ids.Keys)} qpc={Stopwatch.GetTimestamp()} hz={Stopwatch.Frequency}");
    var timer = Stopwatch.StartNew();
    long sample = 0;
    while (timer.Elapsed.TotalSeconds < seconds && !game.HasExited && !File.Exists(tag + ".finish"))
    {
        long now = timer.ElapsedMilliseconds;
        foreach (var (role, device, sessions) in watchers)
        {
            for (int i = 0; i < 1024 && sessions.TryRead(out var change, 0, default); i++)
            {
                if (change.State == PlaybackSessions.Kind.Error)
                    throw new InvalidOperationException("Session notification error or overflow.");
                if (change.Pid == pid) Write(change.At, role, change.State.ToString(), session: change.Session);
            }
            if (now >= sample)
            {
                var (peak, active) = sessions.Measure(pid);
                Write(Stopwatch.GetTimestamp(), role, "sample", active, 0, peak);
            }
        }
        if (now >= sample)
        {
            sample = now + 40;
            output.Flush();
        }
        Thread.Sleep(5);
    }
    var final = Routes.Identify(en, mode);
    if (final.Count != ids.Count || ids.Any(pair => final.GetValueOrDefault(pair.Key) != pair.Value))
        throw new InvalidOperationException("Playback routes changed during the comparison.");
    Console.WriteLine("finish");
    return 0;
}
catch (InvalidOperationException error)
{
    Console.Error.WriteLine(error.Message);
    return 4;
}
catch (Exception error)
{
    Console.Error.WriteLine($"Playback observation unavailable ({error.GetType().Name}, 0x{error.HResult:X8}).");
    return 5;
}
finally
{
    foreach (var (_, device, sessions) in watchers)
    {
        sessions.Dispose();
        device.Dispose();
    }
}
