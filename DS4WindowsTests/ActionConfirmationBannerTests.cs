using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using DS4WinWPF.DS4Forms;

namespace DS4WindowsTests;

[TestClass]
[DoNotParallelize]
public sealed class ActionConfirmationBannerTests
{
    [TestMethod]
    public void LoadedBannerFadesAndAnInterruptedDismissalCannotHideItsReplacement()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var banner = new ActionConfirmationBanner();
            using var source = new HwndSource(new HwndSourceParameters("DS4Windows banner transitions")
                { Width = 500, Height = 100, WindowStyle = unchecked((int)0x80000000) });
            source.RootVisual = new Grid { Children = { banner } };
            DisclosureAnimationTests.Pump(50);
            Assert.IsTrue(banner.IsLoaded);
            int dismissed = 0;
            banner.Dismissed += () => dismissed++;
            banner.Show("Audio device disabled.", ActionConfirmationKind.Failure, "Enable", () => { });
            bool animate = SystemParameters.ClientAreaAnimation;
            Assert.AreEqual(animate, banner.HasAnimatedProperties);
            Assert.AreEqual(Visibility.Visible, banner.Visibility);
            DisclosureAnimationTests.Pump(300);
            Assert.AreEqual(1d, banner.Opacity);
            Assert.IsFalse(banner.HasAnimatedProperties);

            banner.Dismiss();
            Assert.IsFalse(banner.IsHitTestVisible);
            Assert.AreEqual(animate ? Visibility.Visible : Visibility.Collapsed, banner.Visibility);
            Assert.AreEqual(animate, banner.HasAnimatedProperties);
            banner.Show("Calibration started.", ActionConfirmationKind.Status);
            DisclosureAnimationTests.Pump(300);
            Assert.AreEqual(animate ? 0 : 1, dismissed);
            Assert.AreEqual(Visibility.Visible, banner.Visibility);
            Assert.AreEqual(1d, banner.Opacity);

            banner.Show("Calibration complete.", ActionConfirmationKind.Success);
            Assert.IsFalse(banner.HasAnimatedProperties, "Updating a visible message should not flash.");
            banner.Dismiss();
            banner.Dismiss();
            DisclosureAnimationTests.Pump(300);
            Assert.AreEqual(Visibility.Collapsed, banner.Visibility);
            Assert.AreEqual(animate ? 1 : 2, dismissed);
            Assert.IsFalse(banner.HasAnimatedProperties);
        });
    }

    [TestMethod]
    public void SupportActionIsClickableAndCalibrationBannerStaysPassive()
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var banner = new ActionConfirmationBanner();
            var enable = (Button)banner.FindName("actionButton");
            var dismiss = (Button)banner.FindName("dismissButton");
            int enabled = 0;
            int dismissed = 0;
            banner.Dismissed += () => dismissed++;

            banner.Show("GameCube Controller detected.", ActionConfirmationKind.Status,
                "Enable support", () => enabled++);
            Assert.IsTrue(banner.IsHitTestVisible);
            Assert.AreEqual(Visibility.Visible, enable.Visibility);
            enable.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.AreEqual(1, enabled);
            Assert.AreEqual(1, dismissed);
            Assert.AreEqual(Visibility.Collapsed, banner.Visibility);

            banner.Show("GameCube Controller detected.", ActionConfirmationKind.Status,
                "Enable support", () => enabled++);
            dismiss.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.AreEqual(1, enabled);
            Assert.AreEqual(2, dismissed);

            banner.Show("Calibration complete.", ActionConfirmationKind.Success);
            Assert.IsFalse(banner.IsHitTestVisible);
            Assert.AreEqual(Visibility.Collapsed, enable.Visibility);
            Assert.AreEqual(Visibility.Collapsed, dismiss.Visibility);
            banner.Dismiss();
        });
    }
}
