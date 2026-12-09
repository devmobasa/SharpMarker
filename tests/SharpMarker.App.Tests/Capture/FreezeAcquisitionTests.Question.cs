using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;
using System.Reflection;
using System.Text.Json;
using SharpMarker.Services;
using SkiaSharp;

namespace SharpMarker.App.Tests;

public sealed partial class FreezeAcquisitionTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task AQuestionReadsATransparentFrameAndWritesOnlyItsMarksOverTheSameDesktop( bool moveToolbar )
    {
        var root = Directory.CreateTempSubdirectory( "sm-ask-capture-" );
        try
        {
            var capture = new CaptureConfig { AllowPortalFallback = false, ScreenshotDirectory = Path.Combine( root.FullName, "screenshots" ) };
            using var fixture = QuestionFixture( capture, moveToolbar );
            var view = fixture.Controller.State.Viewport;
            var anchor = fixture.Controller.CanvasAnchor;
            var stop = TestContext.Current.CancellationToken;
            var question = new RemoteAsked( new( RemoteRequestKind.Question, Wait: true, Question: new( "Which button?", Now: true ) ), stop );

            fixture.Ask( question );
            fixture.PumpUntil( ( ) => question.Reply.IsCompleted || fixture.Requests.Contains( "ext.capture" ) );
            Assert.False( question.Reply.IsCompleted );
            Assert.Equal( anchor, fixture.Controller.CanvasAnchor );
            Assert.Equal( view.SurfaceOffset, fixture.Controller.State.Viewport.SurfaceOffset );

            var clear = fixture.Overlay.GetType( ).GetMethod( "CommittedClear", BindingFlags.NonPublic | BindingFlags.Instance );
            Assert.True( Assert.IsType<bool>( clear!.Invoke( fixture.Overlay, null ) ) );

            fixture.Server.ReleaseCaptures( true );
            fixture.Sync( );
            fixture.PumpUntil( ( ) => fixture.Controller.State.Viewport.Frozen is { Verified: true } );

            fixture.Server.EnterPointer( 300, 260, moveToolbar ? "SECONDARY" : null );
            fixture.Server.LeftButton( true );
            fixture.Server.MovePointer( 350, 300 );
            fixture.Server.LeftButton( false );
            fixture.PumpUntil( ( ) => fixture.Controller.State.Scene.Shapes.Length == 1 );
            fixture.Controller.Handle( new KeyEvent( TimeProvider.System.GetTimestamp( ), KeyCode.Enter, "", true, false, Modifiers.None ) );
            fixture.PumpUntil( ( ) => question.Reply.IsCompletedSuccessfully );

            var reply = await question.Reply;
            Assert.Equal( RemoteReplyCode.Done, reply.Code );
            var bundle = Assert.IsType<SharpMarker.Services.Capture.CaptureBundle>( reply.Data!.Value.Deserialize( CliJson.Default.CaptureBundle ) );
            using var clean = SKBitmap.Decode( Path.Combine( bundle.Bundle, "image-clean.png" ) );
            using var marked = SKBitmap.Decode( bundle.Image );
            Assert.All( clean.Pixels, pixel => Assert.Equal( SKColors.Black, pixel ) );
            Assert.Contains( marked.Pixels, pixel => pixel != SKColors.Black );
            Assert.Equal( 1, bundle.MarkCount );
            Assert.Single( fixture.Requests, request => request == "ext.capture" );
            Assert.Empty( fixture.Controller.State.Scene.Shapes );
            Assert.Equal( anchor, fixture.Controller.CanvasAnchor );
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }

    private static FreezeFixture QuestionFixture( CaptureConfig capture, bool moveToolbar )
    {
        var ext = new FakeCapture( FakeCaptureOutcome.Withheld, 800, 600 );
        if ( !moveToolbar )
        {
            return new( capture, direct: true, wired: true, ext: ext );
        }

        FakeGlobal[] outputs =
        [
            new( 108, "wl_output", 4, new( "SECONDARY", 800, 600, 800, 0, 800, 600 ) ),
            new( 109, "zxdg_output_manager_v1", 3 )
        ];

        var options = new WaylandRuntimeOptions { Arrange = _ => new( [new( 105, "primary" ), new( 108, "secondary" )] ) };
        var fixture = new FreezeFixture( capture, direct: true, wired: true, ext: ext, globals: outputs, outputName: "TEST", options: options );

        try
        {
            Assert.Equal( new Point2( 0, 0 ), fixture.Controller.CanvasAnchor );
            fixture.Overlay.FocusOutput( true );
            fixture.PumpUntil( ( ) => fixture.Controller.State.ActiveOutputName == "SECONDARY" );
            Assert.Equal( new Vector2( 800, 0 ), fixture.Controller.State.Viewport.SurfaceOffset );

            return fixture;
        }
        catch
        {
            fixture.Dispose( );

            throw;
        }
    }
}
