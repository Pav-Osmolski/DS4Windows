using System;
using System.IO;
using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;

namespace DS4Windows;

// Schema 5 is shared by several forks. The writer version is a hint, never
// authority to change a profile, enable an action or launch a program.
internal static class LegacyProfile
{
    internal static bool IsLegacy(string writer, string schema, bool structured, bool legacyActions)
    {
        if (int.TryParse(schema, out int number) && number > Global.CONFIG_VERSION) return false;
        if (number is > 0 and < Global.CONFIG_VERSION) return true;
        if (Version.TryParse(writer, out var version)) return version.Major is >= 1 and <= 3;
        return !structured && legacyActions;
    }

    internal static XDocument Parse(byte[] bytes, string expected)
    {
        using var reader = XmlReader.Create(new MemoryStream(bytes), new XmlReaderSettings
        {
            XmlResolver = null, DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 16 * 1024 * 1024
        });
        var doc = XDocument.Load(reader);
        if (doc.Root?.Name != expected) throw new InvalidDataException($"Expected <{expected}>.");
        return doc;
    }

    internal static byte[] Read(string path)
    {
        RejectLink(path);
        using var input = File.OpenRead(path);
        if (input.Length > 16 * 1024 * 1024) throw new InvalidDataException(Path.GetFileName(path));
        var bytes = new byte[input.Length];
        input.ReadExactly(bytes);
        return bytes;
    }

    internal static void RejectLink(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException($"Cannot migrate a linked file or folder. {path}");
    }

    internal static string EnsureFolder(string parent, string name)
    {
        var folder = Directory.CreateDirectory(Path.Combine(parent, name)).FullName;
        RejectLink(folder);
        return folder;
    }

    internal static void BackupBeforeChange(string file)
    {
        if (!File.Exists(file)) return;
        byte[] data;
        try { data = Read(file); }
        catch (InvalidDataException ex) { throw new IOException("Cannot back up " + file, ex); }
        XElement root;
        try { root = Parse(data, "DS4Windows").Root; }
        catch (Exception e) when (e is XmlException or InvalidDataException)
        {
            // Even an unreadable original deserves a recovery copy.
            root = null;
        }
        if (root != null && !IsLegacy((string)root.Attribute("app_version"), (string)root.Attribute("config_version"),
                root.Element("ProfileActionNames") != null, root.Element("ProfileActions") != null)) return;
        var directory = Path.GetDirectoryName(Path.GetFullPath(file));
        var home = Path.GetFileName(directory).Equals("Profiles", StringComparison.OrdinalIgnoreCase)
            ? Path.GetDirectoryName(directory) ?? directory : directory;
        Backup(home, Path.GetFileName(file), data);
    }

    internal static void Backup(string home, string fileName, byte[] data)
    {
        string folder = EnsureFolder(EnsureFolder(home, "Backups"), "Legacy Profiles");
        // The same original can be saved repeatedly by the appearance editor.
        // A different original with the same name must not replace its backup.
        string digest = Convert.ToHexString(SHA256.HashData(data));
        string path = Path.Combine(EnsureFolder(folder, digest), Path.GetFileName(fileName));
        if (File.Exists(path))
        {
            if (!Read(path).AsSpan().SequenceEqual(data)) throw new IOException(path);
            return;
        }
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                output.Write(data);
                output.Flush(true);
            }
            File.Move(temp, path);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
