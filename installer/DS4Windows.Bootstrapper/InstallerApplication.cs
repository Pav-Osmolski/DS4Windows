using System;
using DS4Windows.Installation;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using WixToolset.BootstrapperApplicationApi;

namespace DS4Windows.Bootstrapper
{
    internal sealed class InstallerApplication : BootstrapperApplication
    {
        private const string ManagedBundleTag = "DS4WindowsManagedV2";
        private readonly Dictionary<string, PackageState> packageStates = new Dictionary<string, PackageState>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> installerBusyRetries = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> managedRelatedBundles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private InstallerWindow window;
        private IBootstrapperCommand command;
        private RegistrationType registrationType;
        private LaunchAction plannedAction = LaunchAction.Install;
        private int result;
        private string lastError;
        private bool infrastructureHealthy;
        private bool infrastructureFailed;
        private bool startupPreflightFailed;
        private bool closingProgrammatically;
        private bool applyCompleted;
        private volatile bool engineShuttingDown;
        private bool failureShown;
        private bool relatedUpgradeDetected;
        private string newerRelatedBundleVersion;
        private bool deferInfrastructureUntilUpgradeCompletes;
        private bool infrastructureRecoveryPass;
        private Mutex bundleMutex;
        private bool bundleMutexOwned;
        private int planStarted;
        private bool requestedSetupResume;
        private bool finishUpdateAutomatically;
        private bool relatedFakerInput;
        private string relatedFakerInputVersion;

        internal IEngine Engine => engine;

        protected override void OnCreate(CreateEventArgs args)
        {
            base.OnCreate(args);
            command = args.Command;
        }

        protected override void OnShutdown(ShutdownEventArgs args)
        {
            engineShuttingDown = true;
            base.OnShutdown(args);
        }

        protected override void Run()
        {
            try
            {
                try
                {
                    HookEvents();
                    engine.Log(LogLevel.Standard, Environment.GetEnvironmentVariable("DS4W_NATIVE_STARTUP") == "legacy-context"
                        ? "Setup compatibility mode active. Windows 10 lacks the .NET shadow stack context API."
                        : "Setup used the default Windows shadow stack policy.");
                    if ((command.CommandLine ?? "").Contains(Installation.StartupSetupRecovery.ResumeArgument,
                            StringComparison.Ordinal))
                    {
                        Match resume = Regex.Match(command.CommandLine,
                            @"^\s*--resume-startup-setup ([0-9a-f]{32})\s*$", RegexOptions.CultureInvariant);
                        if (!resume.Success || command.Action != LaunchAction.Repair ||
                            command.Relation != RelationType.None)
                            throw new InvalidOperationException("The setup resume invocation is invalid.");
                        if (!Installation.StartupSetupRecovery.TryClaimBundle(resume.Groups[1].Value,
                                engine.GetVariableString("WixBundleProviderKey"), out _))
                        {
                            // A repeated logon in the same boot must not retry
                            // the driver transaction or show another UAC prompt.
                            engine.Quit(0);
                            return;
                        }
                        requestedSetupResume = true;
                    }
                    // Burn restores persisted variables when it resumes after a
                    // package-requested reboot. Preserve the user who started the
                    // transaction instead of replacing that identity with whichever
                    // account happens to sign in first after Windows restarts.
                    if (command.Resume != ResumeType.Reboot)
                    {
                        SetInteractiveUserVariables();
                        engine.SetVariableString("SetupCorrelationId",
                            Guid.NewGuid().ToString("N"), true);
                    }
                    window = new InstallerWindow(this);
                    if (command.Display == Display.Full || command.Display == Display.Passive)
                    {
                        window.Show();
                    }

                    engine.CloseSplashScreen();
                    engine.Detect();
                    Dispatcher.Run();
                }
                catch (Exception ex)
                {
                    result = 1;
                    try
                    {
                        engine.Log(LogLevel.Error,
                            "Unhandled bootstrapper failure: " + ex);
                    }
                    catch { }
                    try { engine.CloseSplashScreen(); } catch { }
                }
            }
            finally
            {
                ReleaseBundleMutex();
            }
            try
            {
                engine.Quit(NormalizeExitCode(result));
            }
            catch (COMException ex) when (ex.HResult == unchecked((int)0x80070006) &&
                engineShuttingDown && plannedAction == LaunchAction.Layout && applyCompleted && result == 0)
            {
                // Burn can close its pipe after accepting Quit but before this STA
                // receives the reply. Never retry or log to a closed engine.
                Trace.WriteLine("Setup layout finished. Burn closed the connection during shutdown.");
            }
        }

        private void SetInteractiveUserVariables()
        {
            using (var identity = WindowsIdentity.GetCurrent())
            {
                engine.SetVariableString("TargetUserSid",
                    identity.User?.Value ?? string.Empty, true);
                engine.SetVariableString("TargetUserName",
                    identity.Name ?? Environment.UserName, true);
            }
            engine.SetVariableString("TargetLocalAppData",
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData), true);
            engine.SetVariableString("TargetRoamingAppData",
                Environment.GetFolderPath(
                    Environment.SpecialFolder.ApplicationData), true);
        }

