using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Interaction.Boards;
using Wayscriber.Interaction.Canvas;

namespace Wayscriber.Rendering.Painters;

/// <summary>
/// The halo under the ink being drawn. On, or over a board or the live desktop, it is the ink's own path, or the part of it repainted, as
/// for a shape. Over a picture or a frozen desktop each new segment is sampled as a stroke's path is, as the ink grows, each point once;
/// its faint runs, each from halfway before its first faint sample to halfway after its last, are kept in blocks of at most 64 samples with
/// the area each covers, so a repaint of the newest ink draws only the blocks it touches.
/// </summary>
internal sealed partial class LiveInkPainter
{
    private const int InkHaloBlock = 64;

    /// <summary>A sealed block of the ink's halo, in the ink's own coordinates, and the area it covers.</summary>
    private sealed record HaloBlock( SKPath Path, Rect2 Bounds ) : IDisposable
    {
        public void Dispose( ) => Path.Dispose( );
    }

    private readonly List<HaloBlock> _inkHaloBlocks = [];

    /// <summary>The block being filled, the area it covers so far and how many samples it holds.</summary>
    private SKPathBuilder? _inkHaloBuilder;

    private Rect2? _inkHaloBounds;

    private int _inkHaloSamples;

    /// <summary>How many of the ink's points have been looked at, the last sample and whether it was faint.</summary>
    private int _inkHaloPoints;

    private Point2? _inkHaloLast;

    private bool _inkHaloLastFaint;

    private bool _inkAnyFaint;

    /// <summary>
    /// Lays the halo, if any, under the ink being drawn, whose path is <paramref name="path"/>: all of it, or with <paramref name="region"/>,
    /// the part of the scene repainted, the part of it there.
    /// </summary>
    private void PaintInkHalo( SKCanvas canvas, InkVisual ink, SKPath path, Rect2? region )
    {
        var shape = ink.Prototype;
        if ( !painter.Colors.Rimmed || !ShapePainter.Haloed( shape ) )
        {
            return;
        }

        var color = painter.Ink( shape.Style.Stroke );
        Point2? dot = ink.Count == 1 ? ink.PointAt( 0 ) : null;
        var ground = sampler.LiveGround( );
        if ( painter.Colors.RimmedEverywhere || !ground.Known || ground.Image is null && InkColors.Faint( color, ground.Color!.Value ) )
        {
            painter.DrawHalo( canvas, _paint, shape, path, path, color, dot );

            return;
        }

        if ( ground.Image is null )
        {
            return;
        }

        using ( var pixels = sampler.Pixels( ground ) )
        {
            if ( pixels is null )
            {
                painter.DrawHalo( canvas, _paint, shape, path, path, color, dot );

                return;
            }

            ExtendInkHalo( ink, color, ground, pixels );
        }

        if ( !_inkAnyFaint )
        {
            return;
        }

        using var halo = InkHaloPath( ink, region );
        if ( halo is not null )
        {
            painter.DrawHalo( canvas, _paint, shape, path, halo, color, dot );
        }
    }

    /// <summary>
    /// Samples the ink's new segments, each point once, half a stroke width apart as a stroke's path is sampled. <see cref="Track"/> resets the
    /// samples when the stroke, its points, its ink colour or the ground change.
    /// </summary>
    private void ExtendInkHalo( InkVisual ink, Rgba color, HaloGround ground, SKPixmap pixels )
    {
        var origin = ink.Prototype.Placement.Origin;
        var style = ink.Prototype.Style;
        var radius = style.Width / 2 + ShapePainter.HaloReach( style );
        var step = HaloSampler.Spacing( style );
        var view = new HaloSampler.PixelView( pixels );
        for ( ; _inkHaloPoints < ink.Count; _inkHaloPoints++ )
        {
            var point = ink.PointAt( _inkHaloPoints );
            var from = _inkHaloLast ?? point;
            var along = point - from;
            var count = _inkHaloLast is null ? 1 : Math.Max( 1, ( int ) MathF.Ceiling( along.Length / step ) );
            for ( var sample = 1; sample <= count; sample++ )
            {
                var at = _inkHaloLast is null ? point : from + along * (sample / ( float ) count);
                AddInkSample( at, HaloSampler.Faint( new( origin.X + at.X, origin.Y + at.Y ), radius, color, ground, in view ) );
            }
        }
    }

