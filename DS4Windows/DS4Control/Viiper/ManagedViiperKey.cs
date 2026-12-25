using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace DS4Windows;

internal static class ManagedViiperKey
{
    private const string FileName = "ds4windows-managed.key";
    internal const string SetupArgument = "--provision-installed-viiper-key";
    private const string RepairArgument = "--repair-installed-viiper-key";

    private static string KeyPath =>
        Path.Combine(Path.GetDirectoryName(ViiperSetupManager.GetCanonicalViiperExePath()), FileName);

    internal static bool IsInstalledExecutable => SamePath(Environment.ProcessPath,
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(KeyPath), "..", "DS4Windows.exe")));

    internal static string ExistingPath
    {
        get
        {
            try
            {
                if ((File.GetAttributes(KeyPath) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                    throw new IOException("The managed VIIPER key location is unsafe.");
                return KeyPath;
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
            // A protected key that this account cannot read must fail authentication
            // rather than falling back silently to the account's other VIIPER key.
            catch (UnauthorizedAccessException) { return KeyPath; }
        }
    }

    internal static bool IsManagedPath(string path) => SamePath(path, KeyPath);

    internal static string AddServerArgument(string arguments) => ExistingPath is { } path
        ? arguments + " --key-file \"" + path + "\""
        : arguments;

    internal static FileSecurity CreateSecurity(SecurityIdentifier target)
    {
        var administrators = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        var security = new FileSecurity();
        security.SetOwner(administrators);
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new FileSystemAccessRule(administrators, FileSystemRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new FileSystemAccessRule(system, FileSystemRights.FullControl, AccessControlType.Allow));
        security.AddAccessRule(new FileSystemAccessRule(target, FileSystemRights.Read, AccessControlType.Allow));
        return security;
    }

    private static void Provision(SecurityIdentifier target)
    {
        // Only an elevated helper reached through the registered Program Files
        // application can provision the fixed key. No caller supplies a path.
        PortableLabContext.ValidateNoReparsePoints(Path.GetDirectoryName(KeyPath));
        var file = new FileInfo(KeyPath);
        var security = CreateSecurity(target);
        if (ExistingPath != null)
        {
            string expected = security.GetSecurityDescriptorSddlForm(AccessControlSections.Owner | AccessControlSections.Access);
            string actual = file.GetAccessControl(AccessControlSections.Owner | AccessControlSections.Access)
                .GetSecurityDescriptorSddlForm(AccessControlSections.Owner | AccessControlSections.Access);
            if (!string.Equals(actual, expected, StringComparison.Ordinal) || file.Length != 64)
                throw new UnauthorizedAccessException("The managed VIIPER key belongs to another account or needs administrator review.");
            return;
        }

        var temporary = new FileInfo(Path.Combine(file.DirectoryName, $".viiper-key-{Guid.NewGuid():N}"));
        byte[] random = RandomNumberGenerator.GetBytes(32);
        byte[] key = new byte[64];
        try
        {
            Convert.TryToHexString(random, key, out _);
            using (var stream = FileSystemAclExtensions.Create(temporary, FileMode.CreateNew,
                FileSystemRights.Write, FileShare.None, 4096, FileOptions.WriteThrough, security))
            {
                stream.Write(key);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary.FullName, file.FullName);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(random);
            CryptographicOperations.ZeroMemory(key);
            if (temporary.Exists) temporary.Delete();
        }
    }

    internal static bool CanOfferRepair()
    {
        if (!IsInstalledExecutable || ExistingPath != null || Global.IsAdministrator()) return false;
        try
        {
            var snapshot = PortableBrokerProcessHost.CaptureForRepair();
            if (snapshot.Count != 1 || !IsManagedBackend(snapshot[0])) return false;
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                return ReadProcessUser(snapshot[0].ProcessId) != identity.User;
            }
            catch (Win32Exception error) when (error.NativeErrorCode == 5)
            {
                // A standard token may not be allowed to read a backend
                // running under another administrator. Verify after approval.
                return true;
            }
        }
        catch (IOException) { return false; }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (Win32Exception) { return false; }
    }

    internal static bool CanProvision(SecurityIdentifier elevated, SecurityIdentifier target,
        SecurityIdentifier interactive) => elevated != null && target != null &&
        target != elevated && target == interactive;

    internal static async Task RepairAsync(CancellationToken cancellationToken)
    {
        string executable = ValidateInstalledExecutable();
        using var identity = WindowsIdentity.GetCurrent();
        var snapshot = PortableBrokerProcessHost.CaptureForRepair();
        if (snapshot.Count != 1 || !IsManagedBackend(snapshot[0]))
            throw new IOException("The running VIIPER instance no longer matches the installed backend.");
        cancellationToken.ThrowIfCancellationRequested();
        var info = new ProcessStartInfo(executable)
        {
            WorkingDirectory = Path.GetDirectoryName(executable),
            UseShellExecute = true,
            Verb = "runas",
        };
        info.ArgumentList.Add(RepairArgument);
        info.ArgumentList.Add(identity.User.Value);
        info.ArgumentList.Add(ViiperManagedRepair.EncodeSnapshot(snapshot));
        using var helper = Process.Start(info) ?? throw new IOException("Windows did not start the VIIPER key repair.");
        await helper.WaitForExitAsync().WaitAsync(ViiperManagedRepair.ParentDeadline).ConfigureAwait(false);
        if (helper.ExitCode == 5)
            throw new UnauthorizedAccessException("Windows did not confirm a separate administrator and the signed-in DS4Windows account.");
        if (helper.ExitCode != 0)
            throw new IOException("The VIIPER key repair did not complete. See the DS4Windows setup log.");
    }

    internal static bool TryRunHelper(string[] arguments, out int exitCode)
    {
        exitCode = 0;
        if (arguments.Length == 0 || arguments[0] is not (SetupArgument or RepairArgument)) return false;
        bool repair = arguments[0] == RepairArgument;
        try
        {
            ValidateInstalledExecutable();
            using var identity = WindowsIdentity.GetCurrent();
            if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator) ||
                arguments.Length != (repair ? 3 : 2))
                throw new UnauthorizedAccessException("The VIIPER key helper requires verified installed setup.");
            var target = new SecurityIdentifier(arguments[1]);
            if (!CanProvision(identity.User, target, ReadInteractiveUser()))
                throw new UnauthorizedAccessException("The separate Windows accounts could not be verified.");

            if (!repair)
            {
                // Called by the installed setup script under its setup mutex.
                Provision(target);
                return true;
            }

            using var setup = new Mutex(false, @"Global\DS4Windows-VIIPER-Setup");
            bool ownsSetup;
            try { ownsSetup = setup.WaitOne(TimeSpan.FromSeconds(2)); }
            catch (AbandonedMutexException) { ownsSetup = true; }
            if (!ownsSetup) throw new IOException("Another DS4Windows setup operation is running.");
            try
            {
                var snapshot = ViiperManagedRepair.DecodeSnapshot(arguments[2]);
                var status = ViiperSetupManager.GetFreshDependencyStatus();
                if (snapshot.Length != 1 || !IsManagedBackend(snapshot[0]) ||
                    !status.ServerRunning || !status.ViiperPackageCurrent ||
                    !ViiperSetupManager.HasSafeRuntimePrerequisites(status) ||
                    !PortableBrokerMaintenance.MatchesRelease(ViiperSetupManager.GetCanonicalViiperExePath()) ||
                    !SamePath(status.ViiperPath, snapshot[0].ExecutablePath))
                    throw new IOException("The verified installed VIIPER instance changed before key repair.");
                if (ReadProcessUser(snapshot[0].ProcessId) == target)
                    throw new UnauthorizedAccessException("VIIPER and DS4Windows are already running under the same account.");
                // Validate the enrolled key before interrupting a running backend.
                if (ExistingPath != null) Provision(target);
                PortableBrokerProcessHost.StopCapturedForRepair(snapshot);
                Provision(target);
                if (!ViiperSetupManager.TryStartRepairedServer(snapshot[0].ExecutablePath, out string failure))
                    throw new IOException(failure ?? "The installed VIIPER backend did not restart with the managed key.");
            }
            finally { setup.ReleaseMutex(); }
        }
        catch (UnauthorizedAccessException error)
        {
            ViiperSetupManager.WriteInstallerHostLog("VIIPER key setup denied: " + error.Message);
            exitCode = 5;
        }
        catch (Exception error)
        {
            ViiperSetupManager.WriteInstallerHostLog("VIIPER key setup failed: " + error.Message);
            exitCode = 1;
        }
        return true;
    }

    private static bool IsManagedBackend(PortableBrokerProcessIdentity process) =>
        SamePath(process.ExecutablePath, ViiperSetupManager.GetCanonicalViiperExePath());

    private static bool SamePath(string left, string right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static string ValidateInstalledExecutable()
    {
        string executable = Environment.ProcessPath;
        if (!IsInstalledExecutable)
            throw new UnauthorizedAccessException("VIIPER key setup requires the installed DS4Windows executable.");
        PortableLabContext.ValidateNoReparsePoints(executable);
        return executable;
    }

    private static SecurityIdentifier ReadInteractiveUser()
    {
        IntPtr shell = GetShellWindow();
        if (shell == IntPtr.Zero || GetWindowThreadProcessId(shell, out uint processId) == 0)
            throw new UnauthorizedAccessException("Windows did not identify an interactive desktop account.");
        return ReadProcessUser(checked((int)processId));
    }

    private static SecurityIdentifier ReadProcessUser(int processId)
    {
        const uint tokenQuery = 0x0008;
        using var process = Process.GetProcessById(processId);
        if (!OpenProcessToken(process.SafeHandle, tokenQuery, out var token))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        using (token)
        using (var identity = new WindowsIdentity(token.DangerousGetHandle()))
            return identity.User;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetShellWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenProcessToken(SafeProcessHandle process, uint access, out SafeAccessTokenHandle token);
}
