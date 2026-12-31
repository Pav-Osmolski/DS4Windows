using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using DS4Windows;
using DS4Windows.InputDevices;
using DS4Windows.Switch2;
using DS4WinWPF.DS4Forms.ViewModels;
using DS4WinWPF.DS4Forms;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DS4WindowsTests;

[TestClass]
[DoNotParallelize]
public sealed class ControllerOverviewAudioTests
{
    [TestMethod]
    [DataRow(InputDeviceType.DualSense, ConnectionType.BT, 0x0CE6, true, true)]
    [DataRow(InputDeviceType.DualSense, ConnectionType.USB, 0x0CE6, true, true)]
    [DataRow(InputDeviceType.DualSense, ConnectionType.BT, 0x0DF2, true, true)]
    [DataRow(InputDeviceType.DualSense, ConnectionType.USB, 0x0DF2, true, true)]
    [DataRow(InputDeviceType.DS4, ConnectionType.BT, 0x09CC, true, true)]
    [DataRow(InputDeviceType.DS4, ConnectionType.USB, 0x09CC, true, false)]
    [DataRow(InputDeviceType.Switch2Pro, ConnectionType.BT, 0, false, false)]
    public void IdleAudioIndicatorsFollowThePhysicalControllerAndItsProfile(
        InputDeviceType type, ConnectionType connection, int pid, bool mic, bool speaker)
    {
        var device = new PhysicalDevice(type, connection, pid != 0, (ushort)pid);
        var hub = (ControlService)RuntimeHelpers.GetUninitializedObject(typeof(ControlService));
        hub.DS4Controllers = new DS4Device[ControlService.MAX_DS4_CONTROLLER_COUNT];
        hub.DS4Controllers[0] = device;
        hub.running = true;
        var card = Model(device).SelectedController;
        bool oldMic = Global.DualSenseEnableMicrophonePassthrough[0];
        bool oldSpeaker = Global.DualSenseEnableSpeakerOutput[0];
        try
        {
            foreach (bool enabled in new[] { true, false })
            foreach (bool stream in new[] { true, false })
            {
                Global.DualSenseEnableMicrophonePassthrough[0] = enabled;
                Global.DualSenseEnableSpeakerOutput[0] = stream;
                card.RefreshAudioIndicators(hub);
                Assert.AreEqual(mic && enabled, card.MicrophoneEnabled);
                Assert.IsFalse(card.MicrophoneForwarding);
                Assert.AreEqual(speaker && stream, card.SpeakerStreaming);
            }
            card.UpdateAudioIndicators(true, true, true);
            hub.DS4Controllers[0] = null;
            card.RefreshAudioIndicators(hub);
            Assert.IsFalse(card.MicrophoneEnabled || card.MicrophoneForwarding || card.SpeakerStreaming);
        }
        finally
        {
            Global.DualSenseEnableMicrophonePassthrough[0] = oldMic;
            Global.DualSenseEnableSpeakerOutput[0] = oldSpeaker;
        }
    }

    internal static MainWindowsViewModel JoystickOverviewModel() =>
        Model(new PhysicalDevice(InputDeviceType.DualSense, ConnectionType.USB));

    [TestMethod]
    public void JoystickOverviewEnablesNormalOutputAndRequestsProfileReload()
    {
        var previous = Global.OutContType[0];
        var previousTemp = Global.outDevTypeTemp[0];
        try
        {
            Assert.IsFalse(PortableLabContext.IsActive);
            var model = JoystickOverviewModel();
            var choice = model.OutputControllerChoices.Single(c => c.Type == OutContType.ViiperGenericJoystick);
            Assert.IsTrue(choice.IsEnabled);
            Assert.AreEqual("Generic Joystick", choice.Name);
            Assert.AreEqual(choice.Name, OutContType.ViiperGenericJoystick.ToDisplayName());
            Global.OutContType[0] = OutContType.ViiperGenericJoystick;
            Assert.AreEqual(choice.Name, model.SelectedOutputControllerName);
            Global.OutContType[0] = OutContType.ViiperX360;
            int changes = 0;
            model.QuickProfileSettingChanged += (_, e) =>
            {
                changes++;
                Assert.IsTrue(e.RequiresProfileReload);
                Assert.AreEqual(OutContType.ViiperGenericJoystick, e.RequestedOutputController);
            };
            model.SelectedOutputController = OutContType.ViiperGenericJoystick;
            Assert.AreEqual(OutContType.ViiperGenericJoystick, model.SelectedOutputController);
            Assert.AreEqual(1, changes);
        }
        finally { Global.OutContType[0] = previous; Global.outDevTypeTemp[0] = previousTemp; }
    }

    [TestMethod]
    [DataRow(InputDeviceType.Switch2Pro, ConnectionType.USB, true)]
    [DataRow(InputDeviceType.Switch2Pro, ConnectionType.BT, true)]
    [DataRow(InputDeviceType.Switch2JoyConLeft, ConnectionType.BT, false)]
    [DataRow(InputDeviceType.Switch2JoyConRight, ConnectionType.BT, false)]
    [DataRow(InputDeviceType.Switch2JoyConJoined, ConnectionType.BT, false)]
    [DataRow(InputDeviceType.SwitchPro, ConnectionType.USB, false)]
    public void UnsupportedAudioBindingsCannotRewriteSharedProfile(
        InputDeviceType type, ConnectionType connection, bool usbHelp)
    {
        using var profile = new AudioProfileScope();
        var model = Model(new PhysicalDevice(type, connection));
        Assert.IsFalse(model.SelectedControllerSupportsAudio);
        Assert.AreEqual(usbHelp, model.SelectedControllerShowsUsbHeadsetHelp);
        int changes = 0;
        model.QuickProfileSettingChanged += (_, _) => changes++;
        var before = profile.Snapshot();
        _ = model.ControllerAudioSourceId;
        model.SpeakerOutputEnabled = false;
        model.HeadsetOnlyAudio = false;
        model.MicrophoneInputEnabled = false;
        model.SpeakerVolumePercent = 99;
        model.HeadphoneVolumePercent = 99;
        model.MicrophoneVolumePercent = 99;
        model.SpeakerCompressionIndex = 2;
        model.SpeakerBassBoostDb = 6;
        model.MicrophoneNoiseSuppressionIndex = 2;
        model.ControllerAudioSourceId = "must-not-select-another-device";
        CollectionAssert.AreEqual(before, profile.Snapshot());
        Assert.AreEqual(0, changes, "An inapplicable binding must not save/reload the active profile.");
    }

    [TestMethod]
    public void GenuineDualSenseStillEditsItsManagedSpeakerLevel()
    {
        using var profile = new AudioProfileScope();
        var model = Model(new PhysicalDevice(InputDeviceType.DualSense, ConnectionType.USB, sony: true));
        Assert.IsTrue(model.SelectedControllerSupportsAudio);
        Assert.IsFalse(model.SelectedControllerShowsUsbHeadsetHelp);
        int changes = 0;
        model.QuickProfileSettingChanged += (_, _) => changes++;
        model.SpeakerVolumePercent = 100;
        Assert.AreEqual(byte.MaxValue, Global.DualSenseSpeakerVolume[0]);
        Assert.AreEqual(1, changes);
    }

    [TestMethod]
    public void EmptyOverviewDoesNotAdvertiseAConnectedUsbHeadset()
    {
        var model = new MainWindowsViewModel();
        Assert.IsFalse(model.SelectedControllerShowsUsbHeadsetHelp);
        Assert.IsFalse(model.SelectedControllerSupportsAudio);
    }

    [TestMethod]
    public void OverviewDiscoveryTextDistinguishesSearchFromDetectedDeviceSetup()
    {
        var searching = OverviewConnectionStatus.FromProgress(
            new(ControllerDiscoveryPhase.Searching));
        var preparing = OverviewConnectionStatus.FromProgress(
            new(ControllerDiscoveryPhase.Initialising, "DualSense"));

        Assert.IsTrue(searching.IsBusy);
        Assert.IsTrue(preparing.IsBusy);
        Assert.AreNotEqual(searching.Detail, preparing.Detail);
        StringAssert.Contains(preparing.Title, "DualSense");
        Assert.IsFalse(OverviewConnectionStatus.FromProgress(null).IsBusy);
    }

    [TestMethod]
    public void EveryOverviewAudioControlHasThePhysicalCapabilityGuard()
    {
        var xml = LoadOverview();
        XNamespace wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
        bool HasAudioVisibilityGuard(XElement element)
        {
            const string supportBinding = "{Binding SelectedControllerSupportsAudio}";
            if (((string)element.Attribute("Visibility"))?.Contains("SelectedControllerSupportsAudio") == true)
                return true;

            var style = element.Element(wpf + (element.Name.LocalName + ".Style"))?.Element(wpf + "Style");
            if (style == null && (string)element.Attribute("Style") is { } reference)
                style = xml.Descendants(wpf + "Style").FirstOrDefault(s =>
                    reference == "{StaticResource " + (string)s.Attribute(xaml + "Key") + "}");
            var triggers = style?.Element(wpf + "Style.Triggers")?.Elements(wpf + "MultiDataTrigger");
            return (triggers ?? []).Any(trigger =>
                trigger.Element(wpf + "MultiDataTrigger.Conditions")?.Elements(wpf + "Condition").Any(condition =>
                    (string)condition.Attribute("Binding") == supportBinding && (string)condition.Attribute("Value") == "True") == true &&
                trigger.Elements(wpf + "Setter").Any(setter =>
                    (string)setter.Attribute("Property") == "Visibility" && (string)setter.Attribute("Value") == "Visible") &&
                style.Elements(wpf + "Setter").Any(setter =>
                    (string)setter.Attribute("Property") == "Visibility" && (string)setter.Attribute("Value") == "Collapsed"));
        }

        foreach (string binding in new[] { "SpeakerOutputEnabled", "ControllerAudioRoute",
            "SpeakerVolumePercent", "HeadphoneVolumePercent", "MicrophoneInputEnabled",
            "MicrophoneVolumePercent", "SpeakerCompressionIndex", "SpeakerBassBoostDb",
            "MicrophoneNoiseSuppressionIndex", "ControllerAudioSourceId" })
        {
            var controls = xml.Descendants().Where(n => n.Attributes().Any(a =>
                a.Value.StartsWith("{Binding " + binding + ",", StringComparison.Ordinal))).ToArray();
            Assert.IsTrue(controls.Length > 0, binding);
            foreach (var control in controls)
                Assert.IsTrue(control.Ancestors().Any(HasAudioVisibilityGuard), binding);
        }
        var native = xml.Descendants(wpf + "Border").Single(n =>
            (string)n.Attribute(xaml + "Name") == "nativeUsbHeadsetCard");
        StringAssert.Contains((string)native.Attribute("Visibility"), "SelectedControllerShowsUsbHeadsetHelp");
        Assert.AreEqual("OpenWindowsSoundSettings_Click", (string)native.Descendants(wpf + "Button").Single().Attribute("Click"));
        Assert.IsFalse(native.Descendants(wpf + "Slider").Any());
    }

    private static void ValidateOptionalOverviewCards()
    {
        var overview = new ControllerOverviewControl
        {
            DataContext = Model(new PhysicalDevice(InputDeviceType.Switch2Pro, ConnectionType.USB))
        };
        var haptics = (FrameworkElement)overview.FindName("overviewAudioHapticsCard");
        var gyro = (FrameworkElement)overview.FindName("overviewGyroCard");
        var readings = (FrameworkElement)overview.FindName("overviewReadingsCard");
        Assert.AreEqual(Visibility.Collapsed, haptics.Visibility);
        Assert.AreEqual(Visibility.Collapsed, gyro.Visibility);
        Assert.AreEqual(Visibility.Collapsed, readings.Visibility);

        overview.Layout = new OverviewLayoutPreferences
        {
            ShowAudioHaptics = true,
            ShowGyro = true,
            ShowControllerReadings = true
        };
        Assert.AreEqual(Visibility.Collapsed, haptics.Visibility, "A synthetic device without an Audio Haptics transport must not expose its settings.");
        Assert.AreEqual(Visibility.Visible, gyro.Visibility);
        Assert.AreEqual(Visibility.Visible, readings.Visibility);
        overview.DataContext = new MainWindowsViewModel();
        Assert.AreEqual(Visibility.Collapsed, gyro.Visibility);
        Assert.AreEqual(Visibility.Collapsed, readings.Visibility);
    }

    private static void ValidateProfilePickerPortraitAlignment()
    {
        var model = Model(new PhysicalDevice(InputDeviceType.DualSense, ConnectionType.USB, sony: true));
        model.SelectedController.ProfileListCol.Add(new DS4WinWPF.ProfileEntity { Name = "Test profile" });
        var overview = new ControllerOverviewControl { DataContext = model };
        var picker = (ComboBox)overview.FindName("overviewProfilePicker");
        var profileStatus = (TextBlock)overview.FindName("overviewProfileStatus");
        var card = (Border)overview.FindName("overviewControllerCard");
        bool originalTemporary = Global.useTempProfile[0];
        try
        {
            foreach (int width in new[] { 660, 1100 })
            {
                Global.useTempProfile[0] = true;
                overview.Layout = overview.Layout with { ShowProfilePicker = false };
                ThemeConsistencyValidation.Layout(overview, width, 950);
                var before = card.RenderSize;
                overview.Layout = overview.Layout with { ShowProfilePicker = true };
                ThemeConsistencyValidation.Layout(overview, width, 950);
                Assert.AreEqual(before, card.RenderSize);
                Assert.AreEqual(Visibility.Visible, profileStatus.Visibility);
                Assert.IsTrue(profileStatus.TranslatePoint(new Point(), picker).Y >= picker.ActualHeight);
                Global.useTempProfile[0] = false;
                overview.Layout = overview.Layout with { ShowProfilePicker = false };
                ThemeConsistencyValidation.Layout(overview, width, 950);
                Assert.AreEqual(Visibility.Collapsed, profileStatus.Visibility);
            }
        }
        finally { Global.useTempProfile[0] = originalTemporary; }
    }

