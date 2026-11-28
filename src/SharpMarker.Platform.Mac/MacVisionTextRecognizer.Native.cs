using System.Runtime.InteropServices;

namespace SharpMarker.Platform.Mac;

public sealed partial class MacVisionTextRecognizer
{
    private static readonly Lazy<nint> Framework = new( ( ) => NativeLibrary.Load( NativeNames.Vision ) );

    private static nint Sel( string name ) => RegisterSelector( name );

    private static nint Class( string name )
    {
        var type = GetClass( name );
        if ( type == 0 )
        {
            throw new InvalidOperationException( "A native Vision class is unavailable." );
        }

        return type;
    }

    private static class NativeNames
    {
        internal const string Vision = "/System/Library/Frameworks/Vision.framework/Vision";

        internal const string ObjectiveC = "/usr/lib/libobjc.A.dylib";

        internal const int AccurateRecognition = 0;

        internal const int MinimumMacMajorVersion = 13;

        internal const int Utf8Encoding = 4;

        internal const int BestCandidateCount = 1;

        internal const char LineSeparator = '\n';

        internal const int LineSeparatorUtf8Bytes = 1;
    }

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint RegisterSelector( string name );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_getClass", StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint GetClass( string name );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint Get( nint receiver, nint selector );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint GetAt( nint receiver, nint selector, nint argument );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint GetInteger( nint receiver, nint selector );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint GetWithError( nint receiver, nint selector, out nint error );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend", StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint GetString( nint receiver, nint selector, string value );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint GetData( nint receiver, nint selector, nint bytes, nint length );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint InitImage( nint receiver, nint selector, nint data, nint options );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial void SetInteger( nint receiver, nint selector, nint value );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial void SetBoolean( nint receiver, nint selector, [MarshalAs( UnmanagedType.I1 )] bool value );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial void SetObject( nint receiver, nint selector, nint value );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial void Send( nint receiver, nint selector );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    [return: MarshalAs( UnmanagedType.I1 )]
    private static partial bool PerformRequests( nint receiver, nint selector, nint requests, out nint error );
}
