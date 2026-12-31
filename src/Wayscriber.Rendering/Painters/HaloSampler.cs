using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Interaction.Boards;
using Wayscriber.Interaction.Canvas;
using Wayscriber.Interaction.Runtime.Core;

namespace Wayscriber.Rendering.Painters;

/// <summary>
/// What lies beneath the drawing: a colour, a picture or a frozen desktop over an area of the scene, or nothing known. Where redactions may
/// cover it for a shape, it has them, and how many shapes lie below that one.
/// </summary>
internal readonly record struct HaloGround( Rgba? Color, AssetId? Image, Rect2 Area, RedactionStack? Redactions = null, int Below = 0 )
{
    internal bool Known => Color is not null || Image is not null;
}

/// <summary>
/// What halos look at beneath the drawing, for the painter that owns it: over a picture or a frozen desktop, the stretches of a shape or of
/// pressure ink where its ink is hard to see, kept while the shape, its ink and the ground stay; and the colour under a text that its halo
/// contrasts with in the background view. It reads the painter's colours, background, view and decoded background image, and draws nothing.
/// </summary>
internal sealed partial class HaloSampler( ShapePainter painter, ShapeKindRegistry kinds, ShapeContext context ) : IDisposable
{
    /// <summary>
    /// What auto found for a shape where it was drawn, <paramref name="Shift"/> from where it is stored, as while it is being moved: a halo along
    /// all of it, along the stretches of <paramref name="Stretches"/>, or none.
    /// </summary>
    private sealed record HaloEntry( Shape Shape, Vector2 Shift, Rgba Ink, HaloGround Ground, bool Whole, SKPath? Stretches ) : IDisposable
    {
        public void Dispose( ) => Stretches?.Dispose( );
    }


    /// <summary>The stretches auto found for each shape over a picture or a frozen desktop, kept while the shape, its ink and the ground stay.</summary>
    private readonly NativeCache<ShapeId, HaloEntry> _halos = new( 8L * 1024 * 1024 );

    /// <summary>How far the shape being painted is drawn from where it is stored, as a selection being moved is; auto samples it there.</summary>
    internal Vector2 Shift { get; set; }

    /// <summary>The halo to draw for a shape: its whole path, the stretches of it where its ink is hard to see, or none.</summary>
    internal SKPath? HaloPath( Shape shape, SKPath path, Rgba ink, InkVisual? livePressure = null )
    {
        var (whole, stretches) = ResolveHalo( shape, path, ink, livePressure );

        return whole ? path : stretches;
    }

    private (bool Whole, SKPath? Stretches) ResolveHalo( Shape shape, SKPath? path, Rgba ink, InkVisual? livePressure )
    {
        if ( !painter.Colors.Rimmed || !ShapePainter.Haloed( shape ) )
        {
            return (false, null);
        }

        var ground = Ground( );
        if ( painter.Colors.RimmedEverywhere || !ground.Known )
        {
            return (true, null);
        }

        if ( ground.Image is null )
        {
            return (InkColors.Faint( ink, ground.Color!.Value ), null);
        }

        ground = livePressure is null ? painter.Covers.Over( ground, Reach( shape ) ) : painter.Covers.Over( ground );
        if ( livePressure is null && _halos.TryGet( shape.Id, out var cached ) &&
             ReferenceEquals( cached.Shape, shape ) &&
             cached.Shift == Shift &&
             cached.Ink == ink &&
             cached.Ground == ground )
        {
            return (cached.Whole, cached.Stretches);
        }

        // Without the picture's pixels in memory nothing is known beneath, so the halo goes everywhere, as over the live desktop.
        using var pixels = Pixels( ground );
        if ( pixels is null )
        {
            if ( livePressure is not null )
            {
                ReplaceLiveHalo( null );
            }

            return (true, null);
        }

        var (whole, stretches) = Stretches( shape, path, ink, ground, pixels, livePressure );
        if ( livePressure is not null )
        {
            ReplaceLiveHalo( stretches );

            return (whole, stretches);
        }

        _halos.Put( shape.Id, new( shape, Shift, ink, ground, whole, stretches ), (stretches?.PointCount ?? 0) * 16L + 128 );

        return (whole, stretches);
    }


    /// <summary>The box a shape's halo is looked for in, where the shape is drawn.</summary>
    private Rect2 Reach( Shape shape )
    {
        var local = painter.LocalBounds( shape );

        return shape
            .Placement.Transform( local )
            .Transform( local )
            .Inflate( shape.Style.Width / 2 + ShapePainter.HaloReach( shape.Style ) )
            .Translate( Shift );
    }

