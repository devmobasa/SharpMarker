using SharpMarker.Config;
using SharpMarker.Services.Previews;

namespace SharpMarker.Services.Tests;

public sealed class ChromePreviewAllocationTests
{
    [Fact]
    public void WarmClickAnimationDoesNotAllocateAPixelBufferOrRebuildTheSceneEachFrame( )
    {
        using var renderer = new StylePreviewRenderer( );
        var draft = new AppConfig( );
        var sample = new ChromePreviewSample( "Ctrl Z", "Left click", "Ctrl", new EnglishStylePreviewText( ), new EnglishChromePreviewText( ) );
        const int frames = 20;
        const int maximumBytesPerFrame = 8 * 1024;
        for ( var frame = 0; frame < frames; frame++ )
        {
            renderer.RenderChrome( draft, ChromePreviewKind.ClickHighlight, 480, 160, 2, frame, sample );
        }

        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var frame = 0; frame < frames; frame++ )
        {
            renderer.RenderChrome( draft, ChromePreviewKind.ClickHighlight, 480, 160, 2, frame, sample );
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;
        TestContext.Current.TestOutputHelper!.WriteLine( $"Warm frames allocated {allocated / frames} bytes per frame." );
        Assert.InRange( allocated, 0, frames * maximumBytesPerFrame );
    }
}