        internal void Begin(LaunchAction action, bool desktopShortcut, bool startMenuShortcut, bool hidHide, bool fakerInput)
        {
            // The incoming Burn engine owns the transaction mutex for its
            // complete package chain, including related-bundle removal. An
            // outgoing bundle launched by that engine must not compete with
            // its parent for the same lock; all top-level invocations still
            // have to acquire it before planning anything.
            var parentOwnedRelatedUninstall =
                IsParentOwnedRelatedUninstall(action);
            if (!parentOwnedRelatedUninstall && !EnsureBundleMutex()) return;
            StartPlan(action, () =>
            {
                engine.SetVariableString("ControllerConflictConsent", window.ConflictConsentHash ?? "", false);
                deferInfrastructureUntilUpgradeCompletes =
                    !infrastructureRecoveryPass &&
                    (action == LaunchAction.Install ||
                     action == LaunchAction.Repair) &&
                    relatedUpgradeDetected;
                if (deferInfrastructureUntilUpgradeCompletes)
                {
                    engine.Log(LogLevel.Standard,
                        "Deferring shared infrastructure until older related bundles are removed.");
                }
                engine.SetVariableNumeric("CreateDesktopShortcut", desktopShortcut ? 1 : 0);
                engine.SetVariableNumeric("CreateStartMenuShortcut", startMenuShortcut ? 1 : 0);
                engine.SetVariableNumeric("InstallHidHide", hidHide ? 1 : 0);
                engine.SetVariableNumeric("InstallFakerInput", fakerInput ? 1 : 0);
            });
        }

        private bool StartPlan(LaunchAction action, Action configure = null)
        {
            if (Interlocked.CompareExchange(ref planStarted, 1, 0) != 0)
            {
                engine.Log(LogLevel.Standard,
                    "Ignoring a duplicate installer plan request while the current transaction is active.");
                return false;
            }

            try
            {
                plannedAction = action;
                configure?.Invoke();
                if (command.Display == Display.Full)
                {
                    Ui(() => window.ShowPlanning());
                }
                engine.Plan(action);
                return true;
            }
            catch
            {
                Interlocked.Exchange(ref planStarted, 0);
                throw;
            }
        }

        private bool TryAcquireBundleMutex(int waitMilliseconds)
        {
            if (bundleMutexOwned) return true;
            try
            {
                bundleMutex = new Mutex(false,
                    @"Global\DS4Windows-Installer-Transaction");
                try
                {
                    bundleMutexOwned = bundleMutex.WaitOne(waitMilliseconds);
                }
                catch (AbandonedMutexException)
                {
                    bundleMutexOwned = true;
                }
            }
            catch (Exception ex)
            {
                engine.Log(LogLevel.Error,
                    "Could not inspect the installer transaction mutex: " +
                    ex.Message);
                bundleMutexOwned = false;
            }

            if (!bundleMutexOwned)
            {
                bundleMutex?.Dispose();
                bundleMutex = null;
            }
            return bundleMutexOwned;
        }

        private bool EnsureBundleMutex(int waitMilliseconds = 0)
        {
            if (TryAcquireBundleMutex(waitMilliseconds)) return true;
            ShowFailure(1618,
                "Another DS4Windows installation or repair is already running. Close it, then choose Retry.");
            return false;
        }

        private bool IsParentOwnedRelatedUninstall(LaunchAction action)
        {
            return command.Relation == RelationType.Upgrade &&
                   action == LaunchAction.Uninstall;
        }

        private void ReleaseBundleMutex()
        {
            if (bundleMutexOwned)
            {
                try { bundleMutex.ReleaseMutex(); } catch { }
            }
            bundleMutexOwned = false;
            bundleMutex?.Dispose();
            bundleMutex = null;
        }

        internal void Retry()
        {
            result = 0;
            lastError = null;
            infrastructureFailed = false;
            startupPreflightFailed = false;
            infrastructureRecoveryPass = false;
            deferInfrastructureUntilUpgradeCompletes = false;
            applyCompleted = false;
            failureShown = false;
            lock (installerBusyRetries)
            {
                installerBusyRetries.Clear();
            }
            Interlocked.Exchange(ref planStarted, 0);
            engine.Detect();
        }

        internal void CloseWithCurrentResult() => Close(result);

        internal void LaunchDs4Windows()
        {
            var path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "DS4Windows", "DS4Windows.exe");
            // Setup can reclaim its reserved name, but an unsuccessful repair
            // never authorizes launching an unverified task from that name.
            if (TryRunInstalledDs4Task(path)) return;

