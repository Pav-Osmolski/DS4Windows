namespace DS4Windows;

internal sealed record BluetoothIdleShutdownPreference(bool UseGlobal = false, int Minutes = 5)
{
    internal const int MaximumMinutes = 60;

    internal int GlobalSeconds => System.Math.Clamp(Minutes, 0, MaximumMinutes) * 60;

    internal int ResolveSeconds(int profileSeconds, bool bluetooth) =>
        UseGlobal && bluetooth ? GlobalSeconds : profileSeconds;
}
