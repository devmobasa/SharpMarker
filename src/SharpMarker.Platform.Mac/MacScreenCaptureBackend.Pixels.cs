using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace SharpMarker.Platform.Mac;

public sealed partial class MacScreenCaptureBackend
{
    private sealed record DisplayGeometry( NativeRect Bounds, double Rotation, int Width, int Height );

    private static DisplayGeometry? ReadGeometry( uint display )
    {
        if ( DisplayIsActive( display ) == 0 )
        {
            return null;
        }

        var mode = CopyDisplayMode( display );
        if ( mode == 0 )
        {
            return null;
        }

        try
        {
            var width = checked(( int ) ModePixelWidth( mode ));
            var height = checked(( int ) ModePixelHeight( mode ));
            var rotation = DisplayRotation( display );
            if ( rotation is NativeNames.QuarterTurnDegrees or NativeNames.ThreeQuarterTurnDegrees )
            {
                (width, height) = (height, width);
            }

            return new( DisplayBounds( display ), rotation, width, height );
        }
        finally
        {
            ReleaseDisplayMode( mode );
        }
    }

    private static bool MatchesImage( MacCaptureTarget target, nint image ) =>
        ImageWidth( image ) == ( nuint ) target.PixelWidth && ImageHeight( image ) == ( nuint ) target.PixelHeight;

    internal static unsafe MacCaptureFrame CopyImage( MacCaptureTarget target, nint image )
    {
        if ( !MacScreenCapture.IsUsableSize( target ) || !MatchesImage( target, image ) )
        {
            throw new InvalidDataException( "ScreenCaptureKit returned unexpected image dimensions." );
        }

        var bytes = new byte[checked(target.PixelWidth * target.PixelHeight * CaptureLimits.BytesPerPixel)];
        fixed ( byte* data = bytes )
        {
            DrawImage( target, image, ( nint ) data );
        }

        return new( target.DisplayId, target.PixelWidth, target.PixelHeight, bytes.ToImmutableArray( ) );
    }

    private static void DrawImage( MacCaptureTarget target, nint image, nint data )
    {
        var color = CreateColorSpace( NativeNames.Srgb );
        if ( color == 0 )
        {
            throw new InvalidDataException( "The screenshot sRGB colour space could not be created." );
        }

        try
        {
            DrawInContext( target, image, data, color );
        }
        finally
        {
            ReleaseColorSpace( color );
        }
    }

    private static void DrawInContext( MacCaptureTarget target, nint image, nint data, nint color )
    {
        var context = CreateContext( data, ( nuint ) target.PixelWidth, ( nuint ) target.PixelHeight, NativeNames.BitsPerComponent,
            ( nuint ) target.PixelWidth * CaptureLimits.BytesPerPixel, color, NativeNames.PremultipliedFirstLittleEndian );
        if ( context == 0 )
        {
            throw new InvalidDataException( "The screenshot bitmap context could not be created." );
        }

        try
        {
            var bounds = new NativeRect( 0, 0, target.PixelWidth, target.PixelHeight );
            SetFillColor( context, 0, 0, 0, 1 );
            FillRect( context, bounds );
            DrawCgImage( context, bounds, image );
        }
        finally
        {
            ReleaseContext( context );
        }
    }

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGDisplayIsActive" )]
    private static partial uint DisplayIsActive( uint display );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGDisplayBounds" )]
    private static partial NativeRect DisplayBounds( uint display );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGDisplayRotation" )]
    private static partial double DisplayRotation( uint display );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGDisplayCopyDisplayMode" )]
    private static partial nint CopyDisplayMode( uint display );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGDisplayModeGetPixelWidth" )]
    private static partial nuint ModePixelWidth( nint mode );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGDisplayModeGetPixelHeight" )]
    private static partial nuint ModePixelHeight( nint mode );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGDisplayModeRelease" )]
    private static partial void ReleaseDisplayMode( nint mode );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGImageGetWidth" )]
    private static partial nuint ImageWidth( nint image );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGImageGetHeight" )]
    private static partial nuint ImageHeight( nint image );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGColorSpaceCreateWithName" )]
    private static partial nint CreateColorSpace( nint name );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGColorSpaceRelease" )]
    private static partial void ReleaseColorSpace( nint color );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGBitmapContextCreate" )]
    private static partial nint CreateContext( nint data, nuint width, nuint height, nuint bits, nuint rowBytes, nint color, uint flags );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGContextRelease" )]
    private static partial void ReleaseContext( nint context );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGContextSetRGBFillColor" )]
    private static partial void SetFillColor( nint context, double red, double green, double blue, double alpha );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGContextFillRect" )]
    private static partial void FillRect( nint context, NativeRect rect );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGContextDrawImage" )]
    private static partial void DrawCgImage( nint context, NativeRect rect, nint image );
}