    private static void ValidateOverviewCardAlignmentAndFooter()
    {
        var overview = new ControllerOverviewControl
        {
            DataContext = Model(new PhysicalDevice(InputDeviceType.DualSense, ConnectionType.USB, sony: true))
        };
        var footer = (Panel)overview.FindName("overviewQuickActions");
        var audio = (Border)overview.FindName("managedSpeakerRouteCard");
        var microphone = (Border)overview.FindName("overviewMicrophoneCardBorder");
        var haptics = (Border)overview.FindName("overviewAudioHapticsCard");
        var originalLayout = overview.Layout;
        ThemeConsistencyValidation.Layout(overview, 1280, 950);
        double audioHeight = audio.ActualHeight;
        double microphoneHeight = microphone.ActualHeight;
        Assert.AreEqual(audio.DesiredSize.Height - audio.Margin.Bottom, audioHeight, 0.1);
        Assert.AreEqual(microphone.DesiredSize.Height - microphone.Margin.Bottom, microphoneHeight, 0.1);
        var originalButtons = footer.Children.OfType<Button>()
            .Where(button => button.Visibility == Visibility.Visible)
            .ToDictionary(button => button, button => button.RenderSize);
        double footerHeight = footer.ActualHeight;

        overview.Layout = originalLayout with { ShowControllerReadings = true };
        ThemeConsistencyValidation.Layout(overview, 1280, 950);
        Assert.AreEqual(audioHeight, audio.ActualHeight, 0.1, "Controller Readings must not resize DualSense audio.");
        Assert.AreEqual(microphoneHeight, microphone.ActualHeight, 0.1, "Controller Readings must not resize Microphone.");

        overview.Layout = originalLayout with
        {
            ShowGyro = true,
            ShowControllerReadings = true,
            ShowSpecialActionsAction = true,
            ShowAxisConfigAction = true
        };
        ThemeConsistencyValidation.Layout(overview, 1280, 950);
        Assert.AreEqual(footerHeight, footer.ActualHeight, 0.1);
        Assert.IsFalse(footer.Children.OfType<Button>().Any(button => button.Tag as string == "1"));
        Assert.IsNull(new OverviewHeaderActionsControl().FindName("showButtonMappingAction"));
        Assert.AreEqual(originalButtons.Count + 2,
            footer.Children.OfType<Button>().Count(button => button.Visibility == Visibility.Visible));
        foreach (var (button, size) in originalButtons)
            Assert.AreEqual(size, button.RenderSize);
        var visibleButtons = footer.Children.OfType<Button>()
            .Where(button => button.Visibility == Visibility.Visible).ToArray();
        foreach (var button in visibleButtons)
            Assert.AreEqual(footerHeight, button.ActualHeight, 0.1);

        const double gap = 8;
        double narrowWidth = visibleButtons.Sum(button => button.ActualWidth)
            + gap * (visibleButtons.Length - 1) + footer.Margin.Left + footer.Margin.Right
            - visibleButtons[^1].ActualWidth / 2;
        ThemeConsistencyValidation.Layout(overview, narrowWidth, 950);
        var rows = visibleButtons.GroupBy(button => button.TranslatePoint(new Point(), footer).Y)
            .Select(row => row.ToArray()).ToArray();
        Assert.AreEqual(2, rows.Length);
        Assert.AreEqual(1, rows[1].Length, "The fixture should wrap to an uneven second row.");
        foreach (var row in rows)
        {
            double Left(Button button) => button.TranslatePoint(new Point(), footer).X;
            double right = Left(row[^1]) + row[^1].ActualWidth;
            Assert.AreEqual(Left(row[0]), footer.ActualWidth - right, 0.1, "Each row should be centred.");
            for (int i = 1; i < row.Length; i++)
                Assert.AreEqual(gap, Left(row[i]) - Left(row[i - 1]) - row[i - 1].ActualWidth, 0.1);
        }

        double secondRowTop = rows[1][0].TranslatePoint(new Point(), footer).Y;
        Assert.AreEqual(gap, secondRowTop - rows[0][0].ActualHeight, 0.1);
        Assert.AreEqual(secondRowTop + rows[1][0].ActualHeight, footer.ActualHeight, 0.1);
        ThemeConsistencyValidation.Layout(overview, 1280, 950);
        Assert.AreEqual(footerHeight, footer.ActualHeight, 0.1);

        Assert.AreEqual(audioHeight, audio.ActualHeight, 0.1, "Additional cards must not resize DualSense audio.");
        Assert.AreEqual(microphoneHeight, microphone.ActualHeight, 0.1, "Additional cards must not resize Microphone.");
        // The fixture provides a managed audio device without a live haptics transport.
        haptics.Visibility = Visibility.Visible;
        ThemeConsistencyValidation.Layout(overview, 1280, 950);
        Assert.AreEqual(audioHeight, audio.ActualHeight, 0.1);
        Assert.AreEqual(microphoneHeight, microphone.ActualHeight, 0.1);
        var feedback = (Border)((Panel)overview.FindName("overviewPrimaryCards")).Children[0];
        DockPanel Header(Border card) => (DockPanel)((Panel)card.Child).Children[0];
        double TitleTop(DockPanel header) =>
            ((TextBlock)header.Children[^1]).TranslatePoint(new Point(), header).Y;
        var referenceHeader = Header(feedback);
        var hoverKey = (DependencyPropertyKey)typeof(UIElement)
            .GetField("IsMouseOverPropertyKey", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null);
        foreach (var card in new[] { haptics, (Border)overview.FindName("overviewGyroCard"), (Border)overview.FindName("overviewReadingsCard") })
        {
            var header = Header(card);
            Assert.AreEqual(referenceHeader.ActualHeight, header.ActualHeight, 0.1,
                "A shortcut must not increase the height of a card header.");
            Assert.AreEqual(TitleTop(referenceHeader), TitleTop(header), 0.1);

            var shortcut = header.Children.OfType<Button>().Single();
            var glyph = (System.Windows.Shapes.Path)shortcut.Template.FindName("OpenGlyph", shortcut);
            var title = (TextBlock)header.Children[^1];
            Assert.AreEqual(title.FontSize, glyph.ActualHeight, 0.1);
            Assert.AreEqual(glyph.ActualWidth, glyph.ActualHeight, 0.1);
            Assert.AreEqual(header.ActualHeight / 2,
                glyph.TranslatePoint(new Point(0, glyph.ActualHeight / 2), header).Y, 0.1);
            Assert.AreEqual(Colors.Transparent, ((SolidColorBrush)((Grid)glyph.Parent).Background).Color);
            Assert.AreEqual(shortcut.FindResource("ForegroundColor"), glyph.Stroke);
            Assert.AreEqual(shortcut.FindResource("ThemeFocusVisual"), shortcut.FocusVisualStyle);
            shortcut.SetValue(hoverKey, true);
            Assert.AreEqual(shortcut.FindResource("AccentColor"), glyph.Stroke);
            shortcut.SetValue(hoverKey, false);
        }

        var mode = (ComboBox)overview.FindName("overviewHapticsMode");
        var modeRow = (Grid)mode.Parent;
        var modeLabel = modeRow.Children.OfType<TextBlock>().Single();
        var dynamicRange = (ComboBox)overview.FindName("speakerCompressionCombo");
        var dynamicRangeRow = (Grid)dynamicRange.Parent;
        Assert.AreEqual(DS4WinWPF.Translations.Strings.ResourceManager.GetString("Mode"), modeLabel.Text);
        Assert.AreEqual(mode.ActualHeight, dynamicRange.ActualHeight, 0.1);
        Assert.AreEqual(dynamicRange.TranslatePoint(new Point(), dynamicRangeRow).X / dynamicRangeRow.ActualWidth,
            mode.TranslatePoint(new Point(), modeRow).X / modeRow.ActualWidth, 0.001);
        Assert.AreEqual(mode.ActualHeight / 2,
            modeLabel.TranslatePoint(new Point(0, modeLabel.ActualHeight / 2), mode).Y, 0.1);

        var readings = (FrameworkElement)overview.FindName("overviewReadingsValues");
        readings.Visibility = Visibility.Visible;
        ThemeConsistencyValidation.Layout(overview, 1280, 950);
        foreach (string side in new[] { "Left", "Right" })
        {
            var stick = (Canvas)((FrameworkElement)overview.FindName($"overview{side}Stick")).Parent;
            Assert.AreEqual(104d, stick.ActualWidth, 0.1);
            Assert.AreEqual(104d, stick.ActualHeight, 0.1);
            var trigger = (ProgressBar)overview.FindName($"overview{side}Trigger");
            double CenterX(FrameworkElement element) =>
                element.TranslatePoint(new Point(element.ActualWidth / 2, 0), overview).X;
            Assert.AreEqual(CenterX(stick), CenterX(trigger), 0.1);
            trigger.Value = 128;
            var fill = (FrameworkElement)trigger.Template.FindName("PART_Indicator", trigger);
            Assert.AreEqual(trigger.ActualWidth * 128 / 255, fill.Width, 0.1);
        }

        var gyroMode = (ComboBox)overview.FindName("overviewGyroMode");
        var gyroDescription = (TextBlock)overview.FindName("overviewGyroModeDescription");
        var output = (ComboBox)overview.FindName("outputControllerCombo");
        var outputFields = (StackPanel)output.Parent;
        var outputDescription = (TextBlock)outputFields.Children[outputFields.Children.IndexOf(output) - 1];
        Assert.AreEqual(DS4WinWPF.Translations.Strings.ResourceManager.GetString("OverviewGyroOutputModeDescription"),
            gyroDescription.Text);
        Assert.AreEqual(outputDescription.FontSize, gyroDescription.FontSize);
        Assert.AreEqual(outputDescription.Margin, gyroDescription.Margin);
        Assert.AreEqual(outputDescription.Foreground, gyroDescription.Foreground);
        Assert.IsTrue(gyroDescription.TranslatePoint(new Point(0, gyroDescription.ActualHeight), gyroMode).Y < 0);
        CollectionAssert.AreEqual(
            new[] { GyroOutMode.Controls, GyroOutMode.Mouse, GyroOutMode.MouseJoystick, GyroOutMode.DirectionalSwipe, GyroOutMode.Passthru },
            gyroMode.Items.OfType<ComboBoxItem>().Select(item => (GyroOutMode)item.Tag).ToArray());
        var calibration = (Button)overview.FindName("overviewGyroCardCalibrationButton");
        int calibrationRequests = 0;
        overview.GyroCalibrationRequested += (_, _) => calibrationRequests++;
        calibration.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.AreEqual(1, calibrationRequests);
        Assert.AreEqual(200d, ((Slider)overview.FindName("overviewHapticsGain")).Maximum);
    }

    private static void WaitForStatusArrow(RotateTransform rotation, double expected)
    {
        // Popup dismissal can schedule the return transition after the first
        // dispatcher turn. Observe completion, with a bounded failure deadline.
        var deadline = System.Diagnostics.Stopwatch.StartNew();
        while (Math.Abs(rotation.Angle - expected) > 0.1 && deadline.Elapsed < TimeSpan.FromSeconds(2))
            DisclosureAnimationTests.Pump(20);
        Assert.AreEqual(expected, rotation.Angle, 0.1);
    }

