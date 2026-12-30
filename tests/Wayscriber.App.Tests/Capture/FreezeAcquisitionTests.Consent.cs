using SkiaSharp;
using Wayscriber.Services.Capture;
using Wayscriber.TestSupport;

namespace Wayscriber.App.Tests;

public sealed partial class FreezeAcquisitionTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ConsentLiftsTheOwnerDeadlineAndStillEndsOnEscapeOrHide( bool hide )
    {
        var clock = ManualTimeProvider.Still( );
        using var fixture = new FreezeFixture( time: clock );
        var request = fixture.Request( "zoom" );
        var choosing = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        using var stopped = new ManualResetEventSlim( );

        async Task<OperationCompletion<FrozenCaptured>> Work( CancellationToken stop )
        {
            try
            {
                await fixture.Acquisition( request.Operation ).InteractiveRequested( stop );
                choosing.SetResult( );
                await Task.Delay( Timeout.InfiniteTimeSpan, stop );

                return new OperationFailure( "Unexpected response" );
            }
            finally
            {
                stopped.Set( );
            }
        }

        fixture.Begin( request, Work );
        fixture.AdvanceTimer( clock, CaptureCoordinator.FallbackSettle );
        var purpose = fixture.Controller.UiText.Capture.PortalPurpose;
        fixture.PumpUntil( ( ) => fixture.Controller.State.Notices.Text == purpose && clock.ArmedTimers( ).Contains( PurposeReadingTime ) );
        Assert.False( choosing.Task.IsCompleted );

        clock.Advance( PurposeReadingTime );
        fixture.PumpUntil( ( ) => choosing.Task.IsCompleted );
        var later = clock.GetTimestamp( ) + clock.TimestampFrequency * 8;
        fixture.Controller.Handle( new Tick( later ) );
        Assert.True( fixture.Controller.State.Operations.IsBusy( OperationSlot.ZoomFreeze ) );
        if ( hide )
        {
            foreach ( var effect in fixture.Controller.Suspend( ).Effects )
            {
                fixture.Effect( effect );
            }

            fixture.CloseForShutdown( );
            Assert.True( stopped.Wait( TimeSpan.FromSeconds( 3 ), TestContext.Current.CancellationToken ) );
        }
        else
        {
            fixture.Cancel( "redaction" );
            fixture.PumpUntil( ( ) => stopped.IsSet );
        }

        Assert.Null( fixture.Controller.State.Viewport.Frozen );
    }

    [Theory]
    [InlineData( 0u )]
    [InlineData( 1u )]
    [InlineData( 2u )]
    public async Task ZoomConsentHasItsOwnTimeAfterTheDirectReadBudget( uint code )
    {
        var root = Directory.CreateTempSubdirectory( "sm-zoom-consent-" );
        var original = Environment.GetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS" );
        try
        {
            var file = Path.Combine( root.FullName, "desktop.png" );
            File.WriteAllBytes( file, ScenePngBuilder.Image( 800, 600, PngColor.Rgba, ( _, _ ) => SKColors.Cyan ) );
            using var bus = PrivateBus.Start( );
            await using var portal = await FakePortal.StartAsync( bus.Address, FakeBehavior.RespondBeforeReply( code, new Uri( file ).AbsoluteUri ) );
            Environment.SetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS", bus.Address );
            var time = new ManualTimeProvider( timestamp: 0, timers: ManualTimeProvider.TimerScheduling.Manual );
            var lifecycle = new AcquisitionLifecycle( _ => Task.CompletedTask, _ =>
            {
                time.Advance( TimeSpan.FromSeconds( 8 ) );

                return Task.CompletedTask;
            } );

            var layout = new PortalCaptureLayout( new( "TEST", 0, 0, 800, 600, 800, 600 ), [], null );
            var logger = new RecordingLogger( );
            var result = await new ZoomCaptureService( time: time, portalLayout: _ => Task.FromResult<PortalCaptureLayout?>( layout ), logger: logger )
                .CaptureAsync( TestContext.Current.CancellationToken, lifecycle: lifecycle );
            Assert.Equal( code == 0, result.Png is not null );
            Assert.Equal( code != 0, result.Failure is not null );
            var outcome = Assert.Single( logger.Entries, entry => entry.Level == Microsoft.Extensions.Logging.LogLevel.Information );
            Assert.Equal( $"Zoom capture path=portal success={code == 0} canceled={code == 1}", outcome.Message );
        }
        finally
        {
            Environment.SetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS", original );
            root.Delete( true );
        }
    }
}
