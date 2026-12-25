using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;

namespace DS4Windows;

public static partial class ViiperSetupManager
{
    private const string UsbipComponentHostArgument = "--manage-usbip-component";
    private const string DisableCitrixAction = "DisableCitrix";
    private const string InstallPortableUsbipAction = "InstallPortableUsbip";
    private const string CitrixRestartMessage = "Citrix generic USB redirection is disabled. Restart Windows when ready. After signing in, open this portable copy and select Install / Repair VIIPER again to finish USB/IP setup.";
    private const string UsbipRestartMessage = "Windows needs to restart before it can verify USB/IP. After signing in, open this portable copy again. If virtual output still needs attention, select Install / Repair VIIPER.";
    private static readonly Lazy<string> PortableSetupBootSession = new(Installation.StartupSetupRecovery.BootSessionId);

    private static string GetPortableDriverRestartMessage()
    {
        using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var settings = machine.OpenSubKey(@"SOFTWARE\DS4Windows");
        string citrixBoot = settings?.GetValue("CitrixUsbMonitorRepairBoot") as string;
        string usbipBoot = settings?.GetValue("PortableUsbipInstallBoot") as string;
        if (citrixBoot == null && usbipBoot == null) return null;
        try
        {
            string boot = PortableSetupBootSession.Value;
            if (citrixBoot == boot) return CitrixRestartMessage;
            return usbipBoot == boot ? UsbipRestartMessage : null;
        }
        catch (Exception)
        {
            return "DS4Windows could not verify that Windows restarted after driver setup. Reopen this portable copy after restarting Windows.";
        }
    }