    private static MainWindowsViewModel Model(DS4Device device, string profileName = "Test profile")
    {
        var model = new MainWindowsViewModel();
        // Avoid invoking live runtime/endpoint discovery in a pure binding test.
        var card = new CompositeDeviceModel(device, 0, profileName, new DS4WinWPF.ProfileList());
        typeof(MainWindowsViewModel).GetField("selectedController", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(model, card);
        var status = ControllerRuntimeStatusPolicy.Evaluate(new ControllerRuntimeSignals(
            true, true, true, true, !string.IsNullOrEmpty(profileName), true,
            ControllerRuntimeLaneState.NotRequired, ControllerRuntimeLaneState.NotRequired,
            ControllerRuntimeLaneState.NotRequired, ControllerRuntimeLaneState.NotRequired,
            "Xbox 360", profileSelected: !string.IsNullOrEmpty(profileName)));
        typeof(MainWindowsViewModel).GetField("selectedControllerStartupStatus", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(model, status);
        return model;
    }

    private static void ValidateCustomCardPlacement()
    {
        var overview = new ControllerOverviewControl
        {
            DataContext = Model(new PhysicalDevice(InputDeviceType.DualSense, ConnectionType.USB, sony: true)),
        };
        var order = new OverviewCardOrder("Feedback,Audio|Levels,Microphone,Feedback,Unknown");
        CollectionAssert.AreEqual(new[] { OverviewCard.Feedback, OverviewCard.Audio, OverviewCard.AudioHaptics, OverviewCard.Gyro }, order.Left);
        Assert.IsTrue(order.Move(OverviewCard.Feedback, 1, 0, OverviewColumnMode.Variable, apply: true));
        Assert.IsTrue(order.Move(OverviewCard.Microphone, 0, -1, OverviewColumnMode.Variable, apply: true));
        Assert.IsTrue(order.Move(OverviewCard.Feedback, 0, -1, OverviewColumnMode.OneColumn, apply: true));
        Assert.IsTrue(order.Move(OverviewCard.Feedback, 1, 0, OverviewColumnMode.TwoColumns, apply: true));

        var primary = (Panel)overview.FindName("overviewPrimaryCards");
        var secondary = (Panel)overview.FindName("overviewSecondaryCards");
        var feedback = (FrameworkElement)overview.FindName("overviewFeedbackCard");
        var levels = (FrameworkElement)overview.FindName("overviewLevelsCard");
        var controller = (FrameworkElement)overview.FindName("overviewControllerCard");

        double Left(FrameworkElement element) => element.TranslatePoint(new Point(), overview).X;
        double Top(FrameworkElement element) => element.TranslatePoint(new Point(), overview).Y;

        overview.Layout = overview.Layout with { CardPlacement = order.ToString() };
        ThemeConsistencyValidation.Layout(overview, 1240, 950);
        Assert.AreSame(secondary, feedback.Parent);
        Assert.AreSame(secondary, levels.Parent);
        Assert.IsGreaterThan(Left(primary), Left(secondary));
        Assert.IsGreaterThan(Top(controller), Top(feedback));
        Assert.IsGreaterThan(Top(feedback), Top(levels));
        var cardsPanel = (Grid)overview.FindName("quickProfileControls");
        var beforeLevels = levels.TranslatePoint(new Point(30, 4), cardsPanel);
        var drop = overview.FindCardDropTarget(OverviewCard.Audio, beforeLevels).Value;
        Assert.AreEqual(1, drop.Column);
        Assert.AreEqual(OverviewCard.Levels, drop.Anchor);
        Assert.IsFalse(drop.InsertAfter);
        var dragged = new OverviewCardOrder(overview.Layout.CardPlacement);
        dragged.Place(OverviewCard.Audio, drop.Column, drop.Anchor, drop.InsertAfter);
        Assert.IsFalse(dragged.Left.Contains(OverviewCard.Audio));
        Assert.AreEqual(OverviewCard.Audio, dragged.Right[dragged.Right.IndexOf(OverviewCard.Levels) - 1]);
        var afterLevels = levels.TranslatePoint(new Point(30, levels.ActualHeight - 2), cardsPanel);
        drop = overview.FindCardDropTarget(OverviewCard.Audio, afterLevels).Value;
        Assert.AreEqual(OverviewCard.Levels, drop.Anchor);
        Assert.IsTrue(drop.InsertAfter);
        Assert.IsNull(overview.FindCardDropTarget(OverviewCard.Audio, new Point(30, -25)));
        var grip = ThemeConsistencyValidation.Visuals(feedback).OfType<System.Windows.Controls.Primitives.Thumb>()
            .Single(thumb => Equals(thumb.Tag, "Feedback"));
        Assert.AreEqual(Visibility.Visible, grip.Visibility);
        overview.Layout = overview.Layout with { LockCardPositions = true };
        Assert.AreEqual(Visibility.Collapsed, grip.Visibility);
        Assert.IsNull(overview.FindCardDropTarget(OverviewCard.Audio, beforeLevels));
        overview.Layout = overview.Layout with { LockCardPositions = false };

        ThemeConsistencyValidation.Layout(overview, 690, 950);
        Assert.AreEqual(Left(primary), Left(secondary), 0.1);
        Assert.IsGreaterThan(Top(primary), Top(secondary));
        beforeLevels = levels.TranslatePoint(new Point(30, 4), cardsPanel);
        drop = overview.FindCardDropTarget(OverviewCard.Audio, beforeLevels).Value;
        Assert.AreEqual(OverviewCard.Levels, drop.Anchor);
        Assert.AreEqual(1, drop.Column);

        overview.Layout = overview.Layout with { ColumnMode = OverviewColumnMode.TwoColumns };
        ThemeConsistencyValidation.Layout(overview, 690, 950);
        Assert.AreEqual(Left(primary), Left(secondary), 0.1);
        Assert.IsGreaterThan(Top(primary), Top(secondary));
        ThemeConsistencyValidation.Layout(overview, 1240, 950);
        Assert.IsGreaterThan(Left(primary), Left(secondary));
        Assert.AreSame(secondary, feedback.Parent);

        overview.Layout = overview.Layout with { ColumnMode = OverviewColumnMode.OneColumn };
        ThemeConsistencyValidation.Layout(overview, 1240, 950);
        Assert.AreEqual(Left(primary), Left(secondary), 0.1);
        Assert.IsGreaterThan(Top(primary), Top(secondary));
        var singleCard = overview.Layout with { ShowAudio = false, ShowLevels = false, ShowMicrophone = false };
        overview.Layout = singleCard with { ColumnMode = OverviewColumnMode.Variable };
        ThemeConsistencyValidation.Layout(overview, 1240, 950);
        Assert.AreEqual(Left(primary), Left(secondary), 0.1);
        overview.Layout = singleCard with { ColumnMode = OverviewColumnMode.TwoColumns };
        ThemeConsistencyValidation.Layout(overview, 1240, 950);
        Assert.IsGreaterThan(Left(primary), Left(secondary), "Two-column mode keeps an empty column when there is room.");
        drop = overview.FindCardDropTarget(OverviewCard.Feedback, new Point(30, 10)).Value;
        Assert.AreEqual(0, drop.Column);
        Assert.IsNull(drop.Anchor);
        Assert.IsGreaterThan(0d, drop.Width);
    }

    // Called on the existing theme test's STA. There can be only one WPF
    // Application per process, so do not create a competing test app/window.
    internal static void RenderMicrophoneIndicators(AppThemeChoice theme, FrameworkElement connection,
        string directory, List<string> images)
    {
        var controller = new PhysicalDevice(InputDeviceType.DualSense, ConnectionType.BT, sony: true);
        var model = Model(controller, "Default");
        model.SelectedController.UpdateAudioIndicators(true, false, true);
        var overview = new ControllerOverviewControl { DataContext = model };
        overview.Layout = overview.Layout with { ShowLevels = true, ShowWindowsAudioOutput = true };
        overview.SetResourceReference(Control.ForegroundProperty, "ForegroundColor");
        ThemeConsistencyValidation.Layout(overview, 1100, 950);
        overview.ApplyWindowsAudioOutput(new("Speakers (Focusrite USB Audio)", 0, -1));
        overview.UpdateLayout();
        var badge = (Border)overview.FindName("overviewMicrophoneBadge");
        var portrait = (Border)overview.FindName("overviewControllerPortrait");
        var levels = (Border)overview.FindName("overviewLevelsCard");
        Assert.AreEqual(Visibility.Visible, badge.Visibility);
        Assert.IsTrue(levels.ActualWidth > 0);
        RenderTargetBitmap CapturePortrait()
        {
            var image = new RenderTargetBitmap((int)Math.Ceiling(portrait.ActualWidth * 2),
                (int)Math.Ceiling(portrait.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
            image.Render((Visual)portrait.Parent);
            return image;
        }
        var idlePortrait = CapturePortrait();
        model.SelectedController.UpdateAudioIndicators(true, true, true);
        overview.UpdateLayout();
        var charge = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var level in new[] { 9, 50, 100 })
            charge.Children.Add(new ControllerBattery { Indicator = new(level, true), DisplayText = $"{level}%+",
                Margin = new Thickness(0, 0, 8, 0) });
        ThemeConsistencyValidation.Layout(charge, 260, 20);
        var preview = new DrawingVisual();
        using (var drawing = preview.RenderOpen())
        {
            drawing.DrawRectangle((Brush)Application.Current.FindResource("CardBackgroundColor"), null, new Rect(0, 0, 500, 154));
            void Draw(Visual visual, Rect rect, double x, double y)
            {
                var brush = new VisualBrush(visual) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = rect };
                drawing.DrawRectangle(brush, null, new Rect(x, y, rect.Width, rect.Height));
            }
            drawing.DrawImage(idlePortrait, new Rect(8, 8, 104, 73));
            drawing.DrawImage(CapturePortrait(), new Rect(118, 8, 104, 73));
            var gallery = connection;
            while (VisualTreeHelper.GetParent(gallery) is FrameworkElement parent) gallery = parent;
            Draw(gallery, new Rect(connection.TranslatePoint(new Point(), gallery), new Size(185, 19)), 238, 15);
            Draw(charge, new Rect(0, 0, 260, 20), 238, 48);
            Draw(levels, new Rect(0, 0, 374, 62), 8, 84);
        }
        var bitmap = new RenderTargetBitmap(1000, 308, 192, 192, PixelFormats.Pbgra32);
        bitmap.Render(preview);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        string path = Path.Combine(directory, $"microphone-indicators-{theme}.png");
        using (var stream = File.Create(path)) png.Save(stream);
        images.Add(path);
    }

    internal static void ValidateRenderedOverview(ControllerOverviewControl overview,
        string resultsDirectory, List<string> renderedFiles)
    {
        ValidateDiscoveryCard(overview);
        ValidateImmediateSliderLabels(overview);
        ValidateOptionalOverviewCards();
        ValidateOverviewCardAlignmentAndFooter();
        ValidateCustomCardPlacement();
        ValidateProfilePickerPortraitAlignment();
        var resources = Application.Current.Resources.MergedDictionaries;
        var originalTheme = resources[0];
        foreach (string name in new[] { "DefaultTheme", "DarkTheme", "Graphite", "Paper", "Midnight", "HighContrast" })
        {
            string basis = name is "DefaultTheme" or "Paper" ? "DefaultTheme" : "DarkTheme";
            resources[0] = new ResourceDictionary { Source = new Uri($"/DS4Windows;component/DS4Forms/Themes/{basis}.xaml", UriKind.Relative) };
            var themedOverview = new ControllerOverviewControl();
            if (name is not "DefaultTheme" and not "DarkTheme")
                themedOverview.Resources.MergedDictionaries.Add(DS4WinWPF.DS4Forms.Themes.AppThemeCatalog.Create(
                    Enum.Parse<AppThemeChoice>(name), highContrast: false));
            themedOverview.SetResourceReference(Control.ForegroundProperty, "ForegroundColor");
            themedOverview.SetResourceReference(Control.BackgroundProperty, "SurfaceBackgroundColor");
            var protectedController = new PhysicalDevice(InputDeviceType.DualSense, ConnectionType.USB, sony: true)
            {
                CurrentExclusiveStatus = DS4Device.ExclusiveStatus.HidHideAffected
            };
            themedOverview.DataContext = Model(protectedController);
            ThemeConsistencyValidation.Layout(themedOverview, 1100, 950);
            var portrait = (Border)themedOverview.FindName("overviewControllerPortrait");
            var badge = (Border)themedOverview.FindName("overviewMicrophoneBadge");
            var microphoneIcon = (Image)themedOverview.FindName("overviewMicrophoneIndicator");
            var controller = ((MainWindowsViewModel)themedOverview.DataContext).SelectedController;
            Assert.AreEqual(Visibility.Collapsed, badge.Visibility);
            var originalSize = portrait.RenderSize;
            var speakerBadge = (Border)themedOverview.FindName("overviewSpeakerBadge");
            var speakerIcon = (Image)themedOverview.FindName("overviewSpeakerIndicator");
            Assert.AreEqual(Visibility.Collapsed, speakerBadge.Visibility);
            controller.UpdateAudioIndicators(true, false, true);
            themedOverview.UpdateLayout();
            Assert.AreEqual(Visibility.Visible, badge.Visibility);
            Assert.AreEqual(Visibility.Visible, speakerBadge.Visibility);
            Assert.IsInstanceOfType<DrawingImage>(speakerIcon.Source);
            Assert.AreEqual(3d, speakerBadge.TranslatePoint(new Point(), portrait).X, 0.1);
            Assert.IsFalse(string.IsNullOrWhiteSpace(speakerIcon.ToolTip as string));
            Assert.AreEqual(speakerIcon.ToolTip, System.Windows.Automation.AutomationProperties.GetName(speakerIcon));
            var idleIcon = microphoneIcon.Source;
            var idleName = System.Windows.Automation.AutomationProperties.GetName(microphoneIcon);
            Assert.IsFalse(string.IsNullOrWhiteSpace(idleName));
            Assert.AreEqual(microphoneIcon.ToolTip, idleName);
            controller.UpdateAudioIndicators(true, true, true);
            themedOverview.UpdateLayout();
            Assert.AreNotSame(idleIcon, microphoneIcon.Source);
            Assert.AreNotEqual(idleName, microphoneIcon.ToolTip);
            Assert.AreEqual(Visibility.Visible, badge.Visibility);
            Assert.IsInstanceOfType<DrawingImage>(microphoneIcon.Source);
            Assert.IsFalse(string.IsNullOrWhiteSpace(System.Windows.Automation.AutomationProperties.GetName(microphoneIcon)));
            Assert.AreEqual(microphoneIcon.ToolTip, System.Windows.Automation.AutomationProperties.GetName(microphoneIcon));
            Assert.AreEqual(originalSize, portrait.RenderSize);
            var badgeOrigin = badge.TranslatePoint(new Point(), portrait);
            Assert.AreEqual(3d, badgeOrigin.Y, 0.1);
            Assert.AreEqual(3d, portrait.ActualWidth - badgeOrigin.X - badge.ActualWidth, 0.1);
            controller.UpdateAudioIndicators(true, false, false);
            themedOverview.UpdateLayout();
            Assert.AreEqual(Visibility.Visible, badge.Visibility);
            Assert.AreEqual(Visibility.Collapsed, speakerBadge.Visibility);
            Assert.AreEqual(idleName, microphoneIcon.ToolTip);
            Assert.AreSame(idleIcon, microphoneIcon.Source);
            Assert.AreEqual(badgeOrigin, badge.TranslatePoint(new Point(), portrait));
            controller.UpdateAudioIndicators(false, false, true);
            themedOverview.UpdateLayout();
            Assert.AreEqual(Visibility.Collapsed, badge.Visibility);
            Assert.AreEqual(Visibility.Visible, speakerBadge.Visibility);
            controller.UpdateAudioIndicators(false, false, false);
            themedOverview.UpdateLayout();
            Assert.AreEqual(Visibility.Collapsed, speakerBadge.Visibility);
            Assert.IsInstanceOfType<DrawingImage>(Model(new PhysicalDevice(InputDeviceType.DualSense, ConnectionType.BT, sony: true))
                .SelectedController.StatusSource);
            Assert.IsInstanceOfType<BitmapImage>(controller.StatusSource);
            var inputGap = (TextBlock)themedOverview.FindName("overviewRecentInputGap");
            var openInputTip = typeof(ControllerOverviewControl).GetMethod("OverviewInputRate_ToolTipOpening",
                BindingFlags.Instance | BindingFlags.NonPublic)!;
            openInputTip.Invoke(themedOverview, new object[] { null, null });
            Assert.AreEqual(Visibility.Collapsed, inputGap.Visibility);
            long now = Stopwatch.GetTimestamp();
            protectedController.InputTiming.Observe(now - Stopwatch.Frequency / 10);
            protectedController.InputTiming.Observe(now);
            openInputTip.Invoke(themedOverview, new object[] { null, null });
            Assert.AreEqual(Visibility.Visible, inputGap.Visibility);
            StringAssert.Contains(inputGap.Text, "100");
            var fill = (Border)((ControllerBattery)themedOverview.FindName("overviewBatteryRow")).FindName("batteryFill");
            foreach (var (percent, brush) in new[]
            {
                (100, "SuccessColor"), (50, "SuccessColor"), (25, "SuccessColor"),
                (24, "WarningColor"), (11, "WarningColor"), (10, "DangerColor"), (0, "DangerColor")
            })
            {
                protectedController.SetBattery(percent);
                themedOverview.DataContext = Model(protectedController);
                themedOverview.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.DataBind);
                Assert.AreEqual(percent / 100d, ((ScaleTransform)fill.RenderTransform).ScaleX, 0.001);
                Assert.AreEqual(((SolidColorBrush)themedOverview.FindResource(brush)).Color,
                    ((SolidColorBrush)fill.Background).Color);
            }

            var model = Model(protectedController, "");
            themedOverview.DataContext = model;
            Assert.AreEqual("Select a profile", model.SelectedControllerStartupTitle);
            themedOverview.Measure(new Size(1100, 950));
            themedOverview.Arrange(new Rect(0, 0, 1100, 950));
            themedOverview.UpdateLayout();
            themedOverview.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Assert.IsFalse(((FrameworkElement)themedOverview.FindName("quickProfileControls")).IsEnabled);
            Assert.AreEqual(Visibility.Visible, ((FrameworkElement)themedOverview.FindName("profileSelectionNotice")).Visibility);
            Assert.IsTrue(((Button)themedOverview.FindName("selectProfileButton")).IsEnabled);
            Assert.AreEqual(((SolidColorBrush)themedOverview.FindResource("AccentColor")).Color,
                ((SolidColorBrush)((TextBlock)themedOverview.FindName("controllerStartupTitle")).Foreground).Color,
                "Profile guidance must retain readable contrast in light and dark themes.");
            var image = new RenderTargetBitmap(1100, 950, 96, 96, PixelFormats.Pbgra32);
            image.Render(themedOverview);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            Directory.CreateDirectory(resultsDirectory);
            string path = Path.Combine(resultsDirectory, $"overview-no-profile-{name}.png");
            using (var stream = File.Create(path)) encoder.Save(stream);
            renderedFiles.Add(path);
            themedOverview.DataContext = Model(protectedController);
            themedOverview.UpdateLayout();
            Assert.IsTrue(((FrameworkElement)themedOverview.FindName("quickProfileControls")).IsEnabled);
            Assert.AreEqual(Visibility.Collapsed, ((FrameworkElement)themedOverview.FindName("profileSelectionNotice")).Visibility);
            Assert.AreEqual(DS4WinWPF.Translations.Strings.HidHideAccess,
                ((TextBlock)themedOverview.FindName("overviewAccessStatus")).Text);
            var headerDevice = new PhysicalDevice(InputDeviceType.DualSense, ConnectionType.USB, sony: true, name: "DualSense")
            {
                CurrentExclusiveStatus = DS4Device.ExclusiveStatus.HidHideAffected
            };
            headerDevice.SetBattery(100, true);
            ValidateControllerCardWrapping(themedOverview.Resources, headerDevice, name, resultsDirectory, renderedFiles);
            // Status details live outside the card's layout, including long messages.
            var statusOverview = new ControllerOverviewControl { Resources = themedOverview.Resources, DataContext = Model(protectedController) };
            ThemeConsistencyValidation.Layout(statusOverview, 1100, 950);
            var statusButton = (System.Windows.Controls.Primitives.ToggleButton)statusOverview.FindName("controllerStatusButton");
            var statusPopup = (System.Windows.Controls.Primitives.Popup)statusOverview.FindName("controllerStatusPopup");
            var summaryCard = (FrameworkElement)statusOverview.FindName("overviewControllerCard");
            var toolbar = (FrameworkElement)statusOverview.FindName("quickProfileHeading");
            Rect StatusBounds(FrameworkElement element) => new(element.TranslatePoint(new Point(), statusOverview), element.RenderSize);
            // Popup needs a connected presentation source. Suppress the production
            // Loaded handler so this UI check cannot start endpoint discovery or save preferences.
            var loadedHandler = (RoutedEventHandler)Delegate.CreateDelegate(typeof(RoutedEventHandler), statusOverview,
                typeof(ControllerOverviewControl).GetMethod("ControllerOverviewControl_Loaded", BindingFlags.Instance | BindingFlags.NonPublic)!);
            statusOverview.RemoveHandler(FrameworkElement.LoadedEvent, loadedHandler);
            Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var statusHost = new Window { Content = statusOverview, Width = statusOverview.ActualWidth,
                Height = statusOverview.ActualHeight, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false, ShowActivated = false, Left = -20000, Top = -20000 };
            try
            {
                statusHost.Show();
                statusHost.UpdateLayout();
                Rect readyCardBounds = StatusBounds(summaryCard);
                Rect readyHeadingBounds = StatusBounds(toolbar);
                ValidateStatusLabelsAndBattery(statusOverview, protectedController, name, resultsDirectory, renderedFiles);
                var attentionModel = Model(protectedController);
                string attentionDetail = "Enable this controller's DS4Windows Audio playback device in Windows Sound to restore game haptics. Your headphones can remain the default output. " + new string('x', 1200);
                typeof(MainWindowsViewModel).GetField("selectedControllerStartupStatus", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(attentionModel, new ControllerStartupStatus(ControllerStartupStage.Attention, "Needs attention", attentionDetail));
                statusOverview.DataContext = attentionModel;
                statusOverview.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.DataBind);
                statusOverview.UpdateLayout();
                Assert.AreEqual(readyCardBounds, StatusBounds(summaryCard), "An attention message must not grow the controller card.");
                Assert.AreEqual(readyHeadingBounds, StatusBounds(toolbar), "An attention message must not move the heading.");
                var statusTitle = (TextBlock)statusOverview.FindName("controllerStartupTitle");
                var statusDot = (FrameworkElement)statusOverview.FindName("controllerStatusDot");
                var batteryRow = (FrameworkElement)statusOverview.FindName("overviewBatteryRow");
                var arrowFrame = (FrameworkElement)statusButton.Template.FindName("ArrowFrame", statusButton);
                double statusCentre = StatusBounds(statusButton).Top + statusButton.ActualHeight / 2;
                foreach (var part in new FrameworkElement[] { statusDot, batteryRow, arrowFrame })
                    Assert.AreEqual(statusCentre, StatusBounds(part).Top + part.ActualHeight / 2, 0.1, "Centre the badge text, dot, arrow and battery.");
                Assert.IsTrue(StatusBounds(batteryRow).Left > StatusBounds(statusButton).Right, "Keep status and battery inline.");
                Assert.AreEqual(26d, statusButton.ActualHeight, 0.1, "Leave 48 physical pixels inside the border at 200% scaling.");
                var textColour = ((SolidColorBrush)statusTitle.Foreground).Color;
                // Exercise the hover states and verify the arrow retains its severity colour.
                // The shared disclosure tests cover transition timing.
                var hoverBadge = new System.Windows.Controls.Primitives.ToggleButton
                    { Style = statusButton.Style, Resources = statusOverview.Resources, Foreground = statusTitle.Foreground, Content = "Needs attention" };
                ThemeConsistencyValidation.Layout(hoverBadge, 200, 26);
                var hoverKey = (DependencyPropertyKey)typeof(UIElement).GetField("IsMouseOverPropertyKey", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null);
                hoverBadge.SetValue(hoverKey, true);
                Assert.IsTrue(VisualStateManager.GoToState(hoverBadge, "MouseOver", false));
                var hoverArrowFrame = (FrameworkElement)hoverBadge.Template.FindName("ArrowFrame", hoverBadge);
                var arrow = ThemeConsistencyValidation.Visuals(hoverArrowFrame).OfType<System.Windows.Shapes.Path>()
                    .Single(path => path.Visibility == Visibility.Visible);
                Assert.AreEqual(textColour, ((SolidColorBrush)arrow.Stroke).Color, "Keep the arrow's status colour on hover.");
                hoverBadge.SetValue(hoverKey, false);
                Assert.IsTrue(VisualStateManager.GoToState(hoverBadge, "Normal", false));
                Assert.IsFalse(statusPopup.StaysOpen, "Clicking outside must dismiss the live popover.");
                statusButton.IsChecked = true;
                statusPopup.GetBindingExpression(System.Windows.Controls.Primitives.Popup.IsOpenProperty)?.UpdateTarget();
                DisclosureAnimationTests.Pump(160);
                statusOverview.UpdateLayout();
                Assert.IsTrue(statusPopup.IsOpen);
                Assert.IsFalse(statusButton.IsHitTestVisible, "While open, clicking the badge must dismiss through the outside-click path without toggling it open again.");
                Assert.IsTrue(statusButton.Focusable, "Keyboard toggling must remain available.");
                WaitForStatusArrow((RotateTransform)arrowFrame.RenderTransform, 180d);
                Assert.AreEqual(attentionDetail, ((TextBlock)statusOverview.FindName("controllerStatusDetail")).Text);
                Assert.AreEqual(readyCardBounds, StatusBounds(summaryCard), "Opening the status popover must not move the card.");
                var popupContent = (FrameworkElement)statusOverview.FindName("controllerStatusPopupContent");
                popupContent.UpdateLayout();
                Assert.IsFalse(ThemeConsistencyValidation.Visuals(popupContent).OfType<Button>().Any(), "Do not duplicate Sound settings in the status popover.");
                foreach (var capture in new[] { (element: (FrameworkElement)statusOverview, suffix: "card"), (element: popupContent, suffix: "popup") })
                {
                    int width = Math.Max(1, (int)Math.Ceiling(capture.element.ActualWidth));
                    int height = Math.Max(1, (int)Math.Ceiling(capture.element.ActualHeight));
                    var statusImage = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
                    statusImage.Render(capture.element);
                    var statusEncoder = new PngBitmapEncoder(); statusEncoder.Frames.Add(BitmapFrame.Create(statusImage));
                    string statusPath = Path.Combine(resultsDirectory, $"overview-status-{capture.suffix}-{name}.png");
                    using (var stream = File.Create(statusPath)) statusEncoder.Save(stream);
                    renderedFiles.Add(statusPath);
                }
                var source = PresentationSource.FromVisual(popupContent);
                var escape = new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, source, 0, System.Windows.Input.Key.Escape)
                    { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent };
                popupContent.RaiseEvent(escape);
                DisclosureAnimationTests.Pump(160);
                Assert.IsFalse(statusPopup.IsOpen, "Escape must close status details.");
                Assert.AreEqual(false, statusButton.IsChecked);
                WaitForStatusArrow((RotateTransform)arrowFrame.RenderTransform, 0d);
                statusButton.IsChecked = true;
                DisclosureAnimationTests.Pump(10);
                statusPopup.SetCurrentValue(System.Windows.Controls.Primitives.Popup.IsOpenProperty, false);
                Assert.AreEqual(false, statusButton.IsChecked, "Outside dismissal must reset the arrow state.");
                Assert.IsTrue(statusButton.IsHitTestVisible, "After dismissal the next deliberate click must open normally.");
                typeof(System.Windows.Controls.Primitives.ToggleButton).GetMethod("OnToggle", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(statusButton, null);
                DisclosureAnimationTests.Pump(10);
                Assert.IsTrue(statusPopup.IsOpen);
                typeof(System.Windows.Controls.Primitives.ToggleButton).GetMethod("OnToggle", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(statusButton, null);
                DisclosureAnimationTests.Pump(10);
                Assert.IsFalse(statusPopup.IsOpen, "A second keyboard toggle must close instead of reopen.");
                statusButton.IsChecked = true;
                statusOverview.DataContext = Model(protectedController);
                statusOverview.UpdateLayout();
                Assert.IsFalse(statusPopup.IsOpen, "Changing the controller context must dismiss stale details.");
                ValidateInlineProfileSwitching(statusOverview, protectedController);
            }
            finally
            {
                statusPopup.SetCurrentValue(System.Windows.Controls.Primitives.Popup.IsOpenProperty, false);
                statusHost.Content = null;
                statusHost.Close();
            }
            var audioCard = (Border)themedOverview.FindName("managedSpeakerRouteCard");
            var microphoneCard = (Border)themedOverview.FindName("overviewMicrophoneCardBorder");
            double Bottom(Border card) => card.TranslatePoint(new Point(0, card.ActualHeight), themedOverview).Y;
            Assert.AreEqual(audioCard.DesiredSize.Height - audioCard.Margin.Bottom, audioCard.ActualHeight, 0.1);
            Assert.AreEqual(microphoneCard.DesiredSize.Height - microphoneCard.Margin.Bottom, microphoneCard.ActualHeight, 0.1);

            themedOverview.Measure(new Size(660, 430));
            themedOverview.Arrange(new Rect(0, 0, 660, 430));
            themedOverview.UpdateLayout();
            Assert.IsTrue(Bottom(audioCard) < Bottom(microphoneCard));
            var scroll = (ScrollViewer)themedOverview.FindName("overviewScroll");
            var actions = (Panel)themedOverview.FindName("overviewQuickActions");
            Assert.IsNull(actions.Background);
            Assert.IsGreaterThan(0d, scroll.ScrollableHeight);
            var initialPosition = actions.TranslatePoint(new Point(), themedOverview);
            foreach (Button button in actions.Children.OfType<Button>().Where(button => button.Visibility == Visibility.Visible))
            {
                double top = button.TranslatePoint(new Point(), themedOverview).Y;
                Assert.AreEqual(16d, top - scroll.ActualHeight, 0.1);
                Assert.AreEqual(16d, themedOverview.ActualHeight - top - button.ActualHeight, 0.1);
            }
            scroll.ScrollToEnd();
            themedOverview.UpdateLayout();
            Assert.AreEqual(initialPosition, actions.TranslatePoint(new Point(), themedOverview),
                "Quick actions must stay above the footer while Overview scrolls.");

            var optionsButton = (Button)themedOverview.FindName("overviewDeviceOptionsButton");
            var controlButton = (Button)themedOverview.FindName("overviewControlPanelButton");
            var infoButton = (Button)themedOverview.FindName("overviewControllerInfoButton");
            var editButton = (Button)themedOverview.FindName("overviewEditProfileButton");
            var microphoneToggle = (CheckBox)themedOverview.FindName("overviewMicrophoneInputToggle");
            Assert.IsFalse(string.IsNullOrWhiteSpace(editButton.ToolTip?.ToString()));
            Assert.IsFalse(string.IsNullOrWhiteSpace(microphoneToggle.ToolTip?.ToString()));
            Assert.IsFalse(string.IsNullOrWhiteSpace(infoButton.ToolTip?.ToString()));
            Assert.IsFalse(string.IsNullOrWhiteSpace(optionsButton.ToolTip?.ToString()));
            Assert.IsFalse(string.IsNullOrWhiteSpace(controlButton.ToolTip?.ToString()));
            themedOverview.Layout = themedOverview.Layout with { ShowDeviceOptionsAction = false };
            themedOverview.UpdateLayout();
            Assert.AreEqual(Visibility.Collapsed, optionsButton.Visibility);
            Assert.AreEqual(Visibility.Visible, infoButton.Visibility, "Controller info belongs to the controller card.");
            themedOverview.Layout = themedOverview.Layout with { ShowQuickActions = false };
            themedOverview.UpdateLayout();
            Assert.AreEqual(Visibility.Collapsed, actions.Visibility);
            Assert.AreEqual(Visibility.Visible, scroll.Visibility, "Hiding the action bar must not hide Overview.");
            themedOverview.Layout = themedOverview.Layout with { ShowQuickActions = true };
            themedOverview.UpdateLayout();
            Assert.AreEqual(Visibility.Visible, actions.Visibility);
            Assert.AreEqual(Visibility.Collapsed, optionsButton.Visibility, "Restoring the bar must retain button choices.");
            themedOverview.Layout = themedOverview.Layout with { ShowDeviceOptionsAction = true };
            bool optionsRequested = false, panelRequested = false, infoRequested = false;
            themedOverview.DeviceOptionsRequested += (_, _) => optionsRequested = true;
            themedOverview.ControlPanelRequested += (_, _) => panelRequested = true;
            themedOverview.ControllerInfoRequested += (_, _) => infoRequested = true;
            optionsButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            controlButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            infoButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.IsTrue(optionsRequested && panelRequested && infoRequested);
            Assert.IsFalse(infoButton.IsDescendantOf(actions));

            themedOverview.Layout = themedOverview.Layout with { ShowControlPanelAction = false };
            themedOverview.UpdateLayout();
            Assert.AreEqual(Visibility.Collapsed, controlButton.Visibility);
            themedOverview.Layout = themedOverview.Layout with { ShowControlPanelAction = true };
            themedOverview.UpdateLayout();

            Rect Bounds(FrameworkElement element) => new(element.TranslatePoint(new Point(), themedOverview), element.RenderSize);
            var cards = (FrameworkElement)themedOverview.FindName("quickProfileControls");
            Assert.AreEqual(Visibility.Visible, ((TextBlock)themedOverview.FindName("overviewAccessStatus")).Visibility);
            var heading = (FrameworkElement)themedOverview.FindName("quickProfileHeading");
            Assert.AreEqual(DS4WinWPF.Translations.Strings.ResourceManager.GetString("UI_73633F28FF75F010"),
                heading.ToolTip as string);
            scroll.ScrollToHome();
            themedOverview.UpdateLayout();
            double expandedCardsTop = Bounds(cards).Top;
            var initialLayout = themedOverview.Layout;
            themedOverview.Layout = initialLayout with { ShowQuickProfileHeading = false };
            themedOverview.UpdateLayout();
            Assert.AreEqual(Visibility.Collapsed, heading.Visibility);
            Assert.IsTrue(Bounds(cards).Top < expandedCardsTop, "A hidden heading must reclaim its space.");
            themedOverview.Layout = initialLayout with
                { ShowFeedback = false, ShowAudio = false, ShowLevels = false, ShowMicrophone = false };
            themedOverview.UpdateLayout();
            Assert.AreEqual(Visibility.Collapsed, heading.Visibility);
            Assert.IsTrue(themedOverview.Layout.ShowQuickProfileHeading);
            themedOverview.Layout = initialLayout;
            themedOverview.UpdateLayout();
            Assert.AreEqual(Visibility.Visible, heading.Visibility);
            var levels = (FrameworkElement)themedOverview.FindName("overviewLevelsCard");

            var microphone = (FrameworkElement)themedOverview.FindName("overviewMicrophoneCard");
            themedOverview.Layout = themedOverview.Layout with { ShowLevels = false };
            themedOverview.UpdateLayout();
            Assert.AreEqual(Visibility.Collapsed, levels.Visibility);
            Assert.AreEqual(Visibility.Visible, microphone.Visibility);
            themedOverview.Layout = themedOverview.Layout with { ShowLevels = true };
            themedOverview.UpdateLayout();
            Assert.AreEqual(Visibility.Visible, levels.Visibility);
            // Synthetic endpoint snapshots exercise the real UI without changing
            // the user's Windows audio defaults or enumerating test devices.
            themedOverview.ApplyWindowsAudioOutput(new("Desktop headphones", 0, -1));
            themedOverview.UpdateLayout();
            var routeHelp = (TextBlock)themedOverview.FindName("windowsAudioRouteHelp");
            var route = (TextBlock)themedOverview.FindName("windowsAudioOutputText");
            var audioDescription = (TextBlock)themedOverview.FindName("controllerAudioDescription");
            Assert.AreEqual(audioDescription.FontSize, route.FontSize);
            Assert.AreEqual(audioDescription.Margin.Top, route.Margin.Top + ((FrameworkElement)route.Parent).Margin.Top);
            Assert.AreEqual(11d, route.FontSize);
            Assert.AreEqual(3d, route.Margin.Top);
            Assert.AreEqual(Visibility.Collapsed, routeHelp.Visibility);
            themedOverview.ApplyWindowsAudioOutput(new("DS4Windows Controller 1 Audio", 4, 0));
            themedOverview.Measure(new Size(1100, 950));
            themedOverview.Arrange(new Rect(0, 0, 1100, 950));
            themedOverview.UpdateLayout();
            Assert.AreEqual(Visibility.Visible, routeHelp.Visibility);
            StringAssert.Contains(((TextBlock)themedOverview.FindName("windowsAudioOutputText")).Text, "DS4Windows Controller 1 Audio");
            var routeImage = new RenderTargetBitmap(1100, 950, 96, 96, PixelFormats.Pbgra32);
            routeImage.Render(themedOverview);
            var routeEncoder = new PngBitmapEncoder();
            routeEncoder.Frames.Add(BitmapFrame.Create(routeImage));
            string routePath = Path.Combine(resultsDirectory, $"overview-windows-audio-{name}.png");
            using (var stream = File.Create(routePath)) routeEncoder.Save(stream);
            renderedFiles.Add(routePath);

            themedOverview.Layout = themedOverview.Layout with { ShowWindowsAudioOutput = false };
            themedOverview.ApplyWindowsAudioOutput(new("DS4Windows Controller 1 Audio", 4, 0));
            Assert.AreEqual(Visibility.Collapsed, ((FrameworkElement)themedOverview.FindName("windowsAudioRoute")).Visibility,
                "Audio notifications must not override the saved visibility choice.");
            themedOverview.Layout = themedOverview.Layout with { ShowWindowsAudioOutput = true };
            themedOverview.ApplyWindowsAudioOutput(new("Desktop headphones", 0, -1));
            Assert.AreEqual(Visibility.Visible, ((FrameworkElement)themedOverview.FindName("windowsAudioRoute")).Visibility);
            themedOverview.ApplyWindowsAudioOutput(new("Unrelated USB/IP audio", 6, -1));
            Assert.AreEqual(Visibility.Collapsed, routeHelp.Visibility, "Never claim ownership of another app's virtual audio device.");
            themedOverview.ApplyWindowsAudioOutput(null);
            Assert.AreEqual(Visibility.Collapsed, ((FrameworkElement)themedOverview.FindName("windowsAudioRoute")).Visibility);
        }
        resources[0] = originalTheme;
        var audioLevels = (FrameworkElement)overview.FindName("overviewLevelsCard");
        var speaker = (FrameworkElement)overview.FindName("managedSpeakerRouteCard");
        var native = (FrameworkElement)overview.FindName("nativeUsbHeadsetCard");
        foreach (int width in new[] { 760, 1100 })
        {
            overview.DataContext = Model(new PhysicalDevice(InputDeviceType.Switch2Pro, ConnectionType.USB));
            overview.Measure(new Size(width, 950));
            overview.Arrange(new Rect(0, 0, width, 950));
            overview.UpdateLayout();
            Assert.AreEqual(Visibility.Collapsed, audioLevels.Visibility);
            Assert.AreEqual(Visibility.Collapsed, speaker.Visibility);
            Assert.AreEqual(Visibility.Visible, native.Visibility);
            Assert.IsTrue(native.ActualWidth > 150 && native.ActualHeight > 100);
            var image = new RenderTargetBitmap(width, 950, 96, 96, PixelFormats.Pbgra32);
            image.Render(overview);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            Directory.CreateDirectory(resultsDirectory);
            string path = Path.Combine(resultsDirectory, $"overview-usb-headset-{width}.png");
            using (var stream = File.Create(path)) encoder.Save(stream);
            renderedFiles.Add(path);
        }
        overview.DataContext = Model(new PhysicalDevice(InputDeviceType.DualSense, ConnectionType.USB, sony: true));
        overview.UpdateLayout();
        Assert.AreEqual(Visibility.Collapsed, native.Visibility);
        Assert.AreEqual(Visibility.Visible, audioLevels.Visibility);
        Assert.AreEqual(Visibility.Visible, speaker.Visibility);
        double dropDownHeight = (double)overview.FindResource("AppDropDownHeight");
        foreach (string name in new[]
                 {
                     "outputControllerCombo", "controllerAudioOutputCombo", "controllerAudioSourceCombo",
                     "speakerCompressionCombo", "microphoneNoiseSuppressionCombo", "refreshControllerAudioSourcesButton",
                 })
        {
            var field = (FrameworkElement)overview.FindName(name);
            Assert.AreEqual(dropDownHeight, field.ActualHeight, 0.1, name);
        }
        overview.DataContext = Model(new PhysicalDevice(InputDeviceType.Switch2JoyConLeft, ConnectionType.BT));
        overview.UpdateLayout();
        Assert.AreEqual(Visibility.Collapsed, native.Visibility);
        Assert.AreEqual(Visibility.Collapsed, audioLevels.Visibility);
        Assert.AreEqual(Visibility.Collapsed, speaker.Visibility);
        var previousOutput = Global.OutContType[0];
        try
        {
            Global.OutContType[0] = OutContType.ViiperGenericJoystick;
            var joystickModel = JoystickOverviewModel();
            overview.DataContext = joystickModel;
            overview.UpdateLayout();
            var selector = (ComboBox)overview.FindName("outputControllerCombo");
            var selected = selector.SelectedItem as OutputControllerChoice;
            Assert.IsNotNull(selected, "The joystick profile must not leave the Overview selector blank.");
            Assert.AreEqual(OutContType.ViiperGenericJoystick, selected.Type);
            Assert.AreEqual(selected.Name, joystickModel.SelectedOutputControllerName);
            var originalItemStyle = (Style)overview.FindResource("BridgeDropDownItemStyle");
            var expectedItem = new ComboBoxItem { Style = originalItemStyle };
            var actualItem = new ComboBoxItem { DataContext = selected, Style = selector.ItemContainerStyle };
            Assert.AreEqual(expectedItem.Padding, actualItem.Padding, "Keep the current Overview item spacing.");
            Assert.AreEqual(expectedItem.Margin, actualItem.Margin);
            Assert.AreSame(expectedItem.Template, actualItem.Template, "Keep the current Overview highlight and disabled visuals.");
            Assert.AreEqual(selected.IsEnabled, actualItem.IsEnabled);
        }
        finally { Global.OutContType[0] = previousOutput; }
        overview.DataContext = null;
    }

    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    [DataRow(2.0)]
    public void HeaderActionsInsetUsesScreenPixels(double scale)
    {
        double inset = PageHeaderControl.ActionsRightInset(new DpiScale(scale, scale));
        Assert.AreEqual(32d, inset * scale, .001);
    }

    private static void ValidateDiscoveryCard(ControllerOverviewControl overview)
    {
        var model = new MainWindowsViewModel();
        overview.DataContext = model;
        var statusCard = (Border)overview.FindName("discoveryStatusCard");
        var idleIcon = (TextBlock)overview.FindName("discoveryIdleIcon");
        var spinner = (Grid)overview.FindName("discoverySpinner");
        var title = (TextBlock)overview.FindName("discoveryTitle");
        var detail = (TextBlock)overview.FindName("discoveryDetail");
        var actions = (Panel)overview.FindName("overviewQuickActions");

        var gyroButton = (Button)overview.FindName("overviewGyroCalibrationButton");
        var disconnectButton = (Button)overview.FindName("overviewDisconnectButton");
        Assert.IsFalse(overview.Layout.ShowGyroCalibrationAction);
        Assert.AreEqual(Visibility.Collapsed, gyroButton.Visibility);
        Assert.AreEqual(actions.Children.IndexOf(disconnectButton) - 1, actions.Children.IndexOf(gyroButton));
        overview.Layout = overview.Layout with { ShowGyroCalibrationAction = true };

        foreach (ControllerDiscoveryPhase? phase in new ControllerDiscoveryPhase?[]
                 { ControllerDiscoveryPhase.CheckingComponents, ControllerDiscoveryPhase.Starting,
                   ControllerDiscoveryPhase.Searching, null, ControllerDiscoveryPhase.Stopped,
                   ControllerDiscoveryPhase.Starting })
        {
            model.SetStartupProgress(phase, null);
            ThemeConsistencyValidation.Layout(overview, 620, 500);
            Assert.AreEqual(model.OverviewConnection.Title, title.Text);
            Assert.AreEqual(model.OverviewConnection.Detail, detail.Text);
            Assert.AreEqual(Visibility.Visible, actions.Visibility);
            Assert.IsTrue(((Button)overview.FindName("overviewDeviceOptionsButton")).IsEnabled);
            Assert.IsTrue(((Button)overview.FindName("overviewControlPanelButton")).IsEnabled);
            Assert.AreEqual(Visibility.Visible, gyroButton.Visibility);
            foreach (string action in new[] { "overviewEditProfileButton", "overviewLightbarButton", "overviewGyroCalibrationButton", "overviewDisconnectButton" })
                Assert.IsFalse(((Button)overview.FindName(action)).IsEnabled, action);
            bool isStopped = phase == ControllerDiscoveryPhase.Stopped;
            bool isBusy = phase.HasValue && !isStopped;
            Assert.AreEqual(isStopped, model.OverviewConnection.IsStopped);
            Assert.AreEqual(isBusy ? Visibility.Visible : Visibility.Collapsed, spinner.Visibility);
            Assert.AreEqual(isBusy ? Visibility.Collapsed : Visibility.Visible, idleIcon.Visibility);
            if (isStopped)
                StringAssert.Contains(detail.Text, DS4WinWPF.Translations.Strings.StartText);
        }

        model.SetStartupProgress(ControllerDiscoveryPhase.Stopped, null);
        foreach (var (width, height) in new[] { (620, 430), (1200, 760) })
        {
            ThemeConsistencyValidation.Layout(overview, width, height);
            Point cardPosition = statusCard.TranslatePoint(new Point(), overview);
            Assert.AreEqual(height / 2d, cardPosition.Y + statusCard.ActualHeight / 2d, 0.5,
                "The status card must be centered in the full Overview panel.");

            overview.Layout = overview.Layout with { ShowQuickActions = false };
            ThemeConsistencyValidation.Layout(overview, width, height);
            Assert.AreEqual(Visibility.Collapsed, actions.Visibility);

            Assert.AreEqual(cardPosition, statusCard.TranslatePoint(new Point(), overview),
                "Toggling the sticky footer must not move the status card.");
            overview.Layout = overview.Layout with { ShowQuickActions = true };
        }
        // Calibration belongs to the physical device even without an active profile.
        overview.DataContext = Model(new PhysicalDevice(InputDeviceType.DS4, ConnectionType.USB, sony: true),
            profileName: "");
        ThemeConsistencyValidation.Layout(overview, 1100, 650);
        Assert.IsTrue(gyroButton.IsEnabled);
        int requested = 0;
        void CountGyroRequest(object sender, EventArgs args) => requested++;
        overview.GyroCalibrationRequested += CountGyroRequest;
        gyroButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        overview.GyroCalibrationRequested -= CountGyroRequest;
        Assert.AreEqual(1, requested);
        overview.Layout = overview.Layout with { ShowGyroCalibrationAction = false };
        Assert.AreEqual(Visibility.Collapsed, gyroButton.Visibility);
        overview.DataContext = null;
    }

    private static void ValidateImmediateSliderLabels(ControllerOverviewControl overview)
    {
        using var profile = new AudioProfileScope();
        overview.DataContext = Model(new PhysicalDevice(InputDeviceType.DualSense, ConnectionType.USB, sony: true));
        overview.Measure(new Size(1100, 950)); overview.Arrange(new Rect(0, 0, 1100, 950)); overview.UpdateLayout();
        overview.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        foreach (string name in new[] { "overviewHapticStrengthSlider", "overviewSpeakerVolumeSlider", "overviewHeadphoneVolumeSlider", "overviewSpeakerBassSlider", "overviewMicrophoneVolumeSlider" })
        {
            var slider = (Slider)overview.FindName(name);
            TextBlock label = null;
            foreach (var child in LogicalTreeHelper.GetChildren(slider.Parent))
                if (child is TextBlock text && System.Windows.Data.BindingOperations.GetBinding(text, TextBlock.TextProperty)?.ElementName == name) label = text;
            Assert.IsNotNull(label, name);
            foreach (int value in slider.Maximum == 6 ? new[] { 1, 4, 6, 2 } : new[] { 12, 78, 93, 27 })
            {
                slider.SetCurrentValue(Slider.ValueProperty, (double)value);
                Assert.AreEqual((double)value, slider.Value);
                overview.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.DataBind);
                Assert.AreEqual(slider.Maximum == 6 ? $"{value} dB" : $"{value}%", label.Text,
                    "The numeric readout must follow the thumb without waiting for a delayed profile write.");
            }
            slider.GetBindingExpression(Slider.ValueProperty)?.UpdateSource();
        }
        overview.DataContext = null;
    }

    [TestMethod]
    public void NoProfileCannotWriteAudioOrOutputSettings()
    {
        using var profile = new AudioProfileScope();
        var model = Model(new PhysicalDevice(InputDeviceType.DualSense, ConnectionType.USB, sony: true), "");
        Assert.IsFalse(model.HasSelectedProfile);
        Assert.IsTrue(model.NeedsProfileSelection);
        Assert.AreEqual("Not configured", model.SelectedOutputControllerName);
        var before = profile.Snapshot();
        var output = Global.OutContType[0];
        var haptics = Global.DualSenseHapticPowerLevel[0];
        int changes = 0;
        model.QuickProfileSettingChanged += (_, _) => changes++;
        _ = model.ControllerAudioSourceId;
        model.SelectedOutputController = output == OutContType.X360 ? OutContType.ViiperDualSense : OutContType.X360;
        model.HapticStrengthPercent = 0;
        model.SpeakerVolumePercent = 99;
        model.SpeakerOutputEnabled = false;
        model.ControllerAudioSourceId = "must-not-write";
        CollectionAssert.AreEqual(before, profile.Snapshot());
        Assert.AreEqual(output, Global.OutContType[0]);
        Assert.AreEqual(haptics, Global.DualSenseHapticPowerLevel[0]);
        Assert.AreEqual(0, changes);
    }

    private static XDocument LoadOverview()
    {
        for (var root = new DirectoryInfo(AppContext.BaseDirectory); root != null; root = root.Parent)
        {
            string file = Path.Combine(root.FullName, "DS4Windows", "DS4Forms", "ControllerOverviewControl.xaml");
            if (File.Exists(file)) return LocalizedSource.Load(file);
        }
        throw new FileNotFoundException("Production Overview markup not found.");
    }

    private static void ValidateInlineProfileSwitching(ControllerOverviewControl overview, PhysicalDevice device)
    {
        var model = Model(device, "Windows Control");
        var profiles = model.SelectedController.ProfileListCol;
        profiles.Add(new DS4WinWPF.ProfileEntity { Name = model.CurrentProfileName });
        profiles.Add(new DS4WinWPF.ProfileEntity { Name = "Another profile with a much longer name" });
        model.SelectedController.SelectedIndex = 0;
        overview.DataContext = model;
        var picker = (ComboBox)overview.FindName("overviewProfilePicker");
        var label = (TextBlock)overview.FindName("overviewProfileSummary");
        var area = (Grid)overview.FindName("overviewProfileHitArea");
        var slot = (Grid)overview.FindName("overviewProfileSlot");
        var requests = new List<int>();
        overview.ProfileSelectionRequested += (_, index) => requests.Add(index);
        int closed = 0;
        picker.DropDownClosed += (_, _) => closed++;
        void ClosePicker(int expected)
        {
            // WPF can finish fading out the popup after the chevron has already returned.
            picker.IsDropDownOpen = false;
            var deadline = Stopwatch.StartNew();
            while (closed < expected && deadline.Elapsed < TimeSpan.FromSeconds(2))
                DisclosureAnimationTests.Pump(20);
            Assert.AreEqual(expected, closed);
        }
        foreach (bool enabled in new[] { false, true })
        {
            overview.Layout = overview.Layout with { ShowProfilePicker = enabled };
            overview.UpdateLayout();
            Assert.IsNotNull(area.ToolTip);
            Assert.IsTrue(ToolTipService.GetIsEnabled(area));
            var textPoint = new Point(label.ActualWidth / 2, label.ActualHeight / 2);
            Assert.IsTrue(area.IsAncestorOf((DependencyObject)slot.InputHitTest(textPoint)));
            Assert.IsTrue(slot.ActualWidth > area.ActualWidth + 10);
            var emptyPoint = new Point(slot.ActualWidth - 4, textPoint.Y);
            var hit = (DependencyObject)slot.InputHitTest(emptyPoint);
            Assert.IsFalse(hit == area || hit != null && area.IsAncestorOf(hit),
                "The unused profile column must not open the profile tooltip or picker.");
            AssertTooltipArea(slot, area, enabled ? picker.ActualWidth : label.ActualWidth);
        }

        var toggle = (ToggleButton)picker.Template.FindName("DropDownToggle", picker);
        var frame = (FrameworkElement)toggle.Template.FindName("ArrowFrame", toggle);
        var popup = (Popup)picker.Template.FindName("PART_Popup", picker);
        var rotation = (RotateTransform)frame.RenderTransform;
        Assert.IsNotNull(picker.FocusVisualStyle);
        // Size the keyboard adorner just as WPF does, independently of the hit target.
        var focus = new Control { Style = picker.FocusVisualStyle };
        focus.Measure(picker.RenderSize);
        focus.Arrange(new Rect(picker.RenderSize));
        var ring = ThemeConsistencyValidation.Visuals(focus).OfType<System.Windows.Shapes.Rectangle>().Single();
        var bounds = ring.TransformToAncestor(focus).TransformBounds(new Rect(ring.RenderSize));
        bounds.Inflate(-ring.StrokeThickness, -ring.StrokeThickness);
        Assert.IsTrue(bounds.Contains(new Rect(picker.RenderSize)),
            "The focus stroke must clear both the profile name and its arrow.");
        Assert.IsTrue(bounds.Left <= -2 && bounds.Right >= picker.ActualWidth + 2);
        Assert.AreSame(((ToggleButton)overview.FindName("controllerStatusButton")).Template, toggle.Template);
        static Duration Transition(Control item, string group)
        {
            var root = (FrameworkElement)VisualTreeHelper.GetChild(item, 0);
            return VisualStateManager.GetVisualStateGroups(root).Cast<VisualStateGroup>()
                .Single(g => g.Name == group).Transitions.Cast<VisualTransition>().Single().GeneratedDuration;
        }
        var standard = (ComboBox)overview.FindName("outputControllerCombo");
        standard.ApplyTemplate();
        Assert.AreEqual(Transition(standard, "HoverStates"), Transition(toggle, "CommonStates"));
        Assert.AreEqual(Transition(standard, "OpenStates"), Transition(toggle, "CheckStates"));
        var hoverArrow = (System.Windows.Shapes.Path)toggle.Template.FindName("ActiveArrow", toggle);
        var openArrow = (System.Windows.Shapes.Path)toggle.Template.FindName("OpenArrow", toggle);
        Assert.AreEqual(Visibility.Visible, hoverArrow.Visibility);
        Assert.AreEqual(Visibility.Visible, openArrow.Visibility);
        Assert.AreEqual(toggle.FindResource("AccentColor"), hoverArrow.Stroke);
        Assert.AreEqual(0d, hoverArrow.Opacity, 0.01);
        var original = toggle.Foreground;
        foreach (bool hovering in new[] { true, false })
        {
            DisclosureAnimationTests.SetMouseOver(toggle, hovering);
            Assert.IsTrue(VisualStateManager.GoToState(toggle, hovering ? "MouseOver" : "Normal", true));
            Assert.AreSame(original, toggle.Foreground, "Do not swap the base arrow colour on hover.");
            var target = hovering ? 1d : 0d;
            var watch = Stopwatch.StartNew();
            while (Math.Abs(hoverArrow.Opacity - target) > 0.01 && watch.Elapsed < TimeSpan.FromSeconds(2))
                DisclosureAnimationTests.Pump(15);
            Assert.AreEqual(target, hoverArrow.Opacity, 0.01);
        }
        void ChooseSecondProfile()
        {
            toggle.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            WaitForStatusArrow(rotation, 180);
            Assert.AreEqual(1d, openArrow.Opacity, 0.01);
            Assert.IsTrue(picker.IsDropDownOpen && popup.IsOpen);
            Assert.IsFalse(ToolTipService.GetIsEnabled(area));
            Assert.AreEqual(0, picker.SelectedIndex);
            // Simulate selection without replacing the one-way binding to the active profile.
            picker.SetCurrentValue(Selector.SelectedIndexProperty, 1);
            Assert.AreEqual(1, picker.SelectedIndex);
            Assert.IsTrue(picker.IsDropDownOpen);
            Assert.HasCount(0, requests);
        }
        ChooseSecondProfile();
        var escape = new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
            PresentationSource.FromVisual(picker), 0, System.Windows.Input.Key.Escape)
            { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent };
        picker.RaiseEvent(escape);
        ClosePicker(1);
        WaitForStatusArrow(rotation, 0);
        Assert.AreEqual(0d, openArrow.Opacity, 0.01);
        Assert.HasCount(0, requests, "Escape must discard the pending profile.");
        Assert.AreEqual(0, model.SelectedController.SelectedIndex);
        Assert.IsNotNull(picker.GetBindingExpression(Selector.SelectedIndexProperty));
        Assert.AreEqual(0, picker.SelectedIndex);
        Assert.IsTrue(ToolTipService.GetIsEnabled(area));
        ChooseSecondProfile();
        ClosePicker(2);
        CollectionAssert.AreEqual(new[] { 1 }, requests);

        foreach (int width in new[] { 1000, 650 })
        {
            overview.Width = width;
            overview.UpdateLayout();
            var card = (Border)overview.FindName("overviewControllerCard");
            var controller = (TextBlock)overview.FindName("overviewControllerName");
            AssertTooltipArea(card, controller, controller.ActualWidth);
            var facts = (Panel)overview.FindName("overviewFactsPanel");
            foreach (var item in facts.Children.OfType<DockPanel>().Where(e => e.IsVisible))
            {
                Assert.IsNotNull(item.ToolTip);
                AssertTooltipArea(card, item, item.ActualWidth);
                Assert.AreEqual(HorizontalAlignment.Left, item.HorizontalAlignment);
            }
        }
    }

