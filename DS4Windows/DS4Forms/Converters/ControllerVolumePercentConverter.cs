using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace DS4WinWPF.DS4Forms.Converters;

public sealed class ControllerVolumePercentConverter : IValueConverter
{
    internal static int ToPercent(byte level) =>
        (int)Math.Round(level / 255.0 * 100.0);

    internal static byte FromPercent(int percent) =>
        (byte)Math.Round(Math.Clamp(percent, 0, 100) / 100.0 * 255.0);

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is int level ? (double)ToPercent((byte)level) : DependencyProperty.UnsetValue;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is double percent ? (int)FromPercent((int)Math.Round(percent)) : Binding.DoNothing;
}
