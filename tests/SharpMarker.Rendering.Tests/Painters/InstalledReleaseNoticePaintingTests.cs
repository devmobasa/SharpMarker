using SharpMarker.Config;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class InstalledReleaseNoticePaintingTests
{
    private const int Width = 1280;

    private const int Height = 800;

    [Theory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public void TheReleaseNoticePaintsItsAction( bool chinese, bool light )
    {
        var language = chinese ? UiText.SimplifiedChinese : UiText.English;
        var before = chinese ? UiText.English : UiText.SimplifiedChinese;
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) );
        var controller = new InteractionController( Scenario.StillToolbar( ), new ManualTimeProvider( ), text, new( Width, Height ), uiText: before );
        using var composer = new FrameComposer( text, lightChrome: ( ) => light );
        using var target = new SKBitmap( Width, Height );

        controller.ConfigureOnboarding( new( ) { Tour = TourProgress.Completed }, releaseNotice: "1.0.1" );
        controller.ApplyInterfaceLanguage( language );
        var frame = controller.Build( );
        composer.Render( target, frame, controller.State.Viewport, 1 );

        var status = Assert.IsType<StatusVisual>( Assert.Single( frame, node => node.Payload is StatusVisual ).Payload );
        var cue = Assert.Single( status.Parts, part => part.Segment.Action == StatusAction.WhatsNew );
        Assert.Equal( chinese ? "更新内容… · 已更新到 1.0.1" : "What's new… · Updated to 1.0.1", cue.Segment.Label );
        Assert.NotEqual( 0, target.GetPixel( ( int ) cue.Hit.Center.X, ( int ) cue.Hit.Center.Y ).Alpha );

        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is { Length: > 0 } folder )
        {
            var locale = chinese ? "zh-CN" : "en";
            var theme = light ? "light" : "dark";
            Directory.CreateDirectory( folder );
            using var encoded = target.Encode( SKEncodedImageFormat.Png, 100 );
            File.WriteAllBytes( Path.Combine( folder, $"whats-new-notice-{locale}-{theme}.png" ), encoded.ToArray( ) );
        }
    }
}
