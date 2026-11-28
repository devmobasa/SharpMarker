using SharpMarker.Domain;

namespace SharpMarker.Interaction.Text;

internal sealed partial class TextSurface
{
    private TextNavigationPosition WordTarget( TextLayout layout, int lineIndex, int direction, bool extend )
    {
        var line = layout.Lines[lineIndex];
        var current = TextLineGeometry.CaretX( line, _editor.Caret, _editor.VisualHint?.Alternative );
        var adjacent = AdjacentStop( layout, lineIndex, direction, extend );
        var logicalDirection = Math.Sign( adjacent.Stop.Offset - _editor.Caret );
        if ( logicalDirection == 0 )
        {
            logicalDirection = line.RightToLeft ? -direction : direction;
        }

        var target = WordEdge( layout, lineIndex, _editor.Word( _editor.Caret, logicalDirection ), direction );
        if ( HasVisualProgress( target, lineIndex, current, direction ) )
        {
            return target;
        }

        target = WordEdge( layout, lineIndex, _editor.Word( adjacent.Stop.Offset, logicalDirection ), direction );

        return HasVisualProgress( target, lineIndex, current, direction ) ? target : adjacent;
    }

    private static bool HasVisualProgress( TextNavigationPosition target, int line, float current, int direction ) =>
        target.Line != line || (direction < 0 ? target.Stop.X < current : target.Stop.X > current);

    private static TextNavigationPosition WordEdge( TextLayout layout, int lineIndex, int target, int direction )
    {
        var targetLine = TextEditorLayout.LineAt( layout, target, lineIndex );
        var line = layout.Lines[targetLine];
        var boundaries = line.Spans
            .SelectMany( span => new[] { SpanEdge( targetLine, line, span, -1 ), SpanEdge( targetLine, line, span, 1 ) } )
            .Where( position => position.Stop.Offset == target )
            .ToArray( );
        if ( boundaries.Length == 0 )
        {
            return PositionAt( layout, target );
        }

        // The directional cells own both sides of a word boundary; the primary caret alone can be behind us.
        return direction < 0 ? boundaries.MinBy( position => position.Stop.X ) : boundaries.MaxBy( position => position.Stop.X );
    }

    private TextNavigationPosition? SelectionEdge( TextLayout layout, int direction )
    {
        TextNavigationPosition? edge = null;
        for ( var index = 0; index < layout.Lines.Length; index++ )
        {
            foreach ( var position in SelectionEdgesOnLine( layout, index, direction ) )
            {
                if ( edge is null || IsFurtherSelectionEdge( position, edge.Value, layout.Lines[position.Line], direction ) )
                {
                    edge = position;
                }
            }
        }

        if ( edge is { } selected )
        {
            return PreserveSelectionEndpointLine( layout, selected );
        }

        return null;
    }

    private TextNavigationPosition PreserveSelectionEndpointLine( TextLayout layout, TextNavigationPosition edge )
    {
        var offset = edge.Stop.Offset;
        if ( offset != _editor.Caret && offset != _editor.Anchor )
        {
            return edge;
        }

        var endpoint = PositionAt( layout, offset, SelectionEndpointHint( offset ) );

        // Restore wrap-line affinity without replacing a directional cell's side on the same line.
        return endpoint.Line == edge.Line ? edge : endpoint;
    }

    private IEnumerable<TextNavigationPosition> SelectionEdgesOnLine( TextLayout layout, int lineIndex, int direction )
    {
        var line = layout.Lines[lineIndex];
        foreach ( var span in line.Spans.Where( IsSelectedSpan ) )
        {
            yield return SpanEdge( lineIndex, line, span, direction );
        }

        var lineEnd = line.Offset + line.Text.Length;
        var uncoveredStart = TextSelectionGeometry.UnspannedTailStart( line );
        foreach ( var range in _editor.SelectionRanges )
        {
            var start = Math.Max( range.Start, uncoveredStart );
            var end = Math.Min( range.End, lineEnd );
            if ( start < end )
            {
                // Directional lines omit hidden wrap whitespace from their spans too.
                var logicalDirection = line.RightToLeft ? -direction : direction;
                var offset = logicalDirection < 0 ? start : end;

                yield return NavigationPosition( lineIndex, line, StopAt( line, offset ) );
            }

            var nextLineIndex = lineIndex + 1;
            if ( nextLineIndex >= layout.Lines.Length )
            {
                continue;
            }

            var nextLine = layout.Lines[nextLineIndex];
            if ( !IsSelectedHardBreak( lineEnd, nextLine.Offset, range ) )
            {
                continue;
            }

            // Layout gaps encode every supported hard break, including the two characters of CR LF.
            yield return NavigationPosition( lineIndex, line, StopAt( line, lineEnd ) );
            yield return NavigationPosition( nextLineIndex, nextLine, StopAt( nextLine, nextLine.Offset ) );
        }
    }

