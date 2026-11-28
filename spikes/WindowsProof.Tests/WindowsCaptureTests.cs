using System.Runtime.InteropServices;
using SharpMarker.Interaction.Operations;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;

namespace SharpMarker.WindowsProof.Tests;

public sealed class WindowsCaptureTests
{
    [Fact]
    public async Task UnpackagedWindowsCanBindTheMonitorAndCreateTheGraphicsDeviceWithoutStartingCapture( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindowsVersionAtLeast( 10, 0, 19041 ), "The capture projection requires Windows." );
        await Task.Run( ( ) =>
        {
            Marshal.ThrowExceptionForHR( NativeMethods.RoInitialize( 1 ) );
            try
            {
                Assert.SkipUnless( new WindowsDisplayCapture( ).IsAvailable, "Windows Graphics Capture is unavailable on this desktop." );
                var monitor = NativeMethods.MonitorFromPoint( default, 1 );
                Assert.NotEqual( 0, monitor );
                var item = WindowsDisplayCapture.CreateItem( monitor );
                Assert.True( item.Size.Width > 0 && item.Size.Height > 0 );
                using var device = new WindowsCaptureDevice( );
                device.CheckDevice( );
                var staging = device.StagingTexture( 16, 16 );
                Assert.NotEqual( nint.Zero, staging );
                Assert.Equal( staging, device.StagingTexture( 16, 16 ) );
                Assert.NotEqual( staging, device.StagingTexture( 32, 16 ) );
                using var pool = Direct3D11CaptureFramePool.CreateFreeThreaded( device.Projected, DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, item.Size );
                using var session = pool.CreateCaptureSession( item );
                Assert.NotNull( session );
            }
            finally
            {
                NativeMethods.RoUninitialize( );
            }
        }, TestContext.Current.CancellationToken );
    }

    [Theory]
    [InlineData( 50, 40, 50, 40, true )]
    [InlineData( 50, 40, 80, 60, true )]
    [InlineData( 51, 40, 50, 40, false )]
    [InlineData( 50, 41, 50, 40, false )]
    [InlineData( 0, 40, 50, 40, false )]
    [InlineData( 10000, 10000, 10000, 10000, false )]
    public void FrameContentMustFitTheTextureAndThePixelBudget( int width, int height, int textureWidth, int textureHeight, bool valid )
    {
        Assert.Equal( valid, WindowsCapturePixels.ValidContent( width, height, ( uint ) textureWidth, ( uint ) textureHeight ) );
    }

    [Fact]
    public void ReadbackPacksRowsAndIgnoresGpuPadding( )
    {
        byte[] padded = [1, 2, 3, 0, 4, 5, 6, 0, 254, 253, 252, 251, 7, 8, 9, 0, 10, 11, 12, 0, 254, 253, 252, 251];
        var address = Marshal.AllocHGlobal( padded.Length );
        try
        {
            Marshal.Copy( padded, 0, address, padded.Length );
            var read = WindowsCapturePixels.Copy( address, 12, 2, 2, TestContext.Current.CancellationToken );

            Assert.NotNull( read );
            Assert.Equal( 2, read.Value.Width );
            Assert.Equal( 2, read.Value.Height );
            Assert.Equal<byte>( [1, 2, 3, 255, 4, 5, 6, 255, 7, 8, 9, 255, 10, 11, 12, 255], read.Value.Bgra.ToArray( ) );
        }
        finally
        {
            Marshal.FreeHGlobal( address );
        }
    }

    [Fact]
    public void BlankFramesAndInvalidPitchAreRejected( )
    {
        var stop = TestContext.Current.CancellationToken;
        var address = Marshal.AllocHGlobal( sizeof( int ) );
        try
        {
            Marshal.WriteInt32( address, 0 );
            Assert.Null( WindowsCapturePixels.Copy( address, sizeof( int ), 1, 1, stop ) );
            Assert.Null( WindowsCapturePixels.Copy( 1, 3, 1, 1, stop ) );
        }
        finally
        {
            Marshal.FreeHGlobal( address );
        }
    }

    [Theory]
    [InlineData( unchecked(( int ) 0x887A0005), WorkerNoticeId.CaptureDeviceLost )]
    [InlineData( unchecked(( int ) 0x887A0006), WorkerNoticeId.CaptureDeviceLost )]
    [InlineData( unchecked(( int ) 0x80000013), WorkerNoticeId.CaptureTargetClosed )]
    [InlineData( unchecked(( int ) 0x80070005), WorkerNoticeId.CaptureFrameUnusable )]
    public void NativeFailureTypesStayDistinct( int status, WorkerNoticeId notice )
    {
        Assert.Equal( notice, WindowsDisplayCapture.FailureOf( status ) );
    }
}
