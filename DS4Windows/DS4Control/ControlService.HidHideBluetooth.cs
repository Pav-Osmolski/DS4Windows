using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DS4Windows.DS4Control;
using DS4WinWPF.DS4Control;

namespace DS4Windows;

public partial class ControlService
{
    private sealed class EarlyBluetoothSession(string path)
    {
        internal readonly string Path = path;
        internal HidHideBluetoothIdentity[] Known = [];
        internal int Pending, Working;
    }

    private EarlyBluetoothSession earlyBluetoothSession;

    internal bool WasEarlyHidHideProtected(DS4Device device) =>
        hidHideManagedDevices.WasEarlyProtected(device);

    internal bool CanRetainHidHideOnReconnect(DS4Device device) =>
        running && DS4Devices.isExclusiveMode && Global.hidHideInstalled &&
        Volatile.Read(ref hidHideCurrentProcessAccessVerified) != 0 && hidDeviceHidingEnabled &&
        device is { HidHideSetupFailed: false, IsRemoved: false, IsRemoving: false,
            CurrentExclusiveStatus: DS4Device.ExclusiveStatus.HidHideAffected } &&
        hidHideManagedDevices.CanRetain(device);

    private bool EarlyProtectionEnabled => !PortableLabContext.IsActive && Global.hidHideInstalled &&
        Global.getUseExclusiveMode() && Global.KeepControllersHiddenOnReconnect && hidHideManagedDevices.Retaining;

    private void StartEarlyBluetoothHiding()
    {
        if (!EarlyProtectionEnabled) return;
        try
        {
            var session = new EarlyBluetoothSession(Path.Combine(Global.appdatapath, HidHideBluetoothCache.FileName));
            try { session.Known = HidHideBluetoothCache.Read(session.Path); }
            catch (System.Text.Json.JsonException) { StartupDiag("Ignoring malformed Bluetooth identity cache."); }
            Volatile.Write(ref earlyBluetoothSession, session);
            ProtectKnownBluetoothControllers(session);
        }
        catch (Exception ex) { StartupDiag($"Early Bluetooth protection unavailable ({ex.GetType().Name})"); }
    }

    // Called only after verified normal containment. Unknown, unpaired and
    // rejected controllers can never become early claims just by arriving.
    private void RememberBluetoothController(DS4Device device, string id)
    {
        var session = Volatile.Read(ref earlyBluetoothSession);
        if (session == null || device.ConnectionType != ConnectionType.BT || !EarlyProtectionEnabled ||
            !device.isValidSerial() || !hidHideManagedDevices.CanRetain(device)) return;
        try
        {
            var known = session.Known;
            if (known.Any(x => string.Equals(id, x.HidId, StringComparison.OrdinalIgnoreCase))) return;
            var identity = HidHideBluetoothIdentity.Resolve(id);
            if (identity == null || !identity.TryKey(out var address, out var family) ||
                ControlServiceDeviceOptions.GetSupportFamily(device.DeviceType) != family ||
                !Global.DeviceOptions.IsSupportEnabled(family) ||
                !string.Equals(address, device.MacAddress.Replace(":", ""), StringComparison.OrdinalIgnoreCase) ||
                !PairedBluetoothControllers.Read().Contains(address)) return;
            HidHideBluetoothCache.Remember(session.Path, known, identity);
            Volatile.Write(ref session.Known, HidHideBluetoothCache.Read(session.Path));
        }
        catch (Exception ex) { StartupDiag($"Bluetooth identity could not be remembered ({ex.GetType().Name})"); }
    }

    // Windows can announce several nodes for one controller. Do no I/O on
    // the window thread and do not shorten the regular device settling delay.
    internal void QueueEarlyBluetoothHiding()
    {
        var session = Volatile.Read(ref earlyBluetoothSession);
        if (session == null || Volatile.Read(ref session.Known).Length == 0) return;
        Interlocked.Exchange(ref session.Pending, 1);
        if (Interlocked.CompareExchange(ref session.Working, 1, 0) != 0) return;
        _ = Task.Run(() =>
        {
            try
            {
                while (Interlocked.Exchange(ref session.Pending, 0) != 0 &&
                       ReferenceEquals(Volatile.Read(ref earlyBluetoothSession), session))
                    ProtectKnownBluetoothControllers(session);
            }
            catch (Exception ex) { StartupDiag($"Early Bluetooth arrival unavailable ({ex.GetType().Name})"); }
            finally
            {
                Volatile.Write(ref session.Working, 0);
                if (Volatile.Read(ref session.Pending) != 0 && ReferenceEquals(Volatile.Read(ref earlyBluetoothSession), session))
                    QueueEarlyBluetoothHiding();
            }
        });
    }

