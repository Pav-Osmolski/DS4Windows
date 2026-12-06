using System;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Threading;

namespace DS4WinWPF.DS4Forms;

internal enum ActionConfirmationKind { Status, Success, Failure }

public partial class ActionConfirmationBanner : UserControl
{
    private readonly DispatcherTimer dismissTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    private Action action;
    internal event Action Dismissed;

    public ActionConfirmationBanner()
    {
        InitializeComponent();
        dismissTimer.Tick += (_, _) => Dismiss();
        Unloaded += (_, _) => Dismiss();
    }

    internal void Show(string message, ActionConfirmationKind kind, string actionLabel = null, Action action = null)
    {
        dismissTimer.Stop();
        (string glyph, string color) = kind switch
        {
            ActionConfirmationKind.Success => ("\uE73E", "SuccessColor"),
            ActionConfirmationKind.Failure => ("\uE7BA", "WarningColor"),
            _ => ("\uE946", "AccentColor"),
        };
        icon.Text = glyph;
        icon.SetResourceReference(TextBlock.ForegroundProperty, color);
        messageText.Text = message;
        this.action = action;
        IsHitTestVisible = action != null;
        actionButton.Content = actionLabel;
        actionButton.Visibility = dismissButton.Visibility = action != null ? Visibility.Visible : Visibility.Collapsed;
        dismissButton.Tag = DS4Windows.UiText.Get("Dismiss");
        Visibility = Visibility.Visible;
        UIElementAutomationPeer.CreatePeerForElement(messageText)?.RaiseAutomationEvent(
            AutomationEvents.LiveRegionChanged);
        if (kind != ActionConfirmationKind.Status) dismissTimer.Start();
    }

    internal void Dismiss()
    {
        dismissTimer.Stop();
        action = null;
        if (Visibility != Visibility.Visible)
            return;
        Visibility = Visibility.Collapsed;
        Dismissed?.Invoke();
    }

    private void Dismiss_Click(object sender, RoutedEventArgs e) => Dismiss();

    private void Action_Click(object sender, RoutedEventArgs e)
    {
        Action selected = action;
        selected?.Invoke();
        Dismiss();
    }
}
