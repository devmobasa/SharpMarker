using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed partial class RenderProfilePaintingTests
{
    private const int AllocationFrames = 4;

    private const int AllocationWarmupBatches = 8;

    // A full render allocates about 12 KB over four frames, and that amount moves by up to a few hundred bytes between otherwise identical
    // runs: tiered compilation and its profile decide which small objects the JIT keeps off the heap, and other tests share the process.
    // So the test compares targets of two sizes instead of two renders. One small object for each of the 300 extra rows would add
    // 28,800 bytes over four frames, and one per pixel far more, while that run-to-run movement stays well under this allowance.
    private const int MaximumGrowthBytes = 4096;

    [Theory]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( true, true )]
    public void RemappingDoesNotAllocatePerPixel( bool canvas, bool ui )
    {
        var colors = InkColors.Custom( Mapping( ), StrokeHalo.Off, canvas, ui );
        var small = AllocatedByFrames( colors, 1 ) - AllocatedByFrames( InkColors.AsDrawn, 1 );
        var large = AllocatedByFrames( colors, 2 ) - AllocatedByFrames( InkColors.AsDrawn, 2 );
        Assert.True( large - small <= MaximumGrowthBytes,
            $"Remapping four times the pixels added {large - small} bytes over {AllocationFrames} frames (from {small} to {large})" );
    }

    [Theory]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( true, true )]
    [Trait( "Category", "MacKnownFailure" )]
    public void MovingChromeAndAlternatingBuffersMatchFreshPixels( bool canvas, bool ui )
    {
        var colors = InkColors.Custom( Mapping( ), StrokeHalo.Off, canvas, ui );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, colors: ( ) => colors );
        using var first = ComposerTests.Target( );
        using var second = ComposerTests.Target( );
        var viewport = new Viewport( new( 400, 300 ) );
        var frame = Frame( );
        composer.Render( first, frame, viewport );
        composer.Render( second, frame, viewport );
        var moved = frame[^1] with { Bounds = new( 250, 150, 350, 230 ), Payload = ComposerTests.Box( 250, 150, Red ) };
        var after = frame.SetItem( frame.Length - 1, moved );
        composer.Render( first, after, viewport );
        composer.Render( second, after, viewport );

        using var fresh = ComposerTests.Target( );
        using var freshComposer = new FrameComposer( text, colors: ( ) => colors );
        freshComposer.Render( fresh, after, viewport );
        Assert.True( first.GetPixelSpan( ).SequenceEqual( fresh.GetPixelSpan( ) ) );
        Assert.True( second.GetPixelSpan( ).SequenceEqual( fresh.GetPixelSpan( ) ) );
        Assert.Equal( canvas ? SKColors.Blue : SKColors.Red, first.GetPixel( 130, 120 ) );
    }

    [Fact]
    public void CanvasPreviewsAndImagePixelsAreMappedBeforeTheChromePass( )
    {
        var png = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( _, _ ) => SKColors.Blue );
        var image = new AssetId( new string( 'f', 64 ) );
        var preview = new DisplayNode( new( NodeLayer.Live, "profile-preview", 0 ), new( 100, 100, 180, 180 ), NodeSpace.World,
            ComposerTests.Box( 100, 100, Red ) );

        var frame = ComposerTests.Frame( [], background: new ImageBackground( image ) { Frame = new( 0, 0, 400, 300 ) } ).Add( preview );
        var colors = InkColors.Custom( Mapping( ), StrokeHalo.Off );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, _ => png, colors: ( ) => colors );
        using var target = ComposerTests.Target( );
        composer.Render( target, frame, new( new( 400, 300 ) ) );
        Assert.Equal( SKColors.Blue, target.GetPixel( 130, 120 ) );
        Assert.Equal( new SKColor( 0, 255, 0 ), target.GetPixel( 300, 250 ) );
    }

    private static long AllocatedByFrames( InkColors colors, int scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, colors: ( ) => colors );
        using var target = ComposerTests.Target( scale );
        var frame = Frame( );
        var viewport = new Viewport( new( target.Width, target.Height ) );
        for ( var batch = 0; batch < AllocationWarmupBatches; batch++ )
        {
            DrawFrames( composer, target, frame, viewport );
        }

        return AllocationMeasurement.Minimum( ( ) => DrawFrames( composer, target, frame, viewport ) );
    }

    private static void DrawFrames( FrameComposer composer, SKBitmap target, ImmutableArray<DisplayNode> frame, Viewport viewport )
    {
        for ( var index = 0; index < AllocationFrames; index++ )
        {
            composer.Render( target, frame, viewport, forceFull: true );
        }
    }
}
