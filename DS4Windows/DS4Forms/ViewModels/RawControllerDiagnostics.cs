using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Windows.Gaming.Input;

namespace DS4WinWPF.DS4Forms.ViewModels;

internal readonly record struct RawReading(string Name, string Buttons, string Axes, string Hats);

internal sealed class RawControllerCard : XInputDiagnosticObservable
{
    private string name, buttons, axes, hats;
    public string Name => name;
    public string Buttons => buttons;
    public string Axes => axes;
    public string Hats => hats;

    internal void Apply(RawReading value)
    {
        Set(ref name, value.Name, nameof(Name));
        Set(ref buttons, value.Buttons, nameof(Buttons));
        Set(ref axes, value.Axes, nameof(Axes));
        Set(ref hats, value.Hats, nameof(Hats));
    }
}

// Read only the devices Windows exposes to this process. No exclusive handles,
// HidHide changes or assumptions that the enumeration order matches XInput.
internal sealed class RawControllerDiagnostics
{
    private sealed class Buffers(RawGameController device)
    {
        internal readonly bool[] Buttons = new bool[device.ButtonCount];
        internal readonly double[] Axes = new double[device.AxisCount];
        internal readonly GameControllerSwitchPosition[] Hats = new GameControllerSwitchPosition[device.SwitchCount];
    }

    private readonly Dictionary<RawGameController, Buffers> buffers = new();

    internal RawReading[] Read()
    {
        var devices = RawGameController.RawGameControllers.ToArray();
        foreach (var stale in buffers.Keys.Where(d => !devices.Contains(d)).ToArray())
            buffers.Remove(stale);

        var result = new List<RawReading>(devices.Length);
        foreach (var device in devices)
        {
            string label = $"#{result.Count + 1}";
            try
            {
                label += $"  {device.DisplayName}  ({device.HardwareVendorId:X4}:{device.HardwareProductId:X4})";
                if (!buffers.TryGetValue(device, out var b))
                    buffers.Add(device, b = new Buffers(device));
                device.GetCurrentReading(b.Buttons, b.Hats, b.Axes);
                result.Add(Format(label, b.Buttons, b.Axes, b.Hats));
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException
                or ArgumentException or InvalidOperationException or UnauthorizedAccessException)
            {
                buffers.Remove(device);
                result.Add(new(label, Translations.Strings.ResourceManager.GetString("UI_CA184496974204A0"), "", ""));
            }
        }
        return result.ToArray();
    }

    internal static RawReading Format(string label, bool[] buttons, double[] axes, GameControllerSwitchPosition[] hats)
    {
        var pressed = Enumerable.Range(0, buttons.Length).Where(i => buttons[i]).Select(i => i + 1);
        return new(label, buttons.Contains(true) ? string.Join("  ", pressed) : "—",
            string.Join("   ", axes.Select((v, i) => $"A{i + 1}  {v.ToString("0.000", CultureInfo.InvariantCulture)}")),
            string.Join("   ", hats.Select((v, i) => $"POV{i + 1}  {v}")));
    }
}