    internal static async Task RepairFromComponentsAsync(Window owner, Action onReady = null)
    {
        if (!PortableBrokerContext.IsActive)
        {
            EnsureReadyWithPrompt(owner, forcePrompt: true, onReady: onReady);
            return;
        }

        ViiperPrerequisiteStatus status = await Task.Run(GetFreshDependencyStatus);
        if (status.UsbipPaused) return;
        if (status.PortableDriverRestartMessage != null)
        {
            ShowInstallerMessage(owner, UiText.Get(status.PortableDriverRestartMessage),
                UiText.Get("Restart required"), MessageBoxImage.Warning);
            return;
        }
        if (HasSafeRuntimePrerequisites(status))
        {
            EnsureReadyWithPrompt(owner, forcePrompt: true, onReady: onReady);
            return;
        }

        bool citrixConflict = status.CitrixUsbMonitorConflict;
        string action = citrixConflict ? DisableCitrixAction : InstallPortableUsbipAction;
        string title = UiText.Get(citrixConflict ? "Disable Citrix USB redirection" : "Install or verify USB/IP");
        string detail = citrixConflict
            ? UiText.Get("Citrix generic USB redirection conflicts with USB/IP. Repair turns off that Citrix feature, and it stays off after Windows restarts.") + "\n\n" +
              UiText.Get("Choose No if you rely on redirecting USB devices through Citrix. DS4Windows virtual output will stay paused.") + "\n\n" +
              UiText.Get("Choose Yes to approve the change. Windows will ask for administrator approval, then you can restart when ready.")
            : UiText.Get("Continue to install or verify the supported USB/IP driver? Windows will ask for administrator approval and may need to restart.");
        if (MessageBox.Show(owner, detail, title, MessageBoxButton.YesNo,
                MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;

        int result = await RunUsbipComponentActionAsync(action);
        if (result == 3010)
        {
            string message = UiText.Get(citrixConflict ? CitrixRestartMessage : UsbipRestartMessage);
            ShowInstallerMessage(owner, message, UiText.Get("Restart required"), MessageBoxImage.Warning);
            return;
        }
        if (result != 0) throw new IOException(BuildInstallerFailureMessage(result, GetInfrastructureActionsLogPath()));
        if (citrixConflict)
        {
            ShowInstallerMessage(owner, UiText.Get("The Citrix USB conflict has cleared. Select Install / Repair VIIPER again to check USB/IP."),
                title, MessageBoxImage.Information);
            return;
        }

        status = await Task.Run(GetFreshDependencyStatus);
        if (!HasSafeRuntimePrerequisites(status)) throw new IOException(UiText.Get(status.DisplayText));
        EnsureReadyWithPrompt(owner, forcePrompt: true, onReady: onReady);
    }

    internal static async Task<int> RunUsbipComponentActionAsync(string action)
    {
        string correlationId = Guid.NewGuid().ToString("N");
        var start = new ProcessStartInfo(Global.exelocation)
        {
            UseShellExecute = true,
            Verb = "runas",
        };
        start.ArgumentList.Add(UsbipComponentHostArgument);
        start.ArgumentList.Add(action);
        start.ArgumentList.Add(correlationId);
        using Process process = Process.Start(start) ??
            throw new InvalidOperationException("Windows could not start USB/IP management.");
        await process.WaitForExitAsync();
        if (process.ExitCode is not (0 or 3010))
        {
            string detail = ReadUsbipComponentFailure(correlationId);
            if (detail != null) throw new IOException(detail);
        }
        return process.ExitCode;
    }

    private static string ReadUsbipComponentFailure(string correlationId)
    {
        const string failurePrefix = "Setup could not finish: ";
        string marker = $"[{correlationId}] {failurePrefix}";
        try
        {
            using var stream = new FileStream(GetInfrastructureActionsLogPath(), FileMode.Open,
                FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                int index = line.IndexOf(marker, StringComparison.Ordinal);
                if (index >= 0) return line[(index + marker.Length)..];
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return null;
    }

    internal static bool TryRunUsbipComponentHost(string[] args, out int exitCode)
    {
        exitCode = 1;
        if (args.Length == 0 || args[0] != UsbipComponentHostArgument) return false;

        string directory = null;
        try
        {
            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            if (PortableLabContext.IsActive || !Environment.Is64BitProcess ||
                args.Length != 3 || args[1] is not ("Remove" or "Verify" or "Restore" or DisableCitrixAction or InstallPortableUsbipAction) ||
                !Guid.TryParseExact(args[2], "N", out _) ||
                !new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
                throw new InvalidOperationException("USB/IP management requires an elevated x64 DS4Windows process and a valid component action.");

            if ((args[1] is DisableCitrixAction or InstallPortableUsbipAction) &&
                PortableBrokerRepair.TryGetPortableRoot(ApplicationPaths.PackageRoot) == null)
                throw new InvalidOperationException("Portable USB/IP setup requires the original portable package.");

            string sid = identity.User.Value;
            string root = Installation.StartupSetupRecovery.EnsureProtectedStagingRoot(sid);
            directory = Path.Combine(root, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            EnsurePathDoesNotTraverseReparsePoints(directory, requireExisting: true);
            Installation.StartupSetupRecovery.ProtectSnapshot(directory, sid);
            string script = Path.Combine(directory, InstallerScriptName);
            using (Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream(InstallerResourceName) ??
                throw new InvalidOperationException("The verified USB/IP setup script is missing."))
            using (FileStream output = new FileStream(script, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                resource.CopyTo(output);

            if (args[1] is "Restore" or InstallPortableUsbipAction)
            {
                string source = Path.Combine(ApplicationPaths.PackageRoot, "extras", BundledUsbipName);
                EnsurePathDoesNotTraverseReparsePoints(source, requireExisting: true);
                File.Copy(source, Path.Combine(directory, BundledUsbipName));
            }

            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,
                "WindowsPowerShell", "v1.0", "powershell.exe"))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            foreach (string argument in new[]
            {
                "-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass",
                "-File", script, "-NoPause", "-Yes", "-PackageExtrasRoot", directory,
                "-UsbipComponentAction", args[1], "-CorrelationId", args[2],
            })
                start.ArgumentList.Add(argument);
            using Process process = Process.Start(start) ??
                throw new InvalidOperationException("Windows could not start the USB/IP setup script.");
            process.WaitForExit();
            exitCode = process.ExitCode;
        }
        catch (Exception error)
        {
            WriteInstallerHostLog("USB/IP component action failed: " + error);
        }
        finally
        {
            if (directory != null)
            {
                try { Directory.Delete(directory, recursive: true); }
                catch (Exception error) { WriteInstallerHostLog("USB/IP staging cleanup failed: " + error.Message); }
            }
        }
        return true;
    }
}