    /// <summary>Adds a sample to the halo's runs: a faint one starts or continues a run, and the first that is not ends it halfway to it.</summary>
    private void AddInkSample( Point2 at, bool faint )
    {
        if ( faint || _inkHaloLastFaint )
        {
            _inkHaloBuilder ??= new( );
            var edge = _inkHaloLast is { } last && faint != _inkHaloLastFaint ? last + (at - last) * 0.5f : at;
            if ( faint && !_inkHaloLastFaint )
            {
                // A run of one sample is a line of no length, which the halo's round cap draws as a dot.
                MoveInkHalo( edge );
            }

            LineInkHalo( faint ? at : edge );
            _inkAnyFaint |= faint;
        }

        _inkHaloLast = at;
        _inkHaloLastFaint = faint;
        if ( ++_inkHaloSamples >= InkHaloBlock )
        {
            SealInkHalo( );
        }
    }

    private void MoveInkHalo( Point2 at )
    {
        _inkHaloBuilder!.MoveTo( RenderPrimitives.Point( at ) );
        _inkHaloBounds = _inkHaloBounds is { } bounds ? bounds.Union( Rect2.FromPoints( at, at ) ) : Rect2.FromPoints( at, at );
    }

    private void LineInkHalo( Point2 at )
    {
        _inkHaloBuilder!.LineTo( RenderPrimitives.Point( at ) );
        _inkHaloBounds = _inkHaloBounds is { } bounds ? bounds.Union( Rect2.FromPoints( at, at ) ) : Rect2.FromPoints( at, at );
    }

    /// <summary>Seals the block being filled, and starts the next from the last sample when a run goes on.</summary>
    private void SealInkHalo( )
    {
        if ( _inkHaloBuilder is { } builder && _inkHaloBounds is { } bounds )
        {
            _inkHaloBlocks.Add( new( builder.Snapshot( ), bounds ) );
        }

        _inkHaloBuilder?.Dispose( );
        _inkHaloBuilder = null;
        _inkHaloBounds = null;
        _inkHaloSamples = 0;
        if ( _inkHaloLastFaint && _inkHaloLast is { } last )
        {
            _inkHaloBuilder = new( );
            MoveInkHalo( last );
        }
    }

    /// <summary>The halo of the blocks that reach the part of the scene repainted, or of all of them, in the ink's own coordinates.</summary>
    private SKPath? InkHaloPath( InkVisual ink, Rect2? region )
    {
        var origin = ink.Prototype.Placement.Origin;
        var local = region?.Translate( new( -origin.X, -origin.Y ) );
        var pad = ShapeStrokeBounds.StrokeReach( ink.Prototype, ink.Prototype.Style.Width + 2 * ShapePainter.HaloReach( ink.Prototype.Style ) ) + 1;
        using var builder = new SKPathBuilder( );
        var added = false;
        foreach ( var block in _inkHaloBlocks )
        {
            if ( local is not { } area ||
                 block
                     .Bounds.Inflate( pad )
                     .Intersect( area ) is not null )
            {
                builder.AddPath( block.Path, SKPathAddMode.Append );
                added = true;
            }
        }

        if ( _inkHaloBuilder is { } open &&
             (local is not { } tailArea ||
              _inkHaloBounds is { } openBounds &&
              openBounds
                  .Inflate( pad )
                  .Intersect( tailArea ) is not null) )
        {
            using var tail = open.Snapshot( );
            builder.AddPath( tail, SKPathAddMode.Append );
            added = true;
        }

        return added ? builder.Detach( ) : null;
    }

    private void ResetInkHalo( )
    {
        foreach ( var block in _inkHaloBlocks )
        {
            block.Dispose( );
        }

        _inkHaloBlocks.Clear( );
        _inkHaloBuilder?.Dispose( );
        _inkHaloBuilder = null;
        _inkHaloBounds = null;
        _inkHaloSamples = 0;
        _inkHaloPoints = 0;
        _inkHaloLast = null;
        _inkHaloLastFaint = false;
        _inkAnyFaint = false;
    }
}
