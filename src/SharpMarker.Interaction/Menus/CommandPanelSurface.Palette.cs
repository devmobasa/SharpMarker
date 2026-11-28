using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;

namespace SharpMarker.Interaction.Menus;

internal sealed partial class CommandPanelSurface
{
    private const int RecentLimit = 5;

    private readonly Dictionary<int, string> _paletteFooters = [];

    private readonly Dictionary<int, string> _paletteDetails = [];

    private bool Grouped => Id.Value is SurfaceNames.Help or SurfaceNames.Palette;

    private ImmutableArray<CommandPanelRow> PaletteEntries( )
    {
        if ( _step is not null || !string.IsNullOrWhiteSpace( _query ) )
        {
            return SearchEntries( );
        }

        _results.Clear( );
        EnsureEntities( );
        var builder = ImmutableArray.CreateBuilder<CommandPanelRow>( );
        var used = new HashSet<CommandId>( );
        if ( _app.SelectionCount > 0 )
        {
            AddCommandResults( builder, SelectionRows( ), GroupTitle( PaletteKind.Selection ), used );
        }

        AddResultGroup( builder, PaletteKind.Pages, RecentPageRows( ), capped: false, _app.UiText.CommandPanel.RecentPages );
        AddPaletteGroup( builder, used, _app.UiText.CommandPanel.Recent, _app.Recent.Take( RecentLimit ).Select( id => _app.Commands.Get( id.Value ) ) );
        var suggested = LocalNames.Suggestions
            .Select( name => _app.Commands.Get( name ) )
            .Where( command => _app.Availability( command.Name ).Available );
        AddPaletteGroup( builder, used, _app.UiText.CommandPanel.Suggested, suggested );
        AddPaletteGroup( builder, used, _app.UiText.CommandPanel.AllCommands, _rows );

        return builder.ToImmutable( );
    }

    /// <summary>The pages just left, as their usual rows, so each says which board it is on.</summary>
    private PaletteResult[] RecentPageRows( )
    {
        var pages = _entities.Where( row => row.Kind == PaletteKind.Pages ).ToDictionary( row => row.Value! );
        var rows = _app.RecentPages.Take( LocalNames.RecentPageLimit ).Select( page => pages[page] );

        return [.. rows];
    }

    private void AddPaletteGroup( ImmutableArray<CommandPanelRow>.Builder rows, HashSet<CommandId> used,
        string title, IEnumerable<CommandDef> commands )
    {
        var heading = false;
        foreach ( var command in commands.Where( IsListedPaletteCommand ) )
        {
            if ( !used.Add( command.Id ) )
            {
                continue;
            }

            if ( !heading )
            {
                rows.Add( new( title, null ) );
                heading = true;
            }

            rows.Add( new( title, command ) );
        }
    }

    private void RefreshPaletteRows( )
    {
        _paletteFooters.Clear( );
        _paletteDetails.Clear( );
    }

    private void PreparePaletteRow( int index )
    {
        if ( Id.Value != SurfaceNames.Palette || _paletteDetails.ContainsKey( index ) || _help[index].Command is not { } command )
        {
            return;
        }

        _paletteDetails[index] = PaletteDetail( command );

        // A result row carries a palette command, whose shortcut is not the row's to change.
        if ( !_results.ContainsKey( index ) )
        {
            _paletteFooters[index] = CommandFooter( command );
        }
    }

    /// <summary>What a command row offers: its shortcut actions, or the step's keys, with Ctrl+, where the command has a setting.</summary>
    private string CommandFooter( CommandDef command )
    {
        var keys = _app.Commands.Bindings( command.Id );
        var defaults = DefaultShortcuts( command );
        var footer = _app.UiText.CommandPanel.PaletteActions( command.Specification.Bindable, ModifiedBindings( command ), !keys.IsEmpty, defaults );
        if ( _step is not null && _scope == PaletteKind.Commands )
        {
            footer = _app.UiText.CommandPanel.StepKeys;
        }

        if ( PaletteSource.Setting( command.Name ) is not null )
        {
            footer = _app.UiText.CommandPanel.SettingHint( footer );
        }

        return footer;
    }

    private string DefaultShortcuts( CommandDef command )
    {
        if ( command.Specification.DefaultBindings.IsEmpty )
        {
            return _app.UiText.CommandPanel.NotBound;
        }

        return string.Join( _app.UiText.CommandPanel.DefaultShortcutSeparator, command.Specification.DefaultBindings );
    }

    private bool ModifiedBindings( CommandDef command )
    {
        var keys = _app.Commands.Bindings( command.Id ).Select( chord => chord.Chord );
        var defaults = command.Specification.DefaultBindings.Select( value => KeyChordParser.TryParse( value, out var chord, out _ ) ? chord.Chord : default );

        return !keys.SequenceEqual( defaults );
    }

    private string PaletteDetail( CommandDef command )
    {
        var live = _app.LiveValue( command.Name );
        if ( live is not null )
        {
            return live;
        }

        if ( string.IsNullOrWhiteSpace( _query ) && _app.Recent.Contains( command.Id ) )
        {
            return _app.UiText.CommandPanel.Recent;
        }

        return command.Category;
    }

    private int CommandIndex( string? name )
    {
        for ( var index = 0; index < _help.Length; index++ )
        {
            if ( _help[index].Command?.Name == name )
            {
                return index;
            }
        }

        return -1;
    }
}

file static class LocalNames
{
    internal const int RecentPageLimit = 3;

    internal static readonly string[] Suggestions =
    [
        CommandNames.CaptureRegionInteractive, CommandNames.CopyTextFromScreen, CommandNames.ToggleWhiteboard,
        CommandNames.TogglePresenterMode, CommandNames.ClearCanvas, CommandNames.Undo
    ];
}