    /// <summary>What the ink being drawn is shown over: the ground, and every redaction of the document, as it lies on top of them all.</summary>
    internal HaloGround LiveGround( ) => painter.Covers.Over( Ground( ) );

    /// <summary>What the drawing is shown over now: a board or underlay colour, and a picture or the frozen desktop over its area.</summary>
    internal HaloGround Ground( ) => Ground( painter.Background, painter.View.Frozen, painter.View.DesktopArea );

    /// <summary>The ground of a backdrop as shown, over a live page the frozen desktop, if any, over its <paramref name="area"/> of the scene.</summary>
    private static HaloGround Ground( Backdrop background, FrozenBackground? frozen, Rect2 area )
    {
        if ( background.Picture is { Frame: { } frame } picture )
        {
            return new( background.Color, picture.Asset, frame );
        }

        if ( background.IsLive && frozen is { } desktop )
        {
            return new( null, desktop.Asset, area );
        }

        return new( background.Color, null, default );
    }

    /// <summary>The pixels of the ground's image, when this painter has them decoded in memory; none, and so a halo everywhere, otherwise.</summary>
    internal SKPixmap? Pixels( HaloGround ground ) => ground.Image is { } asset && painter.BackgroundImage( asset ) is { } image ? image.PeekPixels( ) : null;

    /// <summary>
    /// One pixmap's hoisted dimensions, row stride and pixel bytes, so per-sample lookups avoid repeated native queries and read opaque
    /// BGRA8888 pixels directly without unpremultiplying.
    /// </summary>
    internal readonly ref struct PixelView
    {
        private readonly SKPixmap _pixmap;

        private readonly ReadOnlySpan<byte> _bytes;

        private readonly int _rowBytes;

        private readonly bool _bgra8888;

        internal int Width { get; }

        internal int Height { get; }

        internal PixelView( SKPixmap pixmap )
        {
            var info = pixmap.Info;
            _pixmap = pixmap;
            Width = info.Width;
            Height = info.Height;
            _rowBytes = pixmap.RowBytes;
            _bgra8888 = info.ColorType == SKColorType.Bgra8888;
            _bytes = _bgra8888 ? pixmap.GetPixelSpan( ) : default;
        }

        internal bool TryReadOpaque( int x, int y, out Rgba color )
        {
            if ( _bgra8888 )
            {
                var offset = y * _rowBytes + x * 4;
                if ( _bytes[offset + 3] == byte.MaxValue )
                {
                    color = new Rgba( _bytes[offset + 2], _bytes[offset + 1], _bytes[offset] );

                    return true;
                }
            }

            color = default;

            return false;
        }

        internal SKColor GetPixelColor( int x, int y ) => _pixmap.GetPixelColor( x, y );
    }

    /// <summary>
    /// The stretches of a shape's path whose ink is hard to see over the picture beneath, as one path of segments, or none; a dot is whole or
    /// none. The path is sampled every half stroke width, at least every 2 units and at most 4096 times a contour, where the shape is drawn;
    /// each sample looks at the pixels on four sides of it, just beyond the stroke, and is faint when any of them is close to the ink.
    /// </summary>
    private (bool Whole, SKPath? Stretches) Stretches( Shape shape, SKPath? path, Rgba ink, HaloGround ground, SKPixmap pixels, InkVisual? livePressure )
    {
        if ( livePressure is not null )
        {
            return PressureStretches( livePressure, ink, ground, pixels, live: true );
        }

        if ( shape is StrokeShape { Pressure: not null } pressure )
        {
            return PressureStretches( PressureInk.Visual( pressure ), ink, ground, pixels, live: false );
        }

        if ( path is null )
        {
            return (false, null);
        }

        var toWorld = shape.Placement.Transform( kinds
            .For( shape )
            .LocalBounds( shape, context ) );

        var shift = Shift;
        var radius = shape.Style.Width / 2 + ShapePainter.HaloReach( shape.Style );
        var view = new PixelView( pixels );
        if ( shape is StrokeShape { Points.Length: 1 } dot )
        {
            return (Faint( toWorld.Transform( dot.Points[0] ) + shift, radius, ink, ground, in view ), null);
        }

        using var measure = new SKPathMeasure( path, false );
        using var builder = new SKPathBuilder( );
        var any = false;
        do
        {
            any |= Contour( measure, builder, Spacing( shape.Style ), toWorld, shift, radius, ink, ground, in view );
        } while ( measure.NextContour( ) );

        return (false, any ? builder.Detach( ) : null);
    }

    /// <summary>How far apart auto looks along a stroke: half its width, at least every 2 units.</summary>
    internal static float Spacing( Style style ) => MathF.Max( 2, style.Width / 2 );

