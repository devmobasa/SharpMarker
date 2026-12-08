using System.Collections.Frozen;

namespace SharpMarker.App;

/// <summary>Names of settings documents used in asynchronous save-result notices.</summary>
internal abstract class SettingsWriteText
{
    internal abstract IReadOnlyDictionary<SettingsWriteKind, string> Names { get; }
}

internal sealed class EnglishSettingsWriteText : SettingsWriteText
{
    internal EnglishSettingsWriteText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Names = new Dictionary<SettingsWriteKind, string>
        {
            [SettingsWriteKind.StyleLibrary] = transform( "Style library" ),
            [SettingsWriteKind.ToolbarPreferences] = transform( "Toolbar preferences" ),
            [SettingsWriteKind.OverlayPreferences] = transform( "Overlay preferences" ),
            [SettingsWriteKind.Configuration] = transform( "Configuration" ),
            [SettingsWriteKind.TourProgress] = transform( "Tour progress" ),
            [SettingsWriteKind.PaletteRecents] = transform( "Palette recents" )
        }.ToFrozenDictionary( );
    }

    internal override IReadOnlyDictionary<SettingsWriteKind, string> Names { get; }
}
