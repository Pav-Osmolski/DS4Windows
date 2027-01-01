using System;
using System.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace DS4Windows.Tests;

[TestClass]
public class ViiperStartupTaskTests
{
    private const string Canonical = @"C:\Program Files\DS4Windows\VIIPER\viiper.exe";
    private const string Legacy = @"C:\Users\Tester\AppData\Local\VIIPER\viiper.exe";
    private const string Portable = @"C:\Users\Tester\Desktop\RC452\viiper.exe";
    private const string Sid = "S-1-5-21-100-200-300-1001";
    private const string Marker = "DS4Windows managed startup task v1";

    [TestMethod]
    [DataRow(Sid, "WORKSTATION", null, true)]
    [DataRow(Sid, Sid, null, true)]
    [DataRow(Sid, "S-1-5-18", null, false)]
    [DataRow("S-1-5-18", "WORKSTATION", null, false)]
    [DataRow("S-1-5-18", Sid, null, false)]
    [DataRow(Sid, "WORKSTATION", "S-1-5-18", false)]
    public void RegisteredIdentityControlsValidationAndRepair(string stored, string displayed,
        string displayedLogon, bool expected)
    {
        string xml = $"""
            <Task xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <Principals><Principal><UserId>{stored}</UserId></Principal></Principals>
              <Triggers><LogonTrigger><Enabled>true</Enabled></LogonTrigger></Triggers>
            </Task>
            """;
        var identity = DS4WinWPF.StartupRegistrationPolicy.ReadTaskIdentity(xml, displayed, displayedLogon);
        var task = ManagedTask() with
        {
            PrincipalSid = identity.PrincipalSid,
            LogonUserSid = identity.LogonUserSid,
            AllUsersLogon = identity.AllUsersLogon
        };
        Assert.AreEqual(expected, ViiperStartupTaskPolicy.IsValid(task, Canonical, Sid));
        if (!expected)
        {
            var store = new MemoryStore { Task = task };
            Assert.ThrowsExactly<InvalidOperationException>(() => Register(store));
            Assert.ThrowsExactly<InvalidOperationException>(() => ViiperStartupTaskPolicy.Remove(Sid, store));
            Assert.AreEqual(0, store.Writes);
            Assert.AreEqual(0, store.Deletes);
        }
    }

    [TestMethod]
    public void RegistrationWritesTheInstallerOwnershipMarkerAndHighPriority()
    {
        var store = new MemoryStore();
        Register(store);
        Assert.AreEqual(Marker, store.Task.Description);
        Assert.AreEqual(ProcessPriorityClass.High, store.Task.Priority);
        Assert.AreEqual(Canonical, store.Task.ExecutablePath);
        Assert.AreEqual(Sid, store.Task.PrincipalSid);
        Assert.IsFalse(store.UpdatedExisting);
        Assert.IsTrue(ViiperStartupTaskPolicy.IsValid(store.Task, Canonical, Sid));
    }

