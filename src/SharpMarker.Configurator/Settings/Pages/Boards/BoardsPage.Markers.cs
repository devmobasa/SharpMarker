using System.Globalization;
using Avalonia.Controls;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>The Boards page's modified markers and resets for its start board, board limit and switches, and opening a result on the page.</summary>
internal sealed partial class BoardsPage
{
    private static readonly BoardsConfig Defaults = new( );

    private static readonly string DefaultMaxCount = Defaults.MaxCount.ToString( CultureInfo.InvariantCulture );

    private readonly Dictionary<string, SettingMarker> _markers = [];

    private readonly NumericUpDown _maxCount = new( );

    /// <summary>The page's reset: its settings back to their defaults. Templates are the user's own content and stay.</summary>
    internal ResetPrompt Reset { get; }

    /// <summary>Shows the dot and reset button on the settings that differ from their defaults, and enables the page reset.</summary>
    internal void RefreshMarkers( )
    {
        var boards = _document.Config.Boards;
        _markers[BoardKeys.Start].Show( BoardSettings.IsModified( BoardKeys.Start, boards ) );
        _markers[BoardKeys.MaxCount].Show( BoardSettings.IsModified( BoardKeys.MaxCount, boards ) );
        RefreshSwitchMarkers( boards );
        Reset.Refresh( );
        DismissWhenEdited( );
        WithdrawWhenEdited( );
        RefreshGallery( );
    }

    /// <summary>
    /// Brings a setting row, or the card of the template with this id, into view, focuses its first field and highlights it. A key that
    /// names neither is ignored.
    /// </summary>
    internal void Reveal( string key )
    {
        if ( key == BoardKeys.Start )
        {
            RevealRow( BoardKeys.Start, _start );
        }
        else if ( key == BoardKeys.MaxCount )
        {
            RevealRow( BoardKeys.MaxCount, _maxCount );
        }
        else if ( !RevealSwitch( key ) && _entries.Find( entry => entry.Id == key ) is { } found )
        {
            Select( found );
            PageScroll.BringIntoView( found.View );
            found.Focus( );
            RowSpotlight.Show( found.View );
        }
    }

    private ResetPrompt PageReset( ) => new( _text.Controls, EditorNames.ResetPage( ConfiguratorSections.Boards ), _text.Editor.ResetPage,
        SettingsTheme.ControlHeight,
        ( ) => BoardSettings.CountModified( _document.Config.Boards ), ( ) => SettingsDefaults.Stamp( _document.Config ), ResetPage );

    private void RevealRow( string key, Control control )
    {
        if ( _markers[key].Row is not { } row )
        {
            return;
        }

        PageScroll.BringIntoView( row );
        SettingFocus.Focus( control );
        RowSpotlight.Show( row );
    }

    private void ResetStart( )
    {
        Update( boards => boards with { Start = Defaults.Start } );
        ShowStart( );
        _start.Focus( );
    }

    private void ResetMaxCount( )
    {
        Update( boards => boards with { MaxCount = Defaults.MaxCount } );
        _maxCount.Value = Defaults.MaxCount;
        _maxCount.Focus( );
    }

    private void ResetPage( )
    {
        _document.Update( config => SettingsDefaults.Reset( config, ConfiguratorSections.Boards ) );
        ShowStart( );
        _maxCount.Value = Defaults.MaxCount;
        ShowSwitches( );
        _changed( );
        _start.Focus( );
    }
}
