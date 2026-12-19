using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DS4Windows.Tests
{
    [TestClass]
    public class ViiperStartupDiagnosticsTests
    {
        private static ViiperPrerequisiteStatus Ready() => new()
        {
            UsbipVersion = "0.9.8.1", UsbipInstalled = true, UsbipExecutableSafe = true,
            UsbipDriverFilesSafe = true, UsbipRuntimeReady = true,
            ViiperInstalled = true, ViiperPackageCurrent = true, ServerRunning = true
        };

        [TestMethod]
        public void RunningServerWithBrokenUsbipCannotBeReportedReady()
        {
            var status = Ready();
            status.UsbipRuntimeReady = false;
            status.UsbipProbeMessage = "Driver could not be opened";
            var lines = ViiperStartupDiagnostics.Describe(status).ToArray();
            Assert.IsFalse(lines.Contains("VIIPER virtual-controller backend ready"));
            Assert.IsTrue(lines.Any(line => line.Contains(status.UsbipProbeMessage)));
            Assert.IsTrue(lines.Any(line => line.Contains("runtime: not ready")));
        }

        [TestMethod]
        public void UnsupportedInstalledVersionIsReportedAlongsideRequirement()
        {
            var status = Ready();
            status.UsbipVersion = "0.9.7.7";
            status.UsbipInstalled = false;
            status.UsbipExecutableSafe = false;
            var lines = ViiperStartupDiagnostics.Describe(status).ToArray();
            Assert.IsTrue(lines[0].Contains("installed version 0.9.7.7; required 0.9.8.1"));
            Assert.IsFalse(lines.Contains("VIIPER virtual-controller backend ready"));
        }

        [TestMethod]
        public void MissingVersionDoesNotPretendTheBundledVersionIsInstalled()
        {
            var status = new ViiperPrerequisiteStatus();
            Assert.IsTrue(ViiperStartupDiagnostics.Describe(status).First().Contains("unknown or missing"));
        }

        [TestMethod]
        [DataRow(true, "verified selected executable")]
        [DataRow(false, "expected build (selected executable unverified)")]
        public void BuildDiagnosticsIdentifyThePinnedExecutableAndItsVerification(bool verified, string buildStatus)
        {
            var status = Ready();
            status.ViiperPackageCurrent = verified;
            var line = ViiperStartupDiagnostics.Describe(status)
                .Single(entry => entry.StartsWith("VIIPER (DS4Windows fork)", System.StringComparison.Ordinal));
            StringAssert.Contains(line, buildStatus);
            StringAssert.Contains(line, ViiperSetupManager.SupportedViiperReleaseTag);
            StringAssert.Contains(line, ViiperSetupManager.SupportedViiperSourceCommit);
            StringAssert.Contains(line, ViiperSetupManager.SupportedViiperSha256);
            StringAssert.Contains(line, "Server running and reachable");
        }

        [TestMethod]
        public void PortableLabReportsItsOwnDigest()
        {
            var status = Ready();
            status.AlternateViiperSha256 = new string('A', 64);
            var line = ViiperStartupDiagnostics.Describe(status)
                .Single(entry => entry.StartsWith("VIIPER portable lab", System.StringComparison.Ordinal));
            StringAssert.Contains(line, status.AlternateViiperSha256);
            Assert.IsFalse(line.Contains(ViiperSetupManager.SupportedViiperSourceCommit));
        }

        [TestMethod]
        public void ReadyRequiresVerifiedPackageAndReachableServer()
        {
            var status = Ready();
            Assert.IsTrue(ViiperStartupDiagnostics.Describe(status).Contains("VIIPER virtual-controller backend ready"));
            status.ServerRunning = false;
            Assert.IsFalse(ViiperStartupDiagnostics.Describe(status).Contains("VIIPER virtual-controller backend ready"));
        }
    }
}
