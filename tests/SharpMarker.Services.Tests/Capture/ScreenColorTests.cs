using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;
using Tmds.DBus.Protocol;

namespace SharpMarker.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class ScreenColorTests
{
    /// <summary>With the portal turned off there is nothing to pick from, and the overlay is never asked to give way.</summary>
    [Fact]
    public async Task WithThePortalOffNothingIsPickedAndTheOverlayStays( )
    {
        var lifecycle = new AcquisitionLifecycle( _ => throw new InvalidOperationException( "No pixels were acquired" ),
            _ => throw new InvalidOperationException( "The overlay must not give way" ) );

        var picked = await new ScreenColorService( NullLogger.Instance ).PickAsync( false, TestContext.Current.CancellationToken, lifecycle );

        Assert.Null( picked );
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

        var picked = await new ScreenColorService( NullLogger.Instance, bus: bus.Address ).PickAsync( true, TestContext.Current.CancellationToken, lifecycle );

        Assert.Equal( new SharpMarker.Domain.Rgba( 128, 64, 255 ), picked );
        Assert.Equal( 1, interactive );
    }
}