    private static void AssertTooltipArea(UIElement host, FrameworkElement owner, double visibleWidth)
    {
        bool Hits(double x)
        {
            Point point = owner.TranslatePoint(new Point(x, owner.ActualHeight / 2), host);
            var hit = host.InputHitTest(point) as DependencyObject;
            return hit == owner || hit != null && owner.IsAncestorOf(hit);
        }
        Assert.IsTrue(Hits(visibleWidth - 4), $"Missing hover target on {owner.Name}.");
        Assert.IsFalse(Hits(visibleWidth + 3), $"Trailing space must not activate {owner.Name}.");
    }

    private static void ValidateControllerCardWrapping(ResourceDictionary resources, PhysicalDevice device,
        string theme, string directory, List<string> renderedFiles)
    {
        var model = Model(device, "Windows Control");
        model.SelectedController.ProfileListCol.Add(new DS4WinWPF.ProfileEntity { Name = model.CurrentProfileName });
        model.SelectedController.SelectedIndex = 0;
        var overview = new ControllerOverviewControl { Resources = resources, DataContext = model };
        overview.SetResourceReference(Control.ForegroundProperty, "ForegroundColor");
        FrameworkElement Find(string name) => (FrameworkElement)overview.FindName(name);
        var card = (Border)Find("overviewControllerCard");
        var facts = (Panel)Find("overviewFactsPanel");
        var info = Find("overviewControllerInfoButton");
        var summary = (TextBlock)Find("overviewProfileSummary");
        var picker = (ComboBox)Find("overviewProfilePicker");
        var number = (TextBlock)Find("overviewControllerNumber");
        var profile = (TextBlock)Find("overviewProfileLabel");
        var controller = (TextBlock)Find("overviewControllerName");
        Assert.AreEqual(number.FontSize, profile.FontSize);
        Assert.AreEqual(controller.FontSize, summary.FontSize);
        Assert.AreEqual(controller.FontWeight, summary.FontWeight);
        Rect Bounds(FrameworkElement element) => new(element.TranslatePoint(new Point(), card), element.RenderSize);
        double Centre(FrameworkElement e) => Bounds(e).Y + e.ActualHeight / 2;
        var fixedElements = new[] { card, Find("overviewControllerPortrait"), controller, number, profile,
            Find("controllerStatusButton"), Find("overviewBatteryRow"), info, Find("quickProfileHeading") }
            .Concat(facts.Children.Cast<FrameworkElement>()).ToArray();

        foreach (bool compact in new[] { false, true })
        foreach (int width in new[] { 909, 841, 840, 751, 608, 540, 1100 })
        {
            overview.Layout = overview.Layout with { CompactSpacing = compact, ShowProfilePicker = false, ShowInputRate = true };
            ThemeConsistencyValidation.Layout(overview, width, 950);
            // Allow for the scrollbar, then exercise exact card widths on both sides of the breakpoint.
            double pageWidth = width + (width - card.ActualWidth);
            ThemeConsistencyValidation.Layout(overview, pageWidth, 950);
            string context = $"{theme}, {width}, compact={compact}";
            Assert.AreEqual(width, card.ActualWidth, 0.1, context);
            Assert.AreEqual(compact ? 138d : 150d, card.ActualHeight, 0.1, context);
            Assert.AreEqual(Bounds(number).Top, Bounds(profile).Top, 0.1, context);
            Assert.AreEqual(Bounds(controller).Top, Bounds(summary).Top, 0.1, context);
            Assert.AreEqual(card.Padding.Bottom + card.BorderThickness.Bottom,
                card.ActualHeight - Bounds(info).Bottom, 0.1, context);
            var fixedBounds = fixedElements.Select(Bounds).ToArray();
            var label = Bounds(summary);
            Assert.AreEqual(Visibility.Collapsed, picker.Visibility);
            Assert.AreEqual("Windows Control", summary.Text);
            CheckFacts(4);
            SavePreview("summary");
            overview.Layout = overview.Layout with { ShowProfilePicker = true };
            ThemeConsistencyValidation.Layout(overview, pageWidth, 950);
            Assert.AreEqual(Visibility.Visible, picker.Visibility);
            Assert.AreEqual(Visibility.Visible, summary.Visibility);
            Assert.AreEqual(label, Bounds(summary), context);
            Assert.AreEqual(label.TopLeft, Bounds(picker).TopLeft, context);
            var toggle = (ToggleButton)picker.Template.FindName("DropDownToggle", picker);
            var arrow = (FrameworkElement)toggle.Template.FindName("ArrowFrame", toggle);
            Assert.AreEqual(label.Right + 4, Bounds(arrow).Left, 0.51, context);
            Assert.AreEqual(Centre(summary), Centre(arrow), 0.51, context);
            Assert.AreEqual(Bounds(arrow).Right, Bounds(picker).Right, 0.51, context);
            Assert.AreEqual(label.Height, picker.ActualHeight, 0.51, context);
            Assert.IsTrue(Bounds(picker).Right <= Bounds(Find("controllerStatusButton")).Left, context);
            CollectionAssert.AreEqual(fixedBounds, fixedElements.Select(Bounds).ToArray(), context);
            SavePreview("picker");
            overview.Layout = overview.Layout with { ShowInputRate = false };
            ThemeConsistencyValidation.Layout(overview, pageWidth, 950);
            CheckFacts(3);

            void CheckFacts(int expectedCount)
            {
                var visible = facts.Children.OfType<DockPanel>().Where(e => e.Visibility == Visibility.Visible).ToArray();
                Assert.HasCount(expectedCount, visible, context);
                Assert.HasCount(width > 840 ? 1 : 2, visible.Select(e => Centre(e)).Distinct().ToArray(), context);
                foreach (var item in visible)
                {
                    Assert.HasCount(2, item.Children, "One icon and one value");
                    var icon = (FrameworkElement)item.Children[0];
                    var value = (TextBlock)item.Children[1];
                    Assert.AreEqual(Centre(icon), Centre(value), 0.51, context);
                    if (width > 840 || Array.IndexOf(visible, item) >= 2)
                        Assert.AreEqual(Centre(info), Centre(value), 0.51, context);
                    Assert.IsTrue(Bounds(value).Right <= Bounds(info).Left, context);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(System.Windows.Automation.AutomationProperties.GetName(item)));
                }
            }

            void SavePreview(string state)
            {
                if (width is not (909 or 751 or 608) || (compact && width != 608)) return;
                SaveHeader($"overview-header-{theme}-{width}-{state}{(compact ? "-compact" : "")}");
            }
        }

