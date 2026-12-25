using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DS4Windows;
using DS4WinWPF.DS4Forms.ViewModels;

namespace DS4WinWPF.DS4Forms
{
    public sealed class ProfileFeatureSettingsChangedEventArgs : EventArgs
    {
        public ProfileFeatureSettingsChangedEventArgs(int deviceIndex) => DeviceIndex = deviceIndex;
        public int DeviceIndex { get; }
    }

    public partial class AudioHapticsControl : UserControl
    {
        internal sealed class AudioSourceChoice
        {
            public string DisplayName { get; init; }
            public AudioHapticsSourceKind Kind { get; init; }
            public int ProcessId { get; init; }
            public string ExecutableName { get; init; } = string.Empty;
            public string ProcessPath { get; init; } = string.Empty;
            public string SessionIdentifier { get; init; } = string.Empty;
            public string SessionInstanceIdentifier { get; init; } = string.Empty;
        }

        private int deviceIndex = -1;
        private bool loading;
        private bool refreshPending = true;
        private bool audioDiscoveryRunning;
        private readonly Func<IReadOnlyList<AppAudioSnapshot>> discoverAudioSessions;
        private IReadOnlyList<AppAudioSnapshot> audioSessions = Array.Empty<AppAudioSnapshot>();
        private readonly DispatcherTimer statusRefreshTimer;

        public AudioHapticsControl() : this(AppAudioSessionDiscovery.Read) { }