    private void ProtectKnownBluetoothControllers(EarlyBluetoothSession session)
    {
        if (!EarlyProtectionEnabled) return;
        var nodes = ConfigurationManagerHidHideDeviceNodeTree.Instance;
        var candidates = Volatile.Read(ref session.Known).Where(x =>
            x.NeedsCheck(hidHideManagedDevices.NeedsEarlyProtection, nodes.GetChildren)).ToArray();
        if (candidates.Length == 0) return;
        var paired = PairedBluetoothControllers.Read();
        if (paired.Count == 0) return;
        foreach (var saved in candidates)
        {
            var current = saved.Validate(paired, Global.DeviceOptions.IsSupportEnabled,
                HidHideBluetoothIdentity.Resolve, nodes.GetChildren);
            if (current == null) continue;
            lock (hidHideDriverMutationLock)
            {
                if (!ReferenceEquals(Volatile.Read(ref earlyBluetoothSession), session) || !EarlyProtectionEnabled ||
                    !hidHideManagedDevices.NeedsEarlyProtection(current.HidId) ||
                    !current.Matches(HidHideBluetoothIdentity.Resolve(current.HidId))) continue;
                // Check the actual driver policy again. Last service generation's
                // whitelist observation cannot authorize a new early claim.
                Volatile.Write(ref hidHideCurrentProcessAccessVerified, 0);
                CheckHidHidePresence();
                if (Volatile.Read(ref hidHideCurrentProcessAccessVerified) == 0) return;
                TryProtectBluetoothController(current);
            }
        }
    }

    private void TryProtectBluetoothController(HidHideBluetoothIdentity current)
    {
        using var ownership = HidHideOwnership.Open();
        using var device = new HidHideAPIDevice(exclusive: true);
        if (!device.IsOpen() || !device.TryGetBlacklist(out var blacklist) ||
            !device.TryGetActiveState(out bool active)) return;

        string[] ids = [current.HidId, current.ParentId];
        var additions = ids.Except(blacklist, StringComparer.OrdinalIgnoreCase)
            .Except(hidHideManagedDevices.SessionOwnedIds, StringComparer.OrdinalIgnoreCase).ToArray();
        // Enabling an inactive driver would also activate every manual entry.
        // In that case wait for the normal connected-controller policy.
        if (!active && (blacklist.Count != 0 || additions.Length == 0)) return;
        lock (hidHideSessionLock)
            hidHideActiveStateBeforeManagedSession ??= active;
        if (!active && !device.SetActiveState(true)) return;
        bool installed = false;
        try
        {
            if (!TryInstallHidHideRules(device, ownership, null,
                    blacklist, ids, additions, out var sessions, out var persistent)) return;
            hidHideManagedDevices.TrackEarlyProtection(sessions, persistent);
            installed = true;
            if (sessions.Count + persistent.Count > 0)
                LogDebug($"Early HidHide protection for a paired Bluetooth controller ({sessions.Count} session, {persistent.Count} leased).");
        }
        finally
        {
            if (!installed && !active && !hidHideManagedDevices.HasOwnedIds && !ownership.HasOtherLiveOwners)
                device.SetActiveState(false);
        }
    }

    // Both early and ordinary claims share the same serialized, journalled
    // mutation. Pre-existing entries owned by the user are never adopted.
    private bool TryInstallHidHideRules(HidHideAPIDevice device, HidHideOwnershipStore.Transaction ownership,
        string label, List<string> blacklist, IReadOnlyList<string> ids, IReadOnlyList<string> uncovered,
        out IReadOnlyList<string> sessions, out IReadOnlyList<string> persistent)
    {
        sessions = Array.Empty<string>();
        persistent = ownership.Claim(ids.Where(id => blacklist.Contains(id, StringComparer.OrdinalIgnoreCase)), blacklist);
        if (uncovered.Count == 0) return true;
        var additions = uncovered.ToList();
        if (device.AddSessionBlacklist(additions))
        {
            sessions = additions;
            if (label != null)
                LogDebug($"HidHide session hiding enabled for {label} ({string.Join(", ", additions)})", false);
            return true;
        }

        var claimed = ownership.Claim(additions, blacklist);
        persistent = persistent.Concat(claimed).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var next = blacklist.Concat(additions).ToList();
        if (!device.SetBlacklist(next))
        {
            if (device.TryGetBlacklist(out var unchanged) && blacklist.SequenceEqual(unchanged, StringComparer.Ordinal))
            {
                ownership.Release(claimed);
                ownership.ConfirmAbsent(unchanged);
            }
            StartupDiag("HidHide controller rules could not be installed.");
            return false;
        }
        try
        {
            if (!device.TryGetBlacklist(out var actual) || !next.SequenceEqual(actual, StringComparer.Ordinal))
                throw new IOException("HidHide could not verify the controller rules.");
            ownership.ConfirmAdded(claimed);
        }
        catch
        {
            // The successful write above added exactly these entries. Roll
            // back while we still hold the exclusive driver handle.
            if (TrySetHidHideBlacklist(device, blacklist))
            {
                ownership.Release(claimed);
                ownership.ConfirmAbsent(blacklist);
            }
            else ownership.ConfirmAdded(claimed);
            throw;
        }
        if (label != null)
            LogDebug($"HidHide persistent hiding enabled for {label} ({string.Join(", ", additions)})", false);
        return true;
    }
}
