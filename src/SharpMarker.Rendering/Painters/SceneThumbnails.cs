using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// Pictures of scenes for the scene list. Each is rendered once per scene version at its device size and reused until the
/// scene changes, so a scene with many shapes costs one small render, not one per frame.
/// </summary>
/// <remarks>
/// A thumbnail paints with its own <see cref="ShapePainter"/>, set up with its scene's background, so redactions sample that scene
/// and a highlighter reads that scene's board. Images come only from those the frame's painter has already decoded: rendering a
/// thumbnail never decodes, never switches the frame's background image and never consumes pixels meant for it. A thumbnail
/// rendered without one of its images is rendered again once that image is decoded, and one that used an image is rendered again
/// when that image changes; either way the painter's processed redactions, which sampled the old pixels, are dropped first. The
/// snapshot is all a thumbnail keeps: after each render the painter lets go of the scene's shapes, paths and redactions.
/// </remarks>
internal sealed class SceneThumbnails : IDisposable
{
    private const int Capacity = 64;

    private sealed record Entry(
        Scene Scene,
        Backdrop Backdrop,
        Rect2 Frame,
        int Width,
        int Height,
        SKImage Image,
        ImmutableHashSet<AssetId> Used,
        ImmutableHashSet<AssetId> Missing );

    private readonly Dictionary<SceneId, Entry> _cache = [];

    private readonly SKPaint _paint = new( ) { IsAntialias = true };

    private readonly Func<AssetId, SKImage?> _decoded;

    private readonly Func<SceneId, Rect2?>? _frame;

    private readonly ShapePainter _painter;

    private readonly HashSet<AssetId> _used = [];

    private readonly HashSet<AssetId> _missing = [];

    /// <param name="decoded">An image the frame's painter has already decoded, or null; asking never decodes.</param>
    /// <param name="frame">Reads the scene area on the render owner thread, only for visible thumbnails; null keeps their reference frames.</param>
    /// <param name="scales">How much smaller than its picture each decoded image is; none is without it.</param>
    internal SceneThumbnails( SkiaTextLayoutEngine text, Func<AssetId, SKImage?> decoded, Func<SceneId, Rect2?>? frame = null,
        Func<AssetId, Vector2>? scales = null )
    {
        _decoded = decoded;
        _frame = frame;
        _painter = new( text, new ImageSource( pending: _ => true, borrowed: Borrow, copyScale: scales ), new( Paths: 2 * 1024 * 1024, Images: 1 ) );
    }

    /// <summary>Resolve monitor frames before chrome damage is compared, so a changed frame repaints even when its scene is unchanged.</summary>
    internal ImmutableArray<DisplayNode> WithFrames( ImmutableArray<DisplayNode> nodes )
    {
        if ( _frame is null )
        {
            return nodes;
        }

        ImmutableArray<DisplayNode>.Builder? resolved = null;
        // Display lists are ordered by layer. Only chrome has thumbnails, so ordinary frames never scan the document's shapes here.
        for ( var index = nodes.Length - 1; index >= 0; index-- )
        {
            var node = nodes[index];
            if ( node.Key.Layer < NodeLayer.Chrome )
            {
                break;
            }

            if ( node.Payload is not SceneThumbnailVisual thumbnail )
            {
                continue;
            }

            var frame = _frame( thumbnail.Scene.Id );
            if ( frame is null || frame == thumbnail.Frame )
            {
                continue;
            }

            resolved ??= nodes.ToBuilder( );
            resolved[index] = node with { Payload = thumbnail with { Frame = frame } };
        }

        return resolved?.ToImmutable( ) ?? nodes;
    }

    private SKImage? Borrow( AssetId asset )
    {
        var image = _decoded( asset );
        _used.Add( asset );
        if ( image is null )
        {
            _missing.Add( asset );
        }

        return image;
    }

    internal void Paint( SKCanvas canvas, SKRect bounds, SceneThumbnailVisual visual, float scale = 1 )
    {
        var width = Math.Max( 1, ( int ) MathF.Round( bounds.Width * scale ) );
        var height = Math.Max( 1, ( int ) MathF.Round( bounds.Height * scale ) );
        var frame = visual.Frame ?? new Rect2( 0, 0, visual.Reference.Width, visual.Reference.Height );
        if ( !_cache.TryGetValue( visual.Scene.Id, out var entry ) ||
             !ReferenceEquals( entry.Scene, visual.Scene ) ||
             entry.Backdrop != visual.Backdrop ||
             entry.Frame != frame ||
             entry.Width != width ||
             entry.Height != height ||
             entry.Missing.Any( asset => _decoded( asset ) is not null ) )
        {
            if ( _cache.Remove( visual.Scene.Id, out var stale ) )
            {
                foreach ( var arrived in stale.Missing.Where( asset => _decoded( asset ) is not null ) )
                {
                    _painter.InvalidateImages( arrived );
                }

                stale.Image.Dispose( );
            }

            if ( _cache.Count >= Capacity )
            {
                Clear( );
            }

            entry = Render( visual, frame, width, height );
            _cache[visual.Scene.Id] = entry;
        }

        using ( var clip = new SKRoundRect( bounds, 3, 3 ) )
        {
            canvas.Save( );
            canvas.ClipRoundRect( clip, antialias: true );
            canvas.DrawImage( entry.Image, bounds, new SKSamplingOptions( SKFilterMode.Linear ) );
            canvas.Restore( );
        }

        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 1;
        _paint.Color = new SKColor( 255, 255, 255, 60 );
        canvas.DrawRoundRect( bounds, 3, 3, _paint );
    }

