using System;
using System.Collections.Generic;

namespace DS4Windows
{
    internal static class ViiperStartupDiagnostics
    {
        internal static string BuildVersionAndCommit =>
            $"{ViiperSetupManager.SupportedViiperReleaseTag} · {ViiperSetupManager.SupportedViiperSourceCommit[..7]}";

        internal static string BuildProvenance =>
            $"{ViiperSetupManager.SupportedViiperReleaseTag}, source commit {ViiperSetupManager.SupportedViiperSourceCommit}, executable SHA-256 {ViiperSetupManager.SupportedViiperSha256}";

        internal static string DescribeApplicationControlBlock(int result)
        {
            // Task Scheduler may expose an HRESULT instead of the raw Win32
            // error. Only unwrap HRESULT_FROM_WIN32.
            int code = ((uint)result >> 16) == 0x8007 ? result & 0xFFFF : result;
            string message = code switch
            {
                577 => "Windows could not verify the digital signature of viiper.exe",
                1260 or 4551 or 4556 or 4557 or 4558 or 4559 =>
                    "Windows application control blocked viiper.exe from starting",
                _ => null,
            };
            return message == null ? null : FormattableString.Invariant(
                $"{message} (Windows error {code}). Check Event Viewer > Microsoft > Windows > CodeIntegrity > Operational for details.");
        }

        internal static IEnumerable<string> Describe(ViiperPrerequisiteStatus status)
        {
            if (status.UsbipPaused)
            {
                yield return "Virtual controller output is paused by choice. Manage USB/IP in Settings > Components.";
                yield break;
            }
            yield return $"USB/IP (usbip-win2): installed version {status.UsbipVersion ?? "unknown or missing"}; required {ViiperSetupManager.RequiredUsbipVersion}";
            yield return $"USB/IP runtime: {(status.UsbipRuntimeReady ? "ready (driver communication succeeded)" : "not ready")}";
            if (!status.UsbipRuntimeReady && !string.IsNullOrWhiteSpace(status.UsbipProbeMessage))
                yield return "USB/IP diagnostic: " + status.UsbipProbeMessage;
            yield return $"USB/IP package verification: {(status.UsbipExecutableSafe && status.UsbipDriverFilesSafe ? "passed" : "not passed")}";
            string buildStatus = status.ViiperPackageCurrent ? "verified selected executable" : "expected build (selected executable unverified)";
            string build = status.AlternateViiperSha256 == null
                ? $"VIIPER (DS4Windows fork) {buildStatus}: {BuildProvenance}"
                : $"VIIPER portable lab {buildStatus}: executable SHA-256 {status.AlternateViiperSha256}";
            yield return $"{build}. Server {(status.ServerRunning ? "running and reachable" : "not ready")}.";
            if (status.InstalledAuthenticationFailure != null)
                yield return "Installed VIIPER authentication: " + status.InstalledAuthenticationFailure;
            yield return status.Ready ? "VIIPER virtual-controller backend ready"
                : "VIIPER virtual-controller backend not ready: " + status.DisplayText;
        }
    }
}
