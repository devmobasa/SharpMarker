using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// Collects vector ink, including stroke caps and joins, before fitting it to the shared icon square.
/// This runs only while an icon picture is recorded; steady-state painting reuses that picture.
/// </summary>
internal sealed class IconGeometry : IDisposable
{
    private readonly System.Collections.Generic.List<Part> _parts = [];

    private readonly Stack<Transform> _stack = [];

    private Transform _transform = new( 1, 0, 0, null );

    private SKRect _bounds;

    public void Save( ) => _stack.Push( _transform );

    public void Restore( ) => _transform = _stack.Pop( );

    public void Translate( float x, float y ) => _transform = _transform with
    {
        X = _transform.X + x * _transform.Scale,
        Y = _transform.Y + y * _transform.Scale
    };

    public void Scale( float scale ) => _transform = _transform with { Scale = _transform.Scale * scale };

    public void ClipRect( SKRect clip ) => _transform = _transform with { Clip = Map( clip ) };

    public void DrawPath( SKPath path, SKPaint ink )
    {
        var fill = ink.GetFillPath( path );
        var bounds = Map( fill.TightBounds );
        if ( _transform.Clip is { } clip )
        {
            bounds = SKRect.Intersect( bounds, clip );
        }

        _bounds = _parts.Count == 0 ? bounds : SKRect.Union( _bounds, bounds );
        _parts.Add( new( fill, _transform ) );
    }

    public void DrawLine( float x1, float y1, float x2, float y2, SKPaint ink )
    {
        using var builder = new SKPathBuilder( );
        builder.MoveTo( x1, y1 );
        builder.LineTo( x2, y2 );
        using var path = builder.Detach( );
        DrawPath( path, ink );
    }

    public void DrawRect( SKRect rect, SKPaint ink )
    {
        using var builder = new SKPathBuilder( );
        builder.AddRect( rect );
        using var path = builder.Detach( );
        DrawPath( path, ink );
    }

    public void DrawRoundRect( float x, float y, float width, float height, float rx, float ry, SKPaint ink ) =>
        DrawRoundRect( SKRect.Create( x, y, width, height ), rx, ry, ink );

    public void DrawRoundRect( SKRect rect, float rx, float ry, SKPaint ink )
    {
        using var builder = new SKPathBuilder( );
        builder.AddRoundRect( rect, rx, ry );
        using var path = builder.Detach( );
        DrawPath( path, ink );
    }

    public void DrawCircle( float x, float y, float radius, SKPaint ink ) => DrawOval( x, y, radius, radius, ink );

    public void DrawOval( float x, float y, float rx, float ry, SKPaint ink )
    {
        using var builder = new SKPathBuilder( );
        builder.AddOval( new( x - rx, y - ry, x + rx, y + ry ) );
        using var path = builder.Detach( );
        DrawPath( path, ink );
    }

    public void Draw( SKCanvas canvas, SKPoint center, float size, SKPaint ink )
    {
        var scale = size / MathF.Max( _bounds.Width, _bounds.Height );
        using var scope = new CanvasScope( canvas );
        canvas.Translate( center.X, center.Y );
        canvas.Scale( scale );
        canvas.Translate( -_bounds.MidX, -_bounds.MidY );
        ink.Style = SKPaintStyle.Fill;
        foreach ( var part in _parts )
        {
            DrawPart( canvas, part, ink );
        }
    }

    private static void DrawPart( SKCanvas canvas, Part part, SKPaint ink )
    {
        using var scope = new CanvasScope( canvas );
        if ( part.Transform.Clip is { } clip )
        {
            canvas.ClipRect( clip );
        }

        canvas.Translate( part.Transform.X, part.Transform.Y );
        canvas.Scale( part.Transform.Scale );
        canvas.DrawPath( part.Path, ink );
    }

    private SKRect Map( SKRect bounds ) => new(
        bounds.Left * _transform.Scale + _transform.X,
        bounds.Top * _transform.Scale + _transform.Y,
        bounds.Right * _transform.Scale + _transform.X,
        bounds.Bottom * _transform.Scale + _transform.Y );

    public void Dispose( )
    {
        foreach ( var part in _parts )
        {
            part.Path.Dispose( );
        }
    }

    private readonly record struct Transform( float Scale, float X, float Y, SKRect? Clip );

    private sealed record Part( SKPath Path, Transform Transform );
}