    private static bool IsSelectedHardBreak( int start, int end, TextEditorBuffer.SelectionRange range ) =>
        end > start && range.Start < end && range.End > start;

    private static bool IsFurtherSelectionEdge( TextNavigationPosition candidate, TextNavigationPosition edge, TextLine line, int direction )
    {
        if ( candidate.Line != edge.Line )
        {
            return direction < 0 ? candidate.Line < edge.Line : candidate.Line > edge.Line;
        }

        if ( MathF.Abs( candidate.Stop.X - edge.Stop.X ) < TextLineGeometry.PositionTolerance )
        {
            var logicalDirection = line.RightToLeft ? -direction : direction;

            return logicalDirection < 0 ? candidate.Stop.Offset < edge.Stop.Offset : candidate.Stop.Offset > edge.Stop.Offset;
        }

        return direction < 0 ? candidate.Stop.X < edge.Stop.X : candidate.Stop.X > edge.Stop.X;
    }

    private static TextNavigationPosition SpanEdge( int lineIndex, TextLine line, TextSpan span, int direction )
    {
        var offset = SpanExitOffset( span, direction );
        var x = direction < 0 ? span.Left : span.Right;

        return NavigationPosition( lineIndex, line, new( offset, x ) );
    }

    private static TextNavigationPosition PositionAt( TextLayout layout, int offset )
    {
        var index = TextEditorLayout.LineAt( layout, offset );

        return NavigationPosition( index, layout.Lines[index], StopAt( layout.Lines[index], offset ) );
    }

    private static TextNavigationPosition PositionAt( TextLayout layout, int offset, TextCaretHint? hint )
    {
        var index = TextEditorLayout.LineAt( layout, offset, hint?.Line );
        var line = layout.Lines[index];

        return NavigationPosition( index, line, StopAt( line, offset, hint?.Alternative ) );
    }

    private TextNavigationPosition AdjacentStop( TextLayout layout, int lineIndex, int direction, bool preserveTraversedSpan )
    {
        var line = layout.Lines[lineIndex];
        var current = TextLineGeometry.CaretX( line, _editor.Caret, _editor.VisualHint?.Alternative );
        if ( preserveTraversedSpan && !line.Spans.IsEmpty )
        {
            foreach ( var span in line.Spans )
            {
                if ( !IsEntryEdge( span, direction, _editor.Caret, current ) )
                {
                    continue;
                }

                var boundaryOffset = SpanExitOffset( span, direction );
                var x = direction < 0 ? span.Left : span.Right;

                return NavigationPosition( lineIndex, line, new( boundaryOffset, x ) );
            }
        }

        var stops = VisualStops( line, lineIndex ).DistinctBy( position => position.Stop.X ).ToArray( );
        var candidates = stops.Where( position => direction < 0
            ? position.Stop.X < current - TextLineGeometry.PositionTolerance
            : position.Stop.X > current + TextLineGeometry.PositionTolerance ).ToArray( );
        if ( candidates.Length > 0 )
        {
            return direction < 0 ? candidates[^1] : candidates[0];
        }

        var forward = line.RightToLeft ? direction < 0 : direction > 0;
        var next = lineIndex + (forward ? 1 : -1);
        if ( next < 0 || next >= layout.Lines.Length )
        {
            return NavigationPosition( lineIndex, line, StopAt( line, _editor.Caret, _editor.VisualHint?.Alternative ) );
        }

        var adjacent = layout.Lines[next];
        var offset = forward ? adjacent.Offset : adjacent.Offset + adjacent.Text.Length;

        return NavigationPosition( next, adjacent, StopAt( adjacent, offset ) );
    }

