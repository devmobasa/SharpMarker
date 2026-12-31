using System.Collections.Immutable;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction.Commands;
using Wayscriber.Interaction.Localization;
using Wayscriber.Interaction.Names;
using Wayscriber.Interaction.Runtime.Core;

namespace Wayscriber.Interaction.Menus;

internal sealed partial class CommandPanelSurface
{
    private const int ResultLimit = 5;

    private ImmutableArray<PaletteResult> _entities;

    private string[] _resultWords = [];

    private PaletteSources _lastSources;

    private readonly Dictionary<int, PaletteResult> _results = [];

    private readonly Dictionary<PaletteResult, PalettePreview?> _previews = [];

    private ImmutableArray<CommandPanelRow> SearchEntries( )
    {
        EnsureEntities( );
        _resultWords = Typed.Split( ' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries );
        var rows = ImmutableArray.CreateBuilder<CommandPanelRow>( );
        _results.Clear( );
        if ( StepCommand is not null )
        {
            AddStepResults( rows );

            return rows.ToImmutable( );
        }

        var exact = PaletteExactNames.Find( Typed, _rows.Select( command => command.Label ), _entities );
        var groups = _entities.Where( MatchesResult ).GroupBy( row => row.Kind ).ToArray( );
        foreach ( var group in groups.Where( group => group.Any( exact.Contains ) ) )
        {
            AddResultGroup( rows, group.Key, [.. group.Where( exact.Contains ).OrderBy( row => row.Current ), .. group.Except( exact )], capped: true );
        }

        var used = new HashSet<CommandId>( );
        if ( _app.SelectionCount > 0 )
        {
            var selection = SelectionRows( );
            AddCommandResults( rows, selection, GroupTitle( PaletteKind.Selection ), used );
        }

        AddCommandResults( rows, _rows, GroupTitle( PaletteKind.Commands ), used );
        foreach ( var group in groups.Where( group => !group.Any( exact.Contains ) ) )
        {
            AddResultGroup( rows, group.Key, PaletteRepeats.Without( group, used, _app.Commands ), capped: true );
        }

        // Only when nothing else is found: the commands the query nearly names.
        if ( rows.Count == 0 )
        {
            var close = _app.Commands.CloseMatches( Typed, _app.IsOn, IsListedPaletteCommand, command => _app.Availability( command.Name ).Available );
            AddCommandResults( rows, close.ToArray( ), _app.UiText.CommandPanel.CloseMatches, used );
        }

        if ( rows.Count == 0 )
        {
            foreach ( var suggestion in PaletteFallbackRows.For( Typed, _app.UiText.CommandPanel ) )
            {
                AddResult( rows, suggestion );
            }
        }

        return rows.ToImmutable( );
    }

    private IEnumerable<CommandDef> SelectionRows( ) => LocalNames.SelectionCommands
        .Select( name => _rows.FirstOrDefault( command => command.Name == name ) )
        .OfType<CommandDef>( );

    private void EnsureEntities( )
    {
        if ( !_entities.IsDefault )
        {
            return;
        }

        _entities = PaletteResultPreparation.Prepare( _app );
    }

    private void DiscardResults( )
    {
        ClearPreview( );
        _entities = default;
        _previews.Clear( );
        InvalidateRows( );
    }

    private void PrepareVisiblePreviews( )
    {
        for ( var index = _scroll; index < Count && index < _scroll + VisibleRows; index++ )
        {
            // Only a step previews its focused row, so the top-level search prepares none.
            if ( StepCommand is not null && _results.TryGetValue( index, out var row ) && !row.More && !_previews.ContainsKey( row ) )
            {
                _previews[row] = _app.PreparePreview( row );
            }
        }
    }

    private bool MatchesResult( PaletteResult row )
    {
        if ( row.Kind == PaletteKind.DrawingAreas && StepCommand is null )
        {
            return false;
        }

        foreach ( var word in _resultWords )
        {
            if ( !PaletteWords.IsFoundIn( row.SearchText, word ) )
            {
                return false;
            }
        }

        return true;
    }

    private string GroupTitle( PaletteKind kind ) => _app.UiText.CommandPanel.ResultGroups[kind];

    private void AddCommandResults( ImmutableArray<CommandPanelRow>.Builder rows, IEnumerable<CommandDef> commands,
        string title, HashSet<CommandId> used )
    {
        var matches = commands.Where( command => !used.Contains( command.Id ) ).ToArray( );
        if ( matches.Length == 0 )
        {
            return;
        }

        rows.Add( new( title, null ) );
        foreach ( var command in matches.Take( ResultLimit ) )
        {
            used.Add( command.Id );
            rows.Add( new( title, command ) );
        }

        if ( matches.Length > ResultLimit )
        {
            AddResult( rows, new( PaletteKind.Commands, _app.UiText.CommandPanel.AllResults( matches.Length, title ), CommandNames.OpenCommandPalette )
            {
                More = true
            } );
        }
    }

    private void AddResultGroup( ImmutableArray<CommandPanelRow>.Builder rows, PaletteKind kind, PaletteResult[] matches, bool capped,
        string? heading = null )
    {
        if ( matches.Length == 0 )
        {
            return;
        }

        var title = heading ?? GroupTitle( kind );
        rows.Add( new( title, null ) );
        foreach ( var row in capped ? matches.Take( ResultLimit ) : matches )
        {
            AddResult( rows, row );
        }

        if ( capped && matches.Length > ResultLimit )
        {
            AddResult( rows, new( kind, _app.UiText.CommandPanel.AllResults( matches.Length, title ), matches[0].Command ) { More = true } );
        }
    }

    private void AddResult( ImmutableArray<CommandPanelRow>.Builder rows, PaletteResult row )
    {
        _results[rows.Count] = row;
        rows.Add( new( GroupTitle( row.Kind ), _app.Commands.Get( row.Command ) ) );
    }

}

internal static class PaletteResultVisuals
{
    /// <summary>A result row under the heading of its group, which names the group, so the row's end says only what is its own.</summary>
    internal static WidgetVisual Visual( this PaletteResult row, bool insideStep, LabelEmphasis? emphasis ) =>
        new( WidgetKind.Command, row.Shown ?? row.Label, row.Availability.Available )
        {
            Look = Widgets.WidgetLook.Action,
            Detail = row.Availability.Text ?? row.Detail,
            Checked = insideStep ? row.Current : null,
            Decoration = row.Decoration ?? emphasis,
            Color = row.Value is Rgba color ? color : null
        };
}

internal enum PaletteFallback
{
    SearchSettings, SearchShortcuts, ShowAll
}

internal static class PaletteFallbackRows
{
    internal static IEnumerable<PaletteResult> For( string query, CommandPanelText text )
    {
        yield return Row( text.SearchSettings( query ), PaletteFallback.SearchSettings );
        if ( KeybindingSyntax.TryParse( query, out _, out _ ) )
        {
            yield return Row( text.SearchShortcuts( query ), PaletteFallback.SearchShortcuts );
        }

        yield return Row( text.ShowAllCommands, PaletteFallback.ShowAll );
    }