    /// <summary>
    /// Adds the faint runs of the measured contour to <paramref name="builder"/>, each from half a step before its first faint sample to half a
    /// step after its last.
    /// </summary>
    private static bool Contour( SKPathMeasure measure, SKPathBuilder builder, float step, Affine2 toWorld, Vector2 shift, float radius, Rgba ink,
        HaloGround ground, in PixelView pixels )
    {
        var length = measure.Length;
        if ( length <= 0 )
        {
            return false;
        }

        var count = Math.Clamp( ( int ) MathF.Ceiling( length / step ), 1, 4096 );
        var spacing = length / count;
        var any = false;
        float? start = null;
        for ( var index = 0; index <= count; index++ )
        {
            var distance = index * spacing;
            var low = measure.GetPosition( distance, out var point ) &&
                      Faint( toWorld.Transform( new Point2( point.X, point.Y ) ) + shift, radius, ink, ground, in pixels );

            if ( low && start is null )
            {
                start = MathF.Max( 0, distance - spacing / 2 );
            }

            if ( !low && start is { } from )
            {
                any |= measure.GetSegment( from, MathF.Min( length, distance - spacing / 2 ), builder, true );
                start = null;
            }
        }

        if ( start is { } open )
        {
            any |= measure.GetSegment( open, length, builder, true );
        }

        return any;
    }

