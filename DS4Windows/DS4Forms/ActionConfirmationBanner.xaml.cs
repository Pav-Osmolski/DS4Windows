using System;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace DS4WinWPF.DS4Forms;

internal enum ActionConfirmationKind { Status, Success, Failure }

public partial class ActionConfirmationBanner : UserControl
{
    private readonly DispatcherTimer dismissTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    private DoubleAnimation fade;
    private Action action;
    internal event Action Dismissed;
    internal Action CloseRequested { get; set; }

    public ActionConfirmationBanner()
    {
        InitializeComponent();
        dismissTimer.Tick += (_, _) => RequestClose();
        Unloaded += (_, _) => Dismiss(animate: false);
    }

    internal void Show(string message, ActionConfirmationKind kind, string actionLabel = null, Action action = null, bool persistent = false)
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
        if (Visibility != Visibility.Visible || fade?.To == 0)
            Fade(show: true);
        UIElementAutomationPeer.CreatePeerForElement(messageText)?.RaiseAutomationEvent(
            AutomationEvents.LiveRegionChanged);
        if (!persistent && kind != ActionConfirmationKind.Status) dismissTimer.Start();
    }

    internal void Dismiss() => Dismiss(animate: true);

    private void Dismiss(bool animate)
    {
        dismissTimer.Stop();
        action = null;
        IsHitTestVisible = false;
        if (Visibility != Visibility.Visible || (animate && fade?.To == 0))
            return;
        Fade(show: false, animate);
    }

    private void Fade(bool show, bool animate = true)
    {
        // Reverse an interrupted fade from its current opacity without flashing.
        double from = Visibility == Visibility.Visible ? Opacity : 0;
        double to = show ? 1 : 0;
        if (show) Visibility = Visibility.Visible;

        if (!animate || !IsLoaded || !SystemParameters.ClientAreaAnimation || from == to)
        {
            FinishFade(show);
            return;
        }

        var transition = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(show ? 150 : 120))
        {
            EasingFunction = new QuadraticEase { EasingMode = show ? EasingMode.EaseOut : EasingMode.EaseIn }
        };
        transition.Completed += (_, _) =>
        {
            // An older dismissal must never collapse a replacement message.
            if (fade == transition) FinishFade(show);
        };
        fade = transition;
        BeginAnimation(OpacityProperty, transition);
    }

    private void FinishFade(bool show)
    {
        fade = null;
        if (!show) Visibility = Visibility.Collapsed;
        BeginAnimation(OpacityProperty, null);
        if (!show) Dismissed?.Invoke();
    }

    private void RequestClose()
    {
        if (CloseRequested != null) CloseRequested();
        else Dismiss();
    }

    private void Dismiss_Click(object sender, RoutedEventArgs e) => RequestClose();

    private void Action_Click(object sender, RoutedEventArgs e)
    {
        Action selected = action;
        RequestClose();
        selected?.Invoke();
    }
}
