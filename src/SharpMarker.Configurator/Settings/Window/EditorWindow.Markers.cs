using Avalonia.Controls;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>Modified markers and resets: a dot and a reset button on each row that differs from its default, and the confirmed page resets.</summary>
public sealed partial class EditorWindow
{
    private ResetPrompt? _resetAll;

    private ResetPrompt ResetAll( )
    {
        _resetAll = new ResetPrompt( _text.Controls, EditorNames.ResetAll, _text.Editor.ResetAll, 4.5 * CompanionTheme.Unit,
            ( ) => SettingsDefaults.CountAll( Snapshot ),
            ( ) => Snapshot.Stamp, ApplyResetAll );

        ToolTip.SetTip( _resetAll.Trigger, _text.Editor.ResetAllHelp );

        return _resetAll;
    }

    /// <summary>One setting back to its default, in the draft only; from its own row, the focus moves to its control.</summary>
    private void ResetSetting( string section, string key, bool focusField = true )
    {
        if ( ToolbarLayoutSettings.IsItemsRow( section, key ) )
        {
            EditToolbarConfig( ToolbarGridModel.WithItemsReset );
            if ( focusField )
            {
                _toolbar?.FocusShowAll( );
            }

            return;
        }

        Edit( section, key, SettingsDefaults.DefaultOf( section, key )?.DeepClone( ) );
        if ( focusField && Generated( section )?.Field( key ) is { } field )
        {
            field.Focus( );
        }
    }

    private void ResetPage( string section )
    {
        _session.Document.Update( config => PreserveHiddenSettings( config, SettingsSections.ResetPage( config, section ),
            SettingsSections.OnPage( section ) ) );
        RefreshControls( );
        RefreshStatus( );
        FocusSelectedSection( );
    }

    private void ApplyResetAll( )
    {
        _session.Document.Update( config => PreserveHiddenSettings( config, new AppConfig( ), SettingsJson.Sections ) );
        Rebuild( );
        FocusSelectedSection( );
    }

    private AppConfig PreserveHiddenSettings( AppConfig original, AppConfig reset, IEnumerable<string> sections ) =>
        _platform.WindowsPreview ? WindowsPreviewSettings.PreserveHiddenSettings( original, reset, sections ) : reset;

    private void FocusSelectedSection( )
    {
        if ( _sections.SelectedItem is ListBoxItem item )
        {
            item.Focus( );
        }
    }

    /// <summary>Each page shows what differs from its defaults, its issues and its reset; the font issues and the save bar's Reset all follow.</summary>
    private void RefreshMarkers( )
    {
        foreach ( var page in _pages.Values )
        {
            page.Refresh( _session );
        }

        var issues = _session.Document.FontIssues;
        foreach ( var view in _issueViews )
        {
            view( issues );
        }

        _resetAll?.Refresh( );
        _changes.Refresh( _search.View is PaneView.Changed, RefreshSidebarName );
        RefreshCounts( );
    }

    /// <summary>Each folded card and each tab of the generated pages counts its changed settings, as the sidebar counts a section's.</summary>
    private void RefreshCounts( )
    {
        var changes = Snapshot.Changes;
        foreach ( var page in GeneratedPages )
        {
            page.RefreshCounts( changes );
        }
    }

    /// <summary>Takes back the question the window shows, whichever page or the save bar asked it: Escape and leaving the page do.</summary>
    private void WithdrawPrompts( ) => Questions.Of( this ).WithdrawAll( );
}
