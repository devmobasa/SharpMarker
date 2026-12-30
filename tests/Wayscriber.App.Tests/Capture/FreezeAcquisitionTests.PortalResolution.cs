using SkiaSharp;
using Wayscriber.TestSupport;

namespace Wayscriber.App.Tests;

public sealed partial class FreezeAcquisitionTests
{
    private const string LowerResolutionNotice = "Zoomed image is lower resolution than the screen";

    [Theory]
    [InlineData( false, true, 2, true )]
    [InlineData( true, true, 2, true )]
    [InlineData( false, false, 2, false )]
    [InlineData( true, false, 2, false )]
    [InlineData( false, true, 1, false )]
    [InlineData( true, true, 1, false )]
    [InlineData( false, false, 1, false )]
    [InlineData( true, false, 1, false )]
    public async Task OnlyLowerResolutionPixelsOfTheActiveOutputTellOneNotice( bool ocr, bool logicalSource, int nativeScale, bool notice )
    {
        var root = Directory.CreateTempSubdirectory( "sm-portal-resolution-" );
        var oldBus = Environment.GetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS" );
        var oldDesktop = Environment.GetEnvironmentVariable( "XDG_CURRENT_DESKTOP" );
        try
        {
            var file = Path.Combine( root.FullName, "desktop.png" );
            var width = logicalSource ? 800 : 1600;
            var height = logicalSource ? 300 : 600;
            File.WriteAllBytes( file, ScenePngBuilder.Image( width, height, PngColor.Rgba, ( _, _ ) => SKColors.Cyan ) );
            using var bus = PrivateBus.Start( );
            await using var portal = await FakePortal.StartAsync( bus.Address, FakeBehavior.RespondBeforeReply( 0, new Uri( file ).AbsoluteUri ) );
            Environment.SetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS", bus.Address );
            Environment.SetEnvironmentVariable( "XDG_CURRENT_DESKTOP", "COSMIC" );
            var clock = ManualTimeProvider.Still( );
            using var fixture = new FreezeFixture( new( ) { AllowPortalFallback = true }, globals:
            [
                new( 108, "zxdg_output_manager_v1", 3 ),
                new( 150, "wl_output", 4, new( "OTHER", 800, 600, 400, 0, 400, 300 ) )
            ], outputName: "TEST", output: new( "TEST", 400 * nativeScale, 300 * nativeScale, 0, 0, 400, 300 ), time: clock );

            Assert.Equal( 400 * nativeScale, fixture.Overlay.CaptureGeometry.NativeWidth );
            var outcome = fixture.Controller.Execute( ocr ? "copy_text_from_screen" : "zoom_in" );
            var request = Assert.Single( outcome.Effects.OfType<CaptureBackground>( ) );

            fixture.StartCapture( request );
            fixture.AdvanceTimer( clock, CaptureCoordinator.FallbackSettle );
            fixture.PumpUntilPortalNotice( clock );
            clock.Advance( PurposeReadingTime );
            fixture.PumpUntil( ( ) => !fixture.Controller.State.Operations.IsBusy( OperationSlot.ZoomFreeze ) );
            Assert.False( fixture.Controller.State.Viewport.Frozen?.Verified );
            var png = Assert.NotNull( fixture.FrozenPng( ) );
            using var pixels = SKBitmap.Decode( png.ToArray( ) );
            Assert.Equal( (logicalSource ? 400 : 800, logicalSource ? 300 : 600), (pixels.Width, pixels.Height) );
            if ( notice )
            {
                Assert.Equal( LowerResolutionNotice, fixture.Controller.State.Notices.Text );
                var afterNotice = clock.GetTimestamp( ) + clock.TimestampFrequency * 7;
                fixture.Controller.Handle( new Tick( afterNotice ) );
                Assert.NotEqual( LowerResolutionNotice, fixture.Controller.State.Notices.Text );
            }
            else
            {
                Assert.NotEqual( LowerResolutionNotice, fixture.Controller.State.Notices.Text );
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS", oldBus );
            Environment.SetEnvironmentVariable( "XDG_CURRENT_DESKTOP", oldDesktop );
            root.Delete( true );
        }
    }
}
