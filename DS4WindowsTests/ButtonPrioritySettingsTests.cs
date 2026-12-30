using System.Runtime.CompilerServices;
using System.Xml.Linq;
using DS4Windows;
using DS4Windows.DS4Control;

namespace DS4WindowsTests;

[TestClass, DoNotParallelize]
public sealed class ButtonPrioritySettingsTests
{
    private const int Slot = Global.TEST_PROFILE_INDEX;

    [TestMethod]
    public void NewProfilesHaveNoPriorityAndSameButtonsCannotActivateOrPersist()
    {
        var store = new BackingStore();
        Assert.IsFalse(store.GetButtonPriority(Slot).Enabled);
        Assert.IsNull(XElement.Parse(store.SerializeProfile(Slot)).Element("ButtonPriority"));

        var invalid = new ButtonPrioritySettings(true, DS4Controls.L1, DS4Controls.L1);
        store.SetButtonPriority(Slot, invalid);
        Assert.IsFalse(invalid.IsActive);
        Assert.IsNull(XElement.Parse(store.SerializeProfile(Slot)).Element("ButtonPriority"));
        Assert.IsFalse((invalid with { Second = DS4Controls.GyroXPos }).IsActive);
        Assert.IsFalse((invalid with { Second = (DS4Controls)255 }).IsActive);
    }

    [TestMethod]
    public void EachSelectableButtonRoundTripsWithoutChangingItsOrder()
    {
        var controls = ButtonPrioritySettings.SupportedControls;
        Assert.AreEqual(controls.Count, controls.Distinct().Count());
        Assert.IsTrue(controls.Count > 1);
        var source = new BackingStore();
        var destination = new BackingStore();
        for (int i = 0; i < controls.Count; i++)
        {
            var pair = new ButtonPrioritySettings(true, controls[i], controls[(i + 1) % controls.Count]);
            Assert.IsTrue(pair.IsActive);
            source.SetButtonPriority(Slot, pair);
            var profile = PreparedProfileLoad.Validate(source.SerializeProfile(Slot), Slot);
            profile.MapTo(destination);
            Assert.AreEqual(pair, destination.GetButtonPriority(Slot));
            var prior = destination.GetButtonPriority(Slot);
            profile.MapTo(destination);
            Assert.AreNotSame(prior, destination.GetButtonPriority(Slot),
                "An identical profile reload must release the previous button latch.");
        }
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("<ButtonPriority Enabled='true' First='Cross' />")]
    [DataRow("<ButtonPriority Enabled='true' First='L1' Second='L1' />")]
    [DataRow("<ButtonPriority Enabled='true' First='None' Second='R1' />")]
    [DataRow("<ButtonPriority Enabled='true' First='18' Second='L2' />")]
    [DataRow("<ButtonPriority Enabled='true' First='Cross, Circle' Second='R2' />")]
    [DataRow("<ButtonPriority Enabled='true' First='Unknown' Second='L1' />")]
    [DataRow("<ButtonPriority Enabled='true' First='L2FullPull' Second='R2' />")]
    [DataRow("<ButtonPriority Enabled='invalid' First='Cross' Second='Circle' />")]
    public void MissingOrInvalidPairDisablesPriorityWithoutAffectingOtherSettings(string contents)
    {
        var store = new BackingStore();
        var previous = new ButtonPrioritySettings(true, DS4Controls.R2, DS4Controls.L2);
        store.SetButtonPriority(0, previous);
        store.SetButtonPriority(Slot, previous);
        var dto = PreparedProfileLoad.Validate($"<DS4Windows>{contents}<RumbleBoost>72</RumbleBoost></DS4Windows>", Slot);
        dto.MapTo(store);
        Assert.AreEqual(new ButtonPrioritySettings(), store.GetButtonPriority(Slot));
        Assert.AreEqual(72, (int)store.rumble[Slot]);
        Assert.AreSame(previous, store.GetButtonPriority(0));
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void ProfileFilesPreservePairEvenWhenDisabledAndResetOnOldProfiles(bool legacy, bool enabled)
    {
        string previousRoot = Global.appdatapath;
        string directory = Directory.CreateTempSubdirectory("ds4w-priority-").FullName;
        try
        {
            Global.appdatapath = directory;
            string profiles = Directory.CreateDirectory(Path.Combine(directory, "Profiles")).FullName;
            var store = new BackingStore();
            var pair = new ButtonPrioritySettings(enabled, DS4Controls.BRP, DS4Controls.DpadUp);
            store.SetButtonPriority(Slot, pair);
            Assert.IsTrue(legacy ? store.SaveProfileOld(Slot, "Priority") : store.SaveProfileNew(Slot, "Priority"));

            string path = Path.Combine(profiles, "Priority.xml");
            var saved = XDocument.Load(path);
            var element = saved.Root.Element("ButtonPriority");
            Assert.AreEqual("BRP", element.Attribute("First").Value);
            Assert.AreEqual("DpadUp", element.Attribute("Second").Value);

            if (!legacy)
            {
                string home = Directory.CreateDirectory(Path.Combine(directory, "imported")).FullName;
                ProfileMigrationPlan.Build(directory, home, MigrationParts.Profiles, [], []).Commit();
                path = Path.Combine(home, "Profiles", "Priority.xml");
            }
            var service = (ControlService)RuntimeHelpers.GetUninitializedObject(typeof(ControlService));
            var target = new BackingStore();
            bool Load() => legacy
                ? target.LoadProfile(Slot, false, service, path, xinputChange: false, postLoad: false)
                : target.LoadProfileNew(Slot, false, service, path, xinputChange: false, postLoad: false);
            Assert.IsTrue(Load());
            Assert.AreEqual(pair, target.GetButtonPriority(Slot));
            Assert.AreEqual(enabled, target.GetButtonPriority(Slot).IsActive);

            element.Remove();
            saved.Save(path);
            Assert.IsTrue(Load());
            Assert.AreEqual(new ButtonPrioritySettings(), target.GetButtonPriority(Slot));
        }
        finally
        {
            Global.appdatapath = previousRoot;
            Directory.Delete(directory, recursive: true);
        }
    }
}
