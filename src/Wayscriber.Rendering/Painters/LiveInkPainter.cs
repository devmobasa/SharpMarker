using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Interaction.Boards;

namespace Wayscriber.Rendering.Painters;

/// <summary>
/// The ink being drawn, painted as it grows without building it again: its path extended point by point, with an index of its blocks so
/// that a repaint of the newest ink draws only the part of it there; pressure ink's outline and halo outline, framed each paint; and the
/// halo under it. It has its own paint, and takes the style, ink colours and halo drawing from the painter that owns it.
/// </summary>
internal sealed partial class LiveInkPainter( ShapePainter painter, HaloSampler sampler ) : IDisposable
{
    private readonly SKPaint _paint = new( ) { IsAntialias = true };

    private SKPath? _inkPrefix;

    private SKPathBuilder? _inkBuilder;

    /// <summary>How many of the ink's points the path holds.</summary>
    private int _inkCount;

    /// <summary>The ink's own bounds across the points added so far, in the ink's local coordinates.</summary>
    private Rect2? _inkBounds;

    private readonly InkRegionIndex _inkRegions = new( );

    private PressureOutline? _pressureInk;

    private PressureOutline? _pressureHalo;

    internal bool Antialiasing
    {
        get => _paint.IsAntialias;
        set => _paint.IsAntialias = value;
    }

    /// <summary>The paths kept for the ink being drawn: its path so far and pressure ink's outlines, as the painter counts them.</summary>
    internal CacheUsage Usage
    {
        get
        {
            var prefix = new CacheUsage( _inkPrefix is null ? 0 : 1, (_inkPrefix?.PointCount ?? 0) * 16L );

            return Add( Add( prefix, _pressureInk ), _pressureHalo );
        }
    }

    /// <summary>A usage with a pressure outline's path added to it, if there is one.</summary>
    internal static CacheUsage Add( CacheUsage usage, PressureOutline? outline ) =>
        outline is null ? usage : new( usage.Entries + 1, usage.Bytes + outline.Bytes );

    internal void Paint( SKCanvas canvas, InkVisual ink, Rect2? region = null )
    {
        Track( ink );

        if ( ink.HasPressure )
        {
            PaintPressureInk( canvas, ink );

            return;
        }

        if ( ink.Count == 0 )
        {
            return;
        }

        ExtendPath( ink );
        if ( canvas.IsClipEmpty )
        {
            return;
        }

        var clipRegion = region ?? ClipRegion( canvas, ink );
        using var local = clipRegion is { } changed && _inkCount > 1 ? _inkRegions.Build( ink, changed, InkReach( ink ) ) : null;
        if ( local is { IsEmpty: true } )
        {
            return;
        }

        using var canvasScope = new CanvasScope( canvas );
        canvas.Translate( ink.Prototype.Placement.Origin.X, ink.Prototype.Placement.Origin.Y );
        painter.SetStyle( _paint, ink.Prototype.Style, ShapePainter.Highlighter( ink.Prototype ) );
        _paint.Style = SKPaintStyle.Stroke;
        if ( local is null )
        {
            _inkPrefix ??= _inkBuilder!.Snapshot( );
        }

        var path = local ?? _inkPrefix!;
        PaintInkHalo( canvas, ink, path, clipRegion );
        if ( _inkCount == 1 )
        {
            _paint.Style = SKPaintStyle.Fill;
            var point = ink.PointAt( 0 );
            canvas.DrawCircle( point.X, point.Y, ink.Prototype.Style.Width / 2, _paint );
        }
        else
        {
            canvas.DrawPath( path, _paint );
        }

        canvas.Restore( );
    }

    private void ExtendPath( InkVisual ink )
    {
        if ( _inkCount == ink.Count )
        {
            return;
        }

        _inkPrefix?.Dispose( );
        _inkPrefix = null;
        _inkBuilder ??= new( );
        for ( var i = _inkCount; i < ink.Count; i++ )
        {
            var raw = ink.PointAt( i );
            var point = RenderPrimitives.Point( raw );
            if ( i == 0 )
            {
                _inkBuilder.MoveTo( point );
                _inkBounds = Rect2.FromPoints( raw, raw );
            }
            else
            {
                _inkBuilder.LineTo( point );
                _inkBounds = _inkBounds!.Value.Union( Rect2.FromPoints( raw, raw ) );
            }
        }

        _inkCount = ink.Count;
    }

    private Rect2? ClipRegion( SKCanvas canvas, InkVisual ink )
    {
        var bounds = canvas.LocalClipBounds;
        if ( bounds.IsEmpty )
        {
            return null;
        }

        var clip = new Rect2( bounds.Left, bounds.Top, bounds.Right, bounds.Bottom );
        if ( _inkBounds is { } localBounds && Contains( clip, InkSceneBounds( ink, localBounds ) ) )
        {
            return null;
        }

        return clip;
    }

    private Rect2 InkSceneBounds( InkVisual ink, Rect2 localBounds )
    {
        var origin = ink.Prototype.Placement.Origin;

        return localBounds
            .Translate( new( origin.X, origin.Y ) )
            .Inflate( InkReach( ink ) );
    }

    private float InkReach( InkVisual ink ) =>
        ShapeStrokeBounds.StrokeReach( ink.Prototype, ink.Prototype.Style.Width + 2 * painter.HaloPadding( ink.Prototype ) ) + 1;

    private static bool Contains( Rect2 outer, Rect2 inner ) =>
        outer.Left <= inner.Left && outer.Top <= inner.Top && outer.Right >= inner.Right && outer.Bottom >= inner.Bottom;

    private void PaintPressureInk( SKCanvas canvas, InkVisual ink )
    {
        if ( ink.Count == 0 )
        {
            return;
        }

        _pressureInk ??= new( );
        using var path = _pressureInk.Frame( ink );
        using var scope = new CanvasScope( canvas );
        canvas.Translate( ink.Prototype.Placement.Origin.X, ink.Prototype.Placement.Origin.Y );
        sampler.Shift = default;
        painter.SetStyle( _paint, ink.Prototype.Style, ShapePainter.Highlighter( ink.Prototype ) );
        PaintPressureHalo( canvas, ink, path );
        _paint.Style = SKPaintStyle.Fill;
        canvas.DrawPath( path, _paint );
    }

    /// <summary>Lays the halo, if any, under pressure ink being drawn, building the grown outline only when the whole halo is needed.</summary>
    private void PaintPressureHalo( SKCanvas canvas, InkVisual ink, SKPath outline )
    {
        var shape = ink.Prototype;
        if ( !painter.Colors.Rimmed || !ShapePainter.Haloed( shape ) )
        {
            return;
        }

        var (whole, stretches) = sampler.PressureHalo( shape, painter.Ink( shape.Style.Stroke ), ink );
        if ( whole )
        {
            _pressureHalo ??= new( );
            using var grown = _pressureHalo.Frame( ink, ShapePainter.HaloReach( shape.Style ) );
            painter.DrawPressureHalo( canvas, _paint, shape, grown, outline );
        }
        else if ( stretches is not null )
        {
            painter.DrawPressureHalo( canvas, _paint, shape, stretches, outline );
        }
    }

    public void Dispose( )
    {
        Forget( );
        _paint.Dispose( );
    }
}
