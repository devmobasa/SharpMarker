using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class ImeInputTests
{
    [Fact]
    public void BatchesUntilDoneConvertsUtf8DeletionAndResendsCursorOnEnterAndDone( )
    {
        using var compositor = new FakeWaylandCompositor( [.. FakeWaylandCompositor.OverlayGlobals( ), new( 105, "zwp_text_input_manager_v3", 1 )] );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        var events = new List<InputEvent>( );
        using var ime = new ImeInput( owner.TextInputs!.GetTextInput( owner.Seat! ), surface.Surface, events.Add, TimeProvider.System );
        ime.Configure( new Rect2( 20, 30, 21, 50 ), "a🙂" );
        ime.OnEnter( surface.Surface );
        ime.OnPreeditString( "漢", 0, 3 );
        ime.OnDeleteSurroundingText( 4, 0 );
        ime.OnCommitString( "字" );
        Assert.Empty( events );
        ime.OnDone( 1 );
        var commit = Assert.Single( events.OfType<TextCommit>( ) );
        Assert.Equal( "字", commit.Text );
        Assert.Equal( 2, commit.DeleteBefore );
        Assert.Equal( "漢", Assert.Single( events.OfType<TextPreedit>( ) )
            .Text );

        owner.Display.Roundtrip( );
        Assert.Equal( 2, compositor.Requests.Count( request => request == "zwp_text_input_v3/6" ) );
        ime.Configure( null );
        ime.OnCommitString( "stale" );
        ime.OnDone( 2 );
        Assert.Single( events.OfType<TextCommit>( ) );
    }
}
