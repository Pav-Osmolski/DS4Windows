using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using DS4Windows;
using DS4WinWPF;
using DS4WinWPF.DS4Forms;
using DS4WinWPF.DS4Forms.ViewModels;
using DS4WinWPF.DS4Control.DTOXml;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace DS4WindowsTests;

[TestClass]
[DoNotParallelize]
public sealed class ProfileEditorSaveTests
{
    private string directory, previousRoot, previousProfile, previousOlderProfile;
    private byte previousRumble;
    private List<string> previousActions;
    private const string Original = "<DS4Windows><RumbleBoost>77</RumbleBoost></DS4Windows>";

    [TestInitialize]
    public void Initialize()
    {
        directory = Directory.CreateTempSubdirectory("ds4w-editor-save-").FullName;
        Directory.CreateDirectory(Path.Combine(directory, "Profiles"));
        previousRoot = Global.appdatapath;
        previousProfile = Global.ProfilePath[0];
        previousOlderProfile = Global.OlderProfilePath[0];
        previousRumble = Global.store.rumble[0];
        previousActions = Global.ProfileActions[0];
        Global.ProfileActions[0] = new List<string>();
        Global.appdatapath = directory;
        Global.ProfilePath[0] = Global.OlderProfilePath[0] = "Original";
        Global.store.rumble[0] = 88;
    }

    [TestCleanup]
    public void Cleanup()
    {
        Global.appdatapath = previousRoot;
        Global.ProfilePath[0] = previousProfile;
        Global.OlderProfilePath[0] = previousOlderProfile;
        Global.store.rumble[0] = previousRumble;
        Global.ProfileActions[0] = previousActions;
        Global.CacheExtraProfileInfo(0);
        foreach (string path in Directory.GetFiles(directory, "*", SearchOption.AllDirectories))
            File.SetAttributes(path, FileAttributes.Normal);
        Directory.Delete(directory, recursive: true);
    }

    [TestMethod]
    public void NewProfileXmlSuffixPublishesTheActualStoredName()
    {
        var editor = CreateEditor(null);
        string publishedName = null;
        editor.CreatedProfile += (_, name) => publishedName = name;
        Assert.IsTrue(editor.SaveProfileChanges("Candidate.xml"));
        Assert.IsTrue(File.Exists(ProfilePath("Candidate")));
        Assert.AreEqual("Candidate", publishedName, "Created event must identify the stored profile basename.");
        Assert.AreEqual("Candidate", Global.ProfilePath[0]);
    }

    [TestMethod]
    public void RenamedProfileXmlSuffixKeepsEntityAndSelectionConsistent()
    {
        WriteProfile("Original", Original);
        var entity = new ProfileEntity { Name = "Original" };
        Assert.IsTrue(CreateEditor(entity).SaveProfileChanges("Renamed.xml"));
        Assert.IsTrue(File.Exists(ProfilePath("Renamed")));
        Assert.AreEqual("Renamed", entity.Name, "Entity must identify the stored profile basename.");
        Assert.AreEqual("Renamed", Global.ProfilePath[0]);
    }

