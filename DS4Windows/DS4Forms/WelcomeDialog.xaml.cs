/*
DS4Windows
Copyright (C) 2026 hbashton

This program is free software: you can redistribute it and/or modify
it under the terms of the GNU General Public License as published by
the Free Software Foundation, either version 3 of the License, or
(at your option) any later version.
*/

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using DS4Windows;

namespace DS4WinWPF.DS4Forms
{
    public partial class WelcomeDialog : Window
    {
        private const string HidHideInstallerFileName =
            "HidHide_1.5.230_x64.exe";
        private const string HidHideInstallerSha256 =
            "F4BBBCB82E6258641B887C74BC81C4C5F66E4AA811808DFC304347687B7605F6";
        private const string FakerInputX64FileName =
            "FakerInput_0.1.0_x64.msi";
        private const string FakerInputX64Sha256 =
            "30CF218B624740A91BE4FCCA3ADFB4550BA8CC8F31AC9625FE39D238E64D13EA";
        private const string FakerInputX86FileName =
            "FakerInput_0.1.0_x86.msi";
        private const string FakerInputX86Sha256 =
            "0C0A01EEF8C57C9B3DB917131995A10ADB3599CC643D2F27AD28D9511B96DEC1";

        private bool actionRunning;
        private bool optionalInstallRunning;
        private string setupLogPath;

        internal bool OpenComponentsRequested { get; private set; }

        public WelcomeDialog()
        {
            InitializeComponent();
            SetUsbipStatus(UiText.Get("Checking component status…"));
        }

        private async void WelcomeDialog_Loaded(object sender, RoutedEventArgs e)
        {
            Loaded -= WelcomeDialog_Loaded;
            componentsBtn.Visibility = Owner == null ? Visibility.Collapsed : Visibility.Visible;
            await RunSetupActionAsync();
        }

        private async void RefreshBtn_Click(object sender, RoutedEventArgs e) =>
            await RunSetupActionAsync();

        private async void ViiperInstallBtn_Click(object sender, RoutedEventArgs e) =>
            await RunSetupActionAsync(() =>
            {
                ViiperSetupManager.EnsureReadyWithPrompt(this, forcePrompt: true);
                return Task.CompletedTask;
            });

        private async void ViiperStartBtn_Click(object sender, RoutedEventArgs e) =>
            await RunSetupActionAsync(() => Task.Run(ViiperSetupManager.StartFromComponents));

        private async void HidHideInstall_Click(object sender, RoutedEventArgs e) =>
            await RunSetupActionAsync(() => RunBundledInstallerAsync(hidHide: true));

        private async void FakerInputInstallBtn_Click(object sender, RoutedEventArgs e) =>
            await RunSetupActionAsync(() => RunBundledInstallerAsync(hidHide: false));

        private async Task RunSetupActionAsync(Func<Task> action = null)
        {
            if (actionRunning) return;
            if (PortableLabContext.IsActive)
            {
                viiperStatusText.Text = UiText.Get("Driver setup is unavailable in the portable lab.");
                SetUsbipStatus(UiText.Get("Status unavailable"));
                driverActions.IsEnabled = false;
                return;
            }

            actionRunning = true;
            driverActions.IsEnabled = optionalDrivers.IsEnabled = false;
            ShowOperationStatus(null);
            try
            {
                if (action != null)
                {
                    try { await action(); }
                    catch (Win32Exception error) when (error.NativeErrorCode == 1223)
                    {
                        ShowOperationStatus(UiText.Get("Administrator approval was cancelled."));
                    }
                    catch (Exception error) { ShowError(error); }
                }

                viiperStatusText.Text = UiText.Get("Checking component status…");
                SetUsbipStatus(viiperStatusText.Text);
                var result = await Task.Run(() =>
                {
                    var status = ViiperSetupManager.GetFreshDependencyStatus();
                    return (Status: status, CanStart: ViiperSetupManager.CanStartFromComponents(status),
                        HidHide: Global.IsHidHideInstalled(), FakerInput: Global.IsFakerInputInstalled());
                });
                ApplyComponentStatus(result.Status, result.CanStart, result.HidHide, result.FakerInput);
            }
            catch (Exception error)
            {
                ApplyComponentStatus(null, false, null, null);
                ShowError(error);
            }
            finally
            {
                actionRunning = false;
                driverActions.IsEnabled = optionalDrivers.IsEnabled = true;
                FindSetupLog();
            }
        }

        private void SetUsbipStatus(string status) => usbipStatusText.Text = $"USB/IP · {status}";

        internal void ApplyComponentStatus(ViiperPrerequisiteStatus status, bool canStart,
            bool? hidHideInstalled, bool? fakerInputInstalled)
        {
            viiperStatusText.Text = status == null ? UiText.Get("Status unavailable") : UiText.Get(status.DisplayText);
            SetUsbipStatus(status?.UsbipDriverStatusText ?? UiText.Get("Status unavailable"));
            bool paused = status?.UsbipPaused == true;
            pausedOutputHelp.Visibility = paused ? Visibility.Visible : Visibility.Collapsed;
            viiperInstallBtn.Visibility = status != null && !paused && (!status.Ready || ViiperRecovery.RepairRequired)
                ? Visibility.Visible : Visibility.Collapsed;
            viiperStartBtn.Visibility = canStart ? Visibility.Visible : Visibility.Collapsed;
            SetOptionalDriverStatus(hidHideStatusText, hidHideInstallBtn, hidHideInstalled,
                Global.IsWin10OrGreater() && Environment.Is64BitOperatingSystem);
            SetOptionalDriverStatus(fakerInputStatusText, fakerInputInstallBtn, fakerInputInstalled, Global.IsWin8OrGreater());
        }

