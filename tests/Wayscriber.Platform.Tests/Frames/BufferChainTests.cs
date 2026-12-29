using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;
using Wayscriber.Platform.Wayland;
using Wayscriber.TestSupport;

namespace Wayscriber.Platform.Tests;

[Collection( "Native environment" )]
public sealed class BufferChainTests
{
    [Fact]
    public void BorrowedBuffersCannotBeReusedAndRetirementWaitsForRelease( )
    {
        using var compositor = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        var retired = new List<SKBitmap>( );
        using var chain = new BufferChain( owner.Shm!, 32, 32, 1, false, NullLogger.Instance,
            retired.Add, ( ) => { } );

        var slot = Assert.IsType<BufferChain.Slot>( chain.Acquire( ) );
        Assert.Null( chain.Acquire( ) );
        Assert.Equal( SKColorType.Bgra8888, slot.Buffer.Bitmap.ColorType );
        Assert.Equal( SKAlphaType.Premul, slot.Buffer.Bitmap.AlphaType );
        chain.Retire( );
        Assert.Empty( retired );
        slot.Buffer.Buffer.Events!.OnRelease( );
        Assert.Equal( [slot.Buffer.Bitmap], retired );
        Assert.Null( chain.Acquire( ) );
    }

    [Fact]
    public void AcquisitionPrefersTheFreshestReleasedRasterAndStillUsesAllThreeWhenBusy( )
    {
        using var compositor = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );
        using var chain = new BufferChain( owner.Shm!, 32, 32, 3, false, NullLogger.Instance,
            _ => { }, ( ) => { } );

        var first = Assert.IsType<BufferChain.Slot>( chain.Acquire( ) );
        var second = Assert.IsType<BufferChain.Slot>( chain.Acquire( ) );
        var third = Assert.IsType<BufferChain.Slot>( chain.Acquire( ) );
        try
        {
            Assert.NotSame( first, second );
            Assert.NotSame( second, third );
            Assert.Null( chain.Acquire( ) );
            first.Buffer.Buffer.Events!.OnRelease( );
            second.Buffer.Buffer.Events!.OnRelease( );
            Assert.Same( second, chain.Acquire( ) );
        }
        finally
        {
            foreach ( var slot in new[] { first, second, third } )
            {
                if ( slot.Busy )
                {
                    slot.Buffer.Buffer.Events!.OnRelease( );
                }
            }
        }
    }

    [Theory]
    [InlineData( 2304, 200, 3840 )]
    [InlineData( 101, 150, 126 )]
    [InlineData( 3, 180, 5 )]
    public void FractionalPixelsUseIntegerRoundHalfAway( int logical, uint units, int expected ) =>
        Assert.Equal( expected, BufferScale.Pixels( logical, units ) );

    [Fact]
    public void FreshShmBufferStartsWithAllZeroTransparentPixels( )
    {
        using var compositor = new FakeWaylandCompositor( FakeWaylandCompositor.OverlayGlobals( ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        WaylandConnection.TryCreate( NullLogger.Instance, compositor.SocketPath, out var connection, out _ );
        using var owner = connection!;
        owner.Initialize( );

        using var buffer = new ShmBuffer( owner.Shm!, 32, 24, false, NullLogger.Instance );

        var pixels = buffer.Bitmap.GetPixelSpan( );
        Assert.Equal( 32 * 24 * 4, pixels.Length );
        Assert.False( pixels.ContainsAnyExcept( ( byte ) 0 ) );
    }
}
