using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;
using FontNames = SharpMarker.Domain.FontNames;

namespace SharpMarker.Interaction.Menus;

internal sealed partial class CommandPanelSurface
{
    private string? _step;

    private PaletteKind? _scope;

    private (string Query, int Focus, int Scroll) _parent;

    private string _stepTitle = "";

    private string _stepFooter = "";

    private float _chipWidth;

    /// <summary>The row a step shows and the one whose preview is pending; <see cref="Preview"/> alone changes it.</summary>
    private StepPreview _preview = StepPreview.None;

    private const int HoverPreviewMs = 150;

    private const int FontPreviewMs = 80;

    private const float ChipPadding = 24;

    internal void EnterStep( string command, PaletteKind? scope = null )
    {
        Closed( );

        // A step opened from inside another step returns, on Backspace, to the search the first one left.
        if ( _step is null )
        {
            _parent = (_query, _focus, _scroll);
        }

        _step = command;
        _scope = scope ?? PaletteCommands.StepKind( command );
        _stepTitle = scope is { } kind ? GroupTitle( kind ) : _app.Commands.Get( command ).Label.TrimEnd( ' ', '›', '…' );
        _stepFooter = _app.UiText.CommandPanel.StepKeys;
        if ( PaletteSource.Setting( command ) is not null )
        {
            _stepFooter = _app.UiText.CommandPanel.SettingHint( _stepFooter );
        }

        _chipWidth = MeasureChip( );
        _query = StepQuery( scope );
        _focus = 0;
        _scroll = 0;
        RefreshRows( );
        var current = _results.FirstOrDefault( pair => pair.Value.Current );
        if ( current.Value is not null )
        {
            _focus = current.Key;
            EnsureVisible( );
        }

        HoldFocusedThumbnail( );
        InvalidateRows( );
    }

    /// <summary>
    /// A rename starts with the name it renames. An "All N ›" row, which names its <paramref name="scope"/>, narrows the same search, so
    /// it keeps the query; any other step starts empty.
    /// </summary>
    private string StepQuery( PaletteKind? scope )
    {
        if ( RenameStep )
        {
            return RenameValue( );
        }

        return scope is null ? "" : _parent.Query;
    }

    private float MeasureChip( )
    {
        var text = _app.TextLayout.Layout( _stepTitle, new( FontNames.Sans, 12 ), null, _app.UiText.Language );

        return MathF.Min( _bounds.Width / 2, text.Size.Width + ChipPadding );
    }

    private void HoldFocusedThumbnail( )
    {
        if ( _step is not null && _results.GetValueOrDefault( _focus ) is { Thumbnail: not null } thumbnail )
        {
            Preview( StepPreviewEvent.Held( thumbnail ) );
        }
    }

    private PaletteLandingStyle LandingStyle => _landingPreview ?? _app.PaletteLandingStyle;

    /// <summary>A row of Palette landing lands the palette again that way, so that each choice shows itself. Off stops it.</summary>
    private void PreviewLanding( PaletteResult row )
    {
        if ( row.Kind != PaletteKind.Landings || _app.MotionReduced )
        {
            return;
        }

        _landingPreview = row.Value as PaletteLandingStyle?;
        _landing = _landingPreview is null ? null : new( _app.Clock, _app.Clock.Timestamp, FrameSchedule.FrameMs );
    }

    private bool RenameStep => _step is CommandNames.RenameBoard or CommandNames.RenameScene;

    private string RenameValue( ) => _step == CommandNames.RenameBoard ? _app.Session.Document.ActiveBoard.Name : _app.Scene.Name;

    private string PaletteLabel( CommandDef command )
    {
        var label = _app.RowLabel( command );

        return IsStepCommand( command.Name ) && !label.EndsWith( '›' ) ? _app.UiText.CommandPanel.ContinueLabel( label.TrimEnd( '…' ) ) : label;
    }

    private static bool IsStepCommand( string name ) =>
        PaletteCommands.StepKind( name ) is not null || name is CommandNames.RenameBoard or CommandNames.RenameScene;

