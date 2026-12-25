using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using DS4Windows;

namespace DS4WinWPF.DS4Forms;

public partial class OverviewHeaderActionsControl : UserControl
{
    private LatestPreferenceWriter<OverviewLayoutPreferences> overviewLayoutWriter;
    private OverviewCardOrder cardOrder = new(null);

    private static readonly DependencyPropertyKey LayoutPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(Layout), typeof(OverviewLayoutPreferences), typeof(OverviewHeaderActionsControl),
        new PropertyMetadata(new OverviewLayoutPreferences()));
    public static readonly DependencyProperty LayoutProperty = LayoutPropertyKey.DependencyProperty;

    public OverviewLayoutPreferences Layout
    {
        get => (OverviewLayoutPreferences)GetValue(LayoutProperty);
        private set => SetValue(LayoutPropertyKey, value);
    }

    public OverviewHeaderActionsControl()
    {
        InitializeComponent();
        Loaded += LoadLayout;
        Unloaded += (_, _) => overviewCustomization.IsOpen = false;
        overviewCustomization.CustomPopupPlacementCallback = (popup, target, _) =>
        [
            new(new Point(target.Width - popup.Width, target.Height + 4), PopupPrimaryAxis.Horizontal),
            new(new Point(target.Width - popup.Width, -popup.Height - 4), PopupPrimaryAxis.Horizontal)
        ];
    }

    private void LoadLayout(object sender, RoutedEventArgs e)
    {
        if (overviewLayoutWriter != null) return;

        var layout = new OverviewLayoutPreferences();
        var logger = NLog.LogManager.GetLogger(nameof(OverviewHeaderActionsControl));
        try { layout = SettingsStorage.Current.OverviewLayout; }
        catch (Exception error) { logger.Warn(error, "Could not load Overview layout preferences."); }

        showProfilePicker.IsChecked = layout.ShowProfilePicker;
        showAudioHaptics.IsChecked = layout.ShowAudioHaptics;
        showGyro.IsChecked = layout.ShowGyro;
        showControllerReadings.IsChecked = layout.ShowControllerReadings;
        showButtonMappingAction.IsChecked = layout.ShowButtonMappingAction;
        showSpecialActionsAction.IsChecked = layout.ShowSpecialActionsAction;
        showAxisConfigAction.IsChecked = layout.ShowAxisConfigAction;
        showQuickProfileHeading.IsChecked = layout.ShowQuickProfileHeading;
        showFeedback.IsChecked = layout.ShowFeedback;
        showAudio.IsChecked = layout.ShowAudio;
        showLevels.IsChecked = layout.ShowLevels;
        showMicrophone.IsChecked = layout.ShowMicrophone;
        showInputRate.IsChecked = layout.ShowInputRate;
        showFactTitles.IsChecked = layout.ShowFactTitles;
        showWindowsAudioOutput.IsChecked = layout.ShowWindowsAudioOutput;
        showQuickActions.IsChecked = layout.ShowQuickActions;
        showEditProfileAction.IsChecked = layout.ShowEditProfileAction;
        showDeviceOptionsAction.IsChecked = layout.ShowDeviceOptionsAction;
        showControlPanelAction.IsChecked = layout.ShowControlPanelAction;
        showLightbarAction.IsChecked = layout.ShowLightbarAction;
        showGyroCalibrationAction.IsChecked = layout.ShowGyroCalibrationAction;
        showDisconnectAction.IsChecked = layout.ShowDisconnectAction;
        compactSpacing.IsChecked = layout.CompactSpacing;
        lockCardPositions.IsChecked = layout.LockCardPositions;
        cardLayoutMode.SelectedIndex = Enum.IsDefined(layout.ColumnMode) ? (int)layout.ColumnMode : 0;
        cardOrder = new OverviewCardOrder(layout.CardPlacement);
        Layout = layout;
        overviewLayoutWriter = new(value => SettingsStorage.Current.SetOverviewLayout(value),
            error => logger.Warn(error, "Could not remember Overview layout preferences."));
        overviewLayoutWriter.Initialize(layout);
        RefreshCardMoveControls();
    }

    private void OverviewLayout_Changed(object sender, RoutedEventArgs e)
    {
        if (overviewLayoutWriter == null) return;
        Layout = Layout with
        {
            ColumnMode = (OverviewColumnMode)Math.Max(0, cardLayoutMode.SelectedIndex),
            LockCardPositions = lockCardPositions.IsChecked == true,
            ShowProfilePicker = showProfilePicker.IsChecked == true,
            ShowAudioHaptics = showAudioHaptics.IsChecked == true,
            ShowGyro = showGyro.IsChecked == true,
            ShowControllerReadings = showControllerReadings.IsChecked == true,
            ShowButtonMappingAction = showButtonMappingAction.IsChecked == true,
            ShowSpecialActionsAction = showSpecialActionsAction.IsChecked == true,
            ShowAxisConfigAction = showAxisConfigAction.IsChecked == true,
            ShowQuickProfileHeading = showQuickProfileHeading.IsChecked == true,
            ShowFeedback = showFeedback.IsChecked == true,
            ShowAudio = showAudio.IsChecked == true,
            ShowLevels = showLevels.IsChecked == true,
            ShowMicrophone = showMicrophone.IsChecked == true,
            ShowInputRate = showInputRate.IsChecked == true,
            ShowFactTitles = showFactTitles.IsChecked == true,
            ShowWindowsAudioOutput = showWindowsAudioOutput.IsChecked == true,
            ShowQuickActions = showQuickActions.IsChecked == true,
            ShowEditProfileAction = showEditProfileAction.IsChecked == true,
            ShowDeviceOptionsAction = showDeviceOptionsAction.IsChecked == true,
            ShowControlPanelAction = showControlPanelAction.IsChecked == true,
            ShowLightbarAction = showLightbarAction.IsChecked == true,
            ShowGyroCalibrationAction = showGyroCalibrationAction.IsChecked == true,
            ShowDisconnectAction = showDisconnectAction.IsChecked == true,
            CompactSpacing = compactSpacing.IsChecked == true
        };
        overviewLayoutWriter.Queue(Layout);
        RefreshCardMoveControls();
    }

    private OverviewCard SelectedCard => Enum.Parse<OverviewCard>((string)((ComboBoxItem)overviewCardPicker.SelectedItem).Tag);

    private void OverviewCardPicker_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        RefreshCardMoveControls();

    private void RefreshCardMoveControls()
    {
        if (overviewLayoutWriter == null || overviewCardPicker.SelectedItem == null)
            return;

        OverviewCard card = SelectedCard;
        bool singleColumn = Layout.ColumnMode == OverviewColumnMode.OneColumn;
        bool left = cardOrder.ColumnOf(card) == 0;
        var column = left ? cardOrder.Left : cardOrder.Right;
        int position = column.IndexOf(card) + 1;
        if (singleColumn && !left)
            position += cardOrder.Left.Count;
        int size = singleColumn ? cardOrder.Left.Count + cardOrder.Right.Count : column.Count;
        string columnLabel = DS4WinWPF.Translations.Strings.ResourceManager
            .GetString(left ? "OverviewLeftColumn" : "OverviewRightColumn");
        cardPosition.Text = singleColumn ? $"{position} / {size}" : $"{columnLabel} · {position} / {size}";
        moveCardUp.IsEnabled = cardOrder.Move(card, 0, -1, Layout.ColumnMode, apply: false);
        moveCardDown.IsEnabled = cardOrder.Move(card, 0, 1, Layout.ColumnMode, apply: false);
        moveCardLeft.IsEnabled = cardOrder.Move(card, -1, 0, Layout.ColumnMode, apply: false);
        moveCardRight.IsEnabled = cardOrder.Move(card, 1, 0, Layout.ColumnMode, apply: false);
    }

    private void MoveOverviewCard_Click(object sender, RoutedEventArgs e)
    {
        if (overviewLayoutWriter == null || overviewCardPicker.SelectedItem == null)
            return;

        int horizontal = sender == moveCardLeft ? -1 : sender == moveCardRight ? 1 : 0;
        int vertical = sender == moveCardUp ? -1 : sender == moveCardDown ? 1 : 0;
        if (!cardOrder.Move(SelectedCard, horizontal, vertical, Layout.ColumnMode, apply: true))
            return;

        SaveCardPlacement(cardOrder.ToString());
        if (sender is Button { IsEnabled: false })
            overviewCardPicker.Focus();
    }

    internal void SetCardPlacement(string placement)
    {
        if (overviewLayoutWriter == null || Layout.LockCardPositions)
            return;

        cardOrder = new OverviewCardOrder(placement);
        SaveCardPlacement(placement);
    }

    private void SaveCardPlacement(string placement)
    {
        Layout = Layout with { CardPlacement = placement };
        overviewLayoutWriter.Queue(Layout);
        RefreshCardMoveControls();
    }

    private void OverviewCustomize_Click(object sender, RoutedEventArgs e)
    {
        overviewCustomization.IsOpen = customizeOverviewButton.IsChecked == true;
        if (overviewCustomization.IsOpen) customizeOverviewButton.IsHitTestVisible = false;
    }

    private void OverviewCustomization_Opened(object sender, EventArgs e)
    {
        if (controllerCustomizationOptions.Visibility == Visibility.Visible)
            showProfilePicker.Focus();
        else
            showQuickActions.Focus();
    }

    private void OverviewCustomization_Closed(object sender, EventArgs e)
    {
        customizeOverviewButton.SetCurrentValue(ToggleButton.IsCheckedProperty, false);
        customizeOverviewButton.SetCurrentValue(IsHitTestVisibleProperty, true);
    }

    private void OverviewCustomization_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        if (cardLayoutMode.IsDropDownOpen || overviewCardPicker.IsDropDownOpen) return;
        overviewCustomization.IsOpen = false;
        customizeOverviewButton.Focus();
        e.Handled = true;
    }

    private void WindowsSoundSettings_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo("ms-settings:sound") { UseShellExecute = true })?.Dispose(); }
        catch (Exception error) { NLog.LogManager.GetCurrentClassLogger().Warn(error, "Could not open Windows Sound settings."); }
    }
}