    [TestMethod]
    public void LockedSaveReportsFailureWithoutSavedEventsAndCanBeRetried()
    {
        string original = WriteProfile("Original", Original);
        var entity = new ProfileEntity { Name = "Original" };
        var editor = CreateEditor(entity);
        int saved = 0;
        entity.ProfileSaved += (_, _) => saved++;
        using (var held = new FileStream(original, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.IsFalse(editor.SaveProfileChanges("Original"));
            Assert.AreEqual(0, saved);
            Assert.AreEqual(Original, File.ReadAllText(original));
        }
        Assert.IsTrue(editor.SaveProfileChanges("Original"));
        Assert.AreEqual(1, saved);
        AssertSavedXml(original);
    }

    [TestMethod]
    public void ReadOnlySaveReportsFailureWithoutAnnouncingSuccess()
    {
        string original = WriteProfile("Original", Original);
        File.SetAttributes(original, FileAttributes.ReadOnly);
        var entity = new ProfileEntity { Name = "Original" };
        int saved = 0;
        entity.ProfileSaved += (_, _) => saved++;
        Assert.IsFalse(CreateEditor(entity).SaveProfileChanges("Original"));
        Assert.AreEqual(0, saved);
        Assert.AreEqual(Original, File.ReadAllText(original));
    }

    [TestMethod]
    public void RenameCollisionPreservesBothFilesNameSelectionAndEvents()
    {
        string original = WriteProfile("Original", Original);
        string collision = WriteProfile("Other", "other profile");
        var entity = new ProfileEntity { Name = "Original" };
        int events = 0;
        entity.NameChanged += (_, _) => events++;
        entity.ProfileSaved += (_, _) => events++;
        entity.ProfileDeleted += (_, _) => events++;
        Assert.IsFalse(CreateEditor(entity).SaveProfileChanges("Other"));
        Assert.AreEqual("Original", entity.Name);
        Assert.AreEqual("Original", Global.ProfilePath[0]);
        Assert.AreEqual("Original", Global.OlderProfilePath[0]);
        Assert.AreEqual(0, events);
        Assert.AreEqual(Original, File.ReadAllText(original));
        Assert.AreEqual("other profile", File.ReadAllText(collision));
    }

    [TestMethod]
    public void SuccessfulRenameUpdatesSelectionAndEventsAfterSavingWithoutDeletionEvent()
    {
        string original = WriteProfile("Original", Original);
        string target = ProfilePath("Renamed");
        var entity = new ProfileEntity { Name = "Original" };
        int renamed = 0, saved = 0, deleted = 0;
        entity.NameChanged += (_, _) => { renamed++; AssertSavedXml(target); };
        entity.ProfileSaved += (_, _) =>
        {
            saved++;
            Assert.AreEqual("Renamed", Global.ProfilePath[0]);
            AssertSavedXml(target);
        };
        entity.ProfileDeleted += (_, _) => deleted++;
        Assert.IsTrue(CreateEditor(entity).SaveProfileChanges("Renamed"));
        Assert.IsFalse(File.Exists(original));
        Assert.AreEqual("Renamed", entity.Name);
        Assert.AreEqual("Renamed", Global.OlderProfilePath[0]);
        Assert.AreEqual(1, renamed);
        Assert.AreEqual(1, saved);
        Assert.AreEqual(0, deleted);
    }

    [TestMethod]
    public void FailedOriginalRemovalKeepsOldSelectionAndReportsFailureWithBothCopiesPreserved()
    {
        string original = WriteProfile("Original", Original);
        var entity = new ProfileEntity { Name = "Original" };
        int events = 0;
        entity.NameChanged += (_, _) => events++;
        entity.ProfileSaved += (_, _) => events++;
        using var held = new FileStream(original, FileMode.Open, FileAccess.Read, FileShare.Read);
        Assert.IsFalse(CreateEditor(entity).SaveProfileChanges("Renamed"));
        Assert.AreEqual("Original", entity.Name);
        Assert.AreEqual("Original", Global.ProfilePath[0]);
        Assert.AreEqual("Original", Global.OlderProfilePath[0]);
        Assert.AreEqual(0, events);
        Assert.AreEqual(Original, File.ReadAllText(original));
        AssertSavedXml(ProfilePath("Renamed"));
    }

    [TestMethod]
    public void NewProfileCollisionDoesNotOverwriteOrPublishCreatedEvent()
    {
        string target = WriteProfile("Other", Original);
        var editor = CreateEditor(null);
        int created = 0;
        editor.CreatedProfile += (_, _) => created++;
        Assert.IsFalse(editor.SaveProfileChanges("Other"));
        Assert.AreEqual(0, created);
        Assert.AreEqual("Original", Global.ProfilePath[0]);
        Assert.AreEqual(Original, File.ReadAllText(target));
    }

    [TestMethod]
    public void FailedNewProfileCanBeRetriedAndPublishesOnlyAfterSuccessfulWrite()
    {
        var editor = CreateEditor(null);
        int created = 0;
        editor.CreatedProfile += (_, name) => { created++; AssertSavedXml(ProfilePath(name)); };
        string profiles = Path.Combine(directory, "Profiles");
        Directory.Move(profiles, profiles + "-unavailable");
        Assert.IsFalse(editor.SaveProfileChanges("New"));
        Assert.AreEqual(0, created);
        Assert.AreEqual("Original", Global.ProfilePath[0]);
        Directory.Move(profiles + "-unavailable", profiles);
        Assert.IsTrue(editor.SaveProfileChanges("New"));
        Assert.AreEqual(1, created);
        Assert.AreEqual("New", Global.ProfilePath[0]);
        Assert.AreEqual("New", Global.OlderProfilePath[0]);
    }

    [TestMethod]
    public void ExistingBasenameEndingInXmlIsNotRedirectedToAnotherProfile()
    {
        string exact = WriteProfile("Existing.xml", Original);
        string other = WriteProfile("Existing", "other profile");
        var entity = new ProfileEntity { Name = "Existing.xml" };
        Assert.IsTrue(CreateEditor(entity).SaveProfileChanges("Existing.xml"));
        AssertSavedXml(exact);
        Assert.AreEqual("other profile", File.ReadAllText(other));
        Assert.AreEqual("Existing.xml", Global.ProfilePath[0]);
    }

    [TestMethod]
    public void ExistingBasenameWithTrailingDotRemainsEditable()
    {
        string path = WriteProfile("Legacy.", Original);
        Assert.IsTrue(CreateEditor(new ProfileEntity { Name = "Legacy." }).SaveProfileChanges("Legacy."));
        AssertSavedXml(path);
        Assert.AreEqual("Legacy.", Global.ProfilePath[0]);
    }

    [TestMethod]
    [DataRow("Candidate.XML", "Candidate")]
    [DataRow("Dotted.name", "Dotted.name")]
    public void UserEnteredSuffixIsNormalizedWithoutRemovingOtherDots(string input, string expected)
    {
        Assert.IsTrue(CreateEditor(null).SaveProfileChanges(input));
        AssertSavedXml(ProfilePath(expected));
        Assert.AreEqual(expected, Global.ProfilePath[0]);
    }

    [TestMethod]
    [DataRow(".xml")]
    [DataRow(" ")]
    [DataRow("Invalid/Name")]
    public void InvalidNameDoesNotPublishOrWrite(string input)
    {
        Assert.IsFalse(CreateEditor(null).SaveProfileChanges(input));
        Assert.AreEqual("Original", Global.ProfilePath[0]);
        Assert.AreEqual(0, Directory.GetFiles(Path.Combine(directory, "Profiles")).Length);
    }

    [TestMethod]
    [DataRow("DarkTheme")]
    [DataRow("DefaultTheme")]
    public void ActionGridMovesSortsAndEditsKeepTheDisplayedActionIdentity(string theme)
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var storage = new SettingsStorage(directory + "/program", directory + "/appdata", directory + "/preferences");
            var vm = new SpecialActionsListViewModel(0) { Storage = () => storage };
            var actions = new[] {
                new SpecialAction("Zulu", "Circle", "Macro", "65/65"),
                new SpecialAction("Alpha", "Triangle", "DisconnectBT", "0"),
                new SpecialAction("Bravo", "Cross", "Macro", "66/66") };
            Global.ProfileActions[0] = new List<string> { "Zulu", "Bravo" };
            vm.LoadActions(actions);
            var editor = CreateEditor(null);
            typeof(ProfileEditor).GetField("specialActionsVM", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(editor, vm);
            var root = ProfileAdvancedLayoutTests.Load(theme, "Special Actions");
            root.DataContext = vm;
            var table = (DataGrid)root.FindName("specialActionsLV");
            typeof(ProfileEditor).GetField("specialActionsLV", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(editor, table);
            // Reproduce the old Reload path's extra view sort. Production
            // initialization must remove it, not hide collection reordering.
            var view = vm.ActionView;
            view.SortDescriptions.Add(new System.ComponentModel.SortDescription("ActionName", System.ComponentModel.ListSortDirection.Ascending));
            editor.RefreshSpecialActionView();
            root.Measure(new Size(1000, 700));
            root.Arrange(new Rect(0, 0, 1000, 700));
            root.UpdateLayout();
            var selected = vm.ActionCol[2];
            table.SelectedItem = selected;
            try
            {
                foreach (int direction in new[] { -1, -1, 1 })
                {
                    typeof(ProfileEditor).GetMethod("MoveAction", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(editor, new object[] { direction });
                    AssertAligned();
                }
                foreach (var column in table.Columns.OfType<DataGridTextColumn>())
                {
                    for (int pass = 0; pass < 2; pass++)
                    {
                        typeof(ProfileEditor).GetMethod("SpecialActions_Sorting", BindingFlags.Instance | BindingFlags.NonPublic)!
                            .Invoke(editor, new object[] { table, new DataGridSortingEventArgs(column) });
                        AssertAligned();
                        var values = table.Items.Cast<SpecialActionItem>().Select(item => column.SortMemberPath switch {
                            "ActionName" => item.ActionName, "Controls" => item.Controls, _ => item.TypeName }).ToArray();
                        var expected = pass == 0 ? values.OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase).ToArray()
                            : values.OrderByDescending(x => x, StringComparer.CurrentCultureIgnoreCase).ToArray();
                        CollectionAssert.AreEqual(expected, values);
                    }
                }
                vm.ExportEnabledActions();
                CollectionAssert.AreEqual(new[] { "Zulu", "Bravo" }, Global.ProfileActions[0]);
                vm.OrderSaved.GetAwaiter().GetResult();
                var reopened = new SpecialActionsListViewModel(0) { Storage = () => storage };
                reopened.LoadActions(actions);
                table.ItemsSource = reopened.ActionCol;
                CollectionAssert.AreEqual(vm.ActionCol.Select(x => x.ActionName).ToArray(), table.Items.Cast<SpecialActionItem>().Select(x => x.ActionName).ToArray());
            }
            finally { vm.OrderSaved.GetAwaiter().GetResult(); }

            void AssertAligned()
            {
                CollectionAssert.AreEqual(vm.ActionCol.ToArray(), table.Items.Cast<SpecialActionItem>().ToArray(), "Visible grid order must match the collection after each operation.");
                Assert.AreSame(selected, table.SelectedItem);
                Assert.AreSame(selected, vm.CurrentSpecialActionItem);
                Assert.AreEqual(vm.ActionCol.IndexOf(selected), vm.SpecialActionIndex);
                Assert.AreSame(selected.SpecialAction, vm.CurrentSpecialActionItem.SpecialAction, "Edit must receive the action shown in the selected row.");
            }
        });
    }

