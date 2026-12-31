using System;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Xml;
using System.Xml.Linq;

namespace DS4WinWPF;

internal static class StartupRegistrationPolicy
{
    internal const string ManagedTaskDescription = "DS4Windows managed startup task v1";

    internal readonly record struct TaskIdentity(string PrincipalSid, bool AllUsersLogon, string LogonUserSid)
    {
        internal bool MatchesPrincipal(string sid) => !string.IsNullOrEmpty(sid) &&
            string.Equals(PrincipalSid, sid, StringComparison.OrdinalIgnoreCase);
        internal bool MatchesTrigger(string sid) => AllUsersLogon || (!string.IsNullOrEmpty(sid) &&
            string.Equals(LogonUserSid, sid, StringComparison.OrdinalIgnoreCase));
    }

    // Task Scheduler can display a bare username even though the registered
    // XML contains its exact SID. Resolving that name fails when it is also
    // the computer name. Never infer the owner from the current login.
    internal static TaskIdentity ReadTaskIdentity(string taskXml, string displayedPrincipal, string displayedTrigger)
    {
        if (string.IsNullOrWhiteSpace(taskXml)) return default;
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
        try
        {
            using var input = new StringReader(taskXml);
            using var reader = XmlReader.Create(input, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = 65536,
            });
            var task = XDocument.Load(reader).Root;
            if (task?.Name != ns + "Task") return default;
            var principal = task.Elements(ns + "Principals").Single().Elements().Single();
            var trigger = task.Elements(ns + "Triggers").Single().Elements().Single();
            if (principal.Name != ns + "Principal" || trigger.Name != ns + "LogonTrigger") return default;
            var owner = principal.Elements(ns + "UserId").Single();
            var logon = trigger.Elements(ns + "UserId").SingleOrDefault();
            // A misplaced or foreign-namespace identity must not turn a
            // restricted trigger into one that appears to allow all users.
            if (owner.HasElements || logon?.HasElements == true ||
                task.Descendants().Any(e => e.Name.LocalName == "GroupId") ||
                task.Descendants().Count(e => e.Name.LocalName == "UserId") != (logon == null ? 1 : 2))
                return default;
            return new TaskIdentity(Resolve(owner.Value, displayedPrincipal),
                logon == null && string.IsNullOrWhiteSpace(displayedTrigger),
                logon == null ? null : Resolve(logon.Value, displayedTrigger));
        }
        catch (Exception ex) when (ex is XmlException or InvalidOperationException or
            ArgumentException or IdentityNotMappedException)
        {
            return default;
        }

        static string Resolve(string saved, string displayed)
        {
            if (string.IsNullOrWhiteSpace(saved) || string.IsNullOrWhiteSpace(displayed)) return null;
            string sid = ToSid(saved);
            // An explicit SID or qualified account from COM must agree with the XML.
            if ((displayed.StartsWith("S-1-", StringComparison.OrdinalIgnoreCase) ||
                 displayed.Contains('\\') || displayed.Contains('@')) &&
                !string.Equals(saved, displayed, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(sid, ToSid(displayed), StringComparison.OrdinalIgnoreCase))
                return null;
            return sid;
        }

        static string ToSid(string value)
        {
            if (value.StartsWith("S-1-", StringComparison.OrdinalIgnoreCase))
                return new SecurityIdentifier(value).Value;
            // Windows can serialize a user-specific trigger as DOMAIN\user.
            if (!value.Contains('\\') && !value.Contains('@')) return null;
            return ((SecurityIdentifier)new NTAccount(value).Translate(typeof(SecurityIdentifier))).Value;
        }
    }

    internal static bool ShouldRepairTask(bool exists, bool enabled,
        bool owned, bool matchesCurrentConfiguration, bool requested = true,
        bool setupDeferred = false) =>
        requested && !setupDeferred && exists && enabled && owned && !matchesCurrentConfiguration;

    internal static bool OwnsTask(string description, bool currentUser,
        bool expectedContract, bool recognizedLegacyExecutable) =>
        currentUser && expectedContract &&
        (string.Equals(description, ManagedTaskDescription, StringComparison.Ordinal) ||
         (string.IsNullOrWhiteSpace(description) && recognizedLegacyExecutable));

    internal static bool AuthorizesTaskHelper(bool elevated, string currentSid, string requestedSid) =>
        elevated && !string.IsNullOrWhiteSpace(currentSid) &&
        string.Equals(currentSid, requestedSid, StringComparison.OrdinalIgnoreCase);

    internal static StartupRegistrationState ResolveState(bool program, bool task,
        bool? userRequested, bool? setupRequested, string deferredReason) =>
        new(program, task, userRequested ?? setupRequested, deferredReason);

    internal static string ResolveDeferredReason(string reason, string infrastructureState) =>
        infrastructureState == "Ready" && reason is ("RepairRequired" or "AdministratorRequired")
            ? null : reason;

