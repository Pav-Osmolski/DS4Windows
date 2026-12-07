using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DS4WinWPF.DS4Forms;

public partial class PageHeaderControl : UserControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(PageHeaderControl), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(
        nameof(Description), typeof(string), typeof(PageHeaderControl), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty ActionsProperty = DependencyProperty.Register(
        nameof(Actions), typeof(object), typeof(PageHeaderControl),
        new PropertyMetadata(null, (sender, _) =>
        {
            var header = (PageHeaderControl)sender;
            header.UpdateActionsInset(VisualTreeHelper.GetDpi(header));
        }));

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Description
    {
        get => (string)GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    public object Actions
    {
        get => GetValue(ActionsProperty);
        set => SetValue(ActionsProperty, value);
    }

    public PageHeaderControl()
    {
        InitializeComponent();
        Loaded += (_, _) => UpdateActionsInset(VisualTreeHelper.GetDpi(this));
    }

    internal static double ActionsRightInset(DpiScale dpi) => 32 / dpi.DpiScaleX;

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        UpdateActionsInset(newDpi);
    }

    private void UpdateActionsInset(DpiScale dpi)
    {
        if (headerSurface == null) return;
        headerActions.Margin = Actions == null ? default : new Thickness(12, 0, 0, 0);
        headerSurface.Padding = new Thickness(28, 10,
            Actions == null ? 28 : ActionsRightInset(dpi), 10);
    }
}
