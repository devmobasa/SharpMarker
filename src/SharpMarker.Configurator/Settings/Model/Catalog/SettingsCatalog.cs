using SharpMarker.Config;
using ConfigTokens = global::SharpMarker.Config;
using LocalNames = SharpMarker.Configurator.SettingsCatalogNames;

namespace SharpMarker.Configurator.Model;

/// <summary>
/// The words Settings shows around the configuration: a description for each section and setting, and units. Keys are the
/// configuration's JSON names. A key without an entry still appears, with its caption alone.
/// </summary>
internal static partial class SettingsCatalog
{
    /// <summary>The colour names the configuration accepts, in the order Settings offers them.</summary>
    internal static readonly string[] ColorNames = ["red", "green", "blue", "yellow", "orange", "pink", "purple", "white", "black"];

    internal static string Title( string section, ConfiguratorText text ) =>
        section == UiLanguageNames.Section ? text.Interface.Title : text.Settings.Title( section );

    internal static string Caption( string key, ConfiguratorText text ) => text.Settings.Caption( key );

    internal static SectionText Group( string section, string group, SettingsText settings, SettingsStructureText structure )
    {
        if ( group == StructureNames.General && SettingsSections.PageOf( section ) != section )
        {
            return new( settings.Title( section ), settings.Description( section ) );
        }

        return structure.Groups[group];
    }

    internal static string SectionDescription( string section, ConfiguratorText text ) =>
        section == UiLanguageNames.Section ? text.Interface.Description : text.Settings.Description( section );

    internal static SettingText Setting( string section, string key, ConfiguratorText text )
    {
        if ( section == UiLanguageNames.Section && key == UiLanguageNames.Language )
        {
            return new( text.Interface.LanguageDescription, Label: text.Interface.LanguageLabel );
        }

        if ( ConfiguratorSettings.IsMonitorsCard( section, key ) )
        {
            return new( text.Editor.MonitorsNote, Label: text.Editor.MonitorsTitle );
        }

        return text.Settings.Setting( section, key );
    }

    internal static bool IsHelpSetting( string section, string key ) => section == TokenNames.Overlay &&
        key is HelpOverlayNames.FontSize or HelpOverlayNames.LineHeight or HelpOverlayNames.Padding or HelpOverlayNames.Background or
            HelpOverlayNames.BorderColor or HelpOverlayNames.BorderWidth or HelpOverlayNames.TextColor;

    /// <summary>Wayscriber's presenter_mode options, which the Overlay page gathers in a card of their own.</summary>
    internal static bool IsPresenterSetting( string section, string key ) =>
        section == TokenNames.Overlay &&
        (key.StartsWith( LocalNames.PresenterPrefix, StringComparison.Ordinal ) || key.StartsWith( LocalNames.TimerPrefix, StringComparison.Ordinal ));

    internal static bool IsStatusSetting( string section, string key ) => section == TokenNames.Overlay &&
        (StatusBarNames.Items.Any( item => item.Key == key && item.Item != StatusBarItem.ActiveOutput ) || IsStatusStyle( key ));

    internal static bool IsZoomSetting( string section, string key ) => section == TokenNames.Overlay &&
        key is ZoomPillNames.PositionKey or ZoomPillNames.FontSizeKey or ZoomPillNames.PaddingKey or ZoomPillNames.BackgroundKey or
            ZoomPillNames.TextKey or ZoomPillNames.FontFamilyKey or ZoomPillNames.OnlyWhenZoomedKey;

    private static bool IsStatusStyle( string key ) => key is StatusBarNames.InteractiveKey or StatusBarNames.PositionKey or StatusBarNames.FontSizeKey or
        StatusBarNames.FontFamilyKey or StatusBarNames.PaddingKey or StatusBarNames.DotRadiusKey or StatusBarNames.BackgroundKey or StatusBarNames.TextKey;

    /// <summary>The status bar's look: its corner, font, padding, dot and colours, not what it shows or whether it takes clicks.</summary>
    internal static bool IsStatusLook( string section, string key ) =>
        section == TokenNames.Overlay && IsStatusStyle( key ) && key != StatusBarNames.InteractiveKey;
}
