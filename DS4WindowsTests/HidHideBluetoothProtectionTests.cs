using DS4Windows;

namespace DS4WindowsTests;

[TestClass]
public sealed class HidHideBluetoothProtectionTests
{
    private const string Address = "123456789ABC";
    private const string Product = @"{00001124-0000-1000-8000-00805F9B34FB}_VID&0002054C_PID&";
    private static readonly Guid Container = new("11111111-aaaa-bbbb-cccc-000000000001");
    private static readonly HidHideBluetoothIdentity Pad = Make("0CE6");
    private static readonly HashSet<string> Paired = [Address];

    private static HidHideBluetoothIdentity Make(string pid) => new(
        @"HID\" + Product + pid + @"\A&ABCDEF&0&0000",
        @"BTHENUM\" + Product + pid + @"\9&12345&0&" + Address + "_C00000000", Container);

    private sealed class Nodes(HidHideBluetoothIdentity pair) : IHidHideDeviceNodeTree
    {
        public Dictionary<string, HidHideDeviceNode> Data { get; } = new()
        {
            [pair.HidId] = new(pair.ContainerId, HidHideDeviceIdentity.HidClassGuid, pair.ParentId),
            [pair.ParentId] = new(pair.ContainerId, HidHideDeviceIdentity.HidClassGuid, null)
        };
        public IReadOnlyList<string> Children { get; set; } = [];
        public bool TryGetNode(string instanceId, out HidHideDeviceNode node) =>
            Data.TryGetValue(instanceId, out node);
        public IReadOnlyList<string> GetChildren(string instanceId) => Children;
    }

    [TestMethod]
    [DataRow("0ce6", true)]
    [DataRow("0DF2", true)]
    [DataRow("05C4", false)]
    [DataRow("09Cc", false)]
    public void PairedGamepadWorksWithOrWithoutLiveChildEnumeration(string pid, bool dualSense)
    {
        var known = Make(pid);
        var tree = new Nodes(known);
        var family = dualSense ? ControllerSupportFamily.DualSense : ControllerSupportFamily.DualShock4;
        HidHideBluetoothIdentity Resolve(string id) => HidHideBluetoothIdentity.Resolve(id, tree, _ => true);
        Assert.AreEqual(known, known.Validate(Paired, f => f == family, Resolve, tree.GetChildren));
        tree.Children = [known.HidId];
        Assert.AreEqual(known, known.Validate(Paired, f => f == family, Resolve, tree.GetChildren));
        Assert.IsNull(known.Validate(Paired, f => f != family, Resolve, tree.GetChildren));
    }

    [TestMethod]
    public void UnknownProductsVirtualIdsUnpairedAndInvalidContainersDoNotTriggerPnpOrDriverAccess()
    {
        foreach (var invalid in new[]
        {
            Make("1234"), Pad with { HidId = @"HID\VID_054C&PID_0CE6\1" },
            Pad with { ParentId = Pad.ParentId.Replace("BTHENUM", "USB") },
            Pad with { ParentId = Pad.ParentId.Replace(Address, "000000000000") },
            Pad with { HidId = Make("0DF2").HidId }, Pad with { ContainerId = Guid.Empty },
            Pad with { ContainerId = HidHideDeviceIdentity.SystemContainerId }, Pad with { ParentId = null },
            Pad with { HidId = Pad.HidId + "*" }, Pad with { HidId = null }
        })
        {
            Assert.IsFalse(invalid.TryKey(out _, out _));
        }
        Assert.IsNull(Pad.Validate(new HashSet<string>(), _ => true,
            _ => throw new InvalidOperationException(), _ => throw new InvalidOperationException()));
    }

    [TestMethod]
    public void StaleMixedAndNonGamepadNodesAreRejected()
    {
        var nodes = new Nodes(Pad);
        HidHideBluetoothIdentity Resolve(string id) => HidHideBluetoothIdentity.Resolve(id, nodes, _ => true);
        Assert.IsNull(HidHideBluetoothIdentity.Resolve(Pad.HidId, nodes, _ => false));
        nodes.Children = [Pad.HidId, @"HID\KEYBOARD"];
        Assert.IsNull(Resolve(Pad.HidId));
        nodes.Children = [];
        var parent = nodes.Data[Pad.ParentId];
        nodes.Data[Pad.ParentId] = parent with { ClassGuid = Guid.Empty };
        Assert.IsNull(Resolve(Pad.HidId));
        nodes.Data[Pad.ParentId] = parent with { ContainerId = Guid.NewGuid() };
        Assert.IsNull(Resolve(Pad.HidId));
        nodes.Data.Remove(Pad.ParentId);
        Assert.IsNull(Resolve(Pad.HidId));
    }

    [TestMethod]
    public void ReindexedGamepadMustStillBeTheSoleChildOfTheSamePairedServiceAndContainer()
    {
        var next = Pad with { HidId = Pad.HidId + "A" };
        var nodes = new Nodes(next) { Children = [next.HidId] };
        HidHideManagedDeviceRegistry<object> registry = new();
        registry.OpenLifecycle(true);
        registry.TrackEarlyProtection([], [Pad.HidId, Pad.ParentId]);
        Assert.IsFalse(Pad.NeedsCheck(registry.NeedsEarlyProtection, _ => [Pad.HidId]));
        Assert.IsTrue(Pad.NeedsCheck(registry.NeedsEarlyProtection, nodes.GetChildren));
        HidHideBluetoothIdentity Resolve(string id) => HidHideBluetoothIdentity.Resolve(id, nodes, _ => true);
        Assert.AreEqual(next, Pad.Validate(Paired, _ => true, Resolve, nodes.GetChildren));
        var stale = Pad with { ContainerId = Guid.NewGuid() };
        Assert.IsNull(stale.Validate(Paired, _ => true, Resolve, nodes.GetChildren));
        var wrongParent = Pad with { ParentId = Pad.ParentId.Replace("12345&", "AA&") };
        Assert.IsNull(wrongParent.Validate(Paired, _ => true, Resolve, nodes.GetChildren));
        nodes.Children = [next.HidId, Pad.HidId];
        Assert.IsNull(Pad.Validate(Paired, _ => true, Resolve, nodes.GetChildren));
    }

    [TestMethod]
    public void StopReleasesPrearmedIdsEvenWhenThePadNeverConnected()
    {
        HidHideManagedDeviceRegistry<object> registry = new();
        Assert.IsFalse(registry.NeedsEarlyProtection(Pad.HidId));
        registry.OpenLifecycle(true);
        Assert.IsTrue(registry.NeedsEarlyProtection(Pad.HidId));
        registry.TrackEarlyProtection([Pad.HidId], [Pad.ParentId]);
        Assert.IsFalse(registry.NeedsEarlyProtection(Pad.HidId));
        Assert.IsFalse(registry.HasConnections);
        Assert.AreEqual(0, registry.RevalidatePersistentRelease([Pad.ParentId]).Count);
        var stop = registry.BeginServiceRelease();
        CollectionAssert.AreEqual(new[] { Pad.HidId }, stop.SessionIds.ToArray());
        CollectionAssert.AreEqual(new[] { Pad.ParentId }, stop.PersistentIds.ToArray());
        registry.CompleteSessionRelease(stop.SessionIds, true);
        registry.CompletePersistentRelease(stop.PersistentIds);
        Assert.IsFalse(registry.HasOwnedIds);
        Assert.IsFalse(registry.NeedsEarlyProtection(Pad.HidId));
    }

    [TestMethod]
    public void EarlyStatusRequiresCompletedLiveBindingAndRetainRequiresEveryIdOwned()
    {
        HidHideManagedDeviceRegistry<object> registry = new();
        registry.OpenLifecycle(true);
        object device = new();
        registry.TrackEarlyProtection([Pad.HidId], [Pad.ParentId]);
        var claim = registry.BeginConnection(device, [Pad.HidId, Pad.ParentId]);
        Assert.IsFalse(registry.WasEarlyProtected(device));
        Assert.IsFalse(registry.CanRetain(device));
        registry.CompleteConnection(claim, [], []);
        Assert.IsTrue(registry.WasEarlyProtected(device));
        Assert.IsTrue(registry.CanRetain(device));
        registry.Disconnect(device);
        Assert.IsFalse(registry.CanRetain(device));
        Assert.IsFalse(registry.WasEarlyProtected(device));
        var next = registry.BeginConnection(device, [Pad.HidId, Pad.ParentId, @"HID\MANUAL"]);
        registry.CompleteConnection(next, [], []);
        Assert.IsFalse(registry.CanRetain(device));
        Assert.IsFalse(registry.WasEarlyProtected(device));
        registry.CloseLifecycle();
        Assert.IsFalse(registry.NeedsEarlyProtection("Other"));
        CollectionAssert.AreEquivalent(new[] { Pad.ParentId }, registry.BeginServiceRelease().PersistentIds.ToArray());
    }

    [TestMethod]
    public void FirstArrivalIsLateButARetainedReconnectIsEarly()
    {
        HidHideManagedDeviceRegistry<object> registry = new();
        registry.OpenLifecycle(true);
        object source = new();
        registry.CompleteConnection(registry.BeginConnection(source, [Pad.HidId]), [], [Pad.HidId]);
        Assert.IsFalse(registry.WasEarlyProtected(source));
        Assert.IsTrue(registry.CanRetain(source));
        registry.Disconnect(source);
        registry.CompleteConnection(registry.BeginConnection(source, [Pad.HidId]), [], []);
        Assert.IsTrue(registry.WasEarlyProtected(source));
        registry.CloseLifecycle();
        Assert.IsFalse(registry.WasEarlyProtected(source));
        Assert.IsFalse(registry.CanRetain(source));
    }

    [TestMethod]
    public void PrivateCacheReplacesReindexedEntryAndRejectsOversizedData()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        try
        {
            HidHideBluetoothCache.Remember(path, [], Pad);
            var next = Pad with { HidId = Pad.HidId + "A" };
            HidHideBluetoothCache.Remember(path, HidHideBluetoothCache.Read(path), next);
            CollectionAssert.AreEqual(new[] { next }, HidHideBluetoothCache.Read(path));
            File.WriteAllText(path, new string(' ', 32769));
            Assert.AreEqual(0, HidHideBluetoothCache.Read(path).Length);
        }
        finally { File.Delete(path); }
    }
}
