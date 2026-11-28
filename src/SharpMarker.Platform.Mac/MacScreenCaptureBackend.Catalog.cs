using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace SharpMarker.Platform.Mac;

public sealed partial class MacScreenCaptureBackend : IMacCaptureCatalog
{
    public MacDesktopSnapshot Read( )
    {
        MacDesktopSnapshot? snapshot = null;
        WithPool( ( ) =>
        {
            var workspace = Get( Class( "NSWorkspace" ), Sel( "sharedWorkspace" ) );
            var application = Get( workspace, Sel( "frontmostApplication" ) );
            var process = checked(( int ) GetInteger( application, Sel( "processIdentifier" ) ));
            snapshot = new( ReadDisplays( ), Preflight( ) ? ReadWindows( ) : [], process );
        } );
        if ( snapshot is null )
        {
            throw new InvalidOperationException( "The desktop layout could not be read." );
        }

        return snapshot;
    }

    private static ImmutableArray<MacCaptureDisplay> ReadDisplays( )
    {
        if ( ActiveDisplays( 0, null, out var count ) != 0 || count > CatalogNames.MaximumDisplays )
        {
            throw new InvalidOperationException( "The active displays could not be listed." );
        }

        var ids = new uint[count];
        if ( ActiveDisplays( count, ids, out var actual ) != 0 || actual != count )
        {
            throw new InvalidOperationException( "The active displays changed during enumeration." );
        }

        var displays = ImmutableArray.CreateBuilder<MacCaptureDisplay>( );
        foreach ( var id in ids )
        {
            if ( ReadGeometry( id ) is not { } geometry )
            {
                throw new InvalidOperationException( "An active display has no coherent geometry." );
            }

            var bounds = geometry.Bounds;
            displays.Add( new( id, new( bounds.X, bounds.Y, bounds.Width, bounds.Height ), geometry.Width, geometry.Height, geometry.Rotation ) );
        }

        return displays.ToImmutable( );
    }

    private static ImmutableArray<MacCaptureWindow> ReadWindows( )
    {
        var array = CopyWindows( CatalogNames.OnScreenExcludingDesktop, CatalogNames.NullWindow );
        if ( array == 0 )
        {
            return [];
        }

        try
        {
            var windows = ImmutableArray.CreateBuilder<MacCaptureWindow>( );
            var count = GetInteger( array, Sel( "count" ) );
            if ( count > CatalogNames.MaximumWindows )
            {
                throw new InvalidOperationException( "The window list exceeds the capture limit." );
            }

            for ( nint index = 0; index < count; index++ )
            {
                var item = GetAt( array, Sel( "objectAtIndex:" ), index );
                if ( ReadWindow( item ) is { } window )
                {
                    windows.Add( window );
                }
            }

            return windows.ToImmutable( );
        }
        finally
        {
            Release( array );
        }
    }

    internal static MacCaptureWindow? ReadWindow( nint item )
    {
        var bounds = DictionaryValue( item, "kCGWindowBounds" );
        if ( bounds == 0 || !DictionaryRect( bounds, out var rect ) )
        {
            return null;
        }

        var id = GetUInt( DictionaryValue( item, "kCGWindowNumber" ), Sel( "unsignedIntValue" ) );
        var pid = checked(( int ) GetInteger( DictionaryValue( item, "kCGWindowOwnerPID" ), Sel( "integerValue" ) ));
        var layer = checked(( int ) GetInteger( DictionaryValue( item, "kCGWindowLayer" ), Sel( "integerValue" ) ));
        var alpha = NumberDouble( DictionaryValue( item, "kCGWindowAlpha" ), Sel( "doubleValue" ) );

        return new( id, pid, layer, alpha, new( rect.X, rect.Y, rect.Width, rect.Height ) );
    }

    private static nint DictionaryValue( nint dictionary, string key )
    {
        var text = Utf8String( Class( "NSString" ), Sel( "stringWithUTF8String:" ), key );

        return ObjectForKey( dictionary, Sel( "objectForKey:" ), text );
    }

    private static class CatalogNames
    {
        internal const uint OnScreenExcludingDesktop = 1 | 16;

        internal const uint NullWindow = 0;

        internal const int MaximumDisplays = 128;

        internal const int MaximumWindows = 16384;
    }

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGGetActiveDisplayList" )]
    private static partial int ActiveDisplays( uint maximum, [Out, MarshalUsing( CountElementName = nameof( maximum ) )] uint[]? displays, out uint count );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGWindowListCopyWindowInfo" )]
    private static partial nint CopyWindows( uint options, uint relative );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGRectMakeWithDictionaryRepresentation" )]
    [return: MarshalAs( UnmanagedType.I1 )]
    private static partial bool DictionaryRect( nint dictionary, out NativeRect rectangle );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend", StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint Utf8String( nint receiver, nint selector, string text );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint ObjectForKey( nint receiver, nint selector, nint key );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial double NumberDouble( nint receiver, nint selector );
}