    private static PaletteResult Row( string label, PaletteFallback action ) =>
        new( PaletteKind.Commands, label, CommandNames.OpenCommandPalette, action ) { Detail = "" };
}

internal sealed partial class HelpRows
{
    private ImmutableArray<CommandPanelRow> WithTextEntries( ImmutableArray<CommandPanelRow> commands )
    {
        var text = app.UiText.CommandPanel.Formatting;
        var title = text[TextFormattingKey.Title];
        var keys = text[TextFormattingKey.Keys];
        var action = text[TextFormattingKey.Action];
        var wholeBox = text[TextFormattingKey.WholeBox];
        var rows = ImmutableArray.CreateBuilder<CommandPanelRow>( );
        if ( MatchesTouch( keys, action, title ) )
        {
            rows.Add( new( title ) );
            rows.Add( new( title, Gesture: keys, Action: action, Typing: true ) );
        }

        if ( MatchesTouch( "", wholeBox, title ) )
        {
            if ( rows.Count == 0 )
            {
                rows.Add( new( title ) );
            }

            rows.Add( new( title, Gesture: "", Action: wholeBox, Typing: true ) );
        }

        var result = commands.ToBuilder( );
        var index = TextSectionIndex( result );
        result.InsertRange( index, rows );

        return result.ToImmutable( );
    }

    private int TextSectionIndex( ImmutableArray<CommandPanelRow>.Builder rows )
    {
        var index = 0;
        if ( quick )
        {
            while ( index < rows.Count && rows[index].Category != app.UiText.CommandPanel.Navigation )
            {
                index++;
            }

            return index;
        }

        var touch = app.UiText.CommandPanel.Touch[TouchHelpKey.Title];
        var tools = app.Commands.Get( CommandNames.EnterTextMode ).Category;
        while ( index < rows.Count && (rows[index].Category == touch || rows[index].Category == tools) )
        {
            index++;
        }

        return index;
    }

