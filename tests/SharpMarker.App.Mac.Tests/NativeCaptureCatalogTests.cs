using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using SharpMarker.Foundation;
using SharpMarker.Platform.Mac;

namespace SharpMarker.App.Mac.Tests;

public sealed partial class NativeCaptureCatalogTests
{
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    [Trait( "Category", "Mac" )]
    [SupportedOSPlatform( OsPlatformNames.MacOsCaptureMinimum )]
    public unsafe void SyntheticWindowDictionaryCopiesGlobalPointBoundsAndIdentity( bool hasBounds )
    {
        Assert.SkipUnless( OperatingSystem.IsMacOSVersionAtLeast( 14 ), "The capture code under test needs macOS 14." );

        var pool = Get( Class( "NSAutoreleasePool" ), Sel( "new" ) );
        try
        {
            var json = hasBounds ? WindowJson : "{}";
            var bytes = Encoding.UTF8.GetBytes( json );
            fixed ( byte* pointer = bytes )
            {
                var data = Data( Class( "NSData" ), Sel( "dataWithBytes:length:" ), ( nint ) pointer, ( nuint ) bytes.Length );
                var dictionary = ParseJson( Class( "NSJSONSerialization" ), Sel( "JSONObjectWithData:options:error:" ), data, 0, 0 );
                Assert.NotEqual( 0, dictionary );
                var result = MacScreenCaptureBackend.ReadWindow( dictionary );
                if ( hasBounds )
                {
                    Assert.Equal( new MacCaptureWindow( 22, 4242, 0, .75, new( -800, -100, 1000, 600 ) ), result );
                }
                else
                {
                    Assert.Null( result );
                }
            }
        }
        finally
        {
            Send( pool, Sel( "drain" ) );
        }
    }

    private const string WindowJson = """
        {"kCGWindowNumber":22,"kCGWindowOwnerPID":4242,"kCGWindowLayer":0,"kCGWindowAlpha":0.75,
         "kCGWindowBounds":{"X":-800,"Y":-100,"Width":1000,"Height":600}}
        """;

    private const string ObjectiveC = "/usr/lib/libobjc.A.dylib";

    [LibraryImport( ObjectiveC, EntryPoint = "objc_getClass", StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint Class( string name );

    [LibraryImport( ObjectiveC, EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint Sel( string name );

    [LibraryImport( ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint Get( nint receiver, nint selector );

    [LibraryImport( ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint Data( nint receiver, nint selector, nint bytes, nuint length );

    [LibraryImport( ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint ParseJson( nint receiver, nint selector, nint data, nuint options, nint error );

    [LibraryImport( ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial void Send( nint receiver, nint selector );
}