            // Alternate admin credentials or intentionally disabled startup
            // must not prevent directly launching the installed application.
            if (File.Exists(path))
            {
                try
                {
                    Process.Start(new ProcessStartInfo(path)
                        { UseShellExecute = true })?.Dispose();
                }
                catch (Exception ex)
                {
                    engine.Log(LogLevel.Error,
                        "Could not launch DS4Windows: " + ex.Message);
                }
            }
        }

        private bool TryRunInstalledDs4Task(string executable)
        {
            object service = null, folder = null, task = null, running = null;
            try
            {
                string sid = engine.GetVariableString("TargetUserSid");
                if (string.IsNullOrWhiteSpace(sid)) return false;
                var type = Type.GetTypeFromProgID("Schedule.Service");
                if (type == null) return false;
                service = Activator.CreateInstance(type);
                ((dynamic)service).Connect();
                folder = ((dynamic)service).GetFolder(@"\");
                task = ((dynamic)folder).GetTask("RunDS4Windows");
                string xml = ((dynamic)task).Xml;
                if (!Installation.InstallerStartupTaskPolicy.IsManaged(xml,
                        executable, "-m", sid, requireEnabled: true)) return false;
                if (!string.Equals(xml, (string)((dynamic)task).Xml, StringComparison.Ordinal))
                    return false;
                running = ((dynamic)task).Run(null);
                // Scheduler acceptance is not process creation. A queued or
                // failed task must still allow the direct-launch fallback.
                return running != null && WaitForInstalledDs4Process(executable);
            }
            catch (COMException error) when (error.HResult == unchecked((int)0x80070002))
            {
                return false;
            }
            catch (Exception error)
            {
                engine.Log(LogLevel.Verbose, "Managed startup launch unavailable: " + error.Message);
            }
            finally
            {
                ReleaseTaskComObject(running);
                ReleaseTaskComObject(task);
                ReleaseTaskComObject(folder);
                ReleaseTaskComObject(service);
            }
            return false;
        }

        private static bool WaitForInstalledDs4Process(string executable)
        {
            var elapsed = Stopwatch.StartNew();
            do
            {
                foreach (var process in Process.GetProcessesByName("DS4Windows"))
                {
                    using (process)
                    {
                        try
                        {
                            if (!process.HasExited && string.Equals(
                                    process.MainModule?.FileName, executable,
                                    StringComparison.OrdinalIgnoreCase)) return true;
                        }
                        catch { /* Exit or inaccessible process is not proof. */ }
                    }
                }
                Thread.Sleep(100);
            } while (elapsed.ElapsedMilliseconds < 3000);
            return false;
        }

        private static void ReleaseTaskComObject(object value)
        {
            if (value != null && Marshal.IsComObject(value)) Marshal.FinalReleaseComObject(value);
        }

        internal void OpenLog()
        {
            try
            {
                // setup-actions.log is appended before target-user validation
                // and before the child PowerShell script starts. It therefore
                // cannot be a stale log from a previous child transaction when
                // an early helper failure occurs.
                var path = infrastructureFailed || startupPreflightFailed ? SetupActionsLogPath : null;
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                {
                    path = engine.GetVariableString("WixBundleLog");
                }
                if (!string.IsNullOrWhiteSpace(path))
                {
                    Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                }
            }
            catch { }
        }

        internal string Diagnostics()
        {
            string log = null;
            try { log = engine.GetVariableString("WixBundleLog"); } catch { }
            var actionLog = InstallerActionLogPath;
            var helperLog = SetupActionsLogPath;
            return "DS4Windows Setup\r\n" +
                   "Action: " + plannedAction + "\r\n" +
                   "Registered: " + registrationType + "\r\n" +
                   "Infrastructure healthy: " + infrastructureHealthy + "\r\n" +
                   "Error: " + (lastError ?? "none") + "\r\n" +
                "Setup ID: " + SetupId() + "\r\n" +
                   "Bundle log: " + (log ?? "unavailable") + "\r\n" +
                   "Setup helper log: " + helperLog + "\r\n" +
                   "Infrastructure log: " + actionLog + "\r\n\r\n" +
                   "--- Setup helper tail ---\r\n" +
                   ReadLogTail(helperLog, 6000) + "\r\n\r\n" +
                   "--- Infrastructure tail ---\r\n" +
                   ReadLogTail(actionLog, 6000);
        }

        internal void Close(int exitCode = 0)
        {
            if (window != null && !window.Dispatcher.CheckAccess())
            {
                window.Dispatcher.BeginInvoke(new Action(() => Close(exitCode)));
                return;
            }
            result = exitCode;
            closingProgrammatically = true;
            window?.Close();
            Dispatcher.ExitAllFrames();
        }

        internal void OnWindowClosed()
        {
            if (!closingProgrammatically && !applyCompleted && !failureShown)
            {
                result = 1223;
            }
            Dispatcher.ExitAllFrames();
        }

        internal bool RestartWindows()
        {
            try
            {
                Process.Start(new ProcessStartInfo("shutdown.exe", "/r /t 0")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                })?.Dispose();
                return true;
            }
            catch (Exception ex)
            {
                engine.Log(LogLevel.Error,
                    "Could not restart Windows: " + ex.Message);
                return false;
            }
        }

        private void HookEvents()
        {
            DetectBegin += (_, e) =>
            {
                registrationType = e.RegistrationType;
                packageStates.Clear();
                managedRelatedBundles.Clear();
                relatedUpgradeDetected = false;
                newerRelatedBundleVersion = null;
            };
            DetectRelatedBundle += (_, e) =>
            {
                if (e.RelationType == RelationType.Upgrade)
                {
                    var managedGeneration = string.Equals(e.BundleTag,
                        ManagedBundleTag, StringComparison.Ordinal);
                    if (managedGeneration)
                    {
                        managedRelatedBundles.Add(e.ProductCode);
                    }
                    var currentVersion = engine.GetVariableVersion(
                        "WixBundleVersion");
                    if (IsRelatedBundleNewer(e.Version, currentVersion))
                    {
                        newerRelatedBundleVersion = e.Version;
                    }
                    else if (managedGeneration)
                    {
                        relatedUpgradeDetected = true;
                    }
                }
            };
            DetectBegin += (_, __) => { relatedFakerInput = false; relatedFakerInputVersion = null; };
            DetectRelatedMsiPackage += (_, e) =>
            {
                if (string.Equals(e.PackageId, "FakerInput", StringComparison.OrdinalIgnoreCase))
                {
                    relatedFakerInput = true;
                    if (Version.TryParse(e.Version, out var detected) &&
                        (!Version.TryParse(relatedFakerInputVersion, out var previous) || detected > previous))
                        relatedFakerInputVersion = e.Version;
                }
            };
            DetectPackageComplete += (_, e) => packageStates[e.PackageId] = e.State;
            DetectComplete += OnDetectComplete;
            PlanPackageBegin += OnPlanPackageBegin;
            PlanRelatedBundle += (_, e) =>
            {
                if (infrastructureRecoveryPass ||
                    (command.Relation == RelationType.Upgrade &&
                     plannedAction == LaunchAction.Uninstall) ||
                    !managedRelatedBundles.Contains(e.BundleId))
                {
                    // The incoming primary engine owns related-bundle
                    // ordering. An outgoing bundle only removes itself, and
                    // the isolated recovery pass only repairs infrastructure;
                    // neither may recursively launch sibling bundle engines.
                    e.State = RequestState.None;
                }
            };
            PlanComplete += OnPlanComplete;
            ApplyBegin += (_, __) => Ui(() => window.ShowApplying());
            ExecutePackageBegin += (_, e) =>
            {
                Ui(() => window.SetCurrentPackage(e.PackageId));
            };
            ExecutePackageComplete += OnExecutePackageComplete;
            ExecuteProgress += (_, e) => Ui(() => window.SetProgress(e.OverallPercentage));
            Error += (_, e) =>
            {
                lastError = string.IsNullOrWhiteSpace(e.ErrorMessage) ? "Setup error " + e.ErrorCode : e.ErrorMessage;
                engine.Log(LogLevel.Error, lastError);
            };
            ApplyComplete += OnApplyComplete;
        }

        private void OnExecutePackageComplete(object sender,
            ExecutePackageCompleteEventArgs e)
        {
            if (IsInstallerBusyStatus(e.Status))
            {
                // Related bundles are non-vital cleanup owned by Burn, not
                // packages in this bundle's chain. Legacy DS4Windows bundles
                // can return ERROR_INSTALL_ALREADY_RUNNING while their child
                // elevated engine is still winding down. Retrying the same
                // stale bundle only repeats the collision and presents a
                // misleading "another installation" status to the user.
                // Keep retry protection for our own vital MSI/setup packages;
                // let Burn continue after one failed legacy cleanup attempt.
                if (!packageStates.ContainsKey(e.PackageId ?? string.Empty))
                {
                    engine.Log(LogLevel.Standard,
                        "Not retrying installer-busy result from non-vital " +
                        "related bundle '" + e.PackageId + "'.");
                    return;
                }

                const int maximumRetries = 3;
                int attempt;
                string packageId = e.PackageId ?? string.Empty;
                lock (installerBusyRetries)
                {
                    installerBusyRetries.TryGetValue(packageId, out attempt);
                    attempt++;
                    installerBusyRetries[packageId] = attempt;
                }

                if (attempt <= maximumRetries)
                {
                    engine.Log(LogLevel.Standard,
                        "Another setup or repair is busy; retrying package '" +
                        packageId + "' (" + attempt + "/" +
                        maximumRetries + ").");
                    Ui(() => window.ShowInstallerBusyRetry(attempt,
                        maximumRetries));
                    Thread.Sleep(750 * attempt);
                    e.Action =
                        BOOTSTRAPPER_EXECUTEPACKAGECOMPLETE_ACTION.Retry;
                    return;
                }

                lastError = "Another setup or repair still owns the installation " +
                    "resources. Let it finish or close its setup window, then " +
                    "choose Retry. See the setup logs if no other setup is visible.";
            }
            else if (e.Status >= 0)
            {
                lock (installerBusyRetries)
                {
                    installerBusyRetries.Remove(e.PackageId ?? string.Empty);
                }
                return;
            }

            if (string.Equals(e.PackageId, "ViiperUsbipSetup",
                    StringComparison.OrdinalIgnoreCase))
            {
                infrastructureFailed = true;
            }
            else if (string.Equals(e.PackageId, "CloseRunningApplications", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(e.PackageId, "CloseRunningApplicationsForUninstall", StringComparison.OrdinalIgnoreCase))
            {
                startupPreflightFailed = true;
                lastError ??= "Setup could not safely close running controller software or pause a startup entry. " +
                    "Open log for details before retrying.";
            }
        }

        internal static bool IsInstallerBusyStatus(int status)
        {
            return status == 1618 ||
                unchecked((uint)status) == 0x80070652u;
        }

        private void OnDetectComplete(object sender, DetectCompleteEventArgs e)
        {
            if (e.Status < 0)
            {
                ShowFailure(e.Status, "Setup could not inspect the current installation.");
                return;
            }

            // During a bundle upgrade Burn launches the outgoing bundle with
            // an Upgrade relation and an Uninstall action. It necessarily
            // detects the incoming bundle as newer. Blocking that child here
            // returns ERROR_PRODUCT_VERSION (1638) to the parent, prevents
            // Burn from unregistering the old bundle, and leaves a stale ARP
            // and package-cache owner behind. Downgrade protection applies
            // only to a top-level install/repair; the parent engine already
            // owns and orders a related-bundle uninstall.
            if (!IsParentOwnedRelatedUninstall(command.Action) &&
                !string.IsNullOrWhiteSpace(newerRelatedBundleVersion))
            {
                ShowFailure(1638,
                    "A newer DS4Windows installer (" +
                    newerRelatedBundleVersion +
                    ") is already installed. This older package will not " +
                    "remove or replace it.");
                return;
            }

            infrastructureHealthy = InfrastructureProbe.IsHealthy();

            // Burn removes related bundles after it executes this bundle's
            // package chain. Older DS4Windows bundles own older infrastructure
            // helpers, so installing VIIPER before those bundles are removed
            // lets their uninstall overwrite or delete the new helper. Finish
            // the app upgrade first, then run one isolated infrastructure
            // recovery pass against the final machine state.
            if (infrastructureRecoveryPass)
            {
                if (!EnsureBundleMutex()) return;
                StartPlan(LaunchAction.Repair);
                return;
            }

            var mode = registrationType == RegistrationType.Full ? InstallerMode.Repair : InstallerMode.Install;
            if (command.Action == LaunchAction.Uninstall)
            {
                mode = InstallerMode.Uninstall;
            }
            else if (registrationType == RegistrationType.None && packageStates.TryGetValue("DS4WindowsMsi", out var msiState) && msiState == PackageState.Present)
            {
                mode = InstallerMode.Update;
            }
            else if (registrationType == RegistrationType.None &&
                     relatedUpgradeDetected)
            {
                mode = InstallerMode.Update;
            }

            // Burn persists the chain state and re-launches the cached bundle
            // after a package-requested reboot. Resume that saved action
            // immediately, just as WixStdBA does, instead of presenting a new
            // confirmation page and leaving the chain half-finished.
            if (command.Resume == ResumeType.Reboot || requestedSetupResume)
            {
                if (!EnsureBundleMutex()) return;
                var resumeAction = requestedSetupResume ? LaunchAction.Repair : command.Action == LaunchAction.Unknown
                    ? LaunchAction.Install
                    : command.Action;
                if (requestedSetupResume && command.Resume != ResumeType.Reboot)
                    engine.SetVariableNumeric("CreateStartMenuShortcut", ReadStartMenuShortcutPreference() ? 1 : 0);
                StartPlan(resumeAction);
                return;
            }

            finishUpdateAutomatically = mode == InstallerMode.Update && command.Relation == RelationType.None &&
                command.Display == Display.Full && command.Action is LaunchAction.Install or LaunchAction.Unknown &&
                command.ParseCommandLine().UnknownCommandLineArgs.Contains("--finish-update-automatically", StringComparer.Ordinal);
            if (finishUpdateAutomatically)
                engine.Log(LogLevel.Standard, "Setup will close after this update succeeds so DS4Updater can reopen the app.");

            string hidHideVersion = OptionalDriverVersions.Installed("HidHide");
            string fakerInputVersion = relatedFakerInputVersion ?? OptionalDriverVersions.Installed("FakerInput");
            bool startMenuShortcut = ReadStartMenuShortcutPreference();
            Ui(() => window.ShowConfirmation(mode, packageStates, infrastructureHealthy, startMenuShortcut, relatedFakerInput, hidHideVersion, fakerInputVersion));

            if (command.Display != Display.Full)
            {
                var action = command.Action == LaunchAction.Unknown ? LaunchAction.Install : command.Action;
                if (action == LaunchAction.Layout)
                {
                    var layoutDirectory = string.IsNullOrWhiteSpace(command.LayoutDirectory)
                        ? Environment.CurrentDirectory
                        : command.LayoutDirectory;
                    engine.SetVariableString("WixBundleLayoutDirectory", layoutDirectory, false);
                }
                Begin(action, true, startMenuShortcut, false, false);
            }
        }

        private void OnPlanPackageBegin(object sender, PlanPackageBeginEventArgs e)
        {
            if (OptionalDriverSelection.PreserveExisting(plannedAction, e.PackageId, packageStates, relatedFakerInput))
            {
                // These are shared, optional drivers. Do not repair/reinstall
                // an existing or newer installation as part of app maintenance.
                e.State = RequestState.None;
                return;
            }
            if (UninstallHelperPackagePlan.TryGetState(e.PackageId,
                    plannedAction, command.Relation, infrastructureRecoveryPass,
                    out RequestState helperState))
            {
                e.State = helperState;
                return;
            }

            if (string.Equals(e.PackageId, "CloseRunningApplications",
                    StringComparison.OrdinalIgnoreCase))
            {
                // Quiesce managed processes before forward install/repair
                // execution. Uninstall uses the dedicated tail preflight
                // below because Burn unwinds its package chain in reverse.
                e.State = !infrastructureRecoveryPass &&
                    (plannedAction == LaunchAction.Install ||
                     plannedAction == LaunchAction.Repair)
                    ? RequestState.Present
                    : RequestState.None;
                return;
            }

            if (command.Relation == RelationType.Upgrade &&
                plannedAction == LaunchAction.Uninstall &&
                string.Equals(e.PackageId, "ViiperUsbipSetup",
                    StringComparison.OrdinalIgnoreCase))
            {
                // Burn is removing this bundle as part of an upgrade. Shared
                // VIIPER/USB-IP belongs to the incoming bundle, so an outgoing
                // bundle must never tear it down or replace it with its older
                // payload. A direct Add/Remove Programs uninstall still runs
                // the infrastructure uninstaller normally.
                e.State = RequestState.None;
                return;
            }

            if (infrastructureRecoveryPass)
            {
                if (string.Equals(e.PackageId, "ViiperUsbipSetup",
                        StringComparison.OrdinalIgnoreCase))
                {
                    e.State = e.CurrentState == PackageState.Present
                        ? RequestState.Repair
                        : RequestState.Present;
                }
                else
                {
                    // The MSI and optional drivers already completed in the
                    // primary transaction. The recovery pass is deliberately
                    // limited to the shared VIIPER/USB-IP contract.
                    e.State = RequestState.None;
                }
                return;
            }

            if (string.Equals(e.PackageId, "ViiperUsbipSetup",
                    StringComparison.OrdinalIgnoreCase) &&
                deferInfrastructureUntilUpgradeCompletes)
            {
                e.State = RequestState.None;
                return;
            }

            if (string.Equals(e.PackageId, "ViiperUsbipSetup",
                    StringComparison.OrdinalIgnoreCase) &&
                (plannedAction == LaunchAction.Install ||
                 plannedAction == LaunchAction.Repair))
            {
                // Preflight intentionally stops both output owners before MSI
                // mutation. Always run the lightweight infrastructure helper
                // afterwards so it can verify exact hashes/ABI, restore the
                // startup contract, and restart the API in this transaction.
                // The helper itself skips replacement when VIIPER and USB-IP
                // are already the exact healthy versions.
                e.State = e.CurrentState == PackageState.Present ? RequestState.Repair : RequestState.Present;
            }
        }

        private void OnPlanComplete(object sender, PlanCompleteEventArgs e)
        {
            if (e.Status < 0)
            {
                ShowFailure(e.Status, "Setup could not create a safe installation plan.");
                return;
            }
            Ui(() => engine.Apply(new WindowInteropHelper(window).EnsureHandle()));
        }

        private void OnApplyComplete(object sender, ApplyCompleteEventArgs e)
        {
            result = e.Status;
            applyCompleted = true;
            if (e.Status < 0)
            {
                var message = infrastructureFailed && !IsInstallerBusyStatus(e.Status)
                    ? InfrastructureFailureSummary()
                    : lastError ?? "Setup did not complete.";
                ShowFailure(e.Status, message);
                return;
            }

            var restartRequired =
                e.Restart == ApplyRestart.RestartRequired ||
                e.Restart == ApplyRestart.RestartInitiated;
            if (restartRequired)
            {
                // Quiet/passive callers must receive the same reboot contract
                // as the full UI rather than a misleading zero exit code.
                result = 3010;
            }

            bool needsDeferredInfrastructure = deferInfrastructureUntilUpgradeCompletes && !infrastructureRecoveryPass;
            if (!restartRequired &&
                (plannedAction == LaunchAction.Install ||
                 plannedAction == LaunchAction.Repair) &&
                (needsDeferredInfrastructure ||
                 (!Installation.UsbipComponentState.IsPaused(Installation.UsbipComponentState.Read()) &&
                  !InfrastructureProbe.IsHealthy())))
            {
                if (infrastructureRecoveryPass)
                {
                    ShowFailure(1,
                        "DS4Windows installed, but VIIPER/USB-IP did not pass " +
                        "the final post-upgrade health check.");
                    return;
                }

                infrastructureRecoveryPass = true;
                applyCompleted = false;
                infrastructureFailed = false;
                engine.Log(LogLevel.Standard,
                    "Starting isolated post-upgrade infrastructure recovery pass.");
                Ui(() => window.ShowPlanning());
                Interlocked.Exchange(ref planStarted, 0);
                engine.Detect();
                return;
            }

            if (command.Display != Display.Full)
            {
                Close(result);
                return;
            }

            bool startupWarning = plannedAction != LaunchAction.Uninstall &&
                HasCurrentStartupWarning();
            if (startupWarning)
                engine.Log(LogLevel.Standard,
                    "Installation completed with a startup-task warning. Automatic logon startup may need Repair.");

            if (finishUpdateAutomatically && !restartRequired)
            {
                // The updater waits for Setup to exit before reopening the app
                // in its original Windows session.
                Ui(window.FinishUpdateWithoutPrompt);
                return;
            }

            Ui(() =>
            {
                if (restartRequired)
                {
                    window.ShowRestart(startupWarning);
                }
                else
                {
                    window.ShowComplete(plannedAction, startupWarning);
                }
            });
        }

        private bool ReadStartMenuShortcutPreference()
        {
            try
            {
                using var machine = Microsoft.Win32.RegistryKey.OpenBaseKey(
                    Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64);
                using var key = machine.OpenSubKey(@"SOFTWARE\DS4Windows");
                return key?.GetValue("CreateStartMenuShortcut") is not 0;
            }
            catch (Exception ex)
            {
                engine.Log(LogLevel.Verbose, "Could not read Start menu shortcut preference: " + ex.Message);
                return true;
            }
        }

        private bool HasCurrentStartupWarning()
        {
            try
            {
                using (var machine = Microsoft.Win32.RegistryKey.OpenBaseKey(
                           Microsoft.Win32.RegistryHive.LocalMachine,
                           Microsoft.Win32.RegistryView.Registry64))
                using (var key = machine.OpenSubKey(@"SOFTWARE\DS4Windows"))
                {
                    return Installation.InstallerStartupTaskPolicy.HasCurrentWarning(
                        engine.GetVariableString("SetupCorrelationId"),
                        key?.GetValue("StartupTaskWarningCorrelationId") as string,
                        key?.GetValue("StartupTaskWarning") as string);
                }
            }
            catch (Exception ex)
            {
                engine.Log(LogLevel.Verbose, "Could not read optional startup warning: " + ex.Message);
                return false;
            }
        }

        private void ShowFailure(int status, string message)
        {
            result = status;
            failureShown = true;
            lastError = message + " (0x" + status.ToString("X8") + ")";
            if (command.Display != Display.Full)
            {
                Close(status);
                return;
            }
            Ui(() => window.ShowFailure(message, status));
        }

        private void Ui(Action action)
        {
            if (window == null) return;
            if (window.Dispatcher.CheckAccess()) action();
            else window.Dispatcher.BeginInvoke(action);
        }

        private static int NormalizeExitCode(int exitCode)
        {
            return (exitCode & unchecked((int)0xFFFF0000)) == unchecked((int)0x80070000) ? exitCode & 0xFFFF : exitCode;
        }

        internal static bool IsRelatedBundleNewer(string relatedVersion,
            string currentVersion)
        {
            Version related;
            Version current;
            return Version.TryParse(relatedVersion, out related) &&
                   Version.TryParse(currentVersion, out current) &&
                   related > current;
        }

        private static string InstallerActionLogPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "DS4Windows", "Installer", "infrastructure-actions.log");

        private static string SetupActionsLogPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "DS4Windows", "Installer", "setup-actions.log");

        private string SetupId()
        {
            try { return engine.GetVariableString("SetupCorrelationId"); }
            catch { return null; }
        }

        private string InfrastructureFailureSummary() =>
            InfrastructureFailureSummary(ReadLogTail(SetupActionsLogPath, 12000), SetupId());

        internal static string InfrastructureFailureSummary(string helperTail, string correlationId)
        {
            var reason = InfrastructureDiagnostic.ReadReason(helperTail, correlationId);
            const string support = "Choose Copy diagnostics and review the text for personal details before sharing it with DS4Windows support.";
            const string close = "Exit DS4Windows and other controller apps from the system tray, then choose Retry.";
            const string fresh = "Download the full Setup installer again from the DS4Windows GitHub releases page and run it.";
            switch (reason)
            {
                case InfrastructureFailure.ScriptPolicy:
                    return "Windows blocked the PowerShell setup script.\r\nOpen log shows the policy error. Ask your administrator to review it before retrying.";
                case InfrastructureFailure.Policy:
                    return "Windows application control blocked VIIPER from starting.\r\n" +
                        "Check the Code Integrity event in Event Viewer or ask your administrator to review it. Open log shows the Windows error code.";
                case InfrastructureFailure.Signature:
                    return "Windows could not verify the digital signature of VIIPER.\r\n" + fresh +
                        " If it still fails, check the Code Integrity event in Event Viewer.";
                case InfrastructureFailure.ViiperTask:
                case InfrastructureFailure.ControllerTask:
                    string task = reason == InfrastructureFailure.ViiperTask ? "RunVIIPER" : "RunDS4Windows";
                    return "Setup could not verify the existing Windows startup task '" + task + "'. It was left unchanged.\r\n" +
                        "Check its owner in Task Scheduler. If another app created it, resolve the name conflict with that app before choosing Retry.";
                case InfrastructureFailure.Account:
                    return "Setup could not verify the signed-in Windows account.\r\nClose Setup, sign back in to the account that will use DS4Windows and run Setup again.";
                case InfrastructureFailure.Permission:
                    return "Windows denied access during setup.\r\nApprove the administrator prompt when you run Setup. If access is still denied, ask your administrator to check the setup log.";
                case InfrastructureFailure.Package:
                    return "Required DS4Windows files are missing or failed verification.\r\n" + fresh;
                case InfrastructureFailure.Busy:
                    return "Another DS4Windows setup is running.\r\nWait for it to finish, then choose Retry.";
                case InfrastructureFailure.ViiperRunning:
                    return "A running controller app or VIIPER process is blocking setup.\r\n" + close +
                        " If viiper.exe is still running, check which app owns it in Task Manager.";
                case InfrastructureFailure.Citrix:
                    return "Setup could not safely resolve a Citrix USB Monitor conflict.\r\nIf you use Citrix USB redirection, check with your administrator before changing it. Open log shows which check failed.";
                case InfrastructureFailure.UsbipRuntime:
                    return "Windows could not load the USB/IP runtime files.\r\nInstall or repair the Microsoft Visual C++ x64 Redistributable, then choose Retry.";
                case InfrastructureFailure.UsbipAttached:
                    return "USB/IP devices are still connected or their owner could not be verified.\r\nClose the apps using USB/IP and disconnect their imported devices in those apps, then choose Retry.";
                case InfrastructureFailure.UsbipRestart:
                    return "USB/IP replacement is waiting for a restart.\r\nRestart Windows, then run DS4Windows Setup again to finish installing USB/IP.";
                case InfrastructureFailure.UsbipIdentity:
                    return "Setup could not verify the existing usbip-win2 installation.\r\nCheck usbip-win2 in Windows Settings > Apps > Installed apps. If it cannot be repaired, choose Copy diagnostics before making further changes.";
                case InfrastructureFailure.UsbipCleanup:
                    return "Windows still has USB/IP driver components that Setup could not safely remove.\r\nLeave driver files in place. " + support;
                case InfrastructureFailure.UsbipInstall:
                    return "The usbip-win2 driver installer failed.\r\nOpen log shows its exit code. Restart Windows and run Setup again. If the error returns, choose Copy diagnostics.";
                case InfrastructureFailure.UsbipRemove:
                    return "Setup could not remove the previous usbip-win2 driver.\r\nClose apps using USB/IP and restart Windows before running Setup again. Open log shows the removal details.";
                case InfrastructureFailure.ViiperKey:
                    return "Setup could not configure VIIPER for the signed-in account.\r\nSign back in and run Setup again. If it fails, include viiper-setup-host.log with your diagnostics.";
                case InfrastructureFailure.UsbPort:
                case InfrastructureFailure.ApiPort:
                    string port = reason == InfrastructureFailure.UsbPort ? "USB/IP" : "API";
                    return "Setup could not connect to VIIPER's local " + port + " port.\r\n" + close +
                        " If it still fails, check the port number in Open log and choose Copy diagnostics.";
                case InfrastructureFailure.PortOwner:
                    return "Setup could not verify that VIIPER owns both local ports.\r\n" + close +
                        " Open log shows the port checks.";
                case InfrastructureFailure.Ping:
                    return "VIIPER accepted the connection but did not answer the status check correctly.\r\n" + close;
                case InfrastructureFailure.Commit:
                    return "Setup could not confirm that Windows saved the VIIPER and USB/IP installation status.\r\nRun Setup again and choose Repair if offered. If this repeats, choose Copy diagnostics.";
                case InfrastructureFailure.ViiperStage:
                    return "Setup stopped while installing VIIPER.\r\n" + support;
                case InfrastructureFailure.UsbipStage:
                    return "Setup stopped while checking or installing the USB/IP driver.\r\n" + support;
                case InfrastructureFailure.LaunchStage:
                    return "Setup stopped while checking how VIIPER starts.\r\n" + support;
                case InfrastructureFailure.VerifyStage:
                    return "Setup could not confirm that VIIPER was ready.\r\n" + support;
                default:
                    return "Setup could not determine why VIIPER or USB/IP failed.\r\n" + support;
            }
        }

        private static string ReadLogTail(string path, int maximumBytes)
        {
            try
            {
                if (!File.Exists(path)) return string.Empty;
                using (var stream = new FileStream(path, FileMode.Open,
                           FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var length = (int)Math.Min(stream.Length, maximumBytes);
                    stream.Seek(-length, SeekOrigin.End);
                    var buffer = new byte[length];
                    var read = stream.Read(buffer, 0, length);
                    return Encoding.UTF8.GetString(buffer, 0, read).Trim();
                }
            }
            catch { return string.Empty; }
        }
    }

    internal enum InstallerMode
    {
        Install,
        Update,
        Repair,
        Uninstall,
    }
}
