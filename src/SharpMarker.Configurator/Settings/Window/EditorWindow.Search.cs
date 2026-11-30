using System.Collections.Immutable;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator;

/// <summary>Opening a search result: its section, its row scrolled into view and spotlit; and the window's first focus and shortcuts.</summary>
public sealed partial class EditorWindow
{
    /// <summary>The search index, which the search controller builds once for what it names; tests read it.</summary>
    internal ImmutableArray<SearchResult> SearchIndex => _search.Index;

    /// <summary>Whether the desktop asks for reduced motion, which turns the spotlight's fade into a still outline from the next reveal.</summary>
    internal void ApplyReducedMotion( bool reduced )
    {
        RowSpotlight.Of( this ).ReducedMotion = reduced;
        _desktopMotionReduced = reduced;
        foreach ( var preview in _chromePreviews )
        {
            preview.Refresh( );
        }
    }

    /// <summary>
    /// The first focus, when the window is shown and usable: the search box, with its caret after any launch text, so typing searches
    /// at once; an explicit field target focuses and reveals that setting instead. The app opens the window disabled and enables it
    /// once the files have loaded, so this runs on opening and again on enabling, and only the first call that finds both does anything.
    /// </summary>
    private void FocusOnOpen( )
    {
        if ( _focusedOnOpen || !IsVisible || !IsEnabled )
        {
            return;
        }

        _focusedOnOpen = true;
        if ( _startupField is { } target )
        {
            UpdateLayout( );
            if ( RevealSetting( target.Section, target.Key ) )
            {
                return;
            }
        }

        _search.FocusAtEnd( );
    }

    /// <summary>
    /// Opens a result, keeping the query for Back: shows its section, scrolls its row into view, focuses its control and spotlights it.
    /// </summary>
    private void OpenResult( SearchResult result )
    {
        _sidebar.Reveal( SidebarItem( SettingsSections.PageOf( result.Section ) ) );
        _section = SettingsSections.PageOf( result.Section );
        _search.Go( new PaneEvent.ResultOpened( result, _page.Offset ) );
        ShowPage( );
        UpdateLayout( );
        Reveal( result );
    }

    private void Reveal( SearchResult result )
    {
        switch ( result.Kind )
        {
            case SearchKind.Group:
                RevealCard( result.Section, result.Key );

                break;
            case SearchKind.Action:
            case SearchKind.LibraryAction:
                RevealAction( result );

                break;
            case SearchKind.Command:
                Bindings?.Reveal( new CommandId( result.Key ) );

                break;
            case SearchKind.Template:
                Boards?.Reveal( result.Key );

                break;
            case SearchKind.Palette or SearchKind.Slot or SearchKind.Preset:
                Presets?.Reveal( result.Key );

                break;
            case SearchKind.Layout:
                Generated( ToolbarLayoutSettings.Section )?.ShowTabOf( StructureNames.Appearance );
                _toolbar?.RevealLayout( result.Key );

                break;
            case SearchKind.Setting:
                RevealSetting( result.Section, result.Key );

                break;
            default:
                // A whole section has no row to spotlight; the sidebar holds scopes while the query is kept, so Back takes focus.
                _search.FocusBack( );

                break;
        }
    }

    /// <summary>A card a result names: the Colour profiles page shows its active profile, a generated page its card.</summary>
    private void RevealCard( string section, string group )
    {
        if ( section == RenderProfileNames.Section )
        {
            _pages.GetValueOrDefault( section )?.Reveal( RenderProfileNames.ActiveKey );

            return;
        }

        Generated( section )?.RevealCard( group );
    }

    private void RevealAction( SearchResult result )
    {
        switch ( result.Section )
        {
            case ConfiguratorSections.Presets:
                Presets?.Reveal( result.Key );

                break;
            case SettingNames.Session:
                _savedSessionsCard?.RevealClearTools( );

                break;
            default:
                Bindings?.RevealShapeSuggestions( );

                break;
        }
    }

    private bool RevealSetting( string section, string key )
    {
        if ( !SettingSupported( section, key ) )
        {
            return false;
        }

        if ( section == ConfiguratorSections.Diagnostics )
        {
            return _pages.GetValueOrDefault( section )?.Reveal( key ) == true;
        }

        if ( RevealPreview( section, key ) )
        {
            return true;
        }

        if ( ConfiguratorSettings.IsMonitorsCard( section, key ) )
        {
            Generated( section )?.ShowTabOf( StructureNames.Monitors );
            _monitors.Card?.Reveal( );

            return _monitors.Card is not null;
        }

        if ( !_pages.ContainsKey( section ) || !ConfiguratorSettings.HasRow( section, key ) )
        {
            return false;
        }

        if ( section == ToolbarLayoutSettings.Section && ToolbarLayoutSettings.Rows.Any( row => row.Key == key ) )
        {
            Generated( section )?.ShowTabOf( StructureNames.Appearance );

            return _toolbar?.RevealLayout( key ) == true;
        }

        return _pages[section].Reveal( key );
    }

    /// <summary>The platform's command modifier with F focuses search, with S saves eligible edits. Escape withdraws the question asked.</summary>
    private void OnShortcut( object? sender, KeyEventArgs args )
    {
        if ( SettingsShortcuts.IsCommandShortcut( args, SettingsShortcuts.FindKey ) )
        {
            args.Handled = true;
            _search.Focus( );
        }
        else if ( SettingsShortcuts.IsCommandShortcut( args, Key.S ) )
        {
            args.Handled = true;
            SaveWithShortcut( );
        }
        else if ( args.Key == Key.Escape && Questions.Of( this ).IsAsking )
        {
            args.Handled = true;
            WithdrawPrompts( );
        }
    }

    /// <summary>The Save button's action, for the keyboard: nothing when there is nothing to save or the save gate refuses.</summary>
    private void SaveWithShortcut( )
    {
        if ( IsDirty && CanSave( SaveScope.Both ) )
        {
            _ = SaveAsync( new SaveRequest( ) );
        }
    }
}

internal static class SettingsShortcuts
{
    internal const Key FindKey = Key.F;

    private static KeyModifiers? CommandModifier => Application.Current?.PlatformSettings?.HotkeyConfiguration.CommandModifiers;

    internal static bool IsCommandShortcut( KeyEventArgs args, Key key ) => args.Key == key && args.KeyModifiers == CommandModifier;

    internal static string FindHint( ) => $"{(CommandModifier == KeyModifiers.Meta ? "Cmd" : "Ctrl")}+{FindKey}";
}
