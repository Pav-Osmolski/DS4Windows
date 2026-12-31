using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DS4Windows;

namespace DS4WinWPF.DS4Forms;

// The controller frame docks above the navigation heading and scrollable tab strip.
// Measure the full menu first so a short viewport never becomes the next size target.
public sealed class SidebarPanel : DockPanel
{
    public static RoutedUICommand AboutCommand { get; } = new(
        UiText.Get("_About").Replace("_", ""), nameof(AboutCommand), typeof(SidebarPanel));

    protected override Size MeasureOverride(Size constraint)
    {
        if (InternalChildren is [.., var controllers, var heading, ScrollViewer { Content: UIElement tabs }])
        {
            var natural = new Size(constraint.Width, double.PositiveInfinity);
            heading.Measure(natural);
            tabs.Measure(natural);
            controllers.SetValue(ControllerCardPanel.ReservedHeightProperty,
                heading.DesiredSize.Height + tabs.DesiredSize.Height);
        }

        return base.MeasureOverride(constraint);
    }
}