    private TextNavigationPosition ResolveSelectionAnchor( TextLayout layout, int lineIndex, int direction )
    {
        var line = layout.Lines[lineIndex];
        var current = TextLineGeometry.CaretX( line, _editor.Caret, _editor.VisualHint?.Alternative );
        foreach ( var span in line.Spans )
        {
            var edgeX = direction < 0 ? span.Right : span.Left;
            if ( MathF.Abs( edgeX - current ) >= TextLineGeometry.PositionTolerance )
            {
                continue;
            }

            var edgeOffset = SpanEntryOffset( span, direction );
            if ( edgeOffset == _editor.Caret )
            {
                continue;
            }

            return NavigationPosition( lineIndex, line, new( edgeOffset, edgeX ) );
        }

        return NavigationPosition( lineIndex, line, StopAt( line, _editor.Caret, _editor.VisualHint?.Alternative ) );
    }

    private TextNavigationPosition SelectionPathAnchor( TextLayout layout, int lineIndex )
    {
        var line = layout.Lines[lineIndex];
        var current = NavigationPosition( lineIndex, line, StopAt( line, _editor.Caret, _editor.VisualHint?.Alternative ) );
        if ( !_editor.Selected )
        {
            return current;
        }

        var anchor = PositionAt( layout, _editor.Anchor ?? _editor.Caret, _editor.AnchorVisualHint );
        if ( !_editor.HasVisualSelection || anchor.Line != lineIndex )
        {
            return anchor;
        }

        var selectedSpans = line.Spans.Where( IsSelectedSpan ).ToArray( );
        if ( selectedSpans.Length == 0 )
        {
            return anchor;
        }

        var left = selectedSpans.Min( span => span.Left );
        var right = selectedSpans.Max( span => span.Right );
        var caretX = current.Stop.X;
        var anchorX = left;
        if ( MathF.Abs( caretX - left ) < TextLineGeometry.PositionTolerance )
        {
            anchorX = right;
        }

        return NavigationPosition( lineIndex, line, new( _editor.Anchor ?? _editor.Caret, anchorX ) );
    }

    private bool IsSelectedSpan( TextSpan span ) => _editor.SelectionRanges.Any( range =>
        span.Start >= range.Start && span.End <= range.End );

    private static bool IsEntryEdge( TextSpan span, int direction, int caret, float x )
    {
        var edgeX = direction < 0 ? span.Right : span.Left;
        if ( MathF.Abs( edgeX - x ) >= TextLineGeometry.PositionTolerance )
        {
            return false;
        }

        var edgeOffset = SpanEntryOffset( span, direction );

        return edgeOffset == caret;
    }

    private static int SpanEntryOffset( TextSpan span, int direction )
    {
        if ( direction < 0 )
        {
            if ( span.RightToLeft )
            {
                return span.Start;
            }

            return span.End;
        }

        if ( span.RightToLeft )
        {
            return span.End;
        }

        return span.Start;
    }

    private static int SpanExitOffset( TextSpan span, int direction )
    {
        if ( direction < 0 )
        {
            if ( span.RightToLeft )
            {
                return span.End;
            }

            return span.Start;
        }

        if ( span.RightToLeft )
        {
            return span.Start;
        }

        return span.End;
    }

    private static TextNavigationPosition NavigationPosition( int lineIndex, TextLine line, CaretStop stop )
    {
        var alternative = line.AlternateCarets.Any( candidate => candidate.Offset == stop.Offset && candidate.X == stop.X );

        return new( lineIndex, stop, alternative );
    }

    private static CaretStop StopAt( TextLine line, int offset, bool? alternative = null ) =>
        new( offset, TextLineGeometry.CaretX( line, offset, alternative ) );

    private static TextNavigationPosition[] VisualStops( TextLine line, int lineIndex ) => line.Carets
        .Select( stop => new TextNavigationPosition( lineIndex, stop, false ) )
        .Concat( line.AlternateCarets.Select( stop => new TextNavigationPosition( lineIndex, stop, true ) ) )
        .OrderBy( position => position.Stop.X )
        .ToArray( );

    private (int Line, CaretStop Stop, bool Alternative) HitPosition( Point2 local )
    {
        var layout = Geometry.Layout;
        var line = TextEditorLayout.LineAtPosition( layout, local.Y );
        var row = layout.Lines[line];
        var (stop, alternative) = TextLineGeometry.HitTest( row, local.X );

        return (line, stop, alternative);
    }
}
