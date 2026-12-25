using System.Windows;
using System.Windows.Controls;
using DS4Windows;

namespace DS4WinWPF.DS4Forms;

public partial class MainWindow
{
    private bool loadingBluetoothIdleShutdown;

    private void BluetoothIdleShutdown_Loaded(object sender, RoutedEventArgs e) =>
        LoadBluetoothIdleShutdown();

    private void LoadBluetoothIdleShutdown()
    {
        loadingBluetoothIdleShutdown = true;
        try
        {
            var preference = Global.DeviceOptions.BluetoothIdleShutdown;
            bluetoothIdleShutdownMode.SelectedIndex = preference.UseGlobal ? 1 : 0;
            bluetoothIdleShutdownMinutes.Value = preference.Minutes;
            bluetoothIdleShutdownTimeout.IsEnabled = preference.UseGlobal;
        }
        finally { loadingBluetoothIdleShutdown = false; }
    }

    private void BluetoothIdleShutdownMode_Changed(object sender, SelectionChangedEventArgs e) =>
        SaveBluetoothIdleShutdown();

    private void BluetoothIdleShutdownMinutes_Changed(object sender, RoutedPropertyChangedEventArgs<object> e) =>
        SaveBluetoothIdleShutdown();

    private void SaveBluetoothIdleShutdown()
    {
        if (loadingBluetoothIdleShutdown || bluetoothIdleShutdownMode?.IsLoaded != true ||
            bluetoothIdleShutdownMode.SelectedIndex < 0 ||
            bluetoothIdleShutdownMinutes?.Value is not int minutes) return;

        var previous = Global.DeviceOptions.BluetoothIdleShutdown;
        var next = new BluetoothIdleShutdownPreference(bluetoothIdleShutdownMode.SelectedIndex == 1, minutes);
        if (next == previous) return;

        bluetoothIdleShutdownTimeout.IsEnabled = next.UseGlobal;
        Global.DeviceOptions.BluetoothIdleShutdown = next;
        if (!Global.Save())
        {
            Global.DeviceOptions.BluetoothIdleShutdown = previous;
            LoadBluetoothIdleShutdown();
            AppLogger.LogToGui(UiText.Get("The Bluetooth automatic shut-off preference could not be saved."), true);
        }
    }
}
