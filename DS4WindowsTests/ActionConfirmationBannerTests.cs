using System.Windows;
using System.Windows.Controls;
using DS4WinWPF.DS4Forms;

namespace DS4WindowsTests;

[TestClass]
[DoNotParallelize]
public sealed class ActionConfirmationBannerTests
{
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