    internal static bool ResolveRequestedStartup(bool? recordedRequest,
        Func<StartupRegistrationState> readState)
    {
        if (recordedRequest.HasValue) return recordedRequest.Value;
        StartupRegistrationState state = readState();
        if (state.ReadError != null)
            throw new IOException(state.StatusText, new IOException(state.ReadError));
        return state.RunAtStartupRequested;
    }

    internal static StartupRegistrationState RecoverLegacySetupDeferral(
        StartupRegistrationState state, bool hasSetupRecord,
        bool exactOwnedDisabledTask, string infrastructureState)
    {
        if (state.Requested.HasValue || state.Enabled || state.ReadError != null ||
            hasSetupRecord || !exactOwnedDisabledTask ||
            !string.Equals(infrastructureState, "RebootPending", StringComparison.Ordinal))
            return state;

        // Older setup disabled its verified task without recording a separate
        // preference or scheduling a continuation. Preserve that intent, but
        // require explicit repair because no trusted resume snapshot exists.
        return state with { Requested = true, DeferredReason = "RepairRequired" };
    }

    internal static void RemoveShortcut(string path, Func<string, bool> isOwned)
    {
        if (!File.Exists(path)) return;
        if (!isOwned(path))
            throw new InvalidOperationException(
                "The startup shortcut belongs to another application and was not changed.");
        FileAttributes attributes = File.GetAttributes(path);
        if ((attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("The startup shortcut is a filesystem link and was not changed.");
        try
        {
            if ((attributes & FileAttributes.ReadOnly) != 0)
                File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
            File.Delete(path);
            if (File.Exists(path))
                throw new IOException("The startup shortcut remained after removal.");
        }
        catch
        {
            if (File.Exists(path))
            {
                try { File.SetAttributes(path, attributes); } catch { }
            }
            throw;
        }
    }
}

internal enum StartupRegistrationMode { Disabled, Program, Task }

internal readonly record struct StartupRegistrationState(bool Program, bool Task,
    bool? Requested = null, string DeferredReason = null, string ReadError = null,
    bool TaskConflict = false)
{
    internal bool Enabled => Program || Task;
    internal bool RunAtStartupRequested => Requested ?? Enabled;
    internal bool SetupDeferred => !string.IsNullOrWhiteSpace(DeferredReason);
    internal bool Pending => RunAtStartupRequested && !Enabled && SetupDeferred;
    internal bool AllowsTaskRepair => ReadError == null && RunAtStartupRequested && Enabled && !SetupDeferred;
    internal bool Matches(StartupRegistrationMode mode) => ReadError == null && (mode switch
    {
        StartupRegistrationMode.Disabled => !Enabled && !RunAtStartupRequested,
        StartupRegistrationMode.Program => RunAtStartupRequested &&
            (Program && !Task || Pending),
        StartupRegistrationMode.Task => RunAtStartupRequested &&
            (Task && !Program || Pending),
        _ => false,
    });

    internal string StatusText => ReadError != null
        ? "Automatic startup could not be checked. Restart DS4Windows to try again; details are in the Log tab. You can still open DS4Windows manually."
        : !RunAtStartupRequested && Enabled
        ? "Your choice to turn off automatic startup is saved, but Windows may still open DS4Windows when you sign in. Check the Log tab for details."
        : TaskConflict
        ? "Another or unrecognized RunDS4Windows task exists. DS4Windows leaves it alone. Review it in Windows Task Scheduler if you want to change whether it runs."
        : !RunAtStartupRequested || Enabled ? string.Empty
        : DeferredReason switch
        {
            "RestartRequired" => "Automatic startup is waiting for setup to finish. Save your work, restart Windows, and approve DS4Windows setup if prompted. You can still open DS4Windows manually.",
            "AdministratorRequired" => "Automatic startup could not be enabled because setup used a different administrator account. Ask your administrator to review startup access for this Windows account, or open DS4Windows manually.",
            _ => SetupDeferred
                ? "Automatic startup is saved but not active yet. Go to Settings > Components and select Install / Repair VIIPER to finish setup. You can still open DS4Windows manually."
                : "Automatic startup is saved but not active yet. Turn Run at Startup off and back on to register it. You can still open DS4Windows manually.",
        };
}

internal readonly record struct StartupRegistrationChangeResult(
    bool Success, StartupRegistrationState State, string Error);

internal static class StartupRegistrationChange
{
    internal static StartupRegistrationChangeResult Apply(
        StartupRegistrationMode requested, StartupRegistrationState previous,
        Func<StartupRegistrationState> read, Action<StartupRegistrationMode> change)
    {
        try
        {
            change(requested);
            StartupRegistrationState actual = read();
            return actual.Matches(requested)
                ? new(true, actual, null)
                : new(false, actual, "Windows did not confirm the requested startup setting.");
        }
        catch (Exception error)
        {
            // Never show a failed write as a saved preference. If inspection
            // also fails, retain the last verified state rather than guess.
            StartupRegistrationState actual = previous;
            try { actual = read(); }
            catch (Exception inspectionError)
            {
                actual = previous with { ReadError = inspectionError.Message };
            }
            return new(false, actual, error.Message);
        }
    }
}
