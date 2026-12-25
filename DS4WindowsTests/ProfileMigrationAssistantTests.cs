using System.Text;
using System.Xml.Linq;
using DS4Windows;
using DS4Windows.DS4Control;
using DS4WinWPF;

namespace DS4WindowsTests;

[TestClass, DoNotParallelize]
public class ProfileMigrationAssistantTests
{
    private string temp, source, home;
    private const string Legacy = "<DS4Windows app_version='3.3.3.0' config_version='5'><OutputContDevice>X360</OutputContDevice><ProfileActions>Play/Absent</ProfileActions></DS4Windows>";
    private const string Incoming = "<Actions><Action Name='Play'><Trigger>Cross</Trigger><Type>Macro</Type><Details>65/65</Details></Action></Actions>";

    [TestInitialize]
    public void Initialize()
    {
        temp = Directory.CreateTempSubdirectory().FullName;
        source = Path.Combine(temp, "old");
        home = Path.Combine(temp, "current");
        Directory.CreateDirectory(Path.Combine(home, "Profiles"));
        Directory.CreateDirectory(Path.Combine(source, "Profiles"));
    }

    [TestCleanup]
    public void Cleanup() => Directory.Delete(temp, true);

    private ProfileMigrationPlan Plan(MigrationParts parts = MigrationParts.Recommended)
    {
        var actions = Path.Combine(home, "Actions.xml");
        using var stream = File.Exists(actions) ? File.OpenRead(actions) : null;
        return ProfileMigrationPlan.Build(source, home, parts, stream == null ? new() : SpecialActionImport.Read(stream), Array.Empty<string>());
    }

