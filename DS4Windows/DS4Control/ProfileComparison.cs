using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Serialization;
using DS4WinWPF.DS4Control.DTOXml;

namespace DS4Windows.DS4Control;

// A null file is reserved for factory settings. A saved profile called
// "Default" (or even "Factory defaults") is an ordinary, editable file.
internal sealed record ComparisonSource(string Name, string File);

internal sealed record ProfileDifference(string Key, string Left, string Right)
{
    internal bool Changed => Left != Right;
}

internal sealed class ProfileComparison
{
    private readonly SortedDictionary<string, string> settings = new(StringComparer.Ordinal);

    internal static ProfileComparison Read(ComparisonSource source, string[] actionNames)
    {
        if (source.File != null && new FileInfo(source.File).Length > 16 * 1024 * 1024)
            throw new InvalidDataException("Profile exceeds the browser's size limit.");
        var store = BackingStore.CreateComparisonStore();
        // Factory settings take the normal load round trip as well. For example,
        // motion-axis percentages are clamped when a new profile is first read.
        string xml = source.File == null ? store.SerializeProfile(0)
            : PreparedProfileLoad.ReadMigratedXml(source.File, out _);
        // Per-read events only. The shared serializer also serves live loads.
        // Do not classify a newer profile as a duplicate by losing unknown data.
        var events = new XmlDeserializationEvents
        {
            OnUnknownElement = (_, e) =>
            {
                if (e.Element.Name != ProfileAppearance.ElementName)
                    throw new InvalidDataException(e.Element.Name);
            },
            OnUnknownAttribute = (_, e) => throw new InvalidDataException(e.Attr.Name)
        };
        using var reader = XmlReader.Create(new StringReader(xml),
            new XmlReaderSettings { MaxCharactersInDocument = 16 * 1024 * 1024 });
        reader.MoveToContent();
        if (int.TryParse(reader.GetAttribute("config_version"), out int version) &&
            version > Global.CONFIG_VERSION)
            throw new InvalidDataException("Unsupported profile version.");
        var dto = (ProfileDTO)ProfileDTO.Serializer.Deserialize(reader, events);
        dto.DeviceIndex = 0;
        dto.ProfileActionNames = ProfileActionNames.Read(dto.ProfileActions,
            dto.ProfileActionNames, actionNames).ToArray();
        dto.MapTo(store);

        // Let the same mapper that saves profiles normalise defaults, enums,
        // legacy values and bindings. Root version attributes and comments
        // describe the file, not controller behaviour.
        var result = new ProfileComparison();
        var root = XElement.Parse(store.SerializeProfile(0));
        root.Element("ProfileActions")?.Remove(); // redundant legacy string
        // Custom binding serializers tolerate unknown controls and malformed
        // key codes. Never infer equality if a binding disappeared on import.
        if (source.File != null)
        {
            var original = XElement.Parse(xml);
            foreach (var control in original.Elements().Where(e => e.Name == "Control" || e.Name == "ShiftControl"))
            foreach (var kind in control.Elements())
            foreach (var binding in kind.Elements())
            {
                var saved = root.Element(control.Name)?.Element(kind.Name)?.Element(binding.Name);
                if (saved == null || binding.ElementsAfterSelf(binding.Name).Any())
                    throw new InvalidDataException("Unsupported or duplicate binding.");
            }
        }
        result.AddChildren(root, "");
        return result;
    }

    private void AddChildren(XElement parent, string prefix)
    {
        foreach (var group in parent.Elements().GroupBy(e => e.Name.LocalName))
        {
            int index = 0;
            foreach (var child in group)
            {
                // Index ordered collections, but never depend on XML field order.
                string key = prefix + group.Key;
                if (++index > 1) key += $" [{index}]";
                foreach (var attribute in child.Attributes().Where(a => !a.IsNamespaceDeclaration))
                    settings.Add(key + "/@" + attribute.Name.LocalName, attribute.Value);
                if (child.HasElements)
                    AddChildren(child, key + "/");
                else if (child.Value.Length != 0)
                    settings.Add(key, child.Value);
            }
        }
    }

    internal IEnumerable<ProfileDifference> Compare(ProfileComparison other) =>
        settings.Keys.Union(other.settings.Keys, StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .Select(key => new ProfileDifference(key, settings.GetValueOrDefault(key),
                other.settings.GetValueOrDefault(key)));

    internal IEnumerable<string> ReferencedProfiles =>
        new[] { "DualSenseMuteOnProfileName", "DualSenseMuteOffProfileName" }
            .Select(key => settings.GetValueOrDefault(key)).Where(name => !string.IsNullOrEmpty(name));

    private sealed class SettingsComparer : IEqualityComparer<ProfileComparison>
    {
        public bool Equals(ProfileComparison x, ProfileComparison y) =>
            x.settings.SequenceEqual(y.settings);

        public int GetHashCode(ProfileComparison obj)
        {
            var hash = new HashCode();
            foreach (var pair in obj.settings)
            {
                hash.Add(pair.Key);
                hash.Add(pair.Value);
            }
            return hash.ToHashCode();
        }
    }

    internal static ComparisonScan Scan(IEnumerable<ComparisonSource> sources,
        string[] actionNames, CancellationToken cancellation)
    {
        var loaded = new Dictionary<ComparisonSource, ProfileComparison>();
        var skipped = new List<string>();
        foreach (var source in sources)
        {
            cancellation.ThrowIfCancellationRequested();
            try
            {
                loaded[source] = Read(source, actionNames);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException and not OperationCanceledException)
            {
                // One damaged file must not prevent the rest of a library being checked.
                skipped.Add(source.Name);
            }
        }
        var duplicates = loaded.Where(pair => pair.Key.File != null)
            .GroupBy(pair => pair.Value, pair => pair.Key, new SettingsComparer())
            .Where(group => group.Count() > 1).Select(group => group.ToArray()).ToArray();
        return new ComparisonScan(loaded, duplicates, skipped);
    }
}

internal sealed record ComparisonScan(
    IReadOnlyDictionary<ComparisonSource, ProfileComparison> Loaded,
    ComparisonSource[][] Duplicates, IReadOnlyList<string> Skipped);
