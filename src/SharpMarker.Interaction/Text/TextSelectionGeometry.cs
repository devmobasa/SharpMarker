using SharpMarker.Domain;
using SelectionRange = SharpMarker.Interaction.Text.TextEditorBuffer.SelectionRange;

namespace SharpMarker.Interaction.Text;

/// <summary>Projects a visual selection path onto logical ranges, including hidden whitespace and hard breaks.</summary>
internal static class TextSelectionGeometry
{
    internal static int UnspannedTailStart( TextLine line ) => line.Spans.IsEmpty ? line.Offset : line.Spans.Max( span => span.End );

    internal static SelectionRange[]? Between( TextLayout layout, TextNavigationPosition anchor, TextNavigationPosition caret )
    {
        if ( anchor.Line == caret.Line && layout.Lines[anchor.Line].Spans.IsEmpty )
        {
            return null;
        }

        var first = anchor;
        var last = caret;
        if ( anchor.Line > caret.Line )
        {
            first = caret;
            last = anchor;
        }
        else if ( anchor.Line == caret.Line )
        {
            (first, last) = InReadingOrder( layout.Lines[anchor.Line], anchor, caret );
        }

        var ranges = new List<SelectionRange>( );
        for ( var index = first.Line; index <= last.Line; index++ )
        {
            TextNavigationPosition? start = index == first.Line ? first : null;
            TextNavigationPosition? end = index == last.Line ? last : null;
            var line = layout.Lines[index];
            AddLineRanges( ranges, line, start, end );
            if ( index < last.Line )
            {
                AddRange( ranges, line.Offset + line.Text.Length, layout.Lines[index + 1].Offset );
            }
        }

        return ranges.ToArray( );
    }

    private static (TextNavigationPosition First, TextNavigationPosition Last) InReadingOrder( TextLine line,
        TextNavigationPosition anchor, TextNavigationPosition caret )
    {
        if ( MathF.Abs( anchor.Stop.X - caret.Stop.X ) < TextLineGeometry.PositionTolerance )
        {
            return anchor.Stop.Offset <= caret.Stop.Offset ? (anchor, caret) : (caret, anchor);
        }

        var anchorFirst = line.RightToLeft ? anchor.Stop.X > caret.Stop.X : anchor.Stop.X < caret.Stop.X;

        return anchorFirst ? (anchor, caret) : (caret, anchor);
    }

    private static void AddLineRanges( List<SelectionRange> ranges, TextLine line, TextNavigationPosition? start, TextNavigationPosition? end )
    {
        var lineEnd = line.Offset + line.Text.Length;
        if ( line.Spans.IsEmpty )
        {
            AddRange( ranges, start?.Stop.Offset ?? line.Offset, end?.Stop.Offset ?? lineEnd );

            return;
        }

        var startX = start?.Stop.X ?? TextLineGeometry.CaretX( line, line.Offset );
        var endX = end?.Stop.X ?? TextLineGeometry.CaretX( line, lineEnd );
        var left = MathF.Min( startX, endX );
        var right = MathF.Max( startX, endX );
        foreach ( var span in line.Spans )
        {
            if ( span.Left >= left - TextLineGeometry.PositionTolerance && span.Right <= right + TextLineGeometry.PositionTolerance )
            {
                AddRange( ranges, span.Start, span.End );
            }
        }

        AddUnspannedTail( ranges, line, start, end );
    }

    private static void AddUnspannedTail( List<SelectionRange> ranges, TextLine line, TextNavigationPosition? start, TextNavigationPosition? end )
    {
        var tailStart = UnspannedTailStart( line );
        var lineEnd = line.Offset + line.Text.Length;
        if ( tailStart == lineEnd )
        {
            return;
        }

        var readingEnd = TextLineGeometry.CaretX( line, lineEnd );
        if ( end is { } endpoint && MathF.Abs( endpoint.Stop.X - readingEnd ) >= TextLineGeometry.PositionTolerance )
        {
            return;
        }

        var first = tailStart;
        if ( start is { } origin && MathF.Abs( origin.Stop.X - readingEnd ) < TextLineGeometry.PositionTolerance )
        {
            first = Math.Clamp( origin.Stop.Offset, tailStart, lineEnd );
        }

        var last = end is { } final ? Math.Clamp( final.Stop.Offset, tailStart, lineEnd ) : lineEnd;
        AddRange( ranges, first, last );
    }

    private static void AddRange( List<SelectionRange> ranges, int start, int end )
    {
        if ( start < end )
        {
            ranges.Add( new( start, end ) );
        }
    }
}
