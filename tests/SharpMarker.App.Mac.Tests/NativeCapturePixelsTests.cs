using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SharpMarker.Foundation;
using SharpMarker.Platform.Mac;

namespace SharpMarker.App.Mac.Tests;

public sealed partial class NativeCapturePixelsTests
{
    [Fact]
    [Trait( "Category", "Mac" )]
    [SupportedOSPlatform( OsPlatformNames.MacOsCaptureMinimum )]
    public unsafe void QuartzCopyPreservesRowsAndChannelsFlattensAlphaAndOwnsItsBytes( )
    {
        Assert.SkipUnless( OperatingSystem.IsMacOSVersionAtLeast( 14 ), "The capture code under test needs macOS 14." );

        // Padded source rows: translucent red and green, then blue and white.
        byte[] source = [0, 0, 128, 128, 0, 255, 0, 255, 9, 9, 9, 9, 0, 0, 0, 0,
                         255, 0, 0, 255, 255, 255, 255, 255, 8, 8, 8, 8, 0, 0, 0, 0];
        var color = CreateColorSpace( );
        Assert.NotEqual( 0, color );
        try
        {
            fixed ( byte* data = source )
            {
                var context = CreateContext( ( nint ) data, 2, 2, 8, 16, color, 0x2002 );
                Assert.NotEqual( 0, context );
                try
                {
                    var image = CreateImage( context );
                    Assert.NotEqual( 0, image );
                    MacCaptureFrame frame;
                    try
                    {
                        var target = new MacCaptureTarget( 7, 2, 2, Environment.ProcessId );
                        frame = MacScreenCaptureBackend.CopyImage( target, image );
                        Assert.Throws<InvalidDataException>( ( ) =>
                        {
                            if ( OperatingSystem.IsMacOSVersionAtLeast( 14 ) )
                            {
                                MacScreenCaptureBackend.CopyImage( target with { PixelHeight = 3 }, image );
                            }
                        } );
                    }
                    finally
                    {
                        ReleaseImage( image );
                    }

                    Array.Clear( source );
                    Assert.Equal( new byte[] { 0, 0, 128, 255, 0, 255, 0, 255, 255, 0, 0, 255, 255, 255, 255, 255 }, frame.Bgra );
                }
                finally
                {
                    ReleaseContext( context );
                }
            }
        }
        finally
        {
            ReleaseColorSpace( color );
        }
    }

    private const string Quartz = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

    [LibraryImport( Quartz, EntryPoint = "CGColorSpaceCreateDeviceRGB" )]
    private static partial nint CreateColorSpace( );

    [LibraryImport( Quartz, EntryPoint = "CGColorSpaceRelease" )]
    private static partial void ReleaseColorSpace( nint color );

    [LibraryImport( Quartz, EntryPoint = "CGBitmapContextCreate" )]
    private static partial nint CreateContext( nint data, nuint width, nuint height, nuint bits, nuint stride, nint color, uint flags );

    [LibraryImport( Quartz, EntryPoint = "CGBitmapContextCreateImage" )]
    private static partial nint CreateImage( nint context );

    [LibraryImport( Quartz, EntryPoint = "CGContextRelease" )]
    private static partial void ReleaseContext( nint context );

    [LibraryImport( Quartz, EntryPoint = "CGImageRelease" )]
    private static partial void ReleaseImage( nint image );
}
