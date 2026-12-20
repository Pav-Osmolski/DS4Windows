using System.IO;
using System.Xml.Linq;
using DS4Windows;
using DS4Windows.DS4Control;
using DS4WinWPF.DS4Forms;

namespace DS4WindowsTests;

[TestClass, DoNotParallelize]
public class ProfileComparisonTests
{
    private readonly ComparisonSource factory = new("Factory defaults", null);
    private string directory;
    private XElement defaults;

    [TestInitialize]
    public void SetUp()
    {
        directory = Directory.CreateTempSubdirectory().FullName;
        defaults = XElement.Parse(BackingStore.CreateComparisonStore().SerializeProfile(0));
    }

    [TestCleanup]
    public void CleanUp() => Directory.Delete(directory, true);

    private ComparisonSource Save(string name, XElement profile)
    {
        string path = Path.Combine(directory, name + ".xml");
        profile.Save(path);
        return new(name, path);
    }

    private ProfileDifference[] Changes(ComparisonSource first, ComparisonSource second) =>
        ProfileComparison.Read(first, []).Compare(ProfileComparison.Read(second, []))
            .Where(d => d.Changed).ToArray();

    [TestMethod]
    public void FactoryUsesFreshSettingsAndComparisonDoesNotWriteToDisk()
    {
        var original = Save("Fresh", defaults);
        var before = File.ReadAllBytes(original.File);
        var changes = Changes(factory, original);
        Assert.AreEqual(0, changes.Length, string.Join(", ", changes.Select(x => x.Key)));
        defaults.SetElementValue("LSDeadZone", 56);
        var edited = Save("Default", defaults);
        var change = Changes(factory, edited).Single();
        Assert.AreEqual("LSDeadZone", change.Key);
        Assert.AreEqual("56", change.Right);
        Assert.AreEqual("56", Changes(edited, factory).Single().Left);
        CollectionAssert.AreEqual(before, File.ReadAllBytes(original.File));
    }

    [TestMethod]
    public void ScanGroupsBySettingsIgnoringIconMetadataFieldOrderAndEquivalentNumbers()
    {
        var a = Save("A", defaults);
        defaults.Add(new XElement("ProfileAppearance", new XAttribute("Fill", "#123456")));
        defaults.SetAttributeValue("app_version", "5.0.1");
        var zone = defaults.Element("LSDeadZone");
        zone.Value = "00" + zone.Value;
        zone.Remove();
        defaults.AddFirst(zone);
        var b = Save("B", defaults);
        defaults.SetElementValue("GyroSensitivity", 161);
        var c = Save("C", defaults);
        var d = Save("D", defaults);
        var scan = ProfileComparison.Scan([factory, a, b, c, d], [], default);
        Assert.AreEqual(0, scan.Skipped.Count);
        Assert.AreEqual(2, scan.Duplicates.Length);
        CollectionAssert.AreEquivalent(new[] { a, b }, scan.Duplicates[0]);
        CollectionAssert.AreEquivalent(new[] { c, d }, scan.Duplicates[1]);
    }

    [TestMethod]
    public void MalformedMissingAndUnknownProfilesCannotBeCalledDuplicates()
    {
        var missing = new ComparisonSource("Missing", Path.Combine(directory, "missing.xml"));
        var invalid = Save("Wrong", new XElement("Wrong"));
        var valid = Save("Valid", defaults);
        var broken = new XElement(defaults);
        broken.Element("Control")?.Remove();
        broken.Add(XElement.Parse("<Control><Key><Cross>oops</Cross></Key></Control>"));
        var mapping = Save("Broken binding", broken);
        defaults.Add(new XElement("FutureSetting", "custom"));
        var newer = Save("Future", defaults);
        var scan = ProfileComparison.Scan([invalid, valid, newer, missing, mapping], [], default);
        Assert.AreEqual(0, scan.Duplicates.Length);
        CollectionAssert.AreEquivalent(new[] { "Missing", "Wrong", "Future", "Broken binding" }, scan.Skipped.ToArray());
        Assert.IsTrue(scan.Loaded.ContainsKey(valid));
    }

