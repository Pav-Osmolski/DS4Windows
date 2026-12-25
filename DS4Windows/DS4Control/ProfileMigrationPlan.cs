using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;
using DS4WinWPF;
using DS4WinWPF.DS4Control.DTOXml;
using DS4WinWPF.Translations;

namespace DS4Windows.DS4Control;

[Flags]
internal enum MigrationParts
{
    Profiles = 1, Actions = 2, Auto = 4, Links = 8, Devices = 16, Preferences = 32,
    Recommended = Profiles | Actions | Auto | Links
}

// Build a plan from immutable copies. Nothing is written or activated while
// the user reviews it. Only the exact bytes reviewed may be committed.
internal sealed class ProfileMigrationPlan
{
    private sealed record Change(string Path, byte[] Before, byte[] After);
    private readonly List<Change> changes = new();
    private readonly Dictionary<string, byte[]> originals = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> profileNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> actionNames = new(StringComparer.Ordinal);
    private readonly HashSet<string> available = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<SpecialAction> additions = new();
    private readonly List<AutoProfileEntrySerializer> rules = new();
    private readonly Dictionary<string, string> links = new();
    private readonly Dictionary<string, bool> preferences = new();
    private readonly string source, home;
    private long bytesRead;
    private bool committed;
    internal List<string> Preview { get; } = new();
    internal int Count => changes.Count;
    internal string BackupFolder { get; private set; }
    internal bool HasPrograms { get; private set; }
    private static string Label(string key) => Strings.ResourceManager.GetString("Migration" + key);
    private void Note(string key, string text) => Preview.Add(Label(key) + "  ·  " + text);

