using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using SharpMarker.DesktopPreview;

namespace SharpMarker.WindowsProof;

internal sealed class WindowsImageClipboard( Func<IClipboard?> resolve ) : IPreviewImageClipboard
{
    public Task WritePngAsync( ReadOnlyMemory<byte> png, CancellationToken stop ) => Dispatcher.UIThread.InvokeAsync( async ( ) =>
    {
        stop.ThrowIfCancellationRequested( );
        var clipboard = resolve( );
        if ( clipboard is null )
        {
            throw new InvalidOperationException( "The image clipboard is unavailable." );
        }

        using var stream = new MemoryStream( png.ToArray( ), writable: false );

        // Win32 maps Avalonia's bitmap format to PNG, DIB and HBITMAP formats. The transfer owns the decoded bitmap until OLE releases it.
        await clipboard.SetDataAsync( new BitmapTransfer( new Bitmap( stream ) ) );
        await clipboard.FlushAsync( );
    } );

    private sealed class BitmapTransfer( Bitmap bitmap ) : IDataTransfer, IAsyncDataTransfer
    {
        private Bitmap? _bitmap = bitmap;

        private readonly DataTransferItem[] _items = [DataTransferItem.Create( DataFormat.Bitmap, bitmap )];

        public IReadOnlyList<DataFormat> Formats => _items[0].Formats;

        IReadOnlyList<IDataTransferItem> IDataTransfer.Items => _items;

        IReadOnlyList<IAsyncDataTransferItem> IAsyncDataTransfer.Items => _items;

        public void Dispose( ) => Interlocked.Exchange( ref _bitmap, null )?.Dispose( );
    }
}