    [TestMethod]
    [DataRow("DarkTheme")]
    [DataRow("DefaultTheme")]
    public void EnabledHeaderAndFilterTrackProfileWithoutReorderingItsActions(string theme)
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var storage = new SettingsStorage(directory + "/program", directory + "/appdata", directory + "/preferences");
            var vm = new SpecialActionsListViewModel(0) { Storage = () => storage };
            var actions = Enumerable.Range(0, 125).Select(i => new SpecialAction($"Action {i}", "Cross", "Macro", "65/65")).ToArray();
            Global.ProfileActions[0] = new() { "Action 122", "Action 3" };
            vm.LoadActions(actions);
            var editor = CreateEditor(null);
            var root = ProfileAdvancedLayoutTests.Load(theme, "Special Actions");
            root.DataContext = vm;
            var table = (DataGrid)root.FindName("specialActionsLV");
            var filter = (CheckBox)root.FindName("showEnabledActionsOnly");
            var header = table.Columns.Single(c => c.SortMemberPath == nameof(SpecialActionItem.Active));
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(ProfileEditor).GetField("specialActionsVM", flags)!.SetValue(editor, vm);
            typeof(ProfileEditor).GetField("specialActionsLV", flags)!.SetValue(editor, table);
            root.Measure(new Size(900, 640));
            root.Arrange(new Rect(0, 0, 900, 640));
            void Flush()
            {
                root.UpdateLayout();
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
                root.UpdateLayout();
            }
            table.Sorting += (_, args) => typeof(ProfileEditor).GetMethod("SpecialActions_Sorting", flags)!
                .Invoke(editor, new object[] { table, args });
            void Sort()
            {
                var button = Visuals(table).OfType<System.Windows.Controls.Primitives.DataGridColumnHeader>()
                    .Single(h => h.Column == header);
                button.GetType().GetMethod("OnClick", flags)!.Invoke(button, null);
                Flush();
            }
            void Click(CheckBox box) => typeof(CheckBox).GetMethod("OnClick", flags)!.Invoke(box, null);
            void DisableSelected()
            {
                var box = Visuals(table).OfType<CheckBox>().Single(b => b.DataContext == table.SelectedItem);
                box.Click += (_, args) => typeof(ProfileEditor).GetMethod("SpecialActionCheckBox_Click", flags)!
                    .Invoke(editor, new object[] { box, args });
                Click(box);
                Flush();
            }

