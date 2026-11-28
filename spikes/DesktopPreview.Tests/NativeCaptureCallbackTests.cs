using System.Runtime.InteropServices;
using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview.Tests;

public sealed partial class NativeCaptureCallbackTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public unsafe void CopiedNativeCallbackSurvivesItsInitiatingScopeAndReportsExceptions( bool throws )
    {
        if ( !OperatingSystem.IsMacOSVersionAtLeast( 14 ) )
        {
            return;
        }

        nint copied = 0;
        var calls = 0;
        Exception? failure = null;
        MacScreenCaptureBackend.WithBlock( ( value, error ) =>
        {
            Assert.Equal( 7, value );
            Assert.Equal( 0, error );
            calls++;
            if ( throws )
            {
                throw new InvalidOperationException( "Callback failure" );
            }
        }, block => copied = CopyBlock( block ), error => failure = error );

        GC.Collect( );
        GC.WaitForPendingFinalizers( );
        try
        {
            var block = ( TestBlock* ) copied;
            block->Invoke( block, 7, 0 );
            Assert.Equal( 1, calls );
            Assert.Equal( throws, failure is InvalidOperationException );
        }
        finally
        {
            ReleaseBlock( copied );
        }
    }

    [StructLayout( LayoutKind.Sequential )]
    private unsafe struct TestBlock
    {
        internal nint Isa;

        internal int Flags;

        internal int Reserved;

        internal delegate* unmanaged[Cdecl]< TestBlock*, nint, nint, void > Invoke;

        internal nint Descriptor;

        internal nint Context;
    }

    private const string SystemLibrary = "/usr/lib/libSystem.B.dylib";

    [LibraryImport( SystemLibrary, EntryPoint = "_Block_copy" )]
    private static partial nint CopyBlock( nint block );

    [LibraryImport( SystemLibrary, EntryPoint = "_Block_release" )]
    private static partial void ReleaseBlock( nint block );
}