    [TestMethod]
    public void BindingsKeepMacroSequenceShiftTriggerAndSpecialActionIdentity()
    {
        defaults.SetElementValue("Control", null);
        defaults.SetElementValue("ShiftControl", null);
        defaults.Add(XElement.Parse("<Control><Macro><Cross>65/66/66/65</Cross></Macro></Control>"));
        defaults.Add(XElement.Parse("<ShiftControl><Key><Circle Trigger='2'>67</Circle></Key></ShiftControl>"));
        defaults.Element("ProfileActionNames")?.Remove();
        defaults.SetElementValue("ProfileActions", "First/Second");
        var first = Save("First", defaults);
        defaults.Descendants("Cross").Single().Value = "66/65/65/66";
        defaults.Descendants("Circle").Single().SetAttributeValue("Trigger", 3);
        defaults.SetElementValue("ProfileActions", "First/Third");
        var second = Save("Second", defaults);
        var changes = Changes(first, second);
        CollectionAssert.AreEquivalent(new[] { "Control/Macro/Cross", "ShiftControl/Key/Circle/@Trigger",
            "ProfileActionNames/Action [2]" }, changes.Select(c => c.Key).ToArray());
        var rows = changes.Select(ProfileComparisonRow.Create).ToArray();
        var report = ProfileComparisonRow.Report(first.Name, second.Name,
            rows.Append(ProfileComparisonRow.Create(new("Unchanged", "1", "1"))));
        StringAssert.Contains(report, "First  →  Second");
        StringAssert.Contains(report, "Second  →  Third");
        StringAssert.Contains(report, "65/66/66/65");
        Assert.IsFalse(report.Contains("Unchanged"));
        Assert.AreEqual(1, rows.Count(row => row.Matches("cRoSs")));
    }

    [TestMethod]
    public void OmittedSmoothingUses120AndExplicitSmoothingRemainsDistinct()
    {
        defaults.Element("Ds3MotionSmoothingMs")?.Remove();
        var legacy = Save("Legacy", defaults);
        defaults.SetElementValue("Ds3MotionSmoothingMs", 120);
        var current = Save("Current", defaults);
        defaults.SetElementValue("Ds3MotionSmoothingMs", 60);
        var custom = Save("Custom", defaults);
        Assert.AreEqual(0, Changes(legacy, current).Length);
        var row = ProfileComparisonRow.Create(Changes(legacy, custom).Single());
        Assert.AreEqual("120 ms", row.Left);
        Assert.AreEqual("60 ms", row.Right);
    }

    [TestMethod]
    public void LegacyActionWithSlashUsesInstalledNamesAndPreservesDistinctActions()
    {
        defaults.Element("ProfileActionNames")?.Remove();
        defaults.SetElementValue("ProfileActions", "Audio/Mute");
        var legacy = Save("Legacy", defaults);
        defaults.Add(XElement.Parse("<ProfileActionNames><Action>Audio/Mute</Action></ProfileActionNames>"));
        var current = Save("Current", defaults);
        var scan = ProfileComparison.Scan([legacy, current], ["Audio/Mute"], default);
        Assert.AreEqual(1, scan.Duplicates.Length);
        Assert.AreEqual(0, ProfileComparison.Scan([legacy, current], ["Audio", "Mute"], default).Duplicates.Length);
    }

    [TestMethod]
    public void CustomCurveLightbarAndMuteSwitchTargetStayDistinct()
    {
        defaults.SetElementValue("LSOutputCurveMode", "custom");
        defaults.SetElementValue("LSOutputCurveCustom", "0.2, 0.3, 0.7, 0.9");
        defaults.SetElementValue("DualSenseMuteButtonSwitchesProfiles", true);
        defaults.SetElementValue("DualSenseMuteOnProfileName", "Muted");
        var a = Save("A", defaults);
        defaults.SetElementValue("Color", "85,20,190");
        defaults.SetElementValue("LSOutputCurveCustom", "0.1, 0.2, 0.5, 0.6");
        defaults.SetElementValue("DualSenseMuteOnProfileName", "Quiet");
        var b = Save("B", defaults);
        CollectionAssert.AreEquivalent(new[] { "Color", "LSOutputCurveCustom", "DualSenseMuteOnProfileName" },
            Changes(a, b).Select(d => d.Key).ToArray());
        Assert.IsTrue(ProfileComparison.Read(a, []).ReferencedProfiles.Contains("Muted"));
    }

    [TestMethod]
    public void KeyBindingsHaveReadableNamesAndCanBeFoundByDisplayValue()
    {
        var row = ProfileComparisonRow.Create(new("Control/Key/Cross", "65", null));
        Assert.AreEqual("A (65)", row.Left);
        Assert.IsTrue(row.Matches("A (65)"));
        Assert.IsTrue(row.Changed);
    }

    [TestMethod]
    public void CancelledScanDoesNotPublishPartialResults()
    {
        Assert.ThrowsExactly<OperationCanceledException>(() =>
            ProfileComparison.Scan([factory], [], new CancellationToken(true)));
    }
}