    /// <summary>Whether ink at a scene point is hard to see over the pixels on four sides of it, <paramref name="radius"/> away.</summary>
    internal static bool Faint( Point2 point, float radius, Rgba ink, HaloGround ground, in PixelView pixels )
    {
        ReadOnlySpan<(float X, float Y)> sides = [(radius, 0), (-radius, 0), (0, radius), (0, -radius)];
        foreach ( var (x, y) in sides )
        {
            if ( Beneath( new( point.X + x, point.Y + y ), ground, in pixels ) is not { } under || InkColors.Faint( ink, under ) )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The colour beneath a scene point as shown: the picture's pixel laid over its underlay, as the renderer lays it, or past the picture the
    /// underlay; none where nothing is known, as under a picture's translucent pixel with no underlay. What a redaction covers is never read: its
    /// fill lies there, or, under a blur or pixelate, nothing known.
    /// </summary>
    private static Rgba? Beneath( Point2 point, HaloGround ground, in PixelView pixels )
    {
        if ( ground.Redactions is { } redactions && redactions.At( point, ground.Below ) is { Covered: true } redacted )
        {
            return redacted.Fill;
        }

        var area = ground.Area;
        var x = ( int ) MathF.Floor( (point.X - area.Left) / MathF.Max( 1e-3f, area.Width ) * pixels.Width );
        var y = ( int ) MathF.Floor( (point.Y - area.Top) / MathF.Max( 1e-3f, area.Height ) * pixels.Height );
        if ( x < 0 || y < 0 || x >= pixels.Width || y >= pixels.Height )
        {
            return ground.Color;
        }

        if ( pixels.TryReadOpaque( x, y, out var opaque ) )
        {
            return opaque;
        }

        var pixel = pixels.GetPixelColor( x, y );
        if ( pixel.Alpha == 255 )
        {
            return new Rgba( pixel.Red, pixel.Green, pixel.Blue );
        }

        if ( ground.Color is not { } under )
        {
            return null;
        }

        var cover = pixel.Alpha / 255f;

        return new Rgba( Over( pixel.Red, under.R, cover ), Over( pixel.Green, under.G, cover ), Over( pixel.Blue, under.B, cover ) );
    }

    internal static byte Over( byte top, byte bottom, float cover ) => ( byte ) MathF.Round( top * cover + bottom * (1 - cover) );

    /// <summary>The text is sampled over a grid this many columns wide and rows high, as Wayscriber's probe averages an 8 × 4 surface.</summary>
    private const int GroundColumns = 8;

    private const int GroundRows = 4;

    private const int GroundSamples = GroundColumns * GroundRows;

    /// <summary>What one found background is charged in its cache, and how much the cache keeps before it lets the oldest go.</summary>
    private const long TextGroundBytes = 64;

    private const long TextGroundBudgetBytes = 64 * 1024;

    /// <summary>
    /// What the background under a text was found to be where it was drawn, <paramref name="Shift"/> from where it is stored, over the
    /// ground it was looked at on; none where any of it was not opaque and known.
    /// </summary>
    private sealed record TextGround( Shape Shape, Vector2 Shift, HaloGround Ground, Rgba? Color ) : IDisposable
    {
        /// <summary>Nothing native is held; the cache keeps what was found for as long as it keeps the halos.</summary>
        public void Dispose( )
        {
        }
    }

    private readonly NativeCache<ShapeId, TextGround> _textGrounds = new( TextGroundBudgetBytes );

    /// <summary>
    /// What text halos are shown over: the board the drawing was drawn on, for a picture taken off it, and what the screen shows under a
    /// live page, for a picture made without the screen; otherwise what this painter paints over.
    /// </summary>
    private HaloGround TextHaloGround( )
    {
        var background = painter.Colors.DrawnOn is { } drawnOn ? painter.Colors.Shown( drawnOn ) : painter.Background;
        if ( painter.Colors.Desktop is { } screen )
        {
            return Ground( background, screen.Frozen, screen.Area );
        }

        return Ground( background, painter.View.Frozen, painter.View.DesktopArea );
    }

    /// <summary>
    /// The board colour under a text where it is opaque, or the average of the picture or frozen desktop pixels under it where every one of
    /// them is opaque and known. Anything the desktop or nothing could show through is unknown, and the halo takes the text's colour.
    /// </summary>
    internal Rgba? GroundUnder( TextShape text, Rect2 frame )
    {
        var ground = TextHaloGround( );
        if ( ground.Image is null )
        {
            return Opaque( ground.Color );
        }

        ground = Covered( ground, text );
        if ( _textGrounds.TryGet( text.Id, out var cached ) &&
             ReferenceEquals( cached.Shape, text ) &&
             cached.Shift == Shift &&
             cached.Ground == ground )
        {
            return cached.Color;
        }

        // Without the picture's pixels in memory nothing is known beneath, as for the halo under ink.
        using var pixels = Pixels( ground );
        var found = pixels is null ? null : Average( text, frame, ground with { Color = Opaque( ground.Color ) }, pixels );
        _textGrounds.Put( text.Id, new( text, Shift, ground, found ), TextGroundBytes );

        return found;
    }

    /// <summary>
    /// The ground of a text with the redactions there. A drawing taken off its board can lack redactions that covered the board there, so it
    /// brings those of its page, and none of them may be read through, whether below or above the text.
    /// </summary>
    private HaloGround Covered( HaloGround ground, TextShape text )
    {
        if ( painter.Colors.Redactions is { } page )
        {
            return ground with { Redactions = page, Below = int.MaxValue };
        }

        return painter.Covers.Over( ground, Reach( text ) );
    }

    /// <summary>
    /// The mean of the colours at the centres of a grid over the text's frame, where the text is drawn, over a ground whose underlay is opaque or
    /// none: a translucent pixel is then known only over an underlay. None unless every sample is known.
    /// </summary>
    private Rgba? Average( TextShape text, Rect2 frame, HaloGround ground, SKPixmap pixels )
    {
        var toWorld = text.Placement.Transform( kinds
            .For( text )
            .LocalBounds( text, context ) );

        var view = new PixelView( pixels );
        var red = 0L;
        var green = 0L;
        var blue = 0L;
        for ( var row = 0; row < GroundRows; row++ )
        {
            for ( var column = 0; column < GroundColumns; column++ )
            {
                var local = new Point2( frame.Left + frame.Width * (column + 0.5f) / GroundColumns, frame.Top + frame.Height * (row + 0.5f) / GroundRows );
                if ( Beneath( toWorld.Transform( local ) + Shift, ground, in view ) is not { } color )
                {
                    return null;
                }

                red += color.R;
                green += color.G;
                blue += color.B;
            }
        }

        return new Rgba( ( byte ) (red / GroundSamples), ( byte ) (green / GroundSamples), ( byte ) (blue / GroundSamples) );
    }

    /// <summary>A colour that hides what is behind it, or none for a colour that lets anything through.</summary>
    private static Rgba? Opaque( Rgba? color ) => color is { A: byte.MaxValue } ? color : null;

    /// <summary>Keeps the stretches and text grounds of the shapes still shown, and lets go of the rest.</summary>
    internal void Retain( HashSet<ShapeId> ids )
    {
        _halos.Retain( ids );
        _textGrounds.Retain( ids );
    }

    internal void Trim( )
    {
        _halos.Trim( );
        _textGrounds.Trim( );
    }

    /// <summary>
    /// Lets go of every stretch kept for a shape, as when the halo or the pixels beneath change; the live ink painter lets go of those of the
    /// stroke being drawn.
    /// </summary>
    internal void ForgetHalos( )
    {
        _halos.Dispose( );
        ReplaceLiveHalo( null );
    }

    /// <summary>Lets go of every ground found under a text, as when the pixels beneath change.</summary>
    internal void ForgetTextGrounds( ) => _textGrounds.Dispose( );

    public void Dispose( )
    {
        _halos.Dispose( );
        _textGrounds.Dispose( );
        ForgetLiveStretches( );
    }
}
