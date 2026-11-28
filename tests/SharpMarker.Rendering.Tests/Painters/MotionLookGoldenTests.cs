using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

[Collection( "Rendering frame budgets" )]
public sealed partial class MotionLookGoldenTests
{
    [Fact]
    public void SwitchingPicturePagesSnapshotsThePreviousImageBeforeItsDecodeIsRetired( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var oldAsset = new AssetId( new string( 'a', 64 ) );
        var newAsset = new AssetId( new string( 'b', 64 ) );
        var green = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( _, _ ) => SKColors.Green );
        var yellow = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( _, _ ) => SKColors.Yellow );
        using var composer = new FrameComposer( text, asset => asset == oldAsset ? green : yellow );
        using var target = new SKBitmap( 400, 300, SKColorType.Rgba8888, SKAlphaType.Premul );
        var page = Session.Create( ).Document.Active;
        var before = new ImageBackground( oldAsset ) { Frame = new( 0, 0, 400, 300 ) };
        var after = new ImageBackground( newAsset ) { Frame = new( 0, 0, 400, 300 ) };
        var view = new Viewport( new( 400, 300 ) );
        composer.Render( target, ComposerTests.Frame( [], background: before ), view );
        var transition = new PageTransitionVisual( page, Backdrop.Of( BoardLook.Transparent, before ), view,
            page, Backdrop.Of( BoardLook.Transparent, after ), view, 0, 1, false );
        var node = new DisplayNode( new( NodeLayer.Presentation, "page-transition", 0 ), new( 0, 0, 400, 300 ), NodeSpace.Screen, transition );
        composer.Render( target, ComposerTests.Frame( [], node, background: after ), view );

        Assert.Equal( SKColors.Green, target.GetPixel( 200, 150 ) );
    }

    [Theory]
    [InlineData( 0f )]
    [InlineData( 0.5f )]
    [InlineData( 1f )]
    public void AFrozenDesktopStaysOpaqueAndStationaryDuringADrawingCrossfade( float progress )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var asset = new AssetId( new string( 'e', 64 ) );
        var png = ScenePngBuilder.Image( 400, 300, PngColor.Rgba, ( _, _ ) => SKColors.Green );
        using var composer = new FrameComposer( text, _ => png );
        using var target = new SKBitmap( 400, 300, SKColorType.Rgba8888, SKAlphaType.Premul );
        var page = Session.Create( ).Document.Active;
        var backdrop = Backdrop.Of( BoardLook.Transparent, new TransparentBackground( ) );
        var view = new Viewport( new( 400, 300 ) ) { Frozen = new( asset, true ) };
        composer.Render( target, ComposerTests.Frame( [], background: new TransparentBackground( ) ), view );
        Assert.Equal( SKColors.Green, target.GetPixel( 200, 150 ) );
        var transition = new PageTransitionVisual( page, backdrop, view, page, backdrop, view, progress, 0, true );
        var node = new DisplayNode( new( NodeLayer.Presentation, "page-transition", 0 ), new( 0, 0, 400, 300 ), NodeSpace.Screen, transition );
        composer.Render( target, ComposerTests.Frame( [], node, background: new TransparentBackground( ) ), view );

        Assert.Equal( SKColors.Green, target.GetPixel( 200, 150 ) );
    }

    [Theory]
    [InlineData( false, 1 )]
    [InlineData( false, 2 )]
    [InlineData( true, 1 )]
    [InlineData( true, 2 )]
    public void AnAccentRepaintsUnchangedChromeAndHasStablePixels( bool light, int scale )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var accent = new Rgba( 53, 132, 228 );
        using var composer = new FrameComposer( text, lightChrome: ( ) => light, chromeAccent: ( ) => accent );
        var (nodes, size) = GoldenTests.Model( "toolbar", text );
        using var actual = new SKBitmap( ( int ) size.Width * scale, ( int ) size.Height * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( actual, nodes, new( size ), scale );
        var before = actual.Bytes;
        accent = light ? new( 120, 30, 180 ) : new( 255, 230, 0 );
        composer.Render( actual, nodes, new( size ), scale );
        Assert.NotEqual( before, actual.Bytes );
        GoldenTests.Compare( $"accent-toolbar-{light}-{scale}.png", actual );
    }

    [Theory]
    [InlineData( UiLanguageNames.English, 1 )]
    [InlineData( UiLanguageNames.English, 2 )]
    [InlineData( UiLanguageNames.SimplifiedChinese, 1 )]
    [InlineData( UiLanguageNames.SimplifiedChinese, 2 )]
    public void AMovingSnapshotHasStablePixelsAndLeavesNoPixelsInTheRetainedDrawing( string language, int scale )
    {
        var words = TestLanguages.TextFor( language );
        var s = Scenario
            .Start( Scenario.StillToolbar( ), uiText: words )
            .Command( CommandNames.SwitchBoard, BoardId.Whiteboard )
            .Advance( 120 );

        s
            .Press( 150, 220 )
            .Move( 260, 280 )
            .Release( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene )
            .Advance( 72 );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) );
        using var composer = new FrameComposer( text );
        using var actual = new SKBitmap( 800 * scale, 600 * scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        composer.Render( actual, s.App.Build( ), s.App.State.Viewport, scale );
        GoldenTests.Compare( $"page-slide-{language}-{scale}.png", actual );

        s.Advance( 72 );
        var stable = s.App.Build( );
        composer.Render( actual, stable, s.App.State.Viewport, scale );
        using var fresh = new FrameComposer( text );
        using var expected = new SKBitmap( actual.Info );
        fresh.Render( expected, stable, s.App.State.Viewport, scale );
        Assert.Equal( expected.Bytes, actual.Bytes );
    }
}
