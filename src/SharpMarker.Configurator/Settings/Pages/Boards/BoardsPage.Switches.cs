using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// The Boards page's switches, as Wayscriber's: making boards for an empty slot, moving boards with Space+drag and showing Moved. Each is a
/// row with its modified marker and reset, found by search and reset with the page like the start board and the board limit.
/// </summary>
internal sealed partial class BoardsPage
{
    private readonly Dictionary<string, (CheckBox Check, Func<BoardsConfig, bool> Read)> _switches = [];

    /// <summary>The switch rows, each bound to its setting in the board settings' one list.</summary>
    private IEnumerable<Border> SwitchRows( ) => BoardSettings.Switches.Select( setting =>
        SwitchRow( setting.Key, boards => ( bool ) setting.Read( boards )!, ( boards, on ) => setting.Write( boards, on ) ) );

    private Border SwitchRow( string key, Func<BoardsConfig, bool> read, Func<BoardsConfig, bool, BoardsConfig> write )
    {
        var check = new CheckBox
        {
            IsChecked = read( _document.Config.Boards ),
            Theme = CompanionTheme.Kit.Switch,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        check.PropertyChanged += ( _, args ) =>
        {
            if ( args.Property == ToggleButton.IsCheckedProperty && !_quiet.IsRunning && check.IsChecked is { } on && on != read( _document.Config.Boards ) )
            {
                Update( boards => write( boards, on ) );
            }
        };

        _switches[key] = (check, read);
        var shown = read( Defaults ) ? _text.Controls.On : _text.Controls.Off;

        return Row( key, check, shown, ( ) =>
        {
            Update( boards => write( boards, read( Defaults ) ) );
            ShowSwitches( );
            check.Focus( );
        } );
    }

    /// <summary>Each switch as the configuration has it, without writing it back.</summary>
    private void ShowSwitches( ) => _quiet.Run( CheckSwitches );

    private void CheckSwitches( )
    {
        foreach ( var (check, read) in _switches.Values )
        {
            check.IsChecked = read( _document.Config.Boards );
        }
    }

    private void RefreshSwitchMarkers( BoardsConfig boards )
    {
        foreach ( var (key, (_, read)) in _switches )
        {
            _markers[key].Show( read( boards ) != read( Defaults ) );
            var prerequisite = SettingsCatalog.Structure( ConfiguratorSections.Boards, key ).Requires;
            if ( prerequisite is not null && _switches.TryGetValue( prerequisite, out var parent ) && _markers[key].Row is { } row )
            {
                row.Opacity = parent.Read( boards ) ? 1 : StructureNames.InactiveOpacity;
            }
        }
    }

    private bool RevealSwitch( string key )
    {
        if ( !_switches.TryGetValue( key, out var found ) )
        {
            return false;
        }

        RevealRow( key, found.Check );

        return true;
    }
}
