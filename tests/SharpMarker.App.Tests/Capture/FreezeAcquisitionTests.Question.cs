using SharpMarker.Config;
using SharpMarker.TestSupport;
using System.Reflection;
using System.Text.Json;
using SharpMarker.Services;
using SkiaSharp;

namespace SharpMarker.App.Tests;

public sealed partial class FreezeAcquisitionTests
{
    [Fact]
    public async Task AQuestionReadsATransparentFrameAndWritesOnlyItsMarksOverTheSameDesktop( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-ask-capture-" );
        try
        {
            var capture = new CaptureConfig { AllowPortalFallback = false, ScreenshotDirectory = Path.Combine( root.FullName, "screenshots" ) };
            using var fixture = new FreezeFixture( capture, direct: true, wired: true, ext: new( FakeCaptureOutcome.Withheld, 800, 600 ) );
            var stop = TestContext.Current.CancellationToken;
            var question = new RemoteAsked( new( RemoteRequestKind.Question, Wait: true, Question: new( "Which button?" ) ), stop );
            fixture.Controller.Execute( CommandNames.OpenCommandPalette );

            fixture.Ask( question );
            fixture.PumpUntil( ( ) => fixture.Requests.Contains( "ext.capture" ) );

            var clear = fixture.Overlay.GetType( ).GetMethod( "CommittedClear", BindingFlags.NonPublic | BindingFlags.Instance );
            Assert.True( Assert.IsType<bool>( clear!.Invoke( fixture.Overlay, null ) ) );
            fixture.Server.ReleaseCaptures( true );
            fixture.PumpUntil( ( ) => fixture.Controller.State.Viewport.Frozen is { Verified: true } );

            fixture.Server.EnterPointer( 300, 260 );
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
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }
}
