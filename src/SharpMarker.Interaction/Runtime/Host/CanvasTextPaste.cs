using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Text;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>Creates ordinary text shapes; the existing paste publication owns history, selection and page admission.</summary>
internal static class CanvasTextPaste
{
    internal const int MaximumNotes = 50;

    private const int MaximumColumns = 3;

    private const float GridGapSceneUnits = 16;

    private const float MaximumWrapWidthSceneUnits = 640;

    private const float ViewWidthFraction = 0.8f;

    internal static PastedShapes? Prepare( PastedCanvasText payload, AppState state, PastePlacement placement, CommandPanelText captions )
    {
        if ( payload.Text is null )
        {
            Tell( state, captions, CanvasPasteTextKey.Unusable );

            return null;
        }

        var text = TextEditorBuffer.Clean( payload.Text );
        if ( string.IsNullOrWhiteSpace( text ) )
        {
            Tell( state, captions, CanvasPasteTextKey.Empty );

            return null;
        }

        var shapes = payload.AsNotes ? Notes( text, state, placement, captions ) : TextBox( text, state, placement, captions );
        if ( shapes.IsDefaultOrEmpty )
        {
            return null;
        }

        return new( payload.Scene, shapes, [], text, Placement: ObjectPlacement.Exact );
    }

    private static ImmutableArray<Shape> TextBox( string text, AppState state, PastePlacement placement, CommandPanelText captions )
    {
        if ( text.EndsWith( '\n' ) )
        {
            text = text[..^1];
        }

        if ( text.Length > TextLimits.MaximumCharacters )
        {
            Tell( state, captions, CanvasPasteTextKey.TextLimit, TextLimits.MaximumCharacters );

            return [];
        }

        var tools = state.Session.Tools;
        var shape = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = tools.StyleFor( Tool.Text ),
            Text = text,
            TextStyle = tools.Text,
            WrapWidth = MathF.Min( MaximumWrapWidthSceneUnits, placement.Visible.Width * ViewWidthFraction )
        };

        var bounds = state.Kinds.WorldBounds( shape, state.ShapeContext );
        var corner = placement.FitCorner( bounds.Width, bounds.Height );

        return [shape with { Placement = new( new( corner.X - bounds.Left, corner.Y - bounds.Top ), 0 ) }];
    }

    private static ImmutableArray<Shape> Notes( string text, AppState state, PastePlacement placement, CommandPanelText captions )
    {
        var lines = NoteLines( text );
        if ( lines.Length == 0 )
        {
            Tell( state, captions, CanvasPasteTextKey.Empty );

            return [];
        }

        if ( lines.Length > MaximumNotes )
        {
            Tell( state, captions, CanvasPasteTextKey.NoteLimit, MaximumNotes );

            return [];
        }

        if ( lines.Any( line => line.Length > TextLimits.MaximumCharacters ) )
        {
            Tell( state, captions, CanvasPasteTextKey.TextLimit, TextLimits.MaximumCharacters );

            return [];
        }

        var notes = lines
            .Select( line => StickyNotes.Create( state.Session.Tools, state.NextNoteColor ) with { Text = line } )
            .ToArray( );

        var frames = notes
            .Select( note => state.Kinds.WorldBounds( note, state.ShapeContext ) )
            .ToArray( );

        var width = frames.Max( frame => frame.Width );
        var height = frames.Max( frame => frame.Height );
        var columns = GridColumns( notes.Length, width, placement.Visible.Width );
        var rows = (notes.Length + columns - 1) / columns;
        var corner = placement.FitCorner( columns * (width + GridGapSceneUnits) - GridGapSceneUnits, rows * (height + GridGapSceneUnits) - GridGapSceneUnits );
        var placed = ImmutableArray.CreateBuilder<Shape>( notes.Length );
        for ( var index = 0; index < notes.Length; index++ )
        {
            var x = corner.X + index % columns * (width + GridGapSceneUnits) - frames[index].Left;
            var y = corner.Y + index / columns * (height + GridGapSceneUnits) - frames[index].Top;
            placed.Add( notes[index] with { Placement = new( new( x, y ), 0 ) } );
        }

        return placed.ToImmutable( );
    }

    private static int GridColumns( int count, float cardWidth, float visibleWidth )
    {
        var fitting = Math.Max( 1, ( int ) ((visibleWidth + GridGapSceneUnits) / (cardWidth + GridGapSceneUnits)) );

        return Math.Min( count, Math.Min( MaximumColumns, fitting ) );
    }

    private static string[] NoteLines( string text ) => text
        .Split( '\n' )
        .Select( StripMarkers )
        .Where( line => !string.IsNullOrWhiteSpace( line ) )
        .ToArray( );

    private static string StripMarkers( string line )
    {
        line = line.TrimStart( );
        if ( line.Length >= 2 && line[0] is '-' or '*' or '+' && char.IsWhiteSpace( line[1] ) )
        {
            line = line[2..].TrimStart( );
        }
        else
        {
            var digit = 0;
            while ( digit < line.Length && char.IsAsciiDigit( line[digit] ) )
            {
                digit++;
            }

            if ( digit > 0 && digit + 1 < line.Length && line[digit] == '.' && char.IsWhiteSpace( line[digit + 1] ) )
            {
                line = line[(digit + 2)..].TrimStart( );
            }
        }

        if ( HasCheckbox( line ) )
        {
            var marker = line[1] == ' ' ? TextListMarkers.Unchecked : TextListMarkers.Checked;

            return marker + line[3..].Trim( );
        }

        return line.TrimEnd( );
    }

    private static bool HasCheckbox( string line ) =>
        line.Length >= 3 && line[0] == '[' && line[1] is ' ' or 'x' or 'X' && line[2] == ']' &&
        (line.Length == 3 || char.IsWhiteSpace( line[3] ));

    private static void Tell( AppState state, CommandPanelText captions, CanvasPasteTextKey key, int limit = 0 ) =>
        state.Notices.Tell( string.Format( CultureInfo.InvariantCulture, captions.Paste[key], limit ) );
}