        internal AudioHapticsControl(Func<IReadOnlyList<AppAudioSnapshot>> discovery)
        {
            discoverAudioSessions = discovery ?? throw new ArgumentNullException(nameof(discovery));
            InitializeComponent();
            SizeChanged += (_, e) =>
            {
                if (e.WidthChanged)
                    ControllerPageLayout.ArrangePair(e.NewSize.Width, cardGutter, secondaryColumn, secondaryCard);
            };
            statusRefreshTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1),
            };
            statusRefreshTimer.Tick += (_, _) => UpdateStatus(CurrentSettings);
            Loaded += (_, _) =>
            {
                RefreshWhenVisible();
            };
            IsVisibleChanged += (_, _) => RefreshWhenVisible();
            Unloaded += (_, _) => { refreshPending = true; statusRefreshTimer.Stop(); };
            SetEditorEnabled(false);
        }

        public event EventHandler<ProfileFeatureSettingsChangedEventArgs> SettingsChanged;

        public int DeviceIndex => deviceIndex;

        public void SetDevice(int index, int contextIndex = -1)
        {
            hapticsAudioNotice.Slot = ProfileEditor.ResolveReadingsDeviceIndex(index, contextIndex);
            deviceIndex = index >= 0 && index < Global.TEST_PROFILE_ITEM_COUNT ? index : -1;
            refreshPending = true;
            RefreshWhenVisible();
        }

        private void RefreshWhenVisible()
        {
            if (!IsLoaded || !IsVisible)
            {
                refreshPending = true;
                statusRefreshTimer.Stop();
                return;
            }
            if (refreshPending) RefreshSourcesAndSettings();
            statusRefreshTimer.Start();
        }

        public void RefreshSourcesAndSettings()
        {
            refreshPending = false;
            loading = true;
            try
            {
                AudioHapticsProfileSettings settings = CurrentSettings;
                PopulateAudioSources(settings);
                if (settings == null)
                {
                    SetEditorEnabled(false);
                    enabledToggle.IsChecked = false;
                    UpdateStatus(null);
                    return;
                }

                settings.Normalize();
                enabledToggle.IsChecked = settings.Enabled;
                gainSlider.Value = settings.GainPercent;
                gainValueText.Text = $"{settings.GainPercent}%";
                UpdateGainPresetVisuals(settings.GainPercent);
                bassFocusCombo.SelectedIndex = (int)settings.BassFocus;
                UpdateFrequencyControls(settings);
                responseCombo.SelectedIndex = (int)settings.Response;
                attackCombo.SelectedIndex = (int)settings.Attack;
                releaseCombo.SelectedIndex = (int)settings.Release;
                SelectStoredSource(settings);
                automaticGameDetectionToggle.IsChecked =
                    settings.AutomaticGameDetection;
                streamAppToSpeakerToggle.IsChecked =
                    settings.StreamAppAudioToController;
                streamAppToHeadsetOnlyToggle.IsChecked =
                    settings.StreamAppAudioToHeadsetOnly;
                SetEditorEnabled(true);
                UpdateAppSpeakerOption(settings);
                UpdateModeVisuals(settings.Mode);
                UpdateStatus(settings);
            }
            finally
            {
                loading = false;
            }
        }

        private AudioHapticsProfileSettings CurrentSettings =>
            deviceIndex >= 0 && deviceIndex < Global.TEST_PROFILE_ITEM_COUNT
                ? Global.store.audioHapticsSettings[deviceIndex]
                : null;

        private void PopulateAudioSources(AudioHapticsProfileSettings settings)
        {
            sourceCombo.ItemsSource = BuildAudioSourceChoices(settings, audioSessions);
            if (IsLoaded && IsVisible && !audioDiscoveryRunning)
                _ = DiscoverAudioSessionsAsync();
        }

        private async System.Threading.Tasks.Task DiscoverAudioSessionsAsync()
        {
            audioDiscoveryRunning = true;
            try
            {
                // Core Audio/COM and process discovery can take hundreds of
                // milliseconds. Only publish plain snapshots on the UI thread.
                audioSessions = await System.Threading.Tasks.Task.Run(discoverAudioSessions);
                if (!IsLoaded || !IsVisible || Dispatcher.HasShutdownStarted) return;
                bool wasLoading = loading;
                loading = true;
                try
                {
                    sourceCombo.ItemsSource = BuildAudioSourceChoices(CurrentSettings, audioSessions);
                    if (CurrentSettings != null) SelectStoredSource(CurrentSettings);
                }
                finally { loading = wasLoading; }
            }
            catch
            {
                // Keep the stored choice if Windows is rebuilding its graph.
                // The refresh button can retry; this never changes audio routing.
            }
            finally { audioDiscoveryRunning = false; }
        }

        internal static List<AudioSourceChoice> BuildAudioSourceChoices(
            AudioHapticsProfileSettings settings,
            IReadOnlyList<AppAudioSnapshot> sessions)
        {
            List<AudioSourceChoice> choices = new List<AudioSourceChoice>
            {
                new AudioSourceChoice { DisplayName = global::DS4Windows.UiText.Get("System audio · default output"), Kind = AudioHapticsSourceKind.SystemAudio },
                new AudioSourceChoice { DisplayName = global::DS4Windows.UiText.Get("Controller audio"), Kind = AudioHapticsSourceKind.ControllerAudio },
            };
            if (settings?.AutomaticGameDetection == true)
            {
                choices.Add(new AudioSourceChoice
                {
                    DisplayName = global::DS4Windows.UiText.Get("No fallback app selected"),
                    Kind = AudioHapticsSourceKind.AppSession,
                });
            }

            foreach (AppAudioSnapshot session in sessions)
            {
                choices.Add(new AudioSourceChoice
                {
                    DisplayName = global::DS4Windows.UiText.Format("{0}  ·  App", session.Name),
                    Kind = AudioHapticsSourceKind.AppSession,
                    ProcessId = session.ProcessId,
                    ExecutableName = session.ExecutableName,
                    ProcessPath = session.ProcessPath,
                    SessionIdentifier = session.SessionIdentifier,
                    SessionInstanceIdentifier = session.SessionInstanceIdentifier,
                });
            }

            if (settings?.Source == AudioHapticsSourceKind.AppSession &&
                !choices.Any(choice => SourceMatches(choice, settings)))
            {
                choices.Add(new AudioSourceChoice
                {
                    DisplayName = global::DS4Windows.UiText.Format("{0}  ·  Unavailable", (string.IsNullOrWhiteSpace(settings.DisplayName) ? settings.ExecutableName : settings.DisplayName)),
                    Kind = AudioHapticsSourceKind.AppSession,
                    ProcessId = settings.ProcessId,
                    ExecutableName = settings.ExecutableName,
                    ProcessPath = settings.ProcessPath,
                    SessionIdentifier = settings.SessionIdentifier,
                    SessionInstanceIdentifier = settings.SessionInstanceIdentifier,
                });
            }

            return choices
                .GroupBy(choice => $"{choice.Kind}:{choice.ProcessId}:{choice.SessionInstanceIdentifier}")
                .Select(group => group.First())
                .ToList();
        }

        private void SelectStoredSource(AudioHapticsProfileSettings settings)
        {
            sourceCombo.SelectedItem = sourceCombo.Items.Cast<AudioSourceChoice>()
                .FirstOrDefault(choice => SourceMatches(choice, settings))
                ?? (settings.AutomaticGameDetection
                    ? sourceCombo.Items.Cast<AudioSourceChoice>()
                        .FirstOrDefault(choice => choice.Kind ==
                            AudioHapticsSourceKind.AppSession)
                    : null)
                ?? sourceCombo.Items.Cast<AudioSourceChoice>().FirstOrDefault();
        }

        internal static bool SourceMatches(AudioSourceChoice choice, AudioHapticsProfileSettings settings)
        {
            if (choice.Kind != settings.Source) return false;
            if (choice.Kind != AudioHapticsSourceKind.AppSession) return true;
            if (settings.AutomaticGameDetection && settings.ProcessId == 0 &&
                string.IsNullOrWhiteSpace(settings.ExecutableName) &&
                choice.ProcessId == 0 &&
                string.IsNullOrWhiteSpace(choice.ExecutableName)) return true;
            if (!string.IsNullOrEmpty(settings.SessionInstanceIdentifier) &&
                choice.SessionInstanceIdentifier == settings.SessionInstanceIdentifier) return true;
            if (!string.IsNullOrEmpty(settings.SessionIdentifier) &&
                choice.SessionIdentifier == settings.SessionIdentifier) return true;
            if (!string.IsNullOrEmpty(settings.ProcessPath) &&
                string.Equals(choice.ProcessPath, settings.ProcessPath, StringComparison.OrdinalIgnoreCase)) return true;
            return settings.ProcessId > 0 && choice.ProcessId == settings.ProcessId;
        }

        private void SetEditorEnabled(bool hasDevice)
        {
            enabledToggle.IsEnabled = hasDevice;
            gainSlider.IsEnabled = hasDevice;
            sourceCombo.IsEnabled = hasDevice;
            mixModeButton.IsEnabled = hasDevice;
            replaceModeButton.IsEnabled = hasDevice;
            bool custom = CurrentSettings?.CustomFrequencyFilters == true;
            customFiltersToggle.IsEnabled = hasDevice;
            lowPassSlider.IsEnabled = highPassSlider.IsEnabled = hasDevice && custom;
            bassFocusCombo.IsEnabled = hasDevice && !custom;
            responseCombo.IsEnabled = hasDevice;
            attackCombo.IsEnabled = hasDevice;
            releaseCombo.IsEnabled = hasDevice;
            streamAppToSpeakerToggle.IsEnabled = hasDevice;
            streamAppToHeadsetOnlyToggle.IsEnabled = hasDevice;
            automaticGameDetectionToggle.IsEnabled = hasDevice;
        }

        private void UpdateAppSpeakerOption(
            AudioHapticsProfileSettings settings)
        {
            bool appSelected = settings?.Source ==
                AudioHapticsSourceKind.AppSession;
            streamAppToSpeakerPanel.Visibility = appSelected
                ? Visibility.Visible
                : Visibility.Collapsed;
            streamAppToSpeakerToggle.IsEnabled =
                CurrentSettings != null && appSelected;
            streamAppToSpeakerToggle.IsChecked = appSelected &&
                settings.StreamAppAudioToController;
            bool canSelectHeadset = CurrentSettings != null && appSelected &&
                settings.StreamAppAudioToController;
            streamAppToHeadsetOnlyPanel.IsEnabled = canSelectHeadset;
            streamAppToHeadsetOnlyToggle.IsChecked = canSelectHeadset &&
                settings.StreamAppAudioToHeadsetOnly;
        }

        private void UpdateModeVisuals(AudioHapticsMode mode)
        {
            mixModeButton.Style = mode == AudioHapticsMode.Mix
                ? FindResource("BridgeSelectedChoiceButtonStyle") as Style
                : FindResource("BridgeChoiceButtonStyle") as Style;
            replaceModeButton.Style = mode == AudioHapticsMode.Replace
                ? FindResource("BridgeSelectedChoiceButtonStyle") as Style
                : FindResource("BridgeChoiceButtonStyle") as Style;
            modeHelpText.Text = mode == AudioHapticsMode.Mix
                ? global::DS4Windows.UiText.Get("Mix adds audio-driven detail while preserving game-provided advanced haptics.")
                : IsNintendoAudioHapticsDevice
                    ? global::DS4Windows.UiText.Get("Replace uses only the selected audio for vibration. Choose Mix to keep game vibrations too.")
                    : global::DS4Windows.UiText.Get("Replace ignores game-provided advanced haptics and uses only the selected audio source.");
        }

        private bool IsNintendoAudioHapticsDevice => deviceIndex >= 0 &&
            deviceIndex < ControlService.CURRENT_DS4_CONTROLLER_LIMIT &&
            Program.rootHub?.DS4Controllers[deviceIndex] is
                DS4Windows.Switch2.Switch2RuntimeInputDevice;

        private void UpdateGainPresetVisuals(int gainPercent)
        {
            if (lowGainButton == null || mediumGainButton == null ||
                highGainButton == null)
            {
                return;
            }
            Style primary = FindResource("BridgeSelectedChoiceButtonStyle") as Style;
            Style secondary = FindResource("BridgeChoiceButtonStyle") as Style;
            lowGainButton.Style = gainPercent == 50 ? primary : secondary;
            mediumGainButton.Style = gainPercent == 100 ? primary : secondary;
            highGainButton.Style = gainPercent == 150 ? primary : secondary;
        }

        private void UpdateStatus(AudioHapticsProfileSettings settings)
        {
            if (settings == null)
            {
                statusText.Text = global::DS4Windows.UiText.Get("Select a controller");
                sourceStatusText.Text = global::DS4Windows.UiText.Get("No source");
                statusDot.Fill = FindBrush("MutedForegroundColor", Brushes.Gray);
                return;
            }

            sourceStatusText.Text = SourceDisplayName(settings);
            if (!settings.Enabled)
            {
                statusText.Text = global::DS4Windows.UiText.Get("Off");
                statusDot.Fill = FindBrush("MutedForegroundColor", Brushes.Gray);
                return;
            }

            bool liveController = deviceIndex >= 0 &&
                deviceIndex < ControlService.CURRENT_DS4_CONTROLLER_LIMIT &&
                Program.rootHub?.DS4Controllers[deviceIndex] != null;
            if (!liveController)
            {
                statusText.Text = global::DS4Windows.UiText.Get("Saved to profile");
                statusDot.Fill = FindBrush("AccentColor", Brushes.DodgerBlue);
                return;
            }

            AudioHapticsRuntimeStatus runtime =
                Program.rootHub.GetAudioHapticsStatus(deviceIndex);
            statusText.Text = runtime.Active &&
                !settings.AutomaticGameDetection ? global::DS4Windows.UiText.Get("Active") : runtime.Message;
            statusDot.Fill = runtime.Active
                ? FindBrush("SuccessColor", Brushes.LimeGreen)
                : FindBrush("AccentColor", Brushes.DodgerBlue);
        }

        internal static string SourceDisplayName(AudioHapticsProfileSettings settings) => settings.Source switch
        {
            AudioHapticsSourceKind.ControllerAudio => global::DS4Windows.UiText.Get("Controller audio"),
            AudioHapticsSourceKind.AppSession when
                settings.AutomaticGameDetection => global::DS4Windows.UiText.Get("Automatic game detection"),
            AudioHapticsSourceKind.AppSession => string.IsNullOrWhiteSpace(settings.DisplayName)
                ? (string.IsNullOrWhiteSpace(settings.ExecutableName) ? global::DS4Windows.UiText.Get("Selected app") : settings.ExecutableName)
                : settings.DisplayName,
            _ => global::DS4Windows.UiText.Get("System audio · default output"),
        };

        private Brush FindBrush(string key, Brush fallback) => TryFindResource(key) as Brush ?? fallback;

        private void Commit(Action<AudioHapticsProfileSettings> update)
        {
            if (loading || CurrentSettings == null) return;
            update(CurrentSettings);
            CurrentSettings.Normalize();
            UpdateModeVisuals(CurrentSettings.Mode);
            UpdateAppSpeakerOption(CurrentSettings);
            UpdateStatus(CurrentSettings);
            SettingsChanged?.Invoke(this, new ProfileFeatureSettingsChangedEventArgs(deviceIndex));
        }

        private void UpdateFrequencyControls(AudioHapticsProfileSettings settings)
        {
            bool previousLoading = loading;
            loading = true;
            try
            {
                customFiltersToggle.IsChecked = settings.CustomFrequencyFilters;
                lowPassSlider.Value = settings.LowPassHz;
                highPassSlider.Maximum = Math.Min(200, settings.LowPassHz - 10);
                highPassSlider.Value = settings.HighPassHz;
                lowPassValueText.Text = $"{settings.LowPassHz} Hz";
                highPassValueText.Text = $"{settings.HighPassHz} Hz";
                SetEditorEnabled(true);
            }
            finally { loading = previousLoading; }
        }

        private void CustomFiltersToggle_Click(object sender, RoutedEventArgs e)
        {
            Commit(settings => settings.CustomFrequencyFilters = customFiltersToggle.IsChecked == true);
            if (CurrentSettings != null) UpdateFrequencyControls(CurrentSettings);
        }

        private void FrequencySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (loading || CurrentSettings == null) return;
            Commit(settings =>
            {
                if (ReferenceEquals(sender, lowPassSlider)) settings.LowPassHz = (int)Math.Round(e.NewValue);
                else settings.HighPassHz = (int)Math.Round(e.NewValue);
            });
            UpdateFrequencyControls(CurrentSettings);
        }

        private void EnabledToggle_Click(object sender, RoutedEventArgs e) => Commit(settings => settings.Enabled = enabledToggle.IsChecked == true);
        private void GainSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            int value = (int)Math.Round(e.NewValue);
            gainValueText.Text = $"{value}%";
            UpdateGainPresetVisuals(value);
            Commit(settings => settings.GainPercent = value);
        }
        private void GainPreset_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && int.TryParse(button.Tag?.ToString(), out int value)) gainSlider.Value = value;
        }
        private void RefreshSources_Click(object sender, RoutedEventArgs e) => RefreshSourcesAndSettings();
        private void SourceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (sourceCombo.SelectedItem is not AudioSourceChoice choice) return;
            Commit(settings =>
            {
                settings.Source = choice.Kind;
                if (choice.Kind != AudioHapticsSourceKind.AppSession)
                {
                    settings.AutomaticGameDetection = false;
                }
                settings.ProcessId = choice.ProcessId;
                settings.DisplayName = settings.AutomaticGameDetection &&
                    choice.ProcessId == 0 &&
                    string.IsNullOrWhiteSpace(choice.ExecutableName)
                    ? string.Empty
                    : choice.DisplayName.Replace("  ·  App", string.Empty)
                        .Replace("  ·  Unavailable", string.Empty);
                settings.ExecutableName = choice.ExecutableName;
                settings.ProcessPath = choice.ProcessPath;
                settings.SessionIdentifier = choice.SessionIdentifier;
                settings.SessionInstanceIdentifier = choice.SessionInstanceIdentifier;
            });
        }
        private void AutomaticGameDetectionToggle_Click(object sender,
            RoutedEventArgs e)
        {
            Commit(settings =>
            {
                settings.AutomaticGameDetection =
                    automaticGameDetectionToggle.IsChecked == true;
                if (settings.AutomaticGameDetection)
                {
                    settings.Source = AudioHapticsSourceKind.AppSession;
                }
            });
            RefreshSourcesAndSettings();
        }
        private void StreamAppToSpeakerToggle_Click(object sender,
            RoutedEventArgs e) => Commit(settings =>
            {
                settings.StreamAppAudioToController =
                    streamAppToSpeakerToggle.IsChecked == true &&
                    settings.Source == AudioHapticsSourceKind.AppSession;
                if (!settings.StreamAppAudioToController)
                {
                    settings.StreamAppAudioToHeadsetOnly = false;
                }
                if (settings.StreamAppAudioToController && deviceIndex >= 0 &&
                    deviceIndex < Global.TEST_PROFILE_ITEM_COUNT)
                {
                    Global.DualSenseEnableSpeakerOutput[deviceIndex] = true;
                }
            });
        private void StreamAppToHeadsetOnlyToggle_Click(object sender,
            RoutedEventArgs e) => Commit(settings =>
            {
                settings.StreamAppAudioToHeadsetOnly =
                    settings.StreamAppAudioToController &&
                    streamAppToHeadsetOnlyToggle.IsChecked == true;
            });
        private void MixMode_Click(object sender, RoutedEventArgs e) => Commit(settings => settings.Mode = AudioHapticsMode.Mix);
        private void ReplaceMode_Click(object sender, RoutedEventArgs e) => Commit(settings => settings.Mode = AudioHapticsMode.Replace);
        private void BassFocusCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => Commit(settings => settings.BassFocus = (AudioHapticsBassFocus)Math.Max(0, bassFocusCombo.SelectedIndex));
        private void ResponseCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => Commit(settings => settings.Response = (AudioHapticsResponse)Math.Max(0, responseCombo.SelectedIndex));
        private void AttackCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => Commit(settings => settings.Attack = (AudioHapticsAttack)Math.Max(0, attackCombo.SelectedIndex));
        private void ReleaseCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => Commit(settings => settings.Release = (AudioHapticsRelease)Math.Max(0, releaseCombo.SelectedIndex));
    }
}