        void SaveHeader(string file)
        {
            var image = new RenderTargetBitmap((int)Math.Ceiling(card.ActualWidth * 2), (int)Math.Ceiling(card.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
            image.Render(card);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            string path = Path.Combine(directory, file + ".png");
            using (var stream = File.Create(path)) png.Save(stream);
            renderedFiles.Add(path);
        }
        var longName = Model(device, new string('W', 100));
        longName.SelectedController.ProfileListCol.Add(new DS4WinWPF.ProfileEntity { Name = longName.CurrentProfileName });
        overview.DataContext = longName;
        overview.Layout = overview.Layout with { ShowProfilePicker = false };
        ThemeConsistencyValidation.Layout(overview, 625, 950);
        var trimmed = Bounds(summary);
        overview.Layout = overview.Layout with { ShowProfilePicker = true };
        ThemeConsistencyValidation.Layout(overview, 625, 950);
        Assert.AreEqual(trimmed, Bounds(summary), "Long names must keep the same ellipsis.");
        Assert.IsTrue(Bounds(picker).Right <= Bounds(Find("controllerStatusButton")).Left);
        Assert.AreEqual(trimmed.Right + 21, Bounds(picker).Right, 0.51);

        var bluetooth = new PhysicalDevice(InputDeviceType.DualSense, ConnectionType.BT, sony: true, name: "DualSense")
            { CurrentExclusiveStatus = DS4Device.ExclusiveStatus.HidHideAffected };
        var connected = Model(bluetooth, "Windows Control");
        overview.DataContext = connected;
        overview.Layout = overview.Layout with { ShowInputRate = true, CompactSpacing = false };
        var rate = (DockPanel)Find("overviewRateFact");
        var reading = (TextBlock)rate.Children[1];
        var connection = (DockPanel)facts.Children[0];
        var names = DefaultControllerNames().ToArray();
        var natural = new TextBlock { FontFamily = controller.FontFamily, FontSize = controller.FontSize, FontWeight = controller.FontWeight };
        Assert.AreEqual(TextTrimming.CharacterEllipsis, controller.TextTrimming);
        foreach (int width in new[] { 909, 841, 840, 608, 540 })
        {
            ThemeConsistencyValidation.Layout(overview, width, 950);
            double pageWidth = width + (width - card.ActualWidth);
            ThemeConsistencyValidation.Layout(overview, pageWidth, 950);
            Assert.AreEqual(width, card.ActualWidth, 0.1);
            if (width > 840)
                Assert.AreEqual(23, Bounds(rate).Left - Bounds(connection).Right, 0.51, "Keep full gaps while the row fits.");
            var access = (DockPanel)facts.Children[2];
            var output = (DockPanel)facts.Children[3];
            var anchors = fixedElements.Where(e => e != rate).Select(Bounds).ToArray();
            var rateOrigin = Bounds(rate).TopLeft;
            var readingOrigin = Bounds(reading).TopLeft;
            Assert.AreEqual(8, readingOrigin.X - Bounds((FrameworkElement)rate.Children[0]).Right, 0.51);
            foreach (double interval in new[] { 0, 1.86, 1.001, 1, 0.125, 9.99, 10, 50, 4 })
            {
                bluetooth.SetInterval(interval);
                reading.GetBindingExpression(TextBlock.TextProperty)!.UpdateTarget();
                overview.UpdateLayout();
                Assert.AreEqual(connected.SelectedControllerLatency, reading.Text);
                Assert.AreEqual(rateOrigin, Bounds(rate).TopLeft);
                CollectionAssert.AreEqual(anchors, fixedElements.Where(e => e != rate).Select(Bounds).ToArray(),
                    $"Changing to {interval} ms must not move the header at {width}.");
                Assert.AreEqual(readingOrigin, Bounds(reading).TopLeft);
                Assert.AreEqual(reading.Text.Trim(), reading.Text);
                if (width > 840 && interval is 1.86 or 1.001 or 4)
                {
                    double gap = Bounds(rate).Left - Bounds(connection).Right;
                    Assert.AreEqual(gap, Bounds(access).Left - Bounds(rate).Right, 0.51, "No extra space after the input rate.");
                    Assert.AreEqual(gap, Bounds(output).Left - Bounds(access).Right, 0.51, "All three gaps should match.");
                }
                natural.FontSize = reading.FontSize;
                natural.Text = reading.Text;
                natural.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Assert.IsTrue(reading.ActualWidth >= natural.DesiredSize.Width - 1, $"{width} must show {reading.Text}.");
            }
            natural.FontSize = controller.FontSize;
            bluetooth.SetInterval(1.86);
            reading.GetBindingExpression(TextBlock.TextProperty)!.UpdateTarget();
            foreach (string name in names)
            {
                controller.SetCurrentValue(TextBlock.TextProperty, name);
                overview.UpdateLayout();
                Assert.AreEqual(name, controller.Text);
                var bounds = Bounds(controller);
                Assert.IsTrue(bounds.Width > 0 && bounds.Height > 0 && bounds.Bottom <= Bounds(facts).Top + 0.5 &&
                              bounds.Right <= Bounds(profile).Left - 11,
                    $"{theme} {width} {name} bounds {bounds}, Profile {Bounds(profile)}, facts {Bounds(facts)}.");
                Assert.AreEqual(summary.ActualHeight, controller.ActualHeight, 0.5, $"Single line for {name}.");
                natural.Text = name;
                natural.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                if (width > 840 && (name == "DualShock 3 (SXS)" || natural.DesiredSize.Width <= 136))
                    Assert.IsTrue(bounds.Width >= natural.DesiredSize.Width - 0.5,
                        $"{theme} {width} {name} needs {natural.DesiredSize.Width}, got {bounds.Width}.");
                if (width is 608 or 840)
                    Assert.AreEqual(106, Bounds(profile).Left - bounds.Left, 0.5, "Keep the original narrow name slot.");
                if (theme == "DarkTheme" && width is 841 or 909 &&
                    name is "DualSense" or "DualSense Edge" or "DualShock 3 (SXS)" or "DS4 v.2" or "Joy-Con 2 (Joined)")
                    SaveHeader($"overview-example-{width}-{name}");
            }
            controller.GetBindingExpression(TextBlock.TextProperty)!.UpdateTarget();
        }
    }

    private static IEnumerable<string> DefaultControllerNames()
    {
        var known = (VidPidInfo[])typeof(DS4Devices).GetField("knownDevices", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null);
        foreach (var device in known) yield return device.name;
        yield return UiText.Get("Joy-Con Pair");
        foreach (var model in new[] { Switch2ControllerModel.ProController2, Switch2ControllerModel.GameCube })
        {
            Assert.IsTrue(Switch2RuntimeInputDevice.TryCreateFullController(model, 1, 2, Switch2Transport.Usb, out var device, out _));
            yield return device.DisplayName;
        }
        foreach (var model in new[] { Switch2ControllerModel.JoyCon2Left, Switch2ControllerModel.JoyCon2Right })
        {
            Assert.IsTrue(Switch2RuntimeInputDevice.TryCreateStandaloneJoyCon(model, 1, 2, out var device, out _));
            yield return device.DisplayName;
        }
        Assert.IsTrue(Switch2RuntimeInputDevice.TryCreateJoinedJoyCon(1, 2, 3, 4, 5, 6, out var joined, out _));
        yield return joined.DisplayName;
    }

    private static void ValidateStatusLabelsAndBattery(ControllerOverviewControl overview, PhysicalDevice device,
        string theme, string directory, List<string> renderedFiles)
    {
        var model = (MainWindowsViewModel)overview.DataContext;
        var title = (TextBlock)overview.FindName("controllerStartupTitle");
        var badge = (FrameworkElement)overview.FindName("controllerStatusButton");
        var card = (FrameworkElement)overview.FindName("overviewControllerCard");
        var battery = (FrameworkElement)overview.FindName("overviewBatteryRow");
        var batteryText = (TextBlock)battery.FindName("batteryText");
        Rect Bounds(FrameworkElement e) => new(e.TranslatePoint(new Point(), overview), e.RenderSize);
        void Flush()
        {
            overview.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.DataBind);
            overview.UpdateLayout();
        }
        var statusField = typeof(MainWindowsViewModel).GetField("selectedControllerStartupStatus", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var notifyStatus = typeof(MainWindowsViewModel).GetMethod("RaiseControllerStartupStatusChanged", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var savedStatus = statusField.GetValue(model);
        var labels = new[]
        {
            (ControllerStartupStage.Ready, "Ready"), (ControllerStartupStage.Attention, "Needs attention"),
            (ControllerStartupStage.Disconnected, "Disconnected"), (ControllerStartupStage.Connecting, "Connecting"),
            (ControllerStartupStage.Connected, "Connected"), (ControllerStartupStage.CreatingVirtualController, "Connected"),
            (ControllerStartupStage.ArmingAdvancedHaptics, "Arming haptics"), (ControllerStartupStage.StartingSpeaker, "Starting speaker"),
            (ControllerStartupStage.StartingMicrophone, "Starting microphone"), (ControllerStartupStage.StartingAudioHaptics, "Starting Audio Haptics"),
            (ControllerStartupStage.ProfileRequired, "Select a profile")
        };
        Assert.AreEqual(Enum.GetValues<ControllerStartupStage>().Length, labels.Length, "Cover every runtime stage.");
        double? baseline = null;
        Rect originalCard = Bounds(card);
        foreach (var (stage, label) in labels)
        {
            statusField.SetValue(model, new ControllerStartupStatus(stage, UiText.Get(label), "Status alignment test"));
            notifyStatus.Invoke(model, null);
            Flush();
            double currentBaseline = title.TranslatePoint(new Point(0, title.BaselineOffset), badge).Y;
            baseline ??= currentBaseline;
            Assert.AreEqual(baseline.Value, currentBaseline, 0.05, $"Changing to {label} must preserve the baseline.");
            Assert.AreEqual(originalCard, Bounds(card), $"Changing to {label} must not grow the card.");
            var firstLetter = new FormattedText(title.Text[..1], System.Globalization.CultureInfo.CurrentUICulture,
                title.FlowDirection, new Typeface(title.FontFamily, title.FontStyle, title.FontWeight, title.FontStretch),
                title.FontSize, title.Foreground, 1);
            foreach (int scale in new[] { 1, 2 })
            {
                int width = (int)Math.Ceiling(badge.ActualWidth * scale), height = (int)Math.Ceiling(badge.ActualHeight * scale);
                var image = new RenderTargetBitmap(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
                image.Render(badge);
                byte[] pixels = new byte[width * height * 4]; image.CopyPixels(pixels, width * 4, 0);
                Color colour = ((SolidColorBrush)title.Foreground).Color;
                int left = (int)Math.Ceiling(title.TranslatePoint(new Point(), badge).X * scale);
                int right = Math.Min(width, left + (int)Math.Floor(firstLetter.Width * scale));
                var rows = new List<int>();
                for (int y = 0; y < height; y++)
                    for (int x = left; x < right; x++)
                    {
                        int i = (y * width + x) * 4;
                        if (pixels[i + 3] > 240 && Math.Abs(pixels[i] - colour.B) < 16 &&
                            Math.Abs(pixels[i + 1] - colour.G) < 16 && Math.Abs(pixels[i + 2] - colour.R) < 16) rows.Add(y);
                    }
                Assert.IsNotEmpty(rows, label);
                Assert.AreEqual(height / 2d, (rows.Min() + rows.Max() + 1) / 2d, scale,
                    $"Centre the capital-letter band for {label}, {theme}, {scale * 100}% without lifting descenders.");
                string path = Path.Combine(directory, $"status-label-{stage}-{theme}-{scale * 100}.png");
                var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(image));
                using (var stream = File.Create(path)) png.Save(stream);
                renderedFiles.Add(path);
            }
        }
        statusField.SetValue(model, savedStatus); notifyStatus.Invoke(model, null); Flush();
        var percentageSlot = (FrameworkElement)batteryText.Parent;
        Rect badgeBounds = Bounds(badge), batteryBounds = Bounds(battery), textBounds = Bounds(percentageSlot);
        var batteryChanged = typeof(MainWindowsViewModel).GetField("SelectedControllerBatteryChanged", BindingFlags.Instance | BindingFlags.NonPublic)!;
        foreach (var (percent, charging) in new[] { (100, true), (99, true), (9, true), (0, false), (1, false), (10, false), (100, false), (100, true) })
        {
            device.SetBattery(percent, charging);
            ((EventHandler)batteryChanged.GetValue(model))?.Invoke(model, EventArgs.Empty); Flush();
            Assert.AreEqual($"{percent}%{(charging ? "+" : "")}", batteryText.Text);
            Assert.AreEqual(charging ? Visibility.Visible : Visibility.Collapsed,
                ((Grid)((ControllerBattery)battery).FindName("chargingIndicator")).Visibility);
            Assert.AreEqual(badgeBounds, Bounds(badge), "Battery changes must not move the status badge.");
            Assert.AreEqual(batteryBounds, Bounds(battery), "Battery icon and row must remain anchored.");
            Assert.AreEqual(textBounds, Bounds(percentageSlot), "Reserve the same percentage area for every digit count and charging state.");
            Assert.AreEqual(textBounds.TopLeft, Bounds(batteryText).TopLeft);
            AssertTooltipArea(card, battery, Bounds(batteryText).Right - Bounds(battery).Left);
        }
    }

    private sealed class PhysicalDevice : DS4Device
    {
        internal PhysicalDevice(InputDeviceType type, ConnectionType connection, bool sony = false, ushort pid = 0x0CE6,
            string name = "Overview audio test")
            : base(name, type, connection)
        {
            Latency = 4;
            if (sony)
            {
                hDevice = (HidDevice)RuntimeHelpers.GetUninitializedObject(typeof(HidDevice));
                typeof(HidDevice).GetField("_deviceAttributes", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(hDevice, new HidDeviceAttributes(new NativeMethods.HIDD_ATTRIBUTES
                    { VendorID = 0x054C, ProductID = pid }));
            }
        }
        internal void SetBattery(int percent, bool isCharging = false) { battery = percent; charging = isCharging; }
        internal void SetInterval(double milliseconds) => Latency = milliseconds;
        public override bool IsAlive() => true;
    }

    private sealed class AudioProfileScope : IDisposable
    {
        private readonly object[] previous;
        internal AudioProfileScope()
        {
            previous = Snapshot();
            Global.DualSenseEnableSpeakerOutput[0] = true;
            Global.DualSenseHeadsetOnlyAudio[0] = true;
            Global.DualSenseEnableMicrophonePassthrough[0] = true;
            Global.DualSenseSpeakerVolume[0] = 50;
            Global.DualSenseHeadphoneVolume[0] = 50;
            Global.DualSenseMicrophoneVolume[0] = 50;
            Global.DualSenseSpeakerCompression[0] = 0;
            Global.DualSenseSpeakerBassBoost[0] = 0;
            Global.DualSenseMicrophoneNoiseSuppression[0] = 0;
            Global.DualSenseAudioCaptureEndpointId[0] = "saved-source";
        }
        internal object[] Snapshot() => new object[]
        {
            Global.DualSenseEnableSpeakerOutput[0], Global.DualSenseHeadsetOnlyAudio[0],
            Global.DualSenseEnableMicrophonePassthrough[0], Global.DualSenseSpeakerVolume[0],
            Global.DualSenseHeadphoneVolume[0], Global.DualSenseMicrophoneVolume[0],
            Global.DualSenseSpeakerCompression[0], Global.DualSenseSpeakerBassBoost[0],
            Global.DualSenseMicrophoneNoiseSuppression[0], Global.DualSenseAudioCaptureEndpointId[0],
        };
        public void Dispose()
        {
            Global.DualSenseEnableSpeakerOutput[0] = (bool)previous[0];
            Global.DualSenseHeadsetOnlyAudio[0] = (bool)previous[1];
            Global.DualSenseEnableMicrophonePassthrough[0] = (bool)previous[2];
            Global.DualSenseSpeakerVolume[0] = (byte)previous[3];
            Global.DualSenseHeadphoneVolume[0] = (byte)previous[4];
            Global.DualSenseMicrophoneVolume[0] = (byte)previous[5];
            Global.DualSenseSpeakerCompression[0] = (byte)previous[6];
            Global.DualSenseSpeakerBassBoost[0] = (byte)previous[7];
            Global.DualSenseMicrophoneNoiseSuppression[0] = (byte)previous[8];
            Global.DualSenseAudioCaptureEndpointId[0] = (string)previous[9];
        }
    }
}
