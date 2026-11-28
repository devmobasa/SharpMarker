using System.Collections.Immutable;

namespace SharpMarker.Domain;

/// <summary>Logical ranges mapped onto the same visual grapheme cells used by painting and caret movement.</summary>
public static class TextLineGeometry
{
    private const float MinimumSelectionWidth = 2;

    public const float PositionTolerance = .001f;

    public static float CaretX( TextLine line, int offset, bool? alternative = null )
    {
        if ( alternative == true )
        {
            foreach ( var stop in line.AlternateCarets )
            {
                if ( stop.Offset == offset )
                {
                    return stop.X;
                }
            }
        }

        var result = 0f;
        var distance = int.MaxValue;
        foreach ( var stop in line.Carets )
        {
            var next = Math.Abs( stop.Offset - offset );
            if ( next < distance )
            {
                distance = next;
                result = stop.X;
            }
        }

        return result;
    }

    public static CaretStop NearestCaret( TextLine line, float x )
    {
        var closest = new CaretStop( line.Offset, 0 );
        var distance = float.PositiveInfinity;
        FindNearest( line.Carets, x, ref closest, ref distance );
        FindNearest( line.AlternateCarets, x, ref closest, ref distance );

        return closest;
    }

    public static (CaretStop Stop, bool Alternative) HitTest( TextLine line, float x )
    {
        foreach ( var span in line.Spans )
        {
            if ( x <= span.Left || x >= span.Right )
            {
                continue;
            }

            var atLeft = x < (span.Left + span.Right) / 2;
            var atStart = span.RightToLeft ? !atLeft : atLeft;
            var offset = atStart ? span.Start : span.End;
            var edge = atLeft ? span.Left : span.Right;
            foreach ( var stop in line.Carets )
            {
                if ( stop.Offset == offset && MathF.Abs( stop.X - edge ) < PositionTolerance )
                {
                    return (stop, false);
                }
            }

            foreach ( var stop in line.AlternateCarets )
            {
                if ( stop.Offset == offset && MathF.Abs( stop.X - edge ) < PositionTolerance )
                {
                    return (stop, true);
                }
            }
        }

        var nearest = NearestCaret( line, x );

        return (nearest, line.AlternateCarets.Contains( nearest ));
    }

    private static void FindNearest( ImmutableArray<CaretStop> stops, float x, ref CaretStop closest, ref float distance )
    {
        foreach ( var stop in stops )
        {
            var next = MathF.Abs( stop.X - x );
            if ( next < distance )
            {
                distance = next;
                closest = stop;
            }
        }
    }

    public static ImmutableArray<Rect2> Selection( TextLayout layout, int start, int end )
    {
        var result = ImmutableArray.CreateBuilder<Rect2>( );
        if ( start == end )
        {
            return result.ToImmutable( );
        }

        foreach ( var line in layout.Lines )
        {
            var last = line.Offset + line.Text.Length;
            if ( end <= line.Offset || start > last )
            {
                continue;
            }

            if ( line.Spans.IsEmpty )
            {
                var left = CaretX( line, Math.Max( line.Offset, start ) );
                var right = CaretX( line, Math.Min( last, end ) );
                result.Add( new( MathF.Min( left, right ), line.Top, MathF.Max( left + MinimumSelectionWidth, right ), line.Top + line.Height ) );

                continue;
            }

            AddDirectionalSelection( result, line, start, end );
        }

        return result.ToImmutable( );
    }

    private static void AddDirectionalSelection( ImmutableArray<Rect2>.Builder result, TextLine line, int start, int end )
    {
        Rect2? pending = null;
        foreach ( var span in line.Spans )
        {
            if ( span.End <= start || span.Start >= end )
            {
                continue;
            }

            var box = new Rect2( span.Left, line.Top, span.Right, line.Top + line.Height );
            if ( pending is { } previous && box.Left <= previous.Right + PositionTolerance )
            {
                pending = previous.Union( box );
            }
            else
            {
                if ( pending is { } separate )
                {
                    result.Add( separate );
                }

                pending = box;
            }
        }

        if ( pending is { } final )
        {
            result.Add( final );
        }

        if ( end > line.Offset + line.Text.Length )
        {
            var x = CaretX( line, line.Offset + line.Text.Length );
            var left = line.RightToLeft ? x - MinimumSelectionWidth : x;
            result.Add( new( left, line.Top, left + MinimumSelectionWidth, line.Top + line.Height ) );
        }
    }
}