    private ProfileMigrationPlan(string source, string home)
    {
        this.source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
        this.home = Path.TrimEndingDirectorySeparator(Path.GetFullPath(home));
        if (this.source.Equals(this.home, StringComparison.OrdinalIgnoreCase) ||
            this.source.Equals(Path.Combine(this.home, "Profiles"), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(Label("Same"));
        LegacyProfile.RejectLink(this.source);
        LegacyProfile.RejectLink(this.home);
    }

    private byte[] Read(string file)
    {
        var bytes = LegacyProfile.Read(file);
        bytesRead += bytes.Length;
        if (bytesRead > 128 * 1024 * 1024) throw new InvalidDataException("128 MiB");
        return bytes;
    }

    private static byte[] Xml(XDocument document)
    {
        using var stream = new MemoryStream();
        document.Save(stream);
        return stream.ToArray();
    }

    internal static ProfileMigrationPlan Build(string source, string home, MigrationParts parts,
        IReadOnlyList<SpecialAction> existing, IEnumerable<string> assigned)
    {
        var plan = new ProfileMigrationPlan(source, home);
        plan.Prepare(parts, existing, assigned);
        return plan;
    }

    private void Prepare(MigrationParts parts, IReadOnlyList<SpecialAction> existing, IEnumerable<string> assigned)
    {
        var target = Path.Combine(home, "Profiles");
        if (Directory.Exists(target))
        {
            LegacyProfile.RejectLink(target);
            foreach (string path in Directory.EnumerateFiles(target, "*.xml"))
                available.Add(Path.GetFileNameWithoutExtension(path));
        }
        var profiles = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        var folder = Path.Combine(source, "Profiles");
        if (!Directory.Exists(folder) && Path.GetFileName(source).Equals("Profiles", StringComparison.OrdinalIgnoreCase))
            folder = source;
        if (parts.HasFlag(MigrationParts.Profiles) && Directory.Exists(folder))
        {
            LegacyProfile.RejectLink(folder);
            foreach (string path in Directory.EnumerateFiles(folder, "*.xml").OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                if (profiles.Count >= 1024) throw new InvalidDataException("1024 profiles");
                string name = Path.GetFileNameWithoutExtension(path);
                var bytes = Read(path);
                try
                {
                    if (string.IsNullOrWhiteSpace(name) || name.EndsWith('.') || name.EndsWith(' '))
                        throw new InvalidDataException(name);
                    Validate(bytes);
                    profiles.Add(name, bytes);
                }
                catch (Exception e) when (e is XmlException or InvalidDataException or InvalidOperationException
                    or ArgumentException or FormatException or OverflowException or IndexOutOfRangeException)
                {
                    Note("Skipped", Path.GetFileName(path) + " — " + e.Message);
                }
            }
        }
        // Profile-switch actions and profiles can refer to each other. Resolve both
        // against the final names, including copies from a previous migration.
        var installed = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        var output = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        var actionFile = Path.Combine(source, "Actions.xml");
        var actions = parts.HasFlag(MigrationParts.Actions) && File.Exists(actionFile) ? Read(actionFile) : null;
        var notes = Preview.Count;
        var reserved = assigned.ToArray();
        for (int pass = 0; ; pass++)
        {
            if (pass > 8) throw new InvalidDataException(Label("Conflict"));
            Preview.RemoveRange(notes, Preview.Count - notes);
            changes.Clear();
            additions.Clear();
            actionNames.Clear();
            HasPrograms = false;
            // Seed profile-switch targets from matching unmodified copies before
            // comparing their action definitions with the current installation.
            if (actions != null && pass > 0) PrepareActions(actions, existing, reserved);
            var known = existing.Concat(additions).Select(a => a.name).ToHashSet(StringComparer.Ordinal);
            bool changed = false;
            foreach (var (name, bytes) in profiles)
            {
                var doc = LegacyProfile.Parse(bytes, "DS4Windows");
                var root = doc.Root;
                var names = ProfileActionNames.Read(root.Element("ProfileActions")?.Value,
                    root.Element("ProfileActionNames")?.Elements("Action").Select(x => x.Value),
                    actionNames.Count == 0 ? known : actionNames.Keys);
                var resolved = names.Select(n => actionNames.GetValueOrDefault(n, n)).ToArray();
                output[name] = bytes;
                if (!names.SequenceEqual(resolved))
                {
                    root.SetElementValue("ProfileActions", string.Join("/", resolved));
                    root.Element("ProfileActionNames")?.Remove();
                    root.Add(new XElement("ProfileActionNames", resolved.Select(n => new XElement("Action", n))));
                    output[name] = Xml(doc);
                }
                var candidate = name;
                int suffix = 1;
                while (available.Contains(candidate))
                {
                    if (!installed.TryGetValue(candidate, out var current))
                        installed[candidate] = current = Read(Path.Combine(target, candidate + ".xml"));
                    if (current.AsSpan().SequenceEqual(output[name])) break;
                    do { candidate = $"{name} (imported {suffix++})"; } while (profiles.ContainsKey(candidate));
                }
                if (Resolve(name) != candidate) changed = true;
                profileNames[name] = candidate;
                if (available.Contains(candidate)) { Note("Kept", candidate + ".xml"); continue; }
                Note("Add", name == candidate ? name + ".xml" : name + " → " + candidate + ".xml");
                foreach (var missing in resolved.Where(n => !known.Contains(n))) Note("Missing", candidate + " → " + missing);
                CheckProgram(candidate, root.Element("LaunchProgram")?.Value);
            }
            if (actions == null || (pass > 0 && !changed)) break;
        }
        foreach (var (name, bytes) in profiles)
        {
            var mapped = profileNames[name];
            if (!available.Add(mapped)) continue;
            if (output[name] != bytes)
            {
                Validate(output[name]);
                originals.Add(name + ".xml", bytes);
            }
            changes.Add(new(Path.Combine(target, mapped + ".xml"), null, output[name]));
        }
        if (parts.HasFlag(MigrationParts.Auto)) Merge("Auto Profiles.xml", "Programs", MergeRules);
        if (parts.HasFlag(MigrationParts.Links)) Merge("LinkedProfiles.xml", "LinkedControllers", MergeLinks);
        if (parts.HasFlag(MigrationParts.Devices)) Merge("ControllerConfigs.xml", "Controllers", MergeDevices);
        if (parts.HasFlag(MigrationParts.Preferences)) Merge("Profiles.xml", "Profile", MergePreferences);
    }

    private static void Validate(byte[] data)
    {
        var xml = PreparedProfileLoad.ReadMigratedXml(new MemoryStream(data), out _);
        PreparedProfileLoad.Validate(xml, Global.TEST_PROFILE_INDEX);
    }

    private void CheckProgram(string name, string command)
    {
        if (string.IsNullOrWhiteSpace(command)) return;
        HasPrograms = true;
        // Never contact network paths or execute a program while previewing.
        bool found = Path.IsPathFullyQualified(command) && !command.StartsWith('\\') &&
            !command.StartsWith('/') && File.Exists(command);
        Note(found ? "Review" : "Unavailable", name + " → " + command);
    }

    private void PrepareActions(byte[] bytes, IReadOnlyList<SpecialAction> existing, IEnumerable<string> assigned)
    {
        if (!LegacyProfile.Parse(bytes, "Actions").Root.Elements("Action").Any()) return;
        var incoming = SpecialActionImport.Read(new MemoryStream(bytes));
        var originalNames = incoming.Select(a => a.name).ToArray();
        if (originalNames.Distinct(StringComparer.OrdinalIgnoreCase).Count() != incoming.Count)
            throw new InvalidDataException("Actions.xml — " + Label("Conflict"));
        foreach (var action in incoming)
        {
            if (action.typeID == SpecialAction.ActionTypeId.Profile)
                action.details = profileNames.GetValueOrDefault(action.details, action.details);
        }
        var plan = SpecialActionImport.Prepare(incoming, existing, assigned, reuseImported: true);
        for (int i = 0; i < incoming.Count; i++) actionNames.Add(originalNames[i], incoming[i].name);
        additions.AddRange(plan.Additions);
        foreach (var action in incoming)
        {
            bool added = additions.Contains(action);
            Note(added ? "Add" : "Kept", $"{action.name}  ·  {action.type}  ·  {action.controls}");
            if (!added) continue;
            if (action.typeID == SpecialAction.ActionTypeId.Program)
                CheckProgram(action.name, action.details);
            if (action.typeID == SpecialAction.ActionTypeId.Profile)
                Note(available.Contains(action.details) || profileNames.ContainsValue(action.details) ? "Review" : "Skipped",
                    action.name + " → " + action.details);
            if (action.typeID is SpecialAction.ActionTypeId.Macro or SpecialAction.ActionTypeId.MultiAction)
            {
                HasPrograms = true;
                Note("Review", action.details);
            }
            if (!string.IsNullOrEmpty(action.extra)) Note("Review", action.extra);
        }
        if (additions.Count == 0) return;
        var path = Path.Combine(home, "Actions.xml");
        var before = File.Exists(path) ? Read(path) : null;
        if (before != null)
        {
            var installed = LegacyProfile.Parse(before, "Actions");
            // Preserve unrecognised fields on existing definitions.
            var appended = LegacyProfile.Parse(SpecialActionImport.Serialize(additions), "Actions");
            installed.Root.Add(appended.Root.Elements("Action"));
            changes.Add(new(path, before, Xml(installed)));
        }
        else changes.Add(new(path, null, SpecialActionImport.Serialize(existing.Concat(additions))));
    }

    private void Merge(string file, string root, Action<XElement, XElement> merge)
    {
        var input = Path.Combine(source, file);
        if (!File.Exists(input)) return;
        var path = Path.Combine(home, file);
        var imported = LegacyProfile.Parse(Read(input), root);
        var before = File.Exists(path) ? Read(path) : null;
        var document = before == null ? new XDocument(new XElement(root)) : LegacyProfile.Parse(before, root);
        var original = new XElement(document.Root);
        merge(imported.Root, document.Root);
        if (!XNode.DeepEquals(original, document.Root)) changes.Add(new(path, before, Xml(document)));
    }

    private string Resolve(string name) => profileNames.GetValueOrDefault(name, name);

    private void MergeRules(XElement from, XElement to)
    {
        static string Key(XElement rule) => (string)rule.Attribute("path") + "\n" +
            (string)rule.Attribute("title") + "\n" + ((string)rule.Attribute("device") ?? "Any");
        var keys = to.Elements("Program").Select(Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var rule in from.Elements("Program").ToList())
        {
            string path = (string)rule.Attribute("path") ?? "";
            if (string.IsNullOrWhiteSpace(path) && string.IsNullOrWhiteSpace((string)rule.Attribute("title")))
            { Note("Skipped", "Auto Profiles.xml"); continue; }
            if (keys.Contains(Key(rule))) { Note("Kept", path); continue; }
            bool invalid = false;
            foreach (var slot in rule.Elements().Where(e => e.Name.LocalName.StartsWith("Controller", StringComparison.Ordinal)))
            {
                if (string.IsNullOrWhiteSpace(slot.Value) || slot.Value == AutoProfileEntity.NONE_STRING) continue;
                slot.Value = Resolve(slot.Value);
                if (!available.Contains(slot.Value)) { Note("Skipped", path + " → " + slot.Value); invalid = true; }
            }
            if (invalid) continue;
            using var reader = new XElement("Programs", new XElement(rule)).CreateReader();
            var dto = (AutoProfilesDTO)new XmlSerializer(typeof(AutoProfilesDTO)).Deserialize(reader);
            keys.Add(Key(rule));
            rules.Add(dto.programEntries.Single());
            to.Add(new XElement(rule));
            Note("Add", "Auto Profiles.xml → " + path);
        }
    }

    private void MergeLinks(XElement from, XElement to)
    {
        var keys = to.Elements().Select(e => e.Name.LocalName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in from.Elements())
        {
            string key = entry.Name.LocalName;
            string name = Resolve(entry.Value);
            if (entry.Name.Namespace != XNamespace.None || !key.StartsWith("MAC", StringComparison.Ordinal) ||
                key.Length <= 3 || !available.Contains(name)) { Note("Skipped", key + " → " + name); continue; }
            if (!keys.Add(key)) { Note("Kept", key); continue; }
            to.Add(new XElement(key, name));
            links.Add(key[3..], name);
            Note("Add", key + " → " + name);
        }
    }

    private void MergeDevices(XElement from, XElement to)
    {
        var keys = to.Elements("Controller").Select(x => (string)x.Attribute("Mac")).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in from.Elements("Controller"))
        {
            var mac = (string)entry.Attribute("Mac");
            if (string.IsNullOrWhiteSpace(mac) || entry.Elements().Any(e =>
                (e.Name.LocalName is "wheelCenterPoint" or "wheel90DegPointLeft" or "wheel90DegPointRight") &&
                (e.Value.Split(',') is not [var x, var y] || !int.TryParse(x, out _) || !int.TryParse(y, out _))))
            {
                Note("Skipped", "ControllerConfigs.xml → " + mac);
                continue;
            }
            if (!keys.Add(mac)) { Note("Kept", mac); continue; }
            to.Add(new XElement(entry));
            Note("Add", "ControllerConfigs.xml → " + mac);
        }
    }

    private void MergePreferences(XElement from, XElement to)
    {
        // Never import startup tasks, drivers, network listeners, executables or update settings.
        foreach (string key in new[] { "startMinimized", "minimizeToTaskbar", "CloseMinimizes", "ProfileChangedNotification", "FlashWhenLate" })
        {
            if (!bool.TryParse(from.Element(key)?.Value, out bool value)) continue;
            if (bool.TryParse(to.Element(key)?.Value, out bool current) && value == current) continue;
            preferences.Add(key, value);
            to.SetElementValue(key, value.ToString());
            Note("Review", key + " → " + value);
        }
    }

    internal void Commit()
    {
        if (committed || changes.Count == 0) throw new InvalidOperationException();
        foreach (var entry in changes) Verify(entry);
        foreach (var (name, bytes) in originals) LegacyProfile.Backup(home, name, bytes);
        BackupFolder = LegacyProfile.EnsureFolder(LegacyProfile.EnsureFolder(home, "Backups"),
            "Migration-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")[..8]);
        var staged = new List<(Change Entry, string Temp, string Backup)>();
        var written = new Stack<(Change Entry, string Backup)>();
        try
        {
            foreach (var entry in changes)
            {
                string directory = Path.GetDirectoryName(entry.Path);
                if (!directory.Equals(home, StringComparison.OrdinalIgnoreCase))
                    LegacyProfile.EnsureFolder(home, "Profiles");
                string temp = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
                string backup = Path.Combine(BackupFolder, Path.GetFileName(entry.Path));
                using var writer = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                staged.Add((entry, temp, backup));
                writer.Write(entry.After);
                writer.Flush(true);
            }
            foreach (var (entry, temp, backup) in staged)
            {
                Verify(entry);
                if (entry.Before == null) File.Move(temp, entry.Path);
                else File.Replace(temp, entry.Path, backup);
                written.Push((entry, backup));
            }
            committed = true;
        }
        catch
        {
            var failed = new List<string>();
            foreach (var (entry, backup) in written)
            {
                try
                {
                    if (!LegacyProfile.Read(entry.Path).AsSpan().SequenceEqual(entry.After))
                        failed.Add(entry.Path);
                    else if (entry.Before == null) File.Delete(entry.Path);
                    else File.Replace(backup, entry.Path, null);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
                { failed.Add(entry.Path); }
            }
            if (failed.Count != 0) throw new IOException(BackupFolder + "\n" + string.Join("\n", failed));
            throw;
        }
        finally
        {
            foreach (var (_, temp, _) in staged)
                try { File.Delete(temp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    private static void Verify(Change item)
    {
        if (item.Before == null ? File.Exists(item.Path) :
            !LegacyProfile.Read(item.Path).AsSpan().SequenceEqual(item.Before))
            throw new IOException(Label("Conflict") + " — " + item.Path);
    }

    internal void Publish(AutoProfileHolder holder)
    {
        if (!committed) throw new InvalidOperationException();
        if (additions.Count != 0) Global.AppendImportedActions(additions);
        foreach (var (serial, name) in links) Global.changeLinkedProfile(serial, name);
        foreach (var (key, value) in preferences)
        {
            switch (key)
            {
                case "startMinimized": Global.StartMinimized = value; break;
                case "minimizeToTaskbar": Global.MinToTaskbar = value; break;
                case "CloseMinimizes": Global.CloseMini = value; break;
                case "ProfileChangedNotification": Global.ProfileChangedNotification = value; break;
                case "FlashWhenLate": Global.FlashWhenLate = value; break;
            }
        }
        if (rules.Count != 0) new AutoProfilesDTO { programEntries = rules }.MapTo(holder);
    }
}
