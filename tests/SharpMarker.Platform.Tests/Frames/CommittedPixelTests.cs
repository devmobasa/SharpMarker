using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Platform.Tests;

/// <summary>The bytes the client commits, read back from its shared memory as a compositor reads them.</summary>
[Collection( "Native environment" )]
public sealed class CommittedPixelTests
{
    private const int Width = 7;

    private const int Height = 5;

    [Fact]
    public void EachCornerOfABufferArrivesInItsPlaceWithItsChannelsInOrder( )
    {
        using var server = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) ) { SurfaceSize = (Width, Height) };
        server.Memory.ReadsPixels = true;
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        Assert.True( WaylandConnection.TryCreate( NullLogger.Instance, server.SocketPath, out var connection, out var error ), error );
        using var owner = connection!;
        owner.Initialize( );
        using var surface = new OverlaySurface( owner, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        owner.Display.Roundtrip( );
        using var buffer = new ShmBuffer( owner.Shm!, Width, Height, false, NullLogger.Instance );
        buffer.Bitmap.SetPixel( 0, 0, new SKColor( 10, 20, 30 ) );
        buffer.Bitmap.SetPixel( Width - 1, 0, new SKColor( 40, 50, 60 ) );
        buffer.Bitmap.SetPixel( 0, Height - 1, new SKColor( 70, 80, 90 ) );
        buffer.Bitmap.SetPixel( Width - 1, Height - 1, new SKColor( 100, 110, 120 ) );

        surface.Attach( buffer.Buffer, [new( 0, 0, Width, Height )] );
        surface.Surface.Commit( );
        owner.Display.Roundtrip( );

        Assert.Null( server.Failure );
        Assert.Equal( new Rgba( 10, 20, 30 ), server.Memory.PixelAt( 0, 0 ) );
        Assert.Equal( new Rgba( 40, 50, 60 ), server.Memory.PixelAt( Width - 1, 0 ) );
        Assert.Equal( new Rgba( 70, 80, 90 ), server.Memory.PixelAt( 0, Height - 1 ) );
        Assert.Equal( new Rgba( 100, 110, 120 ), server.Memory.PixelAt( Width - 1, Height - 1 ) );
    }

    [Fact]
    public void ARunningOverlayCommitsItsBoardColour( )
    {
        using var fixture = new RuntimeFixture( );

        ShowWhiteboard( fixture );

        Assert.Null( fixture.Server.Failure );
        Assert.Equal( BoardColors.Whiteboard, fixture.Server.Memory.PixelAt( 350, 100 ) );
    }

    [Fact]
    public void AnUnmappedOverlayHasNoCommittedPixel( )
    {
        using var fixture = new RuntimeFixture( );
        ShowWhiteboard( fixture );
        Assert.NotNull( fixture.Server.Memory.PixelAt( 350, 100 ) );

        fixture.Runtime.UnmapForDialog( );
        fixture.Flush( );

        Assert.Null( fixture.Server.Failure );
        Assert.Null( fixture.Server.Memory.PixelAt( 350, 100 ) );
    }

    /// <summary>Shows the whiteboard, so that the overlay commits frames after the test asked the compositor to read them.</summary>
    private static void ShowWhiteboard( RuntimeFixture fixture )
    {
        fixture.Server.Memory.ReadsPixels = true;
        fixture.Controller.Execute( CommandNames.SwitchBoard, BoardId.Whiteboard );
        fixture.Controller.SettleVisualTransitions( );
        fixture.Runtime.RequestFrame( );
        fixture.Flush( );
    }
}
