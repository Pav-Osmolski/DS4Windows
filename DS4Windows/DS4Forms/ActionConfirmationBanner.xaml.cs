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

    public ActionConfirmationBanner()
    {
        InitializeComponent();
        dismissTimer.Tick += (_, _) => Dismiss();
        Unloaded += (_, _) => Dismiss();
    }

    internal void Show(string message, ActionConfirmationKind kind)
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
        Visibility = Visibility.Visible;
        UIElementAutomationPeer.CreatePeerForElement(messageText)?.RaiseAutomationEvent(
            AutomationEvents.LiveRegionChanged);
        if (kind != ActionConfirmationKind.Status) dismissTimer.Start();
    }

    internal void Dismiss()
    {
        dismissTimer.Stop();
        Visibility = Visibility.Collapsed;
    }
}