    [TestMethod]
    public void PreviewRemapsIncomingActionsLinksAndRulesOnly()
    {
        var file = Path.Combine(source, "Profiles", "Game.xml");
        File.WriteAllText(file, Legacy, Encoding.UTF8);
        var bytes = File.ReadAllBytes(file);
        var current = Path.Combine(home, "Profiles", "Game.xml");
        File.WriteAllText(current, "<DS4Windows/>");
        var existing = "<Actions><Action Name='Play'><Trigger>PS</Trigger><Type>Key</Type><Details>179</Details></Action></Actions>";
        File.WriteAllText(Path.Combine(home, "Actions.xml"), existing);
        File.WriteAllText(Path.Combine(source, "Actions.xml"), Incoming);
        File.WriteAllText(Path.Combine(source, "LinkedProfiles.xml"), "<LinkedControllers><MAC112233445566>Game</MAC112233445566></LinkedControllers>");
        File.WriteAllText(Path.Combine(source, "Auto Profiles.xml"), "<Programs><Program path='game'><Controller1>Game</Controller1><Controller2>(none)</Controller2></Program><Program path='bad'><Controller1>Missing</Controller1></Program></Programs>");
        var plan = Plan();
        Assert.AreEqual(4, plan.Count, string.Join("\n", plan.Preview));
        Assert.IsTrue(plan.HasPrograms);
        Assert.IsTrue(plan.Preview.Any(s => s.Contains("Absent")));
        Assert.IsFalse(Directory.Exists(Path.Combine(home, "Backups")));
        Assert.AreEqual(1, Directory.GetFiles(Path.Combine(home, "Profiles")).Length);
        plan.Commit();
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(file));
        Assert.AreEqual("<DS4Windows/>", File.ReadAllText(current));
        Assert.AreEqual(existing, File.ReadAllText(Path.Combine(plan.BackupFolder, "Actions.xml")));
        const string copy = "Game (imported 1)";
        var xml = XElement.Load(Path.Combine(home, "Profiles", copy + ".xml"));
        Assert.AreEqual("Play (imported 1)/Absent", xml.Element("ProfileActions").Value);
        Assert.AreEqual("Play (imported 1)", xml.Element("ProfileActionNames").Element("Action").Value);
        Assert.AreEqual(copy, XElement.Load(Path.Combine(home, "LinkedProfiles.xml")).Element("MAC112233445566").Value);
        Assert.AreEqual(copy, XElement.Load(Path.Combine(home, "Auto Profiles.xml")).Elements().Single().Element("Controller1").Value);
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(Directory.GetFiles(Path.Combine(home, "Backups"), "Game.xml", SearchOption.AllDirectories).Single()));
        Assert.AreEqual(0, Plan().Count, "A repeated import must not create duplicates.");
    }

    [TestMethod]
    public void SameXmlWithConflictingActionCreatesCopyAndPreservesLocalBinding()
    {
        File.WriteAllText(Path.Combine(home, "Profiles", "Game.xml"), Legacy);
        File.WriteAllText(Path.Combine(source, "Profiles", "Game.xml"), Legacy);
        File.WriteAllText(Path.Combine(source, "Actions.xml"), Incoming);
        File.WriteAllText(Path.Combine(home, "Actions.xml"), Incoming.Replace("65/65", "66/66"));
        Plan().Commit();
        Assert.AreEqual(Legacy, File.ReadAllText(Path.Combine(home, "Profiles", "Game.xml")));
        StringAssert.Contains(File.ReadAllText(Path.Combine(home, "Profiles", "Game (imported 1).xml")), "Play (imported 1)");
        Assert.AreEqual(0, Plan().Count);
    }

    [TestMethod]
    public void ActionThatSwitchesProfilesUsesRenamedTarget()
    {
        File.WriteAllText(Path.Combine(home, "Profiles", "Game.xml"), "<DS4Windows/>");
        File.WriteAllText(Path.Combine(source, "Profiles", "Game.xml"), Legacy);
        File.WriteAllText(Path.Combine(source, "Actions.xml"), Incoming.Replace("Macro", "Profile").Replace("65/65", "Game"));
        Plan().Commit();
        var action = XElement.Load(Path.Combine(home, "Actions.xml")).Element("Action");
        Assert.AreEqual("Game (imported 1)", action.Element("Details").Value);
        Assert.AreEqual(0, Plan().Count);
    }

    [TestMethod]
    public void DevicesAndSafePreferencesOnlyByOptIn()
    {
        File.WriteAllText(Path.Combine(source, "ControllerConfigs.xml"), "<Controllers><Controller Mac='01:23:45:67:89:AB'/></Controllers>");
        File.WriteAllText(Path.Combine(source, "Profiles.xml"), "<Profile><startMinimized>True</startMinimized><UDPServerEnabled>True</UDPServerEnabled><CustomExeName>Example</CustomExeName></Profile>");
        File.WriteAllText(Path.Combine(home, "Profiles.xml"), "<Profile><Theme>Dark</Theme></Profile>");
        Assert.AreEqual(0, Plan().Count);
        Plan(MigrationParts.Preferences | MigrationParts.Devices).Commit();
        var settings = XElement.Load(Path.Combine(home, "Profiles.xml"));
        Assert.AreEqual("True", settings.Element("startMinimized").Value);
        Assert.AreEqual("Dark", settings.Element("Theme").Value);
        Assert.AreEqual(2, settings.Elements().Count());
        Assert.AreEqual("01:23:45:67:89:AB", XElement.Load(Path.Combine(home, "ControllerConfigs.xml")).Element("Controller").Attribute("Mac").Value);
        Assert.AreEqual(0, Plan(MigrationParts.Devices | MigrationParts.Preferences).Count);
    }

    [TestMethod]
    public void RejectsFutureMalformedAndUntrustedXmlWithoutActivatingPrograms()
    {
        var folder = Path.Combine(source, "Profiles");
        File.WriteAllText(Path.Combine(folder, "Wrong.xml"), "<Profile/>");
        File.WriteAllText(Path.Combine(folder, "Invalid.xml"), "<DS4Windows");
        File.WriteAllText(Path.Combine(folder, "Future.xml"), Legacy.Replace("'5'", "'99'"));
        File.WriteAllText(Path.Combine(folder, "DTD.xml"), "<!DOCTYPE DS4Windows [<!ENTITY name 'oops'>]>" + Legacy);
        File.WriteAllText(Path.Combine(folder, "Okay.XML"), Legacy.Replace("</DS4Windows>", @"<LaunchProgram>Z:\not-present.exe</LaunchProgram></DS4Windows>"));
        var plan = Plan();
        Assert.AreEqual(1, plan.Count, string.Join("\n", plan.Preview));
        Assert.IsTrue(plan.HasPrograms);
        Assert.IsTrue(plan.Preview.Any(s => s.Contains("not-present.exe")));
        plan.Commit();
        Assert.IsTrue(File.Exists(Path.Combine(home, "Profiles", "Okay.xml")));
        Assert.ThrowsExactly<InvalidDataException>(() => ProfileMigrationPlan.Build(home, home, MigrationParts.Profiles, [], []));
    }

    [TestMethod]
    public void StalePreviewLeavesAllDestinationsAlone()
    {
        File.WriteAllText(Path.Combine(source, "Profiles", "Game.xml"), Legacy);
        File.WriteAllText(Path.Combine(source, "Actions.xml"), Incoming);
        var plan = Plan();
        var destination = Path.Combine(home, "Profiles", "Game.xml");
        File.WriteAllText(destination, "new");
        Assert.ThrowsExactly<IOException>(plan.Commit);
        Assert.AreEqual("new", File.ReadAllText(destination));
        Assert.IsFalse(File.Exists(Path.Combine(home, "Actions.xml")));
    }

    [TestMethod]
    public void LockedLastDestinationRollsBackPriorUpdates()
    {
        File.WriteAllText(Path.Combine(source, "Profiles", "Game.xml"), Legacy);
        File.WriteAllText(Path.Combine(source, "Actions.xml"), Incoming);
        File.WriteAllText(Path.Combine(source, "Profiles.xml"), "<Profile><startMinimized>True</startMinimized></Profile>");
        string path = Path.Combine(home, "Profiles.xml");
        File.WriteAllText(path, "<Profile/>");
        var plan = Plan(MigrationParts.Recommended | MigrationParts.Preferences);
        using var locked = File.OpenRead(path);
        Assert.Throws<IOException>(plan.Commit);
        Assert.IsFalse(File.Exists(Path.Combine(home, "Profiles", "Game.xml")));
        Assert.IsFalse(File.Exists(Path.Combine(home, "Actions.xml")));
        Assert.AreEqual("<Profile/>", File.ReadAllText(path));
        Assert.AreEqual(0, Directory.GetFiles(home, "*.tmp", SearchOption.AllDirectories).Length);
    }

    [TestMethod]
    public void DirectCopiesDetectedWithoutReplacingUnchangedEntities()
    {
        string saved = Global.appdatapath;
        try
        {
            Global.appdatapath = home;
            var list = new ProfileList();
            var file = Path.Combine(home, "Profiles", "Game.XML");
            File.WriteAllText(file, Legacy);
            list.Reconcile([file]);
            var item = list.ProfileListCol.Single();
            Assert.IsTrue(item.IsLegacy);
            CollectionAssert.AreEqual(new[] { "Play", "Absent" }, item.AssignedActions);
            File.WriteAllText(file, Legacy.Replace("3.3.3.0", "5.0.111.0").Replace("<ProfileActions>", "<ProfileActionNames/><ProfileActions>"));
            list.Reconcile([file]);
            Assert.AreSame(item, list.ProfileListCol.Single());
            Assert.IsFalse(item.IsLegacy);
            Assert.AreEqual(0, item.AssignedActions.Length);
            list.Reconcile([]);
            Assert.AreEqual(0, list.ProfileListCol.Count);
        }
        finally { Global.appdatapath = saved; }
    }

    [TestMethod]
    [DataRow("save")]
    [DataRow("appearance")]
    [DataRow("rename")]
    public void PreserveOriginalBytesBeforeFirstWrite(string mode)
    {
        var path = Path.Combine(home, "Profiles", "Game.xml");
        File.WriteAllText(path, Legacy, Encoding.UTF8);
        var bytes = File.ReadAllBytes(path);
        if (mode == "appearance") ProfilePersistence.SaveAppearance(path, new ProfileAppearance());
        else if (mode == "rename") ProfilePersistence.Save(Path.Combine(home, "Profiles", "Moved.xml"), "<DS4Windows/>", originalPath: path);
        else ProfilePersistence.Save(path, "<DS4Windows/>");
        CollectionAssert.AreEqual(bytes, File.ReadAllBytes(Directory.GetFiles(Path.Combine(home, "Backups"), "*.xml", SearchOption.AllDirectories).Single()));
    }
}
