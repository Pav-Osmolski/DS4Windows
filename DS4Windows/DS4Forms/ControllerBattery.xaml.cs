using System.Windows;
using System.Windows.Controls;
using DS4WinWPF.DS4Forms.ViewModels;

namespace DS4WinWPF.DS4Forms;

public partial class ControllerBattery : UserControl
{
    public static readonly DependencyProperty IndicatorProperty = DependencyProperty.Register(
        nameof(Indicator), typeof(OverviewBatteryIndicator), typeof(ControllerBattery),
        new PropertyMetadata(new OverviewBatteryIndicator(-1)));
    public static readonly DependencyProperty DisplayTextProperty = DependencyProperty.Register(
        nameof(DisplayText), typeof(string), typeof(ControllerBattery), new PropertyMetadata("--"));

    public OverviewBatteryIndicator Indicator
    {
        get => (OverviewBatteryIndicator)GetValue(IndicatorProperty);
        set => SetValue(IndicatorProperty, value);
    }
    public string DisplayText
    {
        get => (string)GetValue(DisplayTextProperty);
        set => SetValue(DisplayTextProperty, value);
    }

    public ControllerBattery() => InitializeComponent();
}
