using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class PressurePaintingTests
{
    private const string LiveInkNode = "pressure-ink";

    [Fact]
    public void ATranslucentTaperDoesNotAccumulateOpacityAtJointsOrSelfOverlap( )
    {
        var stroke = Stroke( ) with { Points = [new( 40, 150 ), new( 360, 150 ), new( 40, 150 )], Pressure = [.25f, 1, .25f] };
        stroke = stroke with { Style = stroke.Style with { Opacity = .5f } };
        using var pixels = Draw( stroke );
        Assert.InRange( pixels.GetPixel( 200, 150 ).Alpha, 127, 128 );
        Assert.InRange( pixels.GetPixel( 40, 150 ).Alpha, 127, 128 );
        Assert.Equal( 0, pixels.GetPixel( 40, 157 ).Alpha );
        Assert.InRange( pixels.GetPixel( 360, 167 ).Alpha, 127, 128 );
    }

    [Theory]
    [InlineData( LineCap.Butt )]
    [InlineData( LineCap.Square )]
    [InlineData( LineCap.Round )]
    public void PressureDotsStayRound( LineCap cap )
    {
        var stroke = Stroke( ) with { Points = [new( 100, 150 )], Pressure = [1] };
        stroke = stroke with { Style = stroke.Style with { Cap = cap, Join = LineJoin.Miter } };
        using var pixels = Draw( stroke );
        Assert.Equal( 255, pixels.GetPixel( 100, 150 ).Alpha );
        Assert.Equal( 0, pixels.GetPixel( 82, 132 ).Alpha );
        Assert.Equal( 255, pixels.GetPixel( 84, 150 ).Alpha );
    }

    [Theory]
    [InlineData( LineCap.Butt, LineJoin.Bevel )]
    [InlineData( LineCap.Square, LineJoin.Miter )]
    [InlineData( LineCap.Round, LineJoin.Round )]
    public void FullWidthPressureSegmentsKeepRoundCapsAndJoins( LineCap cap, LineJoin join )
    {
        var stroke = Stroke( ) with { Points = [new( 100, 150 ), new( 180, 150 ), new( 180, 230 )], Pressure = [1, 1, 1] };
        stroke = stroke with { Style = stroke.Style with { Cap = cap, Join = join } };
        using var pixels = Draw( stroke );
        Assert.Equal( 255, pixels.GetPixel( 84, 150 ).Alpha );
        Assert.Equal( 0, pixels.GetPixel( 84, 134 ).Alpha );
        Assert.Equal( 255, pixels.GetPixel( 193, 137 ).Alpha );
        Assert.Equal( 0, pixels.GetPixel( 197, 133 ).Alpha );
        Assert.Equal( 255, pixels.GetPixel( 180, 246 ).Alpha );
        Assert.Equal( 0, pixels.GetPixel( 196, 246 ).Alpha );
    }

    [Theory]
    [InlineData( false, 16 )]
    [InlineData( true, 16 )]
    [InlineData( false, 64 )]
    [InlineData( true, 64 )]
    public void PressureOutlinesPreserveSelfOverlapsHolesAndContainedDiscs( bool reverse, int pointsPerTurn )
    {
        var points = ImmutableArray.CreateBuilder<Point2>( );
        var fractions = ImmutableArray.CreateBuilder<float>( );
        for ( var index = 0; index < 130; index++ )
        {
            var angle = index * MathF.Tau / pointsPerTurn;
            points.Add( new( 200 + 100 * MathF.Cos( angle ), 150 + 80 * MathF.Sin( angle ) ) );
            fractions.Add( index % 7 == 0 ? 1 : .25f );
        }

        var stroke = Stroke( ) with { Points = points.ToImmutable( ), Pressure = fractions.ToImmutable( ) };
        if ( reverse )
        {
            stroke = stroke with { Points = [.. stroke.Points.Reverse( )], Pressure = [.. stroke.Pressure!.Value.Reverse( )] };
        }

        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text ) { Antialiasing = false };
        using var pixels = ComposerTests.Target( );
        using var canvas = new SKCanvas( pixels );
        canvas.Clear( SKColors.Transparent );
        painter.Paint( canvas, stroke );
        var hulls = PressureHulls( stroke );
        for ( var y = 0; y < pixels.Height; y += 3 )
        {
            for ( var x = 0; x < pixels.Width; x += 3 )
            {
                var point = new Point2( x + .5f, y + .5f );
                if ( hulls.Any( hull => hull.HitTest( point, -.25f ) ) )
                {
                    Assert.True( pixels.GetPixel( x, y ).Alpha == 255, $"Missing pressure coverage at {point}, reverse={reverse}" );
                }
                else if ( !hulls.Any( hull => hull.HitTest( point, .25f ) ) )
                {
                    Assert.True( pixels.GetPixel( x, y ).Alpha == 0, $"Extra pressure coverage at {point}, reverse={reverse}" );
                }
            }
        }
    }

    private static List<TaperedSegment> PressureHulls( StrokeShape stroke )
    {
        var result = new List<TaperedSegment>( );
        for ( var index = 1; index < stroke.Points.Length; index++ )
        {
            var first = stroke.Style.Width / 2 * stroke.Pressure!.Value[index - 1];
            var last = stroke.Style.Width / 2 * stroke.Pressure.Value[index];
            result.Add( new( stroke.Points[index - 1], stroke.Points[index], first, last ) );
        }

        return result;
    }

    [Theory]
    [InlineData( StrokeHalo.Off )]
    [InlineData( StrokeHalo.On )]
    public void RestylingAndRestoringTheWidthInvalidatesTheCachedOutlines( StrokeHalo halo )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text ) { Colors = InkColors.For( ColorProfile.Normal, halo ) };
        using var pixels = ComposerTests.Target( );
        using var canvas = new SKCanvas( pixels );
        var narrow = Stroke( );
        var wide = narrow with { Style = narrow.Style with { Width = 80 } };
        foreach ( var stroke in new[] { narrow, wide, narrow, wide } )
        {
            canvas.Clear( SKColors.Transparent );
            painter.Paint( canvas, stroke );
            Assert.Equal( stroke.Style.Width == 80, pixels.GetPixel( 360, 180 ).Alpha > 0 );
            if ( halo == StrokeHalo.On )
            {
                Assert.True( pixels.GetPixel( 40, 150 + ( int ) stroke.Style.Width / 8 + 1 ).Alpha > 0 );
            }
        }

        using var outline = PressureInk.Build( PressureInk.Visual( wide ) );
        var charge = PressureInk.Charge( outline );
        if ( halo == StrokeHalo.On )
        {
            using var grown = PressureInk.Build( PressureInk.Visual( wide ), ShapePainter.HaloReach( wide.Style ) );
            charge += PressureInk.Charge( grown );
        }

        Assert.Equal( charge, painter.PathUsage.Bytes );
        Assert.Equal( 1, painter.PathUsage.Entries );
    }

    [Theory]
    [InlineData( 1f )]
    [InlineData( .4f )]
    public void HalosKeepTheInkUnchangedAtThinAndThickParts( float opacity )
    {
        var stroke = Stroke( );
        stroke = stroke with { Style = stroke.Style with { Opacity = opacity } };
        using var off = Compose( stroke, StrokeHalo.Off );
        using var on = Compose( stroke, StrokeHalo.On );
        Assert.Equal( off.GetPixel( 40, 150 ), on.GetPixel( 40, 150 ) );
        Assert.Equal( off.GetPixel( 300, 150 ), on.GetPixel( 300, 150 ) );
        Assert.NotEqual( off.GetPixel( 40, 157 ), on.GetPixel( 40, 157 ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AutoHaloSamplesThinRadiiAndRefreshesWhenImagePixelsChange( bool live )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var image = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( _, y ) => y is >= 138 and <= 162 ? SKColors.Black : SKColors.White );
        using var composer = new FrameComposer( text, _ => image, colors: ( ) => InkColors.For( ColorProfile.Normal, StrokeHalo.Auto ) );
        using var pixels = ComposerTests.Target( );
        var stroke = Stroke( ) with
        {
            Points = [new( 40, 150 ), new( 200, 150 ), new( 360, 150 )],
            Pressure = [.25f, .25f, .25f]
        };
        var background = new ImageBackground( new( new string( 'c', 64 ) ) ) { Frame = new( 0, 0, 400, 300 ) };
        var frame = ComposerTests.Frame( [stroke], background: background );
        if ( live )
        {
            frame = ComposerTests.Frame( [], LiveNode( PressureInk.Visual( stroke ) ), background: background );
        }

        composer.Render( pixels, frame, new( new( 400, 300 ) ) );
        Assert.True( pixels.GetPixel( 120, 157 ).Red > 100, "Thin black ink over its nearby black background needs a white halo." );

        image = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( _, _ ) => SKColors.Yellow );
        composer.InvalidateImages( background.Asset );
        composer.Render( pixels, frame, new( new( 400, 300 ) ) );
        Assert.Equal( SKColors.Yellow, pixels.GetPixel( 120, 157 ) );
    }

    [Fact]
    public void LiveAndCommittedPressureInkHaveIdenticalPixels( )
    {
        var stroke = Stroke( );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        using var committed = ComposerTests.Target( );
        using var live = ComposerTests.Target( );
        using var committedCanvas = new SKCanvas( committed );
        using var liveCanvas = new SKCanvas( live );
        committedCanvas.Clear( SKColors.Transparent );
        liveCanvas.Clear( SKColors.Transparent );
        painter.Paint( committedCanvas, stroke );
        painter.PaintInk( liveCanvas, PressureInk.Visual( stroke ) );
        Assert.Equal( committed.Bytes, live.Bytes );
    }

    internal static StrokeShape Stroke( ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = default,
        Points = [new( 40, 150 ), new( 360, 150 )],
        Pressure = [.25f, 1],
        Kind = StrokeKind.Pen,
        Style = ToolSettings
                .Create( )
                .StyleFor( Tool.Pen ) with
        {
            Width = 40,
            Stroke = new( 0, 0, 0 ),
            Cap = LineCap.Round,
            Join = LineJoin.Round
        }
    };

    internal static DisplayNode LiveNode( InkVisual ink ) =>
        new( new( NodeLayer.Live, LiveInkNode, 0 ), new( 0, 0, 400, 300 ), NodeSpace.World, ink );

    private static SKBitmap Draw( StrokeShape stroke )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new ShapePainter( text );
        var pixels = ComposerTests.Target( );
        using var canvas = new SKCanvas( pixels );
        canvas.Clear( SKColors.Transparent );
        painter.Paint( canvas, stroke );

        return pixels;
    }

    private static SKBitmap Compose( StrokeShape stroke, StrokeHalo halo )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, colors: ( ) => InkColors.For( ColorProfile.Normal, halo ) );
        var pixels = ComposerTests.Target( );
        var frame = ComposerTests.Frame( [stroke], background: new BoardBackground( new( 0, 0, 0 ) ) );
        composer.Render( pixels, frame, new( new( 400, 300 ) ) );

        return pixels;
    }
}
