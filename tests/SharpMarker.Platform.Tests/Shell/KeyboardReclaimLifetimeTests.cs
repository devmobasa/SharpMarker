using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class KeyboardReclaimLifetimeTests
{
    [Theory]
    [InlineData( "dialog" )]
    [InlineData( "closed" )]
    [InlineData( "disposed" )]
    [InlineData( "none" )]
    public void ADeliberatelyRetiredDrawingClaimCannotBeReassertedByALateLeave( string ending )
    {
        using var server = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        Assert.True( WaylandConnection.TryCreate( NullLogger.Instance, server.SocketPath, out var connection, out var error ), error );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        owner.Display.Roundtrip( );
        surface.Keyboard( OverlayKeyboard.Exclusive );
        surface.Surface.Commit( );
        surface.KeyboardFocus( true );
        switch ( ending )
        {
            case "dialog":
                surface.UnmapForDialog( );
                break;
            case "closed":
                surface.OnClosed( );
                break;
            case "disposed":
                surface.Dispose( );
                break;
            case "none":
                surface.Keyboard( OverlayKeyboard.None );
                surface.Surface.Commit( );
                break;
        }

        owner.Display.Roundtrip( );
        var before = server.Requests.Count;
        surface.KeyboardFocus( false, reclaimAllowed: true );
        owner.Display.Roundtrip( );
        Assert.DoesNotContain( server.Requests.Skip( before ),
            request => request.StartsWith( "zwlr_layer_surface_v1.set_keyboard_interactivity", StringComparison.Ordinal ) );
        Assert.Null( server.Failure );
    }
}
