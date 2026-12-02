using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using SkiaSharp;

namespace SharpMarker.WindowsProof.Tests;

[Trait( "Category", "MacKnownFailure" )]
public sealed class WindowsImageClipboardTests
{
    [AvaloniaFact]
    public async Task ClipboardPublishesAReadableBitmapFromTheUiThread( )
    {
        var stop = TestContext.Current.CancellationToken;
        using var source = new SKBitmap( 2, 1 );
        source.Erase( SKColors.Transparent );
        source.SetPixel( 1, 0, new SKColor( 255, 0, 0, 128 ) );
        using var png = source.Encode( SKEncodedImageFormat.Png, 100 );
        var window = new Window( );
        var target = Assert.IsAssignableFrom<IClipboard>( window.Clipboard );
        var clipboard = new WindowsImageClipboard( ( ) =>
        {
            Dispatcher.UIThread.VerifyAccess( );

            return target;
        } );
        try
        {
            await Task.Run( ( ) => clipboard.WritePngAsync( png.ToArray( ), stop ), stop );

            using var data = await target.TryGetDataAsync( );
            Assert.NotNull( data );
            Assert.Equal( DataFormat.Bitmap, Assert.Single( data.Formats ) );
            var item = Assert.Single( data.Items );
            var bitmap = Assert.IsType<Bitmap>( await item.TryGetRawAsync( DataFormat.Bitmap ) );
            using var stream = new MemoryStream( );
            bitmap.Save( stream, PngBitmapEncoderOptions.Default );
            using var copied = SKBitmap.Decode( stream.ToArray( ) );
            Assert.NotNull( copied );
            Assert.Equal( 2, copied.Width );
            Assert.Equal( 1, copied.Height );
            Assert.Equal( 0, copied.GetPixel( 0, 0 ).Alpha );
            Assert.Equal( source.GetPixel( 1, 0 ), copied.GetPixel( 1, 0 ) );
        }
        finally
        {
            await target.ClearAsync( );
            window.Close( );
        }
    }

    [AvaloniaFact]
    public async Task CanceledPublicationDoesNotResolveOrReplaceTheClipboard( )
    {
        var clipboard = new WindowsImageClipboard( ( ) => throw new InvalidOperationException( "Clipboard was resolved after cancellation." ) );
        var canceled = new CancellationToken( canceled: true );

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => clipboard.WritePngAsync( ReadOnlyMemory<byte>.Empty, canceled ) );
    }
}
