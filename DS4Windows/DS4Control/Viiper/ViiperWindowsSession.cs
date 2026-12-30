using System;
using System.Diagnostics;
using System.Threading;

namespace DS4Windows;

// One WPF application lifetime. Only an accepted Windows session end sets
// this signal. Normal Stop, Restart and Exit still perform full teardown.
internal sealed class ViiperWindowsSession
{
    internal static ViiperWindowsSession Current { get; } = new();

    private readonly object launchGate = new();
    private readonly CancellationTokenSource ending = new();

    internal CancellationToken Ending => ending.Token;
    internal bool IsEnding => ending.IsCancellationRequested;

    internal void End()
    {
        // Serialize with the last CreateProcess, never with a child wait, a
        // broker connection or a UAC prompt. Notify in-flight waits off the UI thread.
        lock (launchGate)
            _ = ending.CancelAsync();
    }

    internal Process StartIfRunning(ProcessStartInfo startInfo)
    {
        // An explicit installed-server launch can show UAC. Don't block
        // Windows session end on user interaction with an elevation prompt.
        if (startInfo.UseShellExecute)
            return IsEnding ? null : Process.Start(startInfo);

        lock (launchGate)
            return IsEnding ? null : Process.Start(startInfo);
    }

    internal bool WaitForUsbipExit(Process child, int milliseconds)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(Ending);
        deadline.CancelAfter(milliseconds);
        try
        {
            child.WaitForExitAsync(deadline.Token).GetAwaiter().GetResult();
            return true;
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            // Each caller owns and retires only the child it started.
            return false;
        }
    }
}