    /// <summary>The colour profile the scenes are shown in, as on the canvas; the composer drops every thumbnail when it changes.</summary>
    internal InkColors Colors
    {
        get => _painter.Colors;
        set => _painter.Colors = value;
    }

    /// <summary>Drops the thumbnails that used an image whose pixels changed, or every thumbnail.</summary>
    internal void InvalidateImages( AssetId? asset )
    {
        _painter.InvalidateImages( asset );
        foreach ( var (id, entry) in _cache
                     .Where( pair => asset is not { } changed || pair.Value.Used.Contains( changed ) )
                     .ToArray( ) )
        {
            entry.Image.Dispose( );
            _cache.Remove( id );
        }
    }

    private Entry Render( SceneThumbnailVisual visual, Rect2 frame, int width, int height )
    {
        _used.Clear( );
        _missing.Clear( );
        using var surface = SKSurface.Create( new SKImageInfo( width, height, SKImageInfo.PlatformColorType, SKAlphaType.Premul ) );
        if ( surface is null )
        {
            throw new InvalidOperationException( "Unable to allocate a scene thumbnail surface." );
        }

        var canvas = surface.Canvas;
        var scene = visual.Scene;
        var background = Colors.Shown( visual.Backdrop );
        canvas.Clear( background.Color is null ? new SKColor( 40, 44, 52 ) : SKColors.Transparent );
        canvas.Scale( MathF.Min( width / MathF.Max( 1, frame.Width ), height / MathF.Max( 1, frame.Height ) ) );
        var viewport = new Viewport( new( frame.Width, frame.Height ) ) { Offset = new( frame.Left, frame.Top ) };
        _painter.PaintOver( background, viewport );

        try
        {
            PaintBackdrop( canvas, background, viewport );
            var nodes = ImmutableArray.CreateBuilder<DisplayNode>( scene.Shapes.Length );
            foreach ( var shape in scene.Shapes )
            {
                nodes.Add( new( new( NodeLayer.Document, LocalNames.Thumbnail, 0, shape.Id ), _painter.PaintedBounds( shape ), NodeSpace.World, shape ) );
            }

            _painter.PaintDocument( canvas, new( nodes.MoveToImmutable( ), null ), viewport );

            return new( scene, visual.Backdrop, frame, width, height, surface.Snapshot( ),
                [.. _used], [.. _missing] );
        }
        finally
        {
            _painter.Forget( );
        }
    }

    private void PaintBackdrop( SKCanvas canvas, Backdrop background, Viewport viewport )
    {
        using var scope = new CanvasScope( canvas );
        canvas.Translate( viewport.Origin.X, viewport.Origin.Y );

        // Paper and pictures use the same scene coordinates as the drawing, including a monitor's nonzero origin.
        BoardPainter.Paint( canvas, background, repeat: false );
        if ( background.Picture is not { Frame: { } frame } picture )
        {
            return;
        }

        var destination = RenderPrimitives.Rect( frame );
        if ( Borrow( picture.Asset ) is null )
        {
            PictureGlyph( canvas, destination );
        }
        else
        {
            _painter.PaintBackgroundImage( canvas, picture.Asset, destination );
        }
    }

    /// <summary>A background image that is not decoded yet: a small picture outline in the middle of its frame.</summary>
    private void PictureGlyph( SKCanvas canvas, SKRect frame )
    {
        var side = MathF.Min( frame.Width, frame.Height ) * 0.3f;
        var box = new SKRect( frame.MidX - side / 2, frame.MidY - side * 0.4f, frame.MidX + side / 2, frame.MidY + side * 0.4f );
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = MathF.Max( 1, side * 0.06f );
        _paint.Color = new SKColor( 255, 255, 255, 110 );
        canvas.DrawRoundRect( box, side * 0.08f, side * 0.08f, _paint );
        using var builder = new SKPathBuilder( );
        builder.MoveTo( box.Left + side * 0.12f, box.Bottom - side * 0.12f );
        builder.LineTo( box.Left + side * 0.4f, box.MidY );
        builder.LineTo( box.Left + side * 0.6f, box.Bottom - side * 0.25f );
        builder.LineTo( box.Left + side * 0.75f, box.MidY + side * 0.05f );
        builder.LineTo( box.Right - side * 0.12f, box.Bottom - side * 0.12f );
        using var hills = builder.Detach( );
        canvas.DrawPath( hills, _paint );
        _paint.Style = SKPaintStyle.Fill;
        canvas.DrawCircle( box.Right - side * 0.28f, box.Top + side * 0.24f, side * 0.07f, _paint );
    }

    private void Clear( )
    {
        foreach ( var entry in _cache.Values )
        {
            entry.Image.Dispose( );
        }

        _cache.Clear( );
    }

    public void Dispose( )
    {
        Clear( );
        _painter.Dispose( );
        _paint.Dispose( );
    }
}

file static class LocalNames
{
    internal const string Thumbnail = "thumbnail";
}
