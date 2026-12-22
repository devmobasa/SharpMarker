using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;
using Tmds.DBus.Protocol;

namespace SharpMarker.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class ScreenColorTests
{
    private static readonly FixedWorkerNotice Unavailable = new( WorkerNoticeId.ScreenColorUnavailable );

    /// <summary>With the portal turned off there is nothing to pick from, and the overlay is never asked to give way.</summary>
    [Fact]
    public async Task WithThePortalOffNothingIsPickedAndTheOverlayStays( )
    {
        var lifecycle = new AcquisitionLifecycle( _ => throw new InvalidOperationException( "No pixels were acquired" ),
            _ => throw new InvalidOperationException( "The overlay must not give way" ) );

        var picked = await new ScreenColorService( NullLogger.Instance, TimeProvider.System )
            .PickAsync( false, TestContext.Current.CancellationToken, lifecycle );

        Assert.Equal( Unavailable, picked.Failure?.Feedback );
    }

    [Theory( Timeout = 10_000 )]
    [InlineData( 0 )]
    [InlineData( 3 )]
    [InlineData( 4 )]
    public async Task PortalPickingReceivesEarlyResponses( int mode )
    {
        using var bus = PrivateBus.Start( );
        await using var portal =
            await FakePortal.StartAsync( bus.Address, new FakeBehavior( ( FakeMode ) mode ) { Color = VariantValue.Struct( 0.5d, 0.25d, 1d ) } );

        var interactive = 0;
        var lifecycle = new AcquisitionLifecycle( _ =>
        {
            Assert.Equal( 1, interactive );

            return Task.CompletedTask;
        }, _ =>
        {
            interactive++;

            return Task.CompletedTask;
        } );

        var picked = await new ScreenColorService( NullLogger.Instance, TimeProvider.System, bus.Address )
            .PickAsync( true, TestContext.Current.CancellationToken, lifecycle );

        Assert.True( picked.TryGetValue( out var color ) );
        Assert.Equal( new Rgba( 128, 64, 255 ), color );
        Assert.Equal( 1, interactive );
    }

    /// <summary>Only opening the desktop's picker is timed; the person may take as long as they like to pick.</summary>
    [Fact( Timeout = 10_000 )]
    public async Task ThePersonMayTakeLongerThanThePickerHasToOpen( )
    {
        using var bus = PrivateBus.Start( );
        await using var portal =
            await FakePortal.StartAsync( bus.Address, FakeBehavior.RespondWhenReleased( 0 ) with { Color = VariantValue.Struct( 0.5d, 0.25d, 1d ) } );

        var clock = ManualTimeProvider.Still( );
        var logger = new OpenedLogger( );
        var picking = new ScreenColorService( logger, clock, bus.Address ).PickAsync( true, TestContext.Current.CancellationToken );
        await logger.Opened.Task.WaitAsync( TestContext.Current.CancellationToken );

        clock.Advance( TimeSpan.FromMinutes( 5 ) );
        portal.ReleaseReply( );
        var picked = await picking;

        Assert.True( picked.TryGetValue( out var color ) );
        Assert.Equal( new Rgba( 128, 64, 255 ), color );
    }

    /// <summary>Response 1 is the person's own cancel and no failure; response 2 is any other end.</summary>
    [Theory( Timeout = 10_000 )]
    [InlineData( 1u )]
    [InlineData( 2u )]
    public async Task ACancelIsToldApartFromAFailure( uint code )
    {
        using var bus = PrivateBus.Start( );
        await using var portal = await FakePortal.StartAsync( bus.Address, FakeBehavior.RespondAfterReply( code ) );

        var picked = await new ScreenColorService( NullLogger.Instance, TimeProvider.System, bus.Address )
            .PickAsync( true, TestContext.Current.CancellationToken );

        Assert.Equal( code == 1 ? new FixedWorkerNotice( WorkerNoticeId.OperationCanceled ) : null, picked.Notice?.Feedback );
        Assert.Equal( code == 1 ? null : Unavailable, picked.Failure?.Feedback );
    }
}
