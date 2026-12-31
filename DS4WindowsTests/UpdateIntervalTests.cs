using System.Xml.Serialization;
using DS4Windows;
using DS4WinWPF.DS4Control.DTOXml;
using DS4WinWPF.DS4Forms.ViewModels;

namespace DS4WindowsTests;

[TestClass]
[DoNotParallelize]
public sealed class UpdateIntervalTests
{
    private const int Hours = 0;
    private const int Days = 1;
    private int originalInterval;
    private readonly List<int> saved = new();

    [TestInitialize]
    public void RememberInterval() => originalInterval = Global.CheckWhen;

    [TestCleanup]
    public void RestoreInterval() => Global.CheckWhen = originalInterval;

    private SettingsViewModel OpenSettings(int intervalHours)
    {
        Global.CheckWhen = intervalHours;
        return new SettingsViewModel(() => new(false, false), _ => { }, () => { }, _ => { },
            saveUpdateSettings: () => saved.Add(Global.CheckWhen));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void EightHourIntervalSurvivesReloadInEitherEditOrder(bool quantityFirst)
    {
        var settings = OpenSettings(24);
        if (quantityFirst) settings.CheckEvery = 8;
        settings.CheckEveryUnit = Hours;
        if (!quantityFirst) settings.CheckEvery = 8;

        Assert.AreEqual(8, Global.CheckWhen);
        Assert.AreEqual(8, saved.Last(), "An update can restart the app before normal shutdown.");

        var dto = new AppSettingsDTO();
        dto.MapFrom(new BackingStore { CheckWhen = saved.Last() });
        var serializer = new XmlSerializer(typeof(AppSettingsDTO));
        using var writer = new StringWriter();
        serializer.Serialize(writer, dto);
        using var reader = new StringReader(writer.ToString());
        var restored = new BackingStore();
        ((AppSettingsDTO)serializer.Deserialize(reader)).MapTo(restored);

        var reopened = OpenSettings(restored.CheckWhen);
        Assert.IsTrue(reopened.CheckForUpdates);
        Assert.AreEqual(Hours, reopened.CheckEveryUnit);
        Assert.AreEqual(8, reopened.CheckEvery);
    }

    [TestMethod]
    [DataRow(0, 0, Days)]
    [DataRow(8, 8, Hours)]
    [DataRow(24, 1, Days)]
    [DataRow(30, 30, Hours)]
    [DataRow(48, 2, Days)]
    public void RebindingSettingsDoesNotResetOrResaveInterval(int stored, int count, int unit)
    {
        var settings = OpenSettings(stored);
        Assert.AreEqual(count, settings.CheckEvery);
        Assert.AreEqual(unit, settings.CheckEveryUnit);
        settings.CheckForUpdates = stored > 0;
        settings.CheckEveryUnit = -1;
        settings.CheckEveryUnit = unit;
        settings.CheckEvery = count;

        Assert.AreEqual(stored, Global.CheckWhen);
        Assert.AreEqual(0, saved.Count);
    }

    [TestMethod]
    public void ChangingOnlyTheUnitSavesTheNewDurationImmediately()
    {
        var settings = OpenSettings(48);
        settings.CheckEveryUnit = Hours;
        Assert.AreEqual(2, settings.CheckEvery);
        settings.CheckEveryUnit = Days;
        CollectionAssert.AreEqual(new[] { 2, 48 }, saved);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void DisablingChecksPersistsZeroUntilExplicitlyReenabled(bool useCheckbox)
    {
        var settings = OpenSettings(8);
        if (useCheckbox) settings.CheckForUpdates = false;
        else settings.CheckEvery = 0;
        Assert.IsFalse(settings.CheckForUpdates);
        Assert.AreEqual(Days, settings.CheckEveryUnit);
        settings.CheckEvery = 8;
        Assert.AreEqual(0, Global.CheckWhen);
        settings.CheckForUpdates = true;
        CollectionAssert.AreEqual(new[] { 0, 24 }, saved);
    }
}
