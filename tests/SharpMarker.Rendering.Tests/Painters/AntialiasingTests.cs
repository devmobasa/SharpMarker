using SharpMarker.Config;
using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

[Trait( "Category", "MacKnownFailure" )]
public sealed class AntialiasingTests
{
    [Fact]
    public void LiveSettingsRepaintEdgesWithoutChangingTheDocument( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var original = Session.Create( );
        var scene = original.Document.Scenes[0] with
        {
            Shapes =
            [
                new LineShape
                {
                    Id = ShapeId.New( ),
                    Placement = default,
                    Start = new( 30.3f, 40.2f ),
                    End = new( 140.8f, 115.7f ),
                    Style = Session
                        .Create( )
                        .Tools.StyleFor( Tool.Line )
                }
            ]
        };

        var session = original with { Document = original.Document with { Scenes = [scene] } };
        var controller = new InteractionController( new( ), TimeProvider.System, text, new( 400, 300 ), session );
        using var composer = FrameComposer.ForController( controller, _ => null, stop: TestContext.Current.CancellationToken );
        using var target = new SKBitmap( 400, 300, SKColorType.Bgra8888, SKAlphaType.Premul );
        var frame = ComposerTests.Frame( scene.Shapes, backdrop: Backdrop.Live );
        composer.Render( target, frame, controller.State.Viewport );
        Assert.True( HasPartialAlpha( target ) );
        controller.ApplyConfiguration( new AppConfig { Performance = new( ) { EnableAntialiasing = false } } );
        var changed = composer.Render( target, frame, controller.State.Viewport );
        Assert.True( changed.DocumentRepainted );
        Assert.False( HasPartialAlpha( target ) );
        var bytes = DocumentRaster.Render( scene, Backdrop.Live, controller.State.Viewport, 400, 300, _ => null,
            _ => null, antialiasing: false, stop: TestContext.Current.CancellationToken );

        using var exported = SKBitmap.Decode( bytes );
        Assert.Equal( target.Bytes, exported.Bytes );
        Assert.Same( session.Document, controller.State.Session.Document );
    }

    private static bool HasPartialAlpha( SKBitmap image )
    {
        for ( var y = 20; y < 150; y++ )
        {
            for ( var x = 20; x < 160; x++ )
            {
                if ( image.GetPixel( x, y )
                        .Alpha is > 0 and < 255 )
                {
                    return true;
                }
            }
        }

        return false;
    }
}
