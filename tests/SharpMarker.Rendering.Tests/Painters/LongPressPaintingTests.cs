using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Presentation;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class LongPressPaintingTests
{
    private const int Width = 400;

    private const int Height = 300;

    private const int CropSize = 128;

    private const string ReviewDirectory = "/tmp/long-press";

    private const int ProgressEdgeChannelTolerance = 6;

    public static TheoryData<bool, int, int, bool> RingFrames
    {
        get
        {
            var cases = new TheoryData<bool, int, int, bool>( );
            foreach ( var light in new[] { false, true } )
            {
                foreach ( var scale in new[] { 1, 2 } )
                {
                    foreach ( var milliseconds in new[] { 200, 350, 500 } )
                    {
                        cases.Add( light, scale, milliseconds, false );
                    }

                    cases.Add( light, scale, 500, true );
                }
            }

            return cases;
        }
    }

    public static TheoryData<bool, int, float, float> EdgePositions
    {
        get
        {
            var cases = new TheoryData<bool, int, float, float>( );
            Point2[] points =
            [
                new( 1, 150 ),
                new( 399, 150 ),
                new( 200, 1 ),
                new( 200, 299 ),
                new( 1, 1 ),
                new( 399, 1 ),
                new( 1, 299 ),
                new( 399, 299 )
            ];

            foreach ( var light in new[] { false, true } )
            {
                foreach ( var scale in new[] { 1, 2 } )
                {
                    foreach ( var point in points )
                    {
                        cases.Add( light, scale, point.X, point.Y );
                    }
                }
            }

            return cases;
        }
    }

    [Theory]
    [MemberData( nameof( RingFrames ) )]
    public void RealHoldsRenderOnlyTheRingBandAndRetireWithoutStalePixels( bool light, int scale, int milliseconds, bool reduced )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, lightChrome: ( ) => light );
        var time = new ManualTimeProvider( );
        var config = new AppConfig
        {
            Toolbar = new( ) { Visible = false },
            Touch = new( ) { Gestures = true },
            Ui = new( ) { ReducedMotion = reduced ? ReducedMotion.On : ReducedMotion.Off }
        };
        var app = new InteractionController( config, time, text, new( Width, Height ) );
        app.Execute( light ? CommandNames.ToggleWhiteboard : CommandNames.ToggleBlackboard );
        app.Execute( CommandNames.EnterSelectMode );
        app.SettleVisualTransitions( );
        using var bitmap = new SKBitmap( Width * scale, Height * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        var backdrop = app
            .Build( )
            .Where( node => node.Key.Layer is NodeLayer.Background or NodeLayer.Document )
            .ToImmutableArray( );
        composer.Render( bitmap, backdrop, app.State.Viewport, scale );
        var resting = bitmap.Bytes;

        var now = time.Timestamp;
        var center = new Point2( Width / 2, Height / 2 );
        app.Handle( new TouchFrame( now, 1, 0, [new( 1, 42, center, TouchPhase.Down, now, 0 )], Modifiers.None, true ) );
        time.Advance( TimeSpan.FromMilliseconds( milliseconds ) );
        app.Handle( new Tick( time.Timestamp ) );
        var nodes = app.Build( );
        var ring = Assert.Single( nodes, node => node.Payload is LongPressVisual );
        Assert.Equal( NodeSpace.Screen, ring.Space );
        Assert.Equal( NodeLayer.Presentation, ring.Key.Layer );
        composer.Render( bitmap, backdrop.Add( ring ), app.State.Viewport, scale );
        AssertRingBand( bitmap, resting, center, scale );
        if ( milliseconds == 500 && scale == 2 )
        {
            AssertProgressAndBackingWidths( bitmap, resting, center );
        }

        SaveReview( bitmap, scale, light, milliseconds, reduced );

        app.Handle( new TouchCanceled( time.Timestamp, 1, TouchCancelReason.Compositor, true ) );
        Assert.DoesNotContain( app.Build( ), node => node.Payload is LongPressVisual );
        composer.Render( bitmap, backdrop, app.State.Viewport, scale );
        Assert.Equal( resting, bitmap.Bytes );
    }

    [Theory]
    [MemberData( nameof( EdgePositions ) )]
    public void ScreenEdgesClipTheRingWithoutMovingItOffTheFinger( bool light, int scale, float x, float y )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, lightChrome: ( ) => light );
        var time = new ManualTimeProvider( );
        var config = new AppConfig
        {
            Toolbar = new( ) { Visible = false },
            Overlay = new( ) { ShowStatusBar = false, ShowZoomPill = false, ControlsDodge = false },
            Touch = new( ) { Gestures = true }
        };

        var app = new InteractionController( config, time, text, new( Width, Height ) );
        app.Execute( CommandNames.EnterSelectMode );
        using var bitmap = new SKBitmap( Width * scale, Height * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, [], app.State.Viewport, scale );
        var resting = bitmap.Bytes;

        var center = new Point2( x, y );
        var now = time.Timestamp;
        app.Handle( new TouchFrame( now, 1, 0, [new( 1, 42, center, TouchPhase.Down, now, 0 )], Modifiers.None, true ) );
        time.Advance( TimeSpan.FromMilliseconds( 500 ) );
        app.Handle( new Tick( time.Timestamp ) );
        var ring = Assert.Single( app.Build( ), node => node.Payload is LongPressVisual );
        Assert.Equal( center, Assert.IsType<LongPressVisual>( ring.Payload ).Center );
        Assert.Equal( new Rect2( x - 40.5f, y - 40.5f, x + 40.5f, y + 40.5f ), ring.Bounds );
        Assert.Equal( default, ring.Offset );
        composer.Render( bitmap, [ring], app.State.Viewport, scale );
        AssertRingBand( bitmap, resting, center, scale );

        app.Handle( new TouchCanceled( time.Timestamp, 1, TouchCancelReason.Compositor, true ) );
        var rings = app
            .Build( )
            .Where( node => node.Payload is LongPressVisual )
            .ToImmutableArray( );
        Assert.Empty( rings );
        composer.Render( bitmap, rings, app.State.Viewport, scale );
        Assert.Equal( resting, bitmap.Bytes );
    }

    [Fact]
    public void ReducedMotionShowsNoIntermediatePixelsAndItsFullRingMatchesTheAnimatedResult( )
    {
        var normal = RenderRing( false, 500 );
        Assert.Equal( normal, RenderRing( true, 500 ) );
        Assert.NotEqual( normal, RenderRing( false, 350 ) );
        Assert.NotEqual( RenderRing( false, 200 ), RenderRing( false, 350 ) );
        Assert.All( RenderRing( true, 499 ), channel => Assert.Equal( 0, channel ) );
    }

    private static byte[] RenderRing( bool reduced, int milliseconds )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var time = new ManualTimeProvider( );
        var config = new AppConfig
        {
            Toolbar = new( ) { Visible = false },
            Touch = new( ) { Gestures = true },
            Ui = new( ) { ReducedMotion = reduced ? ReducedMotion.On : ReducedMotion.Off }
        };
        var app = new InteractionController( config, time, text, new( Width, Height ) );
        app.Execute( CommandNames.EnterSelectMode );
        var now = time.Timestamp;
        app.Handle( new TouchFrame( now, 1, 0, [new( 1, 42, new( Width / 2, Height / 2 ), TouchPhase.Down, now, 0 )], Modifiers.None, true ) );
        time.Advance( TimeSpan.FromMilliseconds( milliseconds ) );
        app.Handle( new Tick( time.Timestamp ) );
        var rings = app
            .Build( )
            .Where( node => node.Payload is LongPressVisual )
            .ToImmutableArray( );
        using var bitmap = new SKBitmap( Width, Height, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( bitmap, rings, app.State.Viewport, 1 );

        return bitmap.Bytes;
    }

    private static void AssertRingBand( SKBitmap bitmap, byte[] resting, Point2 center, int scale )
    {
        var bytes = bitmap.Bytes;
        var changed = 0;
        for ( var y = 0; y < bitmap.Height; y++ )
        {
            for ( var x = 0; x < bitmap.Width; x++ )
            {
                var index = (y * bitmap.Width + x) * 4;
                var actual = bytes.AsSpan( index, 4 );
                if ( actual.SequenceEqual( resting.AsSpan( index, 4 ) ) )
                {
                    continue;
                }

                changed++;
                var point = new Point2( (x + 0.5f) / scale, (y + 0.5f) / scale );
                var radius = (point - center).Length;
                Assert.InRange( radius, 30, 42 );
            }
        }

        Assert.True( changed > 0 );
    }

    private static void AssertProgressAndBackingWidths( SKBitmap bitmap, byte[] resting, Point2 center )
    {
        // At 2x, 37.25 logical pixels is inside the 3px progress stroke, outside a 2px stroke.
        var row = ( int ) (center.Y * 2);
        var progress = bitmap.GetPixel( ( int ) (center.X * 2) + 72, row );
        var outerProgress = bitmap.GetPixel( ( int ) (center.X * 2) + 74, row );
        Assert.InRange( Math.Abs( progress.Red - outerProgress.Red ), 0, ProgressEdgeChannelTolerance );
        Assert.InRange( Math.Abs( progress.Green - outerProgress.Green ), 0, ProgressEdgeChannelTolerance );
        Assert.InRange( Math.Abs( progress.Blue - outerProgress.Blue ), 0, ProgressEdgeChannelTolerance );

        // The 9px backing reaches 40.25 logical pixels from the finger in both themes.
        var column = ( int ) (center.X * 2) + 80;
        var index = (row * bitmap.Width + column) * 4;
        Assert.False( bitmap.Bytes.AsSpan( index, 4 ).SequenceEqual( resting.AsSpan( index, 4 ) ) );
    }

    private static void SaveReview( SKBitmap bitmap, int scale, bool light, int milliseconds, bool reduced )
    {
        var left = (Width - CropSize) / 2 * scale;
        var top = (Height - CropSize) / 2 * scale;
        using var crop = new SKBitmap( );
        Assert.True( bitmap.ExtractSubset( crop, SKRectI.Create( left, top, CropSize * scale, CropSize * scale ) ) );
        Directory.CreateDirectory( ReviewDirectory );
        var theme = light ? "light" : "dark";
        var motion = reduced ? "-reduced" : "";
        var path = Path.Combine( ReviewDirectory, $"ring-{theme}-{milliseconds}ms-{scale}x{motion}.png" );
        using var image = crop.Encode( SKEncodedImageFormat.Png, 100 );
        using var file = File.Create( path );
        image.SaveTo( file );
    }
}