    [TestMethod]
    [DataRow(false, true, "", null, false)]
    [DataRow(true, false, "RestartRequired", null, false)]
    [DataRow(true, true, "RestartRequired", null, false)]
    [DataRow(true, true, "", "inspection denied", false)]
    [DataRow(true, true, "", null, true)]
    public void ElevatedRegistrationRequiresCurrentIntentAndCompletedStartupSetup(
        bool requested, bool actualEnabled, string deferredReason, string readError,
        bool expectedWrite)
    {
        var store = new MemoryStore();
        var state = new DS4WinWPF.StartupRegistrationState(false, actualEnabled,
            requested, deferredReason, readError);

        bool registered = ViiperStartupTaskPolicy.Register(Canonical, Sid,
            Canonical, store, () => state.AllowsTaskRepair);

        Assert.AreEqual(expectedWrite, registered);
        Assert.AreEqual(expectedWrite ? 1 : 0, store.Writes);
        Assert.AreEqual(0, store.Deletes);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void PreferenceOrDeferralChangedDuringTaskInspectionPreventsRegistration(
        bool deferred)
    {
        var state = new DS4WinWPF.StartupRegistrationState(false, true, true);
        var original = ManagedTask() with { Priority = ProcessPriorityClass.BelowNormal };
        var store = new MemoryStore
        {
            Task = original,
            OnRead = () => state = deferred
                ? state with { DeferredReason = "RestartRequired" }
                : state with { Requested = false },
        };

        bool registered = ViiperStartupTaskPolicy.Register(Canonical, Sid,
            Canonical, store, () => state.AllowsTaskRepair);

        Assert.IsFalse(registered);
        Assert.AreEqual(0, store.Writes);
        Assert.AreEqual(0, store.Deletes);
        Assert.AreSame(original, store.Task);
    }

    [TestMethod]
    public void MarkedLowPriorityTaskIsUpdatedWithoutDeletingItsRecoveryState()
    {
        var store = new MemoryStore
        {
            Task = ManagedTask() with
            {
                Arguments = "server",
                Priority = ProcessPriorityClass.BelowNormal,
            },
        };
        Register(store);
        Assert.AreEqual(0, store.Deletes);
        Assert.IsTrue(store.UpdatedExisting);
        Assert.AreEqual(Marker, store.Task.Description);
        Assert.AreEqual(Canonical, store.Task.ExecutablePath);
    }

    [TestMethod]
    public void FailedTaskUpdateLeavesTheExistingRegistrationAvailable()
    {
        var original = ManagedTask() with { Priority = ProcessPriorityClass.BelowNormal };
        var store = new MemoryStore { Task = original, RejectWrite = true };
        Assert.ThrowsExactly<InvalidOperationException>(() => Register(store));
        Assert.AreSame(original, store.Task);
        Assert.AreEqual(0, store.Deletes);
    }

    [TestMethod]
    [DataRow("foreign-description")]
    [DataRow("foreign-account")]
    [DataRow("foreign-command")]
    [DataRow("extra-action")]
    [DataRow("foreign-trigger")]
    [DataRow("unmarked-portable")]
    [DataRow("unmarked-local-appdata")]
    [DataRow("unmarked-canonical")]
    public void ForeignRootTaskSurvivesRegistrationAndRemoval(string conflict)
    {
        var foreign = conflict switch
        {
            "foreign-description" => ManagedTask() with { Description = "Another application" },
            "foreign-account" => ManagedTask() with { PrincipalSid = "S-1-5-21-100-200-300-9999" },
            "foreign-command" => ManagedTask() with { Arguments = "server --foreign-switch" },
            "extra-action" => ManagedTask() with { ActionCount = 2 },
            "foreign-trigger" => ManagedTask() with { AllUsersLogon = false, LogonUserSid = null },
            "unmarked-portable" => ManagedTask() with
            {
                Description = null,
                ExecutablePath = Portable,
                WorkingDirectory = @"C:\Users\Tester\Desktop\RC452",
            },
            "unmarked-local-appdata" => ManagedTask() with
            {
                Description = null,
                ExecutablePath = Legacy,
                WorkingDirectory = @"C:\Users\Tester\AppData\Local\VIIPER",
                Arguments = "server",
                Priority = ProcessPriorityClass.BelowNormal,
            },
            "unmarked-canonical" => ManagedTask() with
            {
                Description = null,
                Arguments = "server",
                Priority = ProcessPriorityClass.BelowNormal,
            },
            _ => throw new InvalidOperationException(),
        };
        var store = new MemoryStore { Task = foreign };
        Assert.ThrowsExactly<InvalidOperationException>(() => Register(store));
        Assert.ThrowsExactly<InvalidOperationException>(() =>
            ViiperStartupTaskPolicy.Remove(Sid, store));
        Assert.AreSame(foreign, store.Task);
        Assert.AreEqual(0, store.Deletes);
        Assert.AreEqual(0, store.Writes);
    }

    [TestMethod]
    public void ValidityRequiresTheOwnershipMarkerEvenForTheCorrectExecutable()
    {
        Assert.IsTrue(ViiperStartupTaskPolicy.IsValid(ManagedTask(), Canonical, Sid));
        Assert.IsFalse(ViiperStartupTaskPolicy.IsValid(
            ManagedTask() with { Enabled = false }, Canonical, Sid));
        Assert.IsFalse(ViiperStartupTaskPolicy.IsValid(
            ManagedTask() with { Description = "Another application" }, Canonical, Sid));
        Assert.IsFalse(ViiperStartupTaskPolicy.IsValid(
            ManagedTask() with { Description = null }, Canonical, Sid));
        Assert.IsFalse(ViiperStartupTaskPolicy.IsValid(
            ManagedTask() with { PrincipalSid = null }, Canonical, null));
    }

    [TestMethod]
    public void RegistrationCannotBeRetargetedToAPortableRuntime()
    {
        var store = new MemoryStore { Task = ManagedTask() };
        Assert.ThrowsExactly<InvalidOperationException>(() =>
            ViiperStartupTaskPolicy.Register(Portable, Sid, Canonical, store));
        Assert.AreEqual(0, store.Deletes);
        Assert.AreEqual(0, store.Writes);
        Assert.AreEqual(Canonical, store.Task.ExecutablePath);
    }

    [TestMethod]
    public void InstalledStartupAlignsRuntimeAndTaskAndClearsStalePortableCache()
    {
        string taskPath = null;
        string runtimePreference = null;
        ViiperStartupTaskPolicy.RefreshOnLaunch(false, Canonical,
            () => Portable, _ => true, () => true,
            path => runtimePreference = path,
            path => { taskPath = path; return true; });
        Assert.AreEqual(Canonical, taskPath);
        Assert.AreEqual(Canonical, runtimePreference);
        Assert.AreEqual(string.Empty, ViiperStartupTaskPolicy.NormalizePreferredRuntimePath(
            runtimePreference, Canonical),
            "Selecting the installed backend must clear the automatically persisted portable cache.");
    }

    [TestMethod]
    [DataRow(true, true, Canonical)]
    [DataRow(true, false, Portable)]
    [DataRow(false, true, Portable)]
    [DataRow(false, false, Portable)]
    public void RuntimeSelectionUsesInstalledStartupOnlyWithAVerifiedCanonicalBackend(
        bool startupEnabled, bool canonicalVerified, string expected)
    {
        string selected = ViiperStartupTaskPolicy.SelectRuntimePath(startupEnabled,
            Canonical, () => Portable, path => path == Portable || canonicalVerified);
        Assert.AreEqual(expected, selected);
        Assert.AreEqual(expected == Canonical ? string.Empty : Portable,
            ViiperStartupTaskPolicy.NormalizePreferredRuntimePath(selected, Canonical));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void InstalledStartupWithStalePortableCacheUsesOneCanonicalBroker(bool alreadyRunning)
    {
        string selected = ViiperStartupTaskPolicy.SelectRuntimePath(true,
            Canonical, () => Portable, _ => true);
        int launches = 0;
        int probes = 0;
        bool ready = ViiperStartupTaskPolicy.TryStartVerifiedServer(
            () => (!alreadyRunning || ViiperSetupManager.IsExactViiperExecutablePath(
                Canonical, selected), alreadyRunning),
            () => { probes++; return true; },
            () =>
            {
                launches++;
                Assert.IsTrue(ViiperStartupTaskPolicy.IsValid(ManagedTask(), selected, Sid),
                    "First launch must select the same canonical backend as its installed task.");
                return true;
            });
        Assert.IsTrue(ready,
            "The canonical broker started at logon must not be classified as a foreign portable copy.");
        Assert.AreEqual(alreadyRunning ? 0 : 1, launches);
        Assert.AreEqual(alreadyRunning ? 1 : 0, probes);
    }

    [TestMethod]
    public void MissingInstalledBackendDoesNotInstallAPortableStartupTask()
    {
        int registrations = 0;
        ViiperStartupTaskPolicy.RefreshOnLaunch(false, Canonical,
            () => Portable, path => path == Portable, () => true, _ => { },
            _ => { registrations++; return true; });
        Assert.AreEqual(0, registrations);
    }

    [TestMethod]
    public void PortableLaunchDoesNotInspectOrChangeInstalledStartup()
    {
        ViiperStartupTaskPolicy.RefreshOnLaunch(true, Canonical,
            () => throw new AssertFailedException("Runtime selection was called."),
            _ => throw new AssertFailedException("File verification was called."),
            () => throw new AssertFailedException("Startup inspection was called."),
            _ => Assert.Fail("Preference was changed."),
            _ => throw new AssertFailedException("Task registration was called."));
    }

    [TestMethod]
    public void DisabledStartupDoesNotRegisterOrRemoveATask()
    {
        ViiperStartupTaskPolicy.RefreshOnLaunch(false, Canonical,
            () => Portable, _ => true, () => false, _ => { },
            _ => throw new AssertFailedException("Task registration was called."));
    }

    [TestMethod]
    public void EnabledInstalledTaskForAnotherBackendUsesVerifiedSessionLaunch()
    {
        var installedTask = ManagedTask();
        string selected = ViiperStartupTaskPolicy.SelectRuntimePath(true,
            Canonical, () => Portable, path => path == Portable);
        bool taskReady = ViiperStartupTaskPolicy.IsValid(installedTask, selected, Sid);
        Assert.IsFalse(taskReady);
        ProcessStartInfo startInfo = null;
        Assert.IsTrue(ViiperStartupTaskPolicy.TryStartVerifiedServer(
            () => (true, false), () => false,
            () =>
            {
                startInfo = ViiperSetupManager.CreateViiperServerStartInfo(
                    selected, taskReady, false, @"C:\Windows\System32");
                return true;
            }));
        Assert.AreEqual(Portable, startInfo.FileName);
        Assert.AreEqual("runas", startInfo.Verb);
        Assert.AreEqual(ViiperSetupManager.ViiperServerArguments +
            (Global.ShowViiperTrayIcon ? " --no-tray=false" : " --no-tray=true"), startInfo.Arguments);
        Assert.AreEqual(ProcessWindowStyle.Hidden, startInfo.WindowStyle);
        Assert.AreEqual(Canonical, installedTask.ExecutablePath);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AnotherOrUnverifiableRunningBrokerBlocksSessionFallback(bool selectedAlsoRunning)
    {
        Assert.IsFalse(ViiperStartupTaskPolicy.TryStartVerifiedServer(
            () => (false, selectedAlsoRunning),
            () => throw new AssertFailedException("A conflict cannot be reported as ready."),
            () => throw new AssertFailedException("A second broker must not be started.")));
    }

    [TestMethod]
    public void SelectedRunningBrokerIsProbedWithoutStartingAnother()
    {
        Assert.IsTrue(ViiperStartupTaskPolicy.TryStartVerifiedServer(
            () => (true, true), () => true,
            () => throw new AssertFailedException("The existing selected broker must be reused.")));
    }

    [TestMethod]
    public void MatchingInstalledTaskStillUsesItsElevatedTaskLaunch()
    {
        var startInfo = ViiperSetupManager.CreateViiperServerStartInfo(Canonical,
            ViiperStartupTaskPolicy.IsValid(ManagedTask(), Canonical, Sid),
            false, @"C:\Windows\System32");
        Assert.AreEqual(@"C:\Windows\System32\schtasks.exe", startInfo.FileName);
        StringAssert.Contains(startInfo.Arguments, @"\RunVIIPER");
        Assert.IsFalse(startInfo.UseShellExecute);
    }

    private static ViiperStartupTaskState ManagedTask() =>
        ViiperStartupTaskPolicy.Create(Canonical, Sid) with { Description = Marker };

    private static void Register(MemoryStore store) =>
        ViiperStartupTaskPolicy.Register(Canonical, Sid, Canonical, store);

    private sealed class MemoryStore : IViiperStartupTaskStore
    {
        internal ViiperStartupTaskState Task;
        internal int Deletes;
        internal int Writes;
        internal bool UpdatedExisting;
        internal bool RejectWrite;
        internal Action OnRead;
        public ViiperStartupTaskState Read() { OnRead?.Invoke(); return Task; }
        public void Delete() { Deletes++; Task = null; }
        public void Write(ViiperStartupTaskState state, bool updateExisting)
        {
            Writes++;
            if (RejectWrite) throw new InvalidOperationException("Scheduler rejected the update.");
            UpdatedExisting = updateExisting;
            Task = state;
        }
    }
}
