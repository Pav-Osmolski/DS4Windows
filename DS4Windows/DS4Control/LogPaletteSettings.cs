using System.Xml.Serialization;

namespace DS4Windows;

// Store stable identifiers per effective theme. Follow Windows uses the same
// Light and Dark choices as switching manually. High contrast stays native.
public sealed record LogPaletteSettings
{
    [XmlAttribute] public string Light { get; set; }
    [XmlAttribute] public string Dark { get; set; }
    [XmlAttribute] public string Graphite { get; set; }
    [XmlAttribute] public string Paper { get; set; }
    [XmlAttribute] public string Midnight { get; set; }

    internal string Get(AppThemeChoice theme) => theme switch
    {
        AppThemeChoice.Light => Light,
        AppThemeChoice.Dark => Dark,
        AppThemeChoice.Graphite => Graphite,
        AppThemeChoice.Paper => Paper,
        AppThemeChoice.Midnight => Midnight,
        _ => null
    };

    internal void Set(AppThemeChoice theme, string id)
    {
        switch (theme)
        {
            case AppThemeChoice.Light: Light = id; break;
            case AppThemeChoice.Dark: Dark = id; break;
            case AppThemeChoice.Graphite: Graphite = id; break;
            case AppThemeChoice.Paper: Paper = id; break;
            case AppThemeChoice.Midnight: Midnight = id; break;
        }
    }
}
