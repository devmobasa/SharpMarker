using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

/// <summary>
/// Presentation-time is bound at version 1, whose feedback must report a zero refresh for a variable refresh rate; version 2 may report
/// the fastest rate instead, and a held render would then wait for refreshes that do not come.
/// </summary>
[Collection( "Native environment" )]
public sealed class PresentationBindingTests
{
    [Theory]
    [InlineData( 1u )]
    [InlineData( 2u )]
    public void PresentationTimeIsBoundAtVersionOne( uint advertised )
    {
        using var server = new FakeWaylandCompositor( [.. FakeWaylandCompositor.OverlayGlobals( ), new( 107, "wp_presentation", advertised )] );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, server.SocketPath, out var connection, out _ );
        using var owner = connection!;

        owner.Initialize( );
        owner.Display.Roundtrip( );

        Assert.Contains( "bind wp_presentation v1", server.Requests );
        Assert.NotNull( owner.Presentation );
    }
}
