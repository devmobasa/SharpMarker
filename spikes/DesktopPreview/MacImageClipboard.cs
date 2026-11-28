using System.Runtime.InteropServices;
using Avalonia.Threading;

namespace SharpMarker.DesktopPreview;

internal sealed class MacImageClipboard( Action<ReadOnlyMemory<byte>>? publish = null ) : IPreviewImageClipboard
{
    public async Task WritePngAsync( ReadOnlyMemory<byte> png, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        byte[] tiff = [];
        if ( publish is null )
        {
            tiff = await Task
                .Run( ( ) => MacImagePasteboard.PrepareTiff( png ), stop )
                .ConfigureAwait( false );
        }

        await Dispatcher.UIThread.InvokeAsync( ( ) =>
        {
            stop.ThrowIfCancellationRequested( );
            if ( publish is { } write )
            {
                write( png );
            }
            else
            {
                new MacImagePasteboard( ).WriteImage( png, tiff );
            }
        } );
    }
}

/// <summary>A single eagerly populated image item. A named board is reserved for isolated, windowless tests.</summary>
internal sealed unsafe partial class MacImagePasteboard( string? name = null )
{
    private static readonly Lazy<nint> AppKit = new( ( ) => NativeLibrary.Load( NativeNames.AppKitPath ) );

    internal static byte[] PrepareTiff( ReadOnlyMemory<byte> png )
    {
        _ = AppKit.Value;
        var pool = Get( Get( Class( "NSAutoreleasePool" ), Sel( "alloc" ) ), Sel( "init" ) );
        try
        {
            var data = Data( png.Span );
            var image = Get( Class( "NSBitmapImageRep" ), Sel( "imageRepWithData:" ), data );
            var tiff = Get( image, Sel( "TIFFRepresentation" ) );
            if ( image == 0 || tiff == 0 )
            {
                throw new InvalidOperationException( "AppKit could not prepare the PNG and TIFF clipboard image." );
            }

            return CopyData( tiff );
        }
        finally
        {
            Send( pool, Sel( "drain" ) );
        }
    }

    internal void WriteImage( ReadOnlyMemory<byte> png, ReadOnlyMemory<byte> tiff )
    {
        Dispatcher.UIThread.VerifyAccess( );
        _ = AppKit.Value;
        var pool = Get( Get( Class( "NSAutoreleasePool" ), Sel( "alloc" ) ), Sel( "init" ) );
        try
        {
            var board = Board( );
            var item = Get( Class( "NSPasteboardItem" ), Sel( "new" ) );
            try
            {
                if ( !SetData( item, Sel( "setData:forType:" ), Data( png.Span ), Text( NativeNames.PngType ) ) ||
                     !SetData( item, Sel( "setData:forType:" ), Data( tiff.Span ), Text( NativeNames.TiffType ) ) )
                {
                    throw new InvalidOperationException( "AppKit refused an image clipboard representation." );
                }

                var items = Get( Class( "NSArray" ), Sel( "arrayWithObject:" ), item );
                Get( board, Sel( "clearContents" ) );
                if ( !WriteObjects( board, Sel( "writeObjects:" ), items ) )
                {
                    throw new InvalidOperationException( "AppKit could not publish the image clipboard item." );
                }
            }
            finally
            {
                Send( item, Sel( "release" ) );
            }
        }
        finally
        {
            Send( pool, Sel( "drain" ) );
        }
    }

    internal byte[] ReadRepresentation( string type )
    {
        Dispatcher.UIThread.VerifyAccess( );
        _ = AppKit.Value;
        var pool = Get( Get( Class( "NSAutoreleasePool" ), Sel( "alloc" ) ), Sel( "init" ) );
        try
        {
            var data = Get( Board( ), Sel( "dataForType:" ), Text( type ) );

            return CopyData( data, SharpMarker.Services.Clipboard.ShapeClipboardCodec.MaximumBytes );
        }
        finally
        {
            Send( pool, Sel( "drain" ) );
        }
    }

    private static byte[] CopyData( nint data, int maximum = int.MaxValue )
    {
        var count = checked(( int ) Get( data, Sel( "length" ) ));
        if ( count > maximum )
        {
            throw new InvalidDataException( "The clipboard representation exceeds its byte limit." );
        }

        var bytes = new byte[count];
        if ( count > 0 )
        {
            Marshal.Copy( Get( data, Sel( "bytes" ) ), bytes, 0, count );
        }

        return bytes;
    }

    internal void ReleaseTemporary( )
    {
        Dispatcher.UIThread.VerifyAccess( );
        if ( name is null )
        {
            throw new InvalidOperationException( "The general pasteboard must never be released globally." );
        }

        Send( Board( ), Sel( "releaseGlobally" ) );
    }

    private nint Board( )
    {
        var pasteboard = Class( "NSPasteboard" );
        nint board;
        if ( name is null )
        {
            board = Get( pasteboard, Sel( "generalPasteboard" ) );
        }
        else
        {
            board = Get( pasteboard, Sel( "pasteboardWithName:" ), Text( name ) );
        }

        if ( board == 0 )
        {
            throw new InvalidOperationException( "The native image clipboard is unavailable." );
        }

        return board;
    }

    private static nint Data( ReadOnlySpan<byte> bytes )
    {
        fixed ( byte* pointer = bytes )
        {
            return GetData( Class( "NSData" ), Sel( "dataWithBytes:length:" ), pointer, ( nuint ) bytes.Length );
        }
    }

    private static nint Text( string text ) => GetString( Class( "NSString" ), Sel( "stringWithUTF8String:" ), text );

    private static class NativeNames
    {
        internal const string PngType = "public.png";

        internal const string TiffType = "public.tiff";

        internal const string AppKitPath = "/System/Library/Frameworks/AppKit.framework/AppKit";

        internal const string ObjectiveC = "/usr/lib/libobjc.A.dylib";
    }

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_getClass", StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint Class( string name );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint Sel( string name );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint Get( nint receiver, nint selector );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint Get( nint receiver, nint selector, nint value );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend", StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint GetString( nint receiver, nint selector, string value );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint GetData( nint receiver, nint selector, byte* bytes, nuint count );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    [return: MarshalAs( UnmanagedType.I1 )]
    private static partial bool SetData( nint receiver, nint selector, nint data, nint type );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    [return: MarshalAs( UnmanagedType.I1 )]
    private static partial bool WriteObjects( nint receiver, nint selector, nint items );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial void Send( nint receiver, nint selector );
}
