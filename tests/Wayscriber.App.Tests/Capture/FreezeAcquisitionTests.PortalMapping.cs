using SkiaSharp;
using Wayscriber.TestSupport;

namespace Wayscriber.App.Tests;

public sealed partial class FreezeAcquisitionTests
{
    [Theory]
    [InlineData( false, false, false )]
    [InlineData( true, false, false )]
    [InlineData( false, true, false )]
    [InlineData( true, true, false )]
    [InlineData( false, false, true )]
    public async Task PortalPixelsBelongToTheActiveOutputOrAreRefused( bool ocr, bool unknownShape, bool changedLayout )
    {
        var root = Directory.CreateTempSubdirectory( "sm-portal-map-" );
        var original = Environment.GetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS" );
        try
        {
            var width = unknownShape ? 400 : 1600;
            var file = Path.Combine( root.FullName, "desktop.png" );
            File.WriteAllBytes( file, ScenePngBuilder.Image( width, 600, PngColor.Rgba, ( x, _ ) => x < 800 ? SKColors.Red : SKColors.Blue ) );
            using var bus = PrivateBus.Start( );
            var mode = changedLayout ? FakeMode.RespondWhenReleased : FakeMode.RespondBeforeReply;
            await using var portal = await FakePortal.StartAsync( bus.Address, new( mode, Uri: new Uri( file ).AbsoluteUri ) );
            Environment.SetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS", bus.Address );
            var clock = ManualTimeProvider.Still( );
            using var fixture = new FreezeFixture( new( ) { AllowPortalFallback = true }, globals:
            [
                new( 108, "zxdg_output_manager_v1", 3 ),
                new( 150, "wl_output", 4, new( "OTHER", 800, 600, 800, 0, 800, 600 ) )
            ], outputName: "TEST", time: clock );
            Assert.Equal( 800, Assert.Single( fixture.Overlay.OtherCaptureOutputs ).X );

            var outcome = fixture.Controller.Execute( ocr ? "copy_text_from_screen" : "zoom_in" );
            var request = Assert.Single( outcome.Effects.OfType<CaptureBackground>( ) );
            fixture.StartCapture( request );
            fixture.AdvanceTimer( clock, CaptureCoordinator.FallbackSettle );
            fixture.PumpUntilPortalNotice( clock );
            clock.Advance( PurposeReadingTime );
            if ( changedLayout )
            {
                fixture.PumpUntil( ( ) => portal.Call.IsCompleted );
                MoveOtherOutputBeforeConsentEnds( fixture );
                portal.ReleaseReply( );
            }

            fixture.PumpUntil( ( ) => !fixture.Controller.State.Operations.IsBusy( OperationSlot.ZoomFreeze ) );
            if ( unknownShape )
            {
                Assert.Null( fixture.Controller.State.Viewport.Frozen );
                Assert.Equal( "The portal image does not match the desktop layout; zoom and screen text are unavailable",
                    fixture.Controller.State.Notices.Text );
            }
            else
            {
                Assert.False( fixture.Controller.State.Viewport.Frozen?.Verified );
                using var pixels = SKBitmap.Decode( Assert.NotNull( fixture.FrozenPng( ) ).ToArray( ) );
                Assert.Equal( (800, 600), (pixels.Width, pixels.Height) );
                Assert.Equal( changedLayout ? SKColors.Blue : SKColors.Red, pixels.GetPixel( 799, 300 ) );
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS", original );
            root.Delete( true );
        }
    }

    private static void MoveOtherOutputBeforeConsentEnds( FreezeFixture fixture )
    {
        fixture.Server.RemoveGlobal( 150 );
        fixture.Server.AnnounceGlobal( new( 151, "wl_output", 4, new( "OTHER", 800, 600, -800, 0, 800, 600 ) ) );
        fixture.Sync( );
        fixture.Sync( );
        fixture.PumpUntil( ( ) => fixture.Overlay.OtherCaptureOutputs is [{ X: -800, LogicalWidth: 800 }] );
    }
}