    private ImmutableArray<CommandPanelRow> WithPasteEntries( ImmutableArray<CommandPanelRow> commands )
    {
        var category = quick ? app.UiText.CommandPanel.Actions : app.Commands.Get( CommandNames.PasteShapes ).Category;
        var text = app.UiText.CommandPanel;
        var entries = new[]
        {
            (CommandNames.ToggleCheckbox, text.Lists[TextListKey.ToggleHelp]),
            (CommandNames.EnterTextMode, text.Lists[TextListKey.TypingHelp]),
            (CommandNames.EnterTextMode, text.Lists[TextListKey.ContinuationHelp]),
            (CommandNames.PasteShapes, text.Paste[CanvasPasteTextKey.PasteHelp]),
            (CommandNames.PasteAsNotes, text.Paste[CanvasPasteTextKey.NotesHelp]),
            (CommandNames.CopyAsMarkdown, text.Markdown[MarkdownTextKey.Help]),
            (CommandNames.SaveBoardMarkdown, text.MarkdownExport[MarkdownExportTextKey.Help])
        };

        var rows = commands;
        foreach ( var (command, action) in entries )
        {
            var label = app.Commands.Get( command ).Label;
            if ( MatchesTouch( label, action, category ) )
            {
                rows = InsertHelpEntry( rows, category, "", label + ": " + action, typing: true );
            }
        }

        return rows;
    }

    private ImmutableArray<CommandPanelRow> WithShapeStyleEntry( ImmutableArray<CommandPanelRow> commands )
    {
        var text = app.UiText.Drag;
        var category = quick ? app.UiText.CommandPanel.Drawing : app.Commands.Get( CommandNames.DrawRectangle ).Category;
        if ( !MatchesTouch( text.ShapeStyleLabel, text.ShapeStyleHelp, category ) )
        {
            return commands;
        }

        return InsertHelpEntry( commands, category, text.ShapeStyleLabel, text.ShapeStyleHelp );
    }

}

file static class LocalNames
{
    internal static readonly string[] SelectionCommands =
    [
        CommandNames.CopyShapes, CommandNames.CutShapes, CommandNames.DuplicateSelected, CommandNames.DeleteSelected, CommandNames.OpenSelectionProperties
    ];
}

/// <summary>
/// A group's results less those that only repeat a command listed above them, such as the first quick colour under Colour: Red, whose row
/// also shows its key. Results no listed command repeats, such as a colour of the palette's own, stay.
/// </summary>
file static class PaletteRepeats
{
    internal static PaletteResult[] Without( IEnumerable<PaletteResult> group, HashSet<CommandId> listed, CommandCatalog commands ) =>
        [.. group.Where( row => row.SameAs is not { } command || !listed.Contains( commands.Get( command ).Id ) )];
}

/// <summary>How a result search finds a typed word: anywhere in the result's text, spelled as typed or the British way the labels use.</summary>
file static class PaletteWords
{
    internal static bool IsFoundIn( string text, string word ) =>
        text.Contains( word, StringComparison.OrdinalIgnoreCase ) ||
        text.Contains( Spellings.British( word.ToLowerInvariant( ) ), StringComparison.OrdinalIgnoreCase );
}

/// <summary>Prepares palette result rows with per-command availability deduplication and per-kind search suffixes.</summary>
file static class PaletteResultPreparation
{
    internal static ImmutableArray<PaletteResult> Prepare( ICommandPanelContext app )
    {
        var results = app.PaletteResults( );
        var prepared = ImmutableArray.CreateBuilder<PaletteResult>( results.Length );
        var availabilities = new Dictionary<string, Availability>( StringComparer.Ordinal );
        var suffixes = new Dictionary<PaletteKind, string>( );
        var groups = app.UiText.CommandPanel.ResultGroups;
        foreach ( var row in results )
        {
            var availability = ResolveAvailability( app, row, availabilities );
            var suffix = GroupSuffix( groups, row.Kind, suffixes );
            var source = string.IsNullOrEmpty( row.Aliases )
                ? $"{row.Label}  {suffix}"
                : $"{row.Label} {row.Aliases} {suffix}";

            prepared.Add( row with { Availability = availability, SearchText = source } );
        }

        return prepared.MoveToImmutable( );
    }

    private static Availability ResolveAvailability( ICommandPanelContext app, PaletteResult row, Dictionary<string, Availability> availabilities )
    {
        if ( !row.Availability.Available )
        {
            return row.Availability;
        }

        if ( !PaletteSource.IsValueIndependentCommand( row.Command, row.Value ) )
        {
            return app.PaletteAvailability( row.Command, row.Value );
        }

        if ( !availabilities.TryGetValue( row.Command, out var cached ) )
        {
            cached = app.PaletteAvailability( row.Command, row.Value );
            availabilities.Add( row.Command, cached );
        }

        return cached;
    }

    private static string GroupSuffix( IReadOnlyDictionary<PaletteKind, string> groups, PaletteKind kind, Dictionary<PaletteKind, string> suffixes )
    {
        if ( !suffixes.TryGetValue( kind, out var suffix ) )
        {
            suffix = $"{groups[kind]} {kind}";
            suffixes.Add( kind, suffix );
        }

        return suffix;
    }
}