    private void AddStepResults( ImmutableArray<CommandPanelRow>.Builder rows )
    {
        if ( RenameStep )
        {
            if ( !string.IsNullOrWhiteSpace( _query ) )
            {
                AddResult( rows, new( PaletteKind.Commands, _query, _step!, _query ) );
            }

            return;
        }

        if ( _scope == PaletteKind.Commands )
        {
            foreach ( var command in _rows )
            {
                rows.Add( new( command.Category, command ) );
            }

            return;
        }

        var matches = _entities.Where( row => row.Kind == _scope && MatchesResult( row ) ).ToArray( );
        AddResultGroup( rows, _scope!.Value, matches, capped: false );
        if ( matches.Length == 0 && !string.IsNullOrWhiteSpace( _query ) )
        {
            AddCreateResult( rows );
        }
    }

    private void AddCreateResult( ImmutableArray<CommandPanelRow>.Builder rows )
    {
        var text = _app.UiText.CommandPanel;
        if ( _scope is PaletteKind.Boards or PaletteKind.Templates )
        {
            var template = BoardTemplates.Whiteboard with { Name = _query };
            AddResult( rows, new( PaletteKind.Boards, text.NewBoard( _query ), PaletteCommandNames.Template, template )
            {
                Availability = _app.PaletteAvailability( PaletteCommandNames.Template, template )
            } );
        }
        else if ( _scope == PaletteKind.Colours && Rgba.TryParseHex( _query, out var color ) )
        {
            AddResult( rows, new( PaletteKind.Colours, text.UseColour( color.ToHex( ) ), PaletteCommandNames.Colour, color )
            {
                Availability = _app.PaletteAvailability( PaletteCommandNames.Colour, color )
            } );
        }
        else if ( _scope == PaletteKind.Sessions )
        {
            AddResult( rows, new( PaletteKind.Sessions, text.NewSession( _query ), PaletteCommandNames.Session,
                new SessionFileRequestChoice( SessionFileAction.New, _query ) )
            { Availability = _app.SessionAvailability } );
        }
    }

    private bool LeaveStep( )
    {
        if ( _step is null || _query.Length > 0 )
        {
            return false;
        }

        Closed( );
        _step = null;
        _scope = null;
        _chipWidth = 0;
        _query = _parent.Query;
        _focus = _parent.Focus;
        _scroll = _parent.Scroll;
        RefreshRows( );
        InvalidateRows( );

        return true;
    }

    public void Closed( ) => Preview( StepPreviewEvent.Cleared );

    /// <summary>The focused row, which only a step previews, is previewed as <paramref name="source"/> asks.</summary>
    private void FocusPreview( PreviewSource source )
    {
        var row = _step is not null && _results.TryGetValue( _focus, out var result ) ? result : null;

        Preview( StepPreviewEvent.Focused( row, source, PreviewDue( row, source ) ) );
    }

    /// <summary>When a focused row's preview applies: after a pause for the pointer and the wheel, a shorter one for a font a key reached.</summary>
    private long? PreviewDue( PaletteResult? row, PreviewSource source )
    {
        if ( source != PreviewSource.Key )
        {
            return _app.Clock.After( TimeSpan.FromMilliseconds( HoverPreviewMs ) );
        }

        return row?.Kind == PaletteKind.Fonts ? _app.Clock.After( TimeSpan.FromMilliseconds( FontPreviewMs ) ) : null;
    }

    /// <summary>The only writer of the step's preview: it shows the row a change applies, and a clear takes the shown preview away.</summary>
    private void Preview( StepPreviewEvent change )
    {
        (_preview, var applied) = _preview.After( change );
        if ( change.Change == StepPreviewChange.Cleared )
        {
            _app.PreviewPalette( null );
        }

        if ( applied is { } row )
        {
            ApplyPreview( row );
        }
    }

    private void ApplyPreview( PaletteResult row )
    {
        PreviewLanding( row );

        // A greyed row shows nothing, so the row before it does not stay previewed under it.
        _app.PreviewPalette( row.Availability.Available ? _previews.GetValueOrDefault( row ) : null );
        if ( row.Thumbnail is not null )
        {
            _painted = default;
        }
    }

    private void InvalidateRows( )
    {
        _painted = default;
        _rowsFor = null;
        _rowVisuals.Clear( );
        _rowNodes.Clear( );
    }

    private Outcome ActivateResult( PaletteResult result )
    {
        if ( result.More )
        {
            EnterStep( result.Command, result.Kind );

            return Outcome.Consumed;
        }

        if ( !result.Availability.Available || !_app.PaletteAvailability( result.Command, result.Value ).Available )
        {
            return Outcome.Consumed;
        }

        _app.Close( Id );

        return _app.Execute( result.Command, _anchor, fromPalette: true, value: result.Value );
    }
}
