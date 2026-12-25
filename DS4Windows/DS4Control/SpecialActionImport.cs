using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Serialization;
using DS4WinWPF.DS4Control.DTOXml;

namespace DS4Windows;

internal static class SpecialActionImport
{
    internal static List<SpecialAction> Read(Stream source)
    {
        using var reader = XmlReader.Create(source, new XmlReaderSettings {
            DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 2 * 1024 * 1024 });
        var dto = (ActionsDTO)new XmlSerializer(typeof(ActionsDTO)).Deserialize(reader);
        if (dto.actionSerializers.Count == 0 || dto.actionSerializers.Count > 512)
            throw new InvalidDataException("Choose an Actions.xml file containing 1 to 512 actions.");
        foreach (var action in dto.actionSerializers)
        {
            if (action == null || string.IsNullOrWhiteSpace(action.Name) || action.Name.Length > 128 ||
                string.IsNullOrWhiteSpace(action.Trigger) || action.Trigger.Length > 1024 || action.Details == null || action.Details.Length > 65536 ||
                !double.IsFinite(action.Delay) || action.Delay < 0 || action.Delay > 60)
                throw new InvalidDataException("An imported action has invalid or oversized fields.");
        }
        var temporary = new BackingStore();
        temporary.actions.Clear();
        dto.MapTo(temporary);
        if (temporary.actions.Count != dto.actionSerializers.Count || temporary.actions.Any(a =>
            a.typeID == SpecialAction.ActionTypeId.None || !a.HasTrigger || a.trigger.Contains(DS4Controls.None)))
            throw new InvalidDataException("The file contains an unsupported action or trigger.");
        if (temporary.actions.Any(a => a.typeID == SpecialAction.ActionTypeId.Key &&
            !ushort.TryParse(a.details, out _)))
            throw new InvalidDataException("An imported key action has an invalid key code.");
        return temporary.actions;
    }

    internal sealed record Plan(List<SpecialAction> Additions, List<string> Renamed);

    internal static Plan Prepare(Stream source, IReadOnlyList<SpecialAction> existing,
        IEnumerable<string> assignedNames = null)
    {
        return Prepare(Read(source), existing, assignedNames);
    }

    private static bool Equivalent(SpecialAction a, SpecialAction b) =>
        a != null && a.type == b.type && a.controls == b.controls && a.details == b.details &&
        a.extra == b.extra && a.delayTime == b.delayTime && a.keyType == b.keyType;

    internal static Plan Prepare(List<SpecialAction> incoming, IReadOnlyList<SpecialAction> existing,
        IEnumerable<string> assignedNames = null, bool reuseImported = false)
    {
        var used = existing.Select(a => a.name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        // Never give a conflict the original name of a later action in the file.
        var reserved = incoming.Select(a => a.name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (assignedNames != null) reserved.UnionWith(assignedNames);
        var additions = new List<SpecialAction>();
        var renamed = new List<string>();
        foreach (var action in incoming)
        {
            string original = action.name;
            if (!used.Add(original))
            {
                // Assignments use exact, case-sensitive names. Never replace a
                // different program, macro, trigger or key with the same name.
                var match = existing.Concat(additions).FirstOrDefault(a => a.name == original);
                if (Equivalent(match, action)) continue;

                int suffix = 1;
                bool reused = false;
                do
                {
                    string ending = " (imported " + suffix++ + ")";
                    int length = Math.Min(original.Length, 128 - ending.Length);
                    if (char.IsHighSurrogate(original[length - 1])) length--;
                    action.name = original[..length] + ending;
                    if (reuseImported && !incoming.Any(a => a != action && a.name == action.name) &&
                        Equivalent(existing.FirstOrDefault(a => a.name == action.name), action))
                    {
                        reused = true;
                        break;
                    }
                } while (reserved.Contains(action.name) || !used.Add(action.name));
                if (reused) continue;
                renamed.Add(action.name);
            }
            additions.Add(action);
        }
        return new Plan(additions, renamed);
    }

    internal static byte[] Serialize(IEnumerable<SpecialAction> actions)
    {
        var store = new BackingStore();
        store.actions.Clear();
        store.actions.AddRange(actions);
        var dto = new ActionsDTO();
        dto.MapFrom(store);
        using var stream = new MemoryStream();
        using (var writer = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true }))
            new XmlSerializer(typeof(ActionsDTO)).Serialize(writer, dto);
        return stream.ToArray();
    }

    internal static void SaveMerged(string path, IEnumerable<SpecialAction> existing, IEnumerable<SpecialAction> imported)
    {
        byte[] bytes = Serialize(existing.Concat(imported));
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(true);
            }
            if (File.Exists(path)) File.Replace(temporary, path, path + ".before-import-" + Guid.NewGuid().ToString("N") + ".bak");
            else File.Move(temporary, path);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