            Flush();
            Assert.IsTrue(header.CanUserSort);
            Assert.IsFalse(filter.IsChecked);
            var original = vm.ActionCol.ToArray();
            table.SelectedItem = original[3];
            Sort();
            Assert.AreSame(original[3], table.Items[0]);
            Assert.AreSame(original[122], table.Items[1]);
            Assert.AreSame(original[3], table.SelectedItem);
            Assert.IsFalse(vm.CanMoveDown);
            Sort();
            Assert.AreSame(original[3], table.Items[123]);
            Assert.AreSame(original[122], table.Items[124]);
            Sort();
            CollectionAssert.AreEqual(original, table.Items.Cast<SpecialActionItem>().ToArray());
            Assert.IsTrue(vm.CanMoveDown);
            Sort();
            original[5].Active = true;
            Flush();
            Assert.AreSame(original[5], table.Items[1]);
            original[5].Active = false;
            Flush();
            Click(filter);
            Flush();
            Assert.IsTrue(vm.ShowEnabledOnly);
            Assert.AreEqual(2, table.Items.Count);
            Assert.AreSame(original[3], vm.CurrentSpecialActionItem);
            Assert.AreEqual(3, vm.SpecialActionIndex);
            vm.ExportEnabledActions();
            CollectionAssert.AreEqual(new[] { "Action 122", "Action 3" }, Global.ProfileActions[0]);
            DisableSelected();
            Assert.AreEqual(1, table.Items.Count);
            Assert.AreSame(original[122], table.Items[0]);
            Assert.IsNull(vm.CurrentSpecialActionItem);
            Assert.IsFalse(vm.ItemSelected);
            CollectionAssert.AreEqual(new[] { "Action 122" }, Global.ProfileActions[0]);
            table.SelectedItem = original[122];
            DisableSelected();
            Assert.IsFalse(table.HasItems);
            Assert.IsEmpty(Global.ProfileActions[0]);
            Assert.IsTrue(Visuals(root).OfType<TextBlock>().Any(b => b.Text == "No actions are enabled for this profile."));
            Click(filter);
            Flush();
            Assert.AreEqual(125, table.Items.Count);
            CollectionAssert.AreEqual(original, vm.ActionCol.ToArray());
            Assert.IsEmpty(storage.SpecialActionOrder);
            Click(filter);
            Global.ProfileActions[0] = new() { "Action 41" };
            vm.LoadActions(actions);
            Flush();
            Assert.AreEqual("Action 41", ((SpecialActionItem)table.Items[0]).ActionName);
            Assert.AreEqual(1, table.Items.Count);
            editor.RefreshSpecialActionView();
            Flush();
            Assert.IsFalse(filter.IsChecked);
            Assert.IsNull(header.SortDirection);
            Assert.AreEqual(125, table.Items.Count);
            Assert.IsTrue(((SpecialActionItem)table.Items[41]).Active);
            table.SelectedIndex = 0;
            Click(filter);
            Flush();
            Assert.IsNull(table.SelectedItem);
            Assert.IsFalse(vm.ItemSelected);
            Assert.AreEqual(1, table.Items.Count);
            // An imported, unassigned action is kept, and a new enabled action appears immediately.
            var added = vm.CreateActionItem(new SpecialAction("Added", "Cross", "Macro", "66/66"));
            vm.ActionCol.Add(added);
            Flush();
            Assert.AreEqual(1, table.Items.Count);
            added.Active = true;
            Flush();
            Assert.AreEqual(2, table.Items.Count);
            Assert.AreSame(added, table.Items[1]);
        });
    }

    [TestMethod]
    [DataRow("DarkTheme", false)]
    [DataRow("DarkTheme", true)]
    [DataRow("DefaultTheme", false)]
    [DataRow("DefaultTheme", true)]
    public void CheckingExistingActionsInAnotherProfilePersistsTheVisibleSelection(string theme, bool existing)
    {
        HeadlessWpfDispatcher.Invoke(() =>
        {
            var vm = new SpecialActionsListViewModel(0);
            foreach (string name in new[] { "test1", "test2", "test3" })
                vm.ActionCol.Add(vm.CreateActionItem(new SpecialAction(name, "Cross", "Macro", "65/65")));
            if (existing) WriteProfile("Second", Original);
            var editor = CreateEditor(existing ? new ProfileEntity { Name = "Second" } : null);
            typeof(ProfileEditor).GetField("specialActionsVM", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(editor, vm);
            var root = ProfileAdvancedLayoutTests.Load(theme, "Special Actions");
            var table = (DataGrid)root.FindName("specialActionsLV");
            table.ItemsSource = vm.ActionCol;
            root.Measure(new Size(1000, 700));
            root.Arrange(new Rect(0, 0, 1000, 700));
            root.UpdateLayout();
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
            root.UpdateLayout();
            var checkboxes = Visuals(table).OfType<CheckBox>().ToArray();
            Assert.AreEqual(3, checkboxes.Length);
            foreach (var checkbox in checkboxes)
                checkbox.Click += (_, args) => typeof(ProfileEditor)
                    .GetMethod("SpecialActionCheckBox_Click", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(editor, new object[] { checkbox, args });
            foreach (var checkbox in checkboxes.Take(2))
                typeof(CheckBox).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(checkbox, null);
            Assert.IsTrue(checkboxes[0].IsChecked);
            Assert.IsTrue(checkboxes[1].IsChecked);
            Assert.IsTrue(vm.ActionCol[0].Active, "Checkbox edits must reach the model before the Click handler exports them.");
            CollectionAssert.AreEqual(new[] { "test1", "test2" }, Global.ProfileActions[0]);
            Assert.AreEqual(2, Global.getProfileActionCount(0));
            Assert.IsTrue(editor.SaveProfileChanges("Second"));
            Assert.AreEqual("test1/test2", XDocument.Load(ProfilePath("Second")).Root.Element("ProfileActions").Value);
            CollectionAssert.AreEqual(new[] { "test1", "test2" }, ReloadActions("Second"));

            // Deselecting every action must also survive saving an existing profile.
            foreach (var checkbox in checkboxes.Take(2))
                typeof(CheckBox).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(checkbox, null);
            typeof(ProfileEditor).GetField("currentProfile", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(editor, new ProfileEntity { Name = "Second" });
            Assert.IsTrue(editor.SaveProfileChanges("Second"));
            Assert.AreEqual("", XDocument.Load(ProfilePath("Second")).Root.Element("ProfileActions").Value);
            Assert.AreEqual(0, ReloadActions("Second").Count);
            Assert.AreEqual(0, Global.getProfileActionCount(0));
        });
    }

    [TestMethod]
    public void SaveCapturesActionChangesWithoutDependingOnACheckboxClick()
    {
        var vm = new SpecialActionsListViewModel(0);
        var item = vm.CreateActionItem(new SpecialAction("Renamed action", "Cross", "Macro", "65/65"));
        item.Active = true;
        vm.ActionCol.Add(item);
        var editor = CreateEditor(null);
        typeof(ProfileEditor).GetField("specialActionsVM", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(editor, vm);
        Assert.AreEqual(0, Global.ProfileActions[0].Count);
        Assert.IsTrue(editor.SaveProfileChanges("Updated"));
        CollectionAssert.AreEqual(new[] { "Renamed action" }, ReloadActions("Updated"));
    }

    [TestMethod]
    public void SaveUsesTheEditorSlotWhileTheControllerHasATemporaryProfile()
    {
        int editorSlot = Global.TEST_PROFILE_INDEX;
        string oldEditorProfile = Global.ProfilePath[editorSlot];
        string oldEditorOlder = Global.OlderProfilePath[editorSlot];
        byte oldEditorRumble = Global.store.rumble[editorSlot];
        var oldEditorActions = Global.ProfileActions[editorSlot];
        bool wasTemporary = Global.useTempProfile[0];
        string oldTemporary = Global.tempprofilename[0];
        const string targetXml = "<DS4Windows><RumbleBoost>19</RumbleBoost></DS4Windows>";
        try
        {
            WriteProfile("Original", Original);
            string targetPath = WriteProfile("Temporary", targetXml);
            Global.store.rumble[editorSlot] = 91;
            Global.ProfileActions[editorSlot] = new();
            var editor = CreateEditor(new ProfileEntity { Name = "Original" }, editorSlot);

            Global.useTempProfile[0] = true;
            Global.tempprofilename[0] = "Temporary";
            Global.store.rumble[0] = 19;

            Assert.IsTrue(editor.SaveProfileChanges("Original"));
            Assert.AreEqual("91", XDocument.Load(ProfilePath("Original")).Root.Element("RumbleBoost").Value);
            Assert.AreEqual(targetXml, File.ReadAllText(targetPath));
            Assert.AreEqual((byte)19, Global.store.rumble[0]);
            Assert.AreEqual("Temporary", Global.tempprofilename[0]);
        }
        finally
        {
            Global.ProfilePath[editorSlot] = oldEditorProfile;
            Global.OlderProfilePath[editorSlot] = oldEditorOlder;
            Global.store.rumble[editorSlot] = oldEditorRumble;
            Global.ProfileActions[editorSlot] = oldEditorActions;
            Global.CacheExtraProfileInfo(editorSlot);
            Global.useTempProfile[0] = wasTemporary;
            Global.tempprofilename[0] = oldTemporary;
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void LegacyAssignmentsSurviveBothImportOrdersAndEditorSaves(bool profilesFirst)
    {
        string zoom = profilesFirst ? "Zoom" : "Zoom/Out";
        string xml = $"""
            <Actions>
              <Action Name="{zoom}"><Trigger>PS/Cross</Trigger><Type>Macro</Type><Details>65/65</Details></Action>
              <Action Name="Mute"><Trigger>PS</Trigger><Type>Key</Type><Details>173</Details></Action>
              <Action Name="Unused"><Trigger>Triangle</Trigger><Type>Key</Type><Details>66</Details></Action>
            </Actions>
            """;
        using var source = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml));
        var existing = new[] { new SpecialAction("Disconnect Controller", "PS/Options", "DisconnectBT", "0") };
        var plan = SpecialActionImport.Prepare(source, existing);
        string path = Path.Combine(directory, "Actions.xml");
        SpecialActionImport.SaveMerged(path, existing, plan.Additions);
        using var file = File.OpenRead(path);
        var merged = SpecialActionImport.Read(file);
        WriteProfile("Desktop", $"<DS4Windows><ProfileActions>Mute/Disconnect Controller/{zoom}</ProfileActions></DS4Windows>");
        Global.ProfileActions[0] = ReloadActions("Desktop", profilesFirst ? existing : merged);
        var editor = CreateEditor(new ProfileEntity { Name = "Desktop" });
        var vm = (SpecialActionsListViewModel)typeof(ProfileEditor)
            .GetField("specialActionsVM", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(editor);
        vm.LoadActions(profilesFirst ? existing : merged);
        vm.ActionCol.Single(a => a.ActionName == "Disconnect Controller").Active = false;
        if (profilesFirst)
        {
            Assert.IsTrue(editor.SaveProfileChanges("Desktop"));
            Global.ProfileActions[0] = ReloadActions("Desktop", existing);
            vm.LoadActions(existing);
            vm.ExportEnabledActions(); // The import button captures any pending checkbox changes.
            vm.LoadActions(merged);
        }

        CollectionAssert.AreEquivalent(new[] { "Mute", zoom },
            vm.ActionCol.Where(a => a.Active).Select(a => a.ActionName).ToArray());
        Assert.IsTrue(editor.SaveProfileChanges("Desktop"));
        CollectionAssert.AreEqual(new[] { "Mute", zoom }, ReloadActions("Desktop", merged));
        vm.ActionCol.Single(a => a.ActionName == zoom).Active = false;
        Assert.IsTrue(editor.SaveProfileChanges("Desktop"));
        CollectionAssert.AreEqual(new[] { "Mute" }, ReloadActions("Desktop", merged));
    }

    private List<string> ReloadActions(string profileName, IEnumerable<SpecialAction> definitions = null)
    {
        using var reader = File.OpenText(ProfilePath(profileName));
        var dto = (ProfileDTO)ProfileDTO.Serializer.Deserialize(reader);
        dto.DeviceIndex = 0;
        var store = new BackingStore();
        store.profileActions[0].Clear();
        if (definitions != null) store.actions.AddRange(definitions);
        dto.MapTo(store);
        return store.profileActions[0];
    }

    private static IEnumerable<DependencyObject> Visuals(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var descendant in Visuals(child)) yield return descendant;
        }
    }

    private string ProfilePath(string name) => Path.Combine(directory, "Profiles", name + ".xml");
    private string WriteProfile(string name, string xml)
    {
        string path = ProfilePath(name);
        File.WriteAllText(path, xml);
        return path;
    }
    private static void AssertSavedXml(string path) =>
        Assert.AreEqual("88", XDocument.Load(path).Root.Element("RumbleBoost").Value);

    private static ProfileEditor CreateEditor(ProfileEntity entity, int device = 0)
    {
        // Exercise the editor's real persistence/event path without its UI
        // constructor, controller service, device discovery or preview output.
        var editor = (ProfileEditor)RuntimeHelpers.GetUninitializedObject(typeof(ProfileEditor));
        typeof(ProfileEditor).GetField("currentProfile", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(editor, entity);
        typeof(ProfileEditor).GetField("deviceNum", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(editor, device);
        var actions = new SpecialActionsListViewModel(device);
        actions.LoadActions();
        typeof(ProfileEditor).GetField("specialActionsVM", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(editor, actions);
        return editor;
    }
}
