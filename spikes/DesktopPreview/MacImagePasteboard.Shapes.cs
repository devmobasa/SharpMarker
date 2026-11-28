using System.Runtime.InteropServices;
using Avalonia.Threading;

namespace SharpMarker.DesktopPreview;

internal sealed unsafe partial class MacImagePasteboard
{
    internal long ChangeCount
    {
        get
        {
            Dispatcher.UIThread.VerifyAccess( );

            return Get( Board( ), Sel( "changeCount" ) );
        }
    }

    internal int ItemCount
    {
        get
        {
            Dispatcher.UIThread.VerifyAccess( );

            return checked(( int ) Get( Get( Board( ), Sel( "pasteboardItems" ) ), Sel( "count" ) ));
        }
    }

    internal void WriteRepresentation( string type, ReadOnlyMemory<byte> bytes )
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
                if ( !SetData( item, Sel( "setData:forType:" ), Data( bytes.Span ), Text( type ) ) )
                {
                    throw new InvalidOperationException( "AppKit refused the clipboard representation." );
                }

                var items = Get( Class( "NSArray" ), Sel( "arrayWithObject:" ), item );
                Get( board, Sel( "clearContents" ) );
                if ( !WriteObjects( board, Sel( "writeObjects:" ), items ) )
                {
                    throw new InvalidOperationException( "AppKit could not publish the clipboard item." );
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

    internal static byte[] PreparePng( ReadOnlyMemory<byte> encoded )
    {
        if ( encoded.Length > PreviewImageLimits.MaximumEncodedBytes )
        {
            throw new InvalidDataException( "The clipboard image exceeds its encoded byte limit." );
        }

        _ = AppKit.Value;
        var pool = Get( Get( Class( "NSAutoreleasePool" ), Sel( "alloc" ) ), Sel( "init" ) );
        try
        {
            var data = Data( encoded.Span );
            ValidateImageHeader( data );

            var image = Get( Class( "NSBitmapImageRep" ), Sel( "imageRepWithData:" ), data );
            var width = ( long ) Get( image, Sel( "pixelsWide" ) );
            var height = ( long ) Get( image, Sel( "pixelsHigh" ) );
            if ( image == 0 || !PreviewImageLimits.IsWithinDimensions( width, height ) )
            {
                throw new InvalidDataException( "The clipboard image dimensions are invalid or exceed the image limit." );
            }

            var properties = Get( Class( "NSDictionary" ), Sel( "dictionary" ) );
            var png = GetRepresentation( image, Sel( "representationUsingType:properties:" ), BitmapTypes.Png, properties );
            if ( png == 0 )
            {
                throw new InvalidDataException( "AppKit could not convert the clipboard image." );
            }

            return CopyData( png, PreviewImageLimits.MaximumEncodedBytes );
        }
        finally
        {
            Send( pool, Sel( "drain" ) );
        }
    }

    private static class BitmapTypes
    {
        internal const long Png = 4;
    }

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint GetRepresentation( nint receiver, nint selector, long type, nint properties );
}
