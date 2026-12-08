using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;

namespace SharpMarker.Interaction.Menus;

internal sealed partial class CommandPanelSurface
{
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

        var pages = PaletteSource.RecentPageRows( _entities, _app.RecentPages );
        AddResultGroup( builder, PaletteKind.Pages, pages, capped: false, _app.UiText.CommandPanel.RecentPages );
        AddPaletteGroup( builder, used, _app.UiText.CommandPanel.Recent, _app.Recent.Select( id => _app.Commands.Get( id.Value ) ) );
        var suggested = LocalNames.Suggestions
            .Select( name => _app.Commands.Get( name ) )
            .Where( command => _app.Availability( command.Name ).Available );
        AddPaletteGroup( builder, used, _app.UiText.CommandPanel.Suggested, suggested );
        AddPaletteGroup( builder, used, _app.UiText.CommandPanel.AllCommands, _rows );

        return builder.ToImmutable( );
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

    private string PaletteFooter( )
    {
        var text = _app.UiText.CommandPanel;
        if ( Count == 0 )
        {
            return CommandPanelText.JoinHints( text.NoMatches, _activeStep is null ? text.CloseKey : text.BackKey );
        }

        var result = _results.GetValueOrDefault( _focus );
        var command = RowCommand( _focus );
        var reason = DisabledReason( );
        var choose = result is null ? command is not null && IsStepCommand( command ) : result.More;
        var primary = reason ?? (choose ? text.ChooseKey : text.RunKey);
        var field = PaletteSource.Setting( _step ) ?? PaletteSource.Setting( command );
        var secondary = field is not null ? text.ShowSetting : RebindOrBack( result is null ? command : null );

        return CommandPanelText.JoinHints( primary, secondary );
    }

    private string RebindOrBack( string? command ) => command switch
    {
        not null when _app.Commands.Get( command ).Specification.Bindable => _app.UiText.CommandPanel.RebindKey,
        _ when _activeStep is not null => _app.UiText.CommandPanel.BackKey,
        _ => _app.UiText.CommandPanel.CloseKey
    };

    private string PaletteDetail( CommandDef command )
    {
        var live = _app.LiveValue( command.Name, _entities );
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
    internal static readonly string[] Suggestions =
    [
        CommandNames.CaptureRegionInteractive, CommandNames.CopyTextFromScreen, CommandNames.ToggleWhiteboard,
        CommandNames.TogglePresenterMode, CommandNames.ClearCanvas, CommandNames.Undo
    ];
}

internal sealed record PaletteStep( string Command, PaletteKind? Scope, string Title, PaletteStep? Parent, string Query, int Focus, int Scroll );
