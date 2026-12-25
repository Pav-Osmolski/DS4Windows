using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

namespace DS4Windows;

internal static class KeyboardSpecialActionInput
{
    internal static readonly IntPtr OwnInputMarker = new(0x44533457);
    private const int KeyboardHook = 13;
    private const int KeyUpFlag = 0x80;
    private const int ExtendedFlag = 0x01;
    private const int MinimumPressMs = 25;
    private const int FakerInputDeliveryMs = 150;

    private static readonly HookProcedure callback = OnKeyboard;
    private static readonly bool[] keysDown = new bool[KeyboardSpecialActionKeys.VirtualKeyLimit];
    private static readonly long[] pressUntil = new long[keysDown.Length];
    private static readonly bool[] fakerInputDown = new bool[keysDown.Length];
    private static readonly long[] fakerInputUntil = new long[keysDown.Length];
    private static bool[] configuredKeys = new bool[keysDown.Length];
    private static CancellationTokenSource listener;

    internal static void Configure(IEnumerable<SpecialAction> actions)
    {
        var keys = new bool[keysDown.Length];
        foreach (SpecialAction action in actions)
        {
            foreach (int key in action.KeyboardTriggerKeys) keys[key] = true;
            foreach (int key in action.KeyboardUnloadKeys) keys[key] = true;
        }
        Volatile.Write(ref configuredKeys, keys);
    }

    internal static bool IsHeld(IReadOnlyList<int> keys)
    {
        if (keys.Count == 0) return true;
        long now = Environment.TickCount64;
        for (int i = 0; i < keys.Count; i++)
        {
            int key = keys[i];
            if (!Volatile.Read(ref keysDown[key]) && Volatile.Read(ref pressUntil[key]) <= now)
                return false;
        }
        return true;
    }

    // Keep the hook responsive while the application thread opens windows or
    // loads a profile. Windows delivers callbacks through this message loop.
    internal static void Start()
    {
        if (listener != null) return;
        listener = new CancellationTokenSource();
        CancellationToken token = listener.Token;
        var thread = new Thread(() => Listen(token))
        {
            IsBackground = true,
            Name = "Special Action keyboard input",
        };
        thread.Start();
    }

    internal static void Stop()
    {
        listener?.Cancel();
    }

    private static void Listen(CancellationToken token)
    {
        if (token.IsCancellationRequested) return;
        var dispatcher = Dispatcher.CurrentDispatcher;
        using var registration = token.Register(() => dispatcher.BeginInvokeShutdown(DispatcherPriority.Send));
        IntPtr hook = SetWindowsHookEx(KeyboardHook, callback, GetModuleHandle(null), 0);
        if (hook == IntPtr.Zero)
        {
            NLog.LogManager.GetCurrentClassLogger().Warn(
                "Keyboard Special Action triggers are unavailable. Windows keyboard hook error {0}.",
                Marshal.GetLastWin32Error());
            return;
        }

        try
        {
            Dispatcher.Run();
        }
        finally
        {
            UnhookWindowsHookEx(hook);
            Array.Clear(keysDown);
            Array.Clear(pressUntil);
        }
    }

    // FakerInput cannot attach the SendInput marker to virtual HID reports.
    // Suppress only keys present in our report, including its delivery delay.
    internal static void SetFakerInputReport(ReadOnlySpan<bool> report)
    {
        long deadline = Environment.TickCount64 + FakerInputDeliveryMs;
        for (int key = 0; key < report.Length; key++)
        {
            if (report[key] == Volatile.Read(ref fakerInputDown[key])) continue;
            Volatile.Write(ref fakerInputUntil[key], deadline);
            Volatile.Write(ref fakerInputDown[key], report[key]);
        }
    }

    private static IntPtr OnKeyboard(int code, IntPtr message, IntPtr data)
    {
        if (code >= 0)
        {
            int key = Marshal.ReadInt32(data);
            if ((uint)key < keysDown.Length &&
                (Volatile.Read(ref configuredKeys)[key] || Volatile.Read(ref keysDown[key])))
            {
                var input = Marshal.PtrToStructure<KeyboardInput>(data);
                if (input.ExtraInfo != OwnInputMarker)
                    UpdateKey(key, input.Flags);
            }
        }

        return CallNextHookEx(IntPtr.Zero, code, message, data);
    }

    private static void UpdateKey(int key, uint flags)
    {
        if ((flags & KeyUpFlag) != 0)
        {
            Volatile.Write(ref keysDown[key], false);
            return;
        }

        long now = Environment.TickCount64;
        if (Volatile.Read(ref keysDown[key]) || IsFakerKey(key, now)) return;
        if ((flags & ExtendedFlag) == 0 && GetNumberPadAlias(key) is int alternate && IsFakerKey(alternate, now))
            return;

        // Keep very short taps visible to the next controller report.
        Volatile.Write(ref pressUntil[key], now + MinimumPressMs);
        Volatile.Write(ref keysDown[key], true);
    }

    private static bool IsFakerKey(int key, long now) =>
        Volatile.Read(ref fakerInputDown[key]) || Volatile.Read(ref fakerInputUntil[key]) > now;

    // Without Num Lock, a non-extended navigation key can come from the numpad.
    private static int? GetNumberPadAlias(int key) => key switch
    {
        0x2D => 0x60, // Insert / Num 0
        0x23 => 0x61, // End / Num 1
        0x28 => 0x62, // Down / Num 2
        0x22 => 0x63, // Page Down / Num 3
        0x25 => 0x64, // Left / Num 4
        0x0C => 0x65, // Clear / Num 5
        0x27 => 0x66, // Right / Num 6
        0x24 => 0x67, // Home / Num 7
        0x26 => 0x68, // Up / Num 8
        0x21 => 0x69, // Page Up / Num 9
        0x2E => 0x6E, // Delete / Num decimal
        _ => null,
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        internal uint VirtualKey;
        internal uint ScanCode;
        internal uint Flags;
        internal uint Time;
        internal IntPtr ExtraInfo;
    }

    private delegate IntPtr HookProcedure(int code, IntPtr message, IntPtr data);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string name);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int id, HookProcedure procedure, IntPtr module, uint thread);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr handle);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr handle, int code, IntPtr message, IntPtr data);
}