        private static void SetOptionalDriverStatus(TextBlock statusText, Button installButton, bool? installed, bool compatible)
        {
            statusText.Text = installed switch
            {
                true => UiText.Get("Installed"),
                false when compatible => string.Empty,
                _ => UiText.Get("Status unavailable"),
            };
            statusText.Visibility = string.IsNullOrEmpty(statusText.Text) ? Visibility.Collapsed : Visibility.Visible;
            installButton.Visibility = installed == false && compatible ? Visibility.Visible : Visibility.Collapsed;
        }

        private async Task RunBundledInstallerAsync(bool hidHide)
        {
            optionalInstallRunning = true;
            componentsBtn.IsEnabled = closeBtn.IsEnabled = false;
            try
            {
                bool restart = await InstallOptionalDriverAsync(hidHide, ShowOperationStatus);
                ShowOperationStatus(UiText.Get(restart ? "Driver setup completed. Restart Windows to finish."
                    : "Driver setup completed. Stop and start the controller service to use the driver."));
            }
            finally
            {
                optionalInstallRunning = false;
                componentsBtn.IsEnabled = closeBtn.IsEnabled = true;
            }
        }

        private void ShowOperationStatus(string message)
        {
            operationStatusText.Text = message ?? string.Empty;
            operationStatusText.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
        }

        private void ShowError(Exception error)
        {
            NLog.LogManager.GetCurrentClassLogger().Warn(error, "Controller/driver setup action failed");
            ShowOperationStatus(error.Message);
        }

        internal static async Task<bool> InstallOptionalDriverAsync(bool hidHide, Action<string> progress = null)
        {
            bool x64 = Environment.Is64BitOperatingSystem;
            string component = hidHide ? "HidHide" : "FakerInput";
            string name = hidHide ? HidHideInstallerFileName : x64 ? FakerInputX64FileName : FakerInputX86FileName;
            string digest = hidHide ? HidHideInstallerSha256 : x64 ? FakerInputX64Sha256 : FakerInputX86Sha256;
            string target = Path.Combine(ApplicationPaths.PackageRoot, "extras", name);
            if (DS4Windows.PortableLabContext.IsActive)
                throw new InvalidOperationException("Optional driver setup is unavailable in the portable lab.");
            if (hidHide ? DS4Windows.Global.IsHidHideInstalled() : DS4Windows.Global.IsFakerInputInstalled())
                return false;

            progress?.Invoke(global::DS4Windows.UiText.Format("Verifying bundled {0}…", component));
            // Hold a handle that denies writes and replacement through launch.
            using FileStream stream = new FileStream(target, FileMode.Open, FileAccess.Read,
                FileShare.Read, bufferSize: 81920, useAsync: true);
            byte[] hash = await SHA256.HashDataAsync(stream);
            if (!string.Equals(Convert.ToHexString(hash), digest, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(global::DS4Windows.UiText.Format("The bundled {0} installer failed verification.", component));

            progress?.Invoke(global::DS4Windows.UiText.Format("Installing {0}…", component));
            var start = new ProcessStartInfo { UseShellExecute = true, Verb = "runas" };
            if (hidHide)
            {
                start.FileName = target;
                start.ArgumentList.Add("/norestart");
            }
            else
            {
                start.FileName = Path.Combine(Environment.SystemDirectory, "msiexec.exe");
                start.ArgumentList.Add("/i");
                start.ArgumentList.Add(target);
                start.ArgumentList.Add("/norestart");
            }
            using Process process = Process.Start(start) ??
                throw new InvalidOperationException(global::DS4Windows.UiText.Format("Windows did not start the {0} installer.", component));
            await process.WaitForExitAsync();
            if (process.ExitCode is not (0 or 3010 or 1641))
                throw new InvalidOperationException(global::DS4Windows.UiText.Format("The {0} installer exited with code {1}.", component, process.ExitCode));
            if (hidHide) DS4Windows.Global.RefreshHidHideInfo();
            else DS4Windows.Global.RefreshFakerInputInfo();
            return process.ExitCode != 0;
        }

        private void FindSetupLog()
        {
            string installerLog = ViiperSetupManager.GetInfrastructureActionsLogPath();
            string hostLog = ViiperSetupManager.GetInstallerHostLogPath();
            setupLogPath = File.Exists(installerLog) ? installerLog : File.Exists(hostLog) ? hostLog : null;
            openLogBtn.Visibility = setupLogPath == null ? Visibility.Collapsed : Visibility.Visible;
        }

        private void OpenLogBtn_Click(object sender, RoutedEventArgs e)
        {
            if (setupLogPath != null) OpenTarget(setupLogPath);
        }

        private void BluetoothSettings_Click(object sender, RoutedEventArgs e) =>
            OpenTarget("ms-settings:bluetooth");

        private void GettingStarted_Click(object sender, RoutedEventArgs e) =>
            OpenTarget("https://github.com/Pav-Osmolski/DS4Windows/blob/main/docs/getting-started.md");

        private void Troubleshooting_Click(object sender, RoutedEventArgs e) =>
            OpenTarget("https://github.com/Pav-Osmolski/DS4Windows/blob/main/docs/troubleshooting.md");

        private void OpenTarget(string target)
        {
            try { using var process = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
            catch (Exception error) { ShowError(error); }
        }

        private void Components_Click(object sender, RoutedEventArgs e)
        {
            OpenComponentsRequested = true;
            Close();
        }

        private void CloseBtn_Click(object sender, RoutedEventArgs e) => Close();

        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            e.Cancel |= optionalInstallRunning;
        }
    }
}
