using System.Runtime.InteropServices;

namespace SharpMarker.Platform.Mac;

public sealed partial class MacScreenCaptureBackend
{
    private static readonly Lazy<nint> Framework = new( ( ) => NativeLibrary.Load( NativeNames.ScreenCaptureKit ) );

    private static readonly Lazy<nint> QuartzFramework = new( ( ) => NativeLibrary.Load( NativeNames.Quartz ) );

    private static nint Sel( string name ) => RegisterSelector( name );

    private static nint Class( string name )
    {
        var type = GetClass( name );
        if ( type == 0 )
        {
            throw new InvalidOperationException( "The native capture class is unavailable: " + name );
        }

        return type;
    }

    private static void Release( nint value ) => Send( value, Sel( "release" ) );

    [StructLayout( LayoutKind.Sequential )]
    private readonly record struct NativeRect( double X, double Y, double Width, double Height );

    private static partial class NativeNames
    {
        internal const string ScreenCaptureKit = "/System/Library/Frameworks/ScreenCaptureKit.framework/ScreenCaptureKit";

        internal const string Quartz = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

        internal const string ObjectiveC = "/usr/lib/libobjc.A.dylib";

        internal const string System = "/usr/lib/libSystem.B.dylib";

        internal const int BlockHasCopyDispose = 1 << 25;

        internal const int BestResolution = 1;

        internal const int BitsPerComponent = 8;

        internal const uint PremultipliedFirstLittleEndian = 0x2002;

        internal const double QuarterTurnDegrees = 90;

        internal const double ThreeQuarterTurnDegrees = 270;

        internal static nint Srgb => Marshal.ReadIntPtr( NativeLibrary.GetExport( QuartzFramework.Value, "kCGColorSpaceSRGB" ) );
    }

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGPreflightScreenCaptureAccess" )]
    [return: MarshalAs( UnmanagedType.I1 )]
    private static partial bool Preflight( );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGRequestScreenCaptureAccess" )]
    [return: MarshalAs( UnmanagedType.I1 )]
    private static partial bool Request( );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint RegisterSelector( string name );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_getClass", StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint GetClass( string name );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint Get( nint receiver, nint selector );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint GetAt( nint receiver, nint selector, nint index );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial uint GetUInt( nint receiver, nint selector );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint GetInteger( nint receiver, nint selector );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial float GetFloat( nint receiver, nint selector );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial NativeRect GetRect( nint receiver, nint selector );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint InitFilter( nint receiver, nint selector, nint display, nint excluded, nint exceptions );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial void Send( nint receiver, nint selector );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial void SendObject( nint receiver, nint selector, nint value );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial void SetInteger( nint receiver, nint selector, nint value );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial void SetBoolean( nint receiver, nint selector, byte value );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial void EnumerateContent( nint receiver, nint selector, byte excludeDesktop, byte onScreenOnly, nint block );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial void Screenshot( nint receiver, nint selector, nint filter, nint configuration, nint block );
}
