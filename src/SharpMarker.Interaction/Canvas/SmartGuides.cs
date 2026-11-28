using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Canvas;

/// <summary>A thin guide line where a moving edge or centre snapped. It is chrome, so no document, export or capture holds it.</summary>
public sealed record GuideVisual( bool Outline = false );

/// <summary>
/// What a move or resize snaps to: the edges and centres of the other shapes on screen and of the page, each as a line with the span it runs along. The lines
/// are gathered once and sorted when the gesture starts, so each pointer motion only searches them, however many shapes a page holds.
/// </summary>
internal sealed class SmartGuides
{
    private const string Vertical = "smart-guide:x";

    private const string Horizontal = "smart-guide:y";

    /// <summary>How close to a line, in logical screen pixels, an edge snaps to it.</summary>
    private const float SnapPixels = 6;

    private const float GuidePixels = 1;

    private readonly record struct Line( float At, float Start, float End );

    private readonly record struct Hit( float Offset, Line Line );

    private readonly Line[] _vertical;

    private readonly Line[] _horizontal;

    private readonly float _reach;

    private Rect2? _shownVertical;

    private Rect2? _shownHorizontal;

    private SmartGuides( Line[] vertical, Line[] horizontal, float reach )
    {
        _vertical = vertical;
        _horizontal = horizontal;
        _reach = reach;
    }

    /// <summary>The lines a gesture on <paramref name="moving"/> snaps to; none while the setting is off.</summary>
    internal static SmartGuides? For( ISmartGuidesContext app, Scene scene, IReadOnlySet<ShapeId> moving )
    {
        if ( !app.SmartGuides )
        {
            return null;
        }

        var view = app.Viewport;
        var topLeft = view.ToScene( new Point2( 0, 0 ) );
        var bottomRight = view.ToScene( new Point2( view.Size.Width, view.Size.Height ) );
        var screen = new Rect2( topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y );
        var vertical = new List<Line>( );
        var horizontal = new List<Line>( );
        AddLines( vertical, horizontal, screen );
        foreach ( var shape in scene.Shapes )
        {
            if ( moving.Contains( shape.Id ) || RedactionKind.Hides( shape ) )
            {
                continue;
            }

            var bounds = app.Kinds.WorldBounds( shape, app.ShapeContext );
            if ( screen.Intersect( bounds ) is not null )
            {
                AddLines( vertical, horizontal, bounds );
            }
        }

        return new( Sorted( vertical ), Sorted( horizontal ), SnapPixels / view.Zoom );
    }

    private static void AddLines( List<Line> vertical, List<Line> horizontal, Rect2 bounds )
    {
        vertical.Add( new( bounds.Left, bounds.Top, bounds.Bottom ) );
        vertical.Add( new( bounds.Center.X, bounds.Top, bounds.Bottom ) );
        vertical.Add( new( bounds.Right, bounds.Top, bounds.Bottom ) );
        horizontal.Add( new( bounds.Top, bounds.Left, bounds.Right ) );
        horizontal.Add( new( bounds.Center.Y, bounds.Left, bounds.Right ) );
        horizontal.Add( new( bounds.Bottom, bounds.Left, bounds.Right ) );
    }

    private static Line[] Sorted( List<Line> lines )
    {
        var sorted = lines.ToArray( );
        Array.Sort( sorted, static ( left, right ) => left.At.CompareTo( right.At ) );

        return sorted;
    }

    internal void Clear( )
    {
        _shownVertical = null;
        _shownHorizontal = null;
    }

    /// <summary>What moves <paramref name="moved"/> onto the nearest lines, each axis on its own.</summary>
    internal Vector2 Snap( Rect2 moved )
    {
        var x = Closest( Nearest( _vertical, moved.Left ), Nearest( _vertical, moved.Center.X ), Nearest( _vertical, moved.Right ) );
        var y = Closest( Nearest( _horizontal, moved.Top ), Nearest( _horizontal, moved.Center.Y ), Nearest( _horizontal, moved.Bottom ) );
        var offset = new Vector2( x?.Offset ?? 0, y?.Offset ?? 0 );
        Show( x, y, moved.Translate( offset ) );

        return offset;
    }

    /// <summary>The dragged edges of <paramref name="span"/> at <paramref name="point"/>, on the nearest lines of the axes they move along.</summary>
    internal Point2 SnapEdges( Point2 point, bool across, bool along, Rect2 span )
    {
        var x = across ? Nearest( _vertical, point.X ) : null;
        var y = along ? Nearest( _horizontal, point.Y ) : null;
        Show( x, y, span );

        return new( point.X + (x?.Offset ?? 0), point.Y + (y?.Offset ?? 0) );
    }

    private void Show( Hit? x, Hit? y, Rect2 moved )
    {
        _shownVertical = x is { } vertical
            ? new Rect2( vertical.Line.At, MathF.Min( vertical.Line.Start, moved.Top ), vertical.Line.At, MathF.Max( vertical.Line.End, moved.Bottom ) )
            : null;

        _shownHorizontal = y is { } horizontal
            ? new Rect2( MathF.Min( horizontal.Line.Start, moved.Left ), horizontal.Line.At, MathF.Max( horizontal.Line.End, moved.Right ), horizontal.Line.At )
            : null;
    }

    private static Hit? Closest( Hit? first, Hit? second, Hit? third )
    {
        var best = first;
        foreach ( var other in ( ReadOnlySpan<Hit?> ) [second, third] )
        {
            if ( other is { } hit && (best is not { } shown || MathF.Abs( hit.Offset ) < MathF.Abs( shown.Offset )) )
            {
                best = other;
            }
        }

        return best;
    }

    /// <summary>The nearest line within reach of <paramref name="value"/>, searched in the sorted lines.</summary>
    private Hit? Nearest( Line[] lines, float value )
    {
        var low = 0;
        var high = lines.Length;
        while ( low < high )
        {
            var middle = low + (high - low) / 2;
            if ( lines[middle].At < value )
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        Hit? best = null;
        for ( var index = Math.Max( 0, low - 1 ); index < Math.Min( lines.Length, low + 1 ); index++ )
        {
            var offset = lines[index].At - value;
            if ( MathF.Abs( offset ) <= _reach && (best is not { } shown || MathF.Abs( offset ) < MathF.Abs( shown.Offset )) )
            {
                best = new( offset, lines[index] );
            }
        }

        return best;
    }

    internal void Build( DisplayListBuilder builder, Viewport view )
    {
        if ( _shownVertical is { } vertical )
        {
            var line = view.ToScreen( vertical );
            AddGuide( builder, Vertical, new( line.Left, line.Top, line.Left + GuidePixels, line.Bottom ) );
        }

        if ( _shownHorizontal is { } horizontal )
        {
            var line = view.ToScreen( horizontal );
            AddGuide( builder, Horizontal, new( line.Left, line.Top, line.Right, line.Top + GuidePixels ) );
        }
    }

    private static void AddGuide( DisplayListBuilder builder, string key, Rect2 bounds ) =>
        builder.Add( new( new( NodeLayer.Overlay, key, 0 ), bounds, NodeSpace.Screen, new GuideVisual( ) ) );
}
