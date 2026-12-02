using Avalonia.Threading;
using SharpMarker.Interaction;
using SharpMarker.Services.Clipboard;

namespace SharpMarker.DesktopPreview;

/// <summary>Only pasteboard access runs on the owner; decoding and TIFF conversion belong to workers.</summary>
internal sealed class MacShapeClipboard( MacImagePasteboard? pasteboard = null ) : IPreviewShapeClipboard
{
    private readonly MacImagePasteboard _pasteboard = pasteboard ?? new( );

    /// <summary>AppKit converts the TIFF on the worker that asks; the conversion needs no pasteboard access.</summary>
    public byte[] ConvertTiffToPng( ReadOnlyMemory<byte> tiff ) => MacImagePasteboard.PreparePng( tiff );

    public async Task<PreviewClipboardData?> ReadAsync( IReadOnlyList<string> types, CancellationToken stop )
    {
        return await Dispatcher.UIThread.InvokeAsync( ( ) =>
        {
            stop.ThrowIfCancellationRequested( );
            foreach ( var type in types )
            {
                var bytes = _pasteboard.ReadRepresentation( NativeType( type ) );
                if ( bytes.Length > 0 )
                {
                    if ( type == PreviewClipboardTypes.FileUrl && _pasteboard.ItemCount != 1 )
                    {
                        throw new InvalidDataException( "Choose one local image file from the clipboard." );
                    }

                    return new PreviewClipboardData( type, bytes );
                }
            }

            return null;
        } );
    }

    public async Task<bool> WriteAsync( PreviewClipboardData data, CancellationToken stop )
    {
        return await Dispatcher.UIThread.InvokeAsync( ( ) =>
        {
            stop.ThrowIfCancellationRequested( );
            try
            {
                _pasteboard.WriteRepresentation( NativeType( data.Type ), data.Bytes );

                return true;
            }
            catch ( InvalidOperationException )
            {
                return false;
            }
        } );
    }

    public async Task<string?> FingerprintAsync( CancellationToken stop )
    {
        return await Dispatcher.UIThread.InvokeAsync( ( ) =>
        {
            stop.ThrowIfCancellationRequested( );
            try
            {
                return _pasteboard.ChangeCount.ToString( System.Globalization.CultureInfo.InvariantCulture );
            }
            catch ( InvalidOperationException )
            {
                return null;
            }
        } );
    }

    public async Task<ClipboardFileResult> WriteIfUnchangedAsync( PreviewClipboardData data, string before, CancellationToken stop )
    {
        return await Dispatcher.UIThread.InvokeAsync( ( ) =>
        {
            stop.ThrowIfCancellationRequested( );

            try
            {
                var current = _pasteboard.ChangeCount.ToString( System.Globalization.CultureInfo.InvariantCulture );
                if ( current != before )
                {
                    return ClipboardFileResult.LeftAlone;
                }

                _pasteboard.WriteRepresentation( NativeType( data.Type ), data.Bytes );

                return ClipboardFileResult.Copied;
            }
            catch ( InvalidOperationException )
            {
                return ClipboardFileResult.Failed;
            }
        } );
    }

    internal static string NativeType( string type ) => type switch
    {
        ShapeClipboardCodec.Mime => "cs.wayscriber.shapes",
        PreviewClipboardTypes.Png => "public.png",
        PreviewClipboardTypes.Jpeg => "public.jpeg",
        PreviewClipboardTypes.Tiff => "public.tiff",
        "text/plain" or "text/plain;charset=utf-8" => "public.utf8-plain-text",
        _ => type
    };
}
