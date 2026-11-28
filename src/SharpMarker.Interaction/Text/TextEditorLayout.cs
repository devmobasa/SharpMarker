using SharpMarker.Domain;

namespace SharpMarker.Interaction.Text;

internal static class TextEditorLayout
{
    internal static int LineAt( TextLayout layout, int caret, int? preferred = null )
    {
        if ( preferred is { } line and >= 0 &&
             line < layout.Lines.Length &&
             caret >= layout.Lines[line].Offset &&
             caret <= layout.Lines[line].Offset + layout.Lines[line].Text.Length )
        {
            return line;
        }

        for ( var index = layout.Lines.Length - 1; index >= 0; index-- )
        {
            if ( caret >= layout.Lines[index].Offset )
            {
                return index;
            }
        }

        return 0;
    }

    internal static int LineAtPosition( TextLayout layout, float y )
    {
        for ( var index = 0; index < layout.Lines.Length; index++ )
        {
            if ( y < layout.Lines[index].Top + layout.Lines[index].Height )
            {
                return index;
            }
        }

        return layout.Lines.Length - 1;
    }

    internal static TextCaretGeometry Caret( Shape draft, ShapeContext context, int index, int? preferredLine = null, bool? alternative = null )
    {
        var info = TextKindData( draft, context );
        var line = info.Layout.Lines[LineAt( info.Layout, index, preferredLine )];

        return new( info.Transform, new( TextLineGeometry.CaretX( line, index, alternative ), line.Top ), line.Height, info.Style );
    }

    internal static TextCaretGeometry CompositionCaret( Shape draft, ShapeContext context, int start, string composition, int caret )
    {
        var info = TextKindData( draft, context );
        var boundary = start + Math.Clamp( caret, 0, composition.Length );
        var previous = FindCompositionPosition( info.Layout, start, start + composition.Length, boundary, previous: true );
        var position = previous ?? FindCompositionPosition( info.Layout, start, start + composition.Length, boundary, previous: false );
        if ( position is { } resolved )
        {
            var line = info.Layout.Lines[resolved.Line];
            var x = TextLineGeometry.CaretX( line, resolved.Stop.Offset, resolved.Alternative );

            return new( info.Transform, new( x, line.Top ), line.Height, info.Style );
        }

        var fallback = info.Layout.Lines[LineAt( info.Layout, boundary )];

        return new( info.Transform, new( TextLineGeometry.CaretX( fallback, boundary ), fallback.Top ), fallback.Height, info.Style );
    }

    private static TextNavigationPosition? FindCompositionPosition( TextLayout layout, int start, int end, int boundary, bool previous )
    {
        for ( var lineIndex = 0; lineIndex < layout.Lines.Length; lineIndex++ )
        {
            var line = layout.Lines[lineIndex];
            foreach ( var span in line.Spans )
            {
                if ( span.Start < start || span.End > end || (previous ? span.End : span.Start) != boundary )
                {
                    continue;
                }

                var offset = previous ? span.End : span.Start;
                var x = GetCompositionEdge( span, previous );
                var stop = new CaretStop( offset, x );
                var alternative = line.AlternateCarets.Any( candidate => candidate.Offset == offset &&
                    MathF.Abs( candidate.X - x ) < TextLineGeometry.PositionTolerance );

                return new( lineIndex, stop, alternative );
            }
        }

        return null;
    }

    private static float GetCompositionEdge( TextSpan span, bool previous )
    {
        if ( previous )
        {
            return span.RightToLeft ? span.Left : span.Right;
        }

        return span.RightToLeft ? span.Right : span.Left;
    }

    internal static (TextLayout Layout, Affine2 Transform, TextStyle Style) TextKindData( Shape draft, ShapeContext context )
    {
        var caret = SharpMarker.Domain.Kinds.TextKind.CaretGeometry( draft, context );
        var content = SharpMarker.Domain.Kinds.TextKind.Content( draft );

        return (context.TextLayout.Layout( content.Text, content.TextStyle, content.WrapWidth ), caret.Transform, content.TextStyle);
    }

}
