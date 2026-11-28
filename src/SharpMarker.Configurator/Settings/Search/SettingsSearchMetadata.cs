using SharpMarker.Config;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator;

/// <summary>Canonical metadata supplied by catalogue composition for English search beside the selected display text.</summary>
public sealed record SettingsSearchMetadata(
    InterfaceText Interface, SettingsText Settings, BoardsEditorText Boards, SettingsSearchText Search,
    PresetsText Presets, ToolbarLayoutsText ToolbarLayouts, ConfigurationChoicesText ConfigurationChoices, StylePreviewText Previews,
    DiagnosticsText Diagnostics, SettingsStructureText Structure, DragShortcutText Drags, SavedSessionsText SavedSessions )
{
    internal static SectionText Diagnostic( DiagnosticsText text, string key ) => key switch
    {
        DiagnosticsNames.CommandsKey => text.CommandsSearch,
        DiagnosticsNames.PerformanceKey => text.PerformanceSearch,
        _ => text.SummarySearch
    };

    internal static SectionText Preview( StylePreviewText text ) => new( text.Title, text.Help );

    internal SectionText Section( string section )
    {
        if ( section == UiLanguageNames.Section )
        {
            return new( Interface.Title, Interface.Description );
        }

        return new( Settings.Title( section ), Settings.Description( section ) );
    }

    internal (string Label, string Description) Setting( string section, string key )
    {
        if ( section == UiLanguageNames.Section && key == UiLanguageNames.Language )
        {
            return (Interface.LanguageLabel, Interface.LanguageDescription);
        }

        var metadata = Settings.Setting( section, key );

        return (metadata.Label ?? Settings.Caption( key ), metadata.Description);
    }
}
