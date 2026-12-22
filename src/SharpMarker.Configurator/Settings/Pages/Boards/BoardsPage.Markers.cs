using System.Globalization;
using Avalonia.Controls;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>The Boards page's modified markers and resets for its start board, numbers and switches, and opening a result on the page.</summary>
internal sealed partial class BoardsPage
{
    private static readonly BoardsConfig Defaults = new( );

    private readonly Dictionary<string, SettingMarker> _markers = [];

    /// <summary>The number boxes, by the key of the setting each edits.</summary>
    private readonly Dictionary<string, NumericUpDown> _numbers = [];

    /// <summary>The page's reset: its settings back to their defaults. Templates are the user's own content and stay.</summary>
    internal ResetPrompt Reset { get; }

    /// <summary>Shows the dot and reset button on the settings that differ from their defaults, and enables the page reset.</summary>
    internal void RefreshMarkers( )
    {
        var boards = _document.Config.Boards;
        _markers[BoardKeys.Start].Show( BoardSettings.IsModified( BoardKeys.Start, boards ) );
        foreach ( var key in _numbers.Keys )
        {
            _markers[key].Show( BoardSettings.IsModified( key, boards ) );
        }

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
            RevealRow( key, _start );
        }
        else if ( _numbers.TryGetValue( key, out var number ) )
        {
            RevealRow( key, number );
        }
        else if ( !RevealSwitch( key ) && _entries.Find( entry => entry.Id == key ) is { } found )
        {
            Select( found );
            PageScroll.BringIntoView( found.View );
            found.Focus( onProblem: true );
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

    private void ResetNumber( NumericUpDown number, BoardSetting setting )
    {
        var standard = Number( setting, Defaults );
        Update( boards => setting.Write( boards, standard ) );
        number.Value = standard;
        number.Focus( );
    }

    private static int Number( BoardSetting setting, BoardsConfig boards ) => ( int ) setting.Read( boards )!;

    private void ResetPage( )
    {
        _document.Update( config => SettingsDefaults.Reset( config, ConfiguratorSections.Boards ) );
        ShowStart( );
        foreach ( var (key, number) in _numbers )
        {
            number.Value = Number( BoardSettings.Of( key ), Defaults );
        }

        ShowSwitches( );
        _changed( );
        _start.Focus( );
    }
}
