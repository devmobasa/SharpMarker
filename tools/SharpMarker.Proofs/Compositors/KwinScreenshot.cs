using Microsoft.Win32.SafeHandles;
using SharpMarker.Tooling;
using SkiaSharp;
using Tmds.DBus.Protocol;

namespace SharpMarker.Proofs.Compositors;

/// <summary>The harness uses KWin's screenshot service; the product's capture capabilities remain untouched.</summary>
internal static class KwinScreenshot
{
    private const string Service = "org.kde.KWin.ScreenShot2";

    private const string ObjectPath = "/org/kde/KWin/ScreenShot2";

    private const int MaximumDimension = 8192;

    private const int BytesPerPixel = 4;

    private const uint Rgb32 = 4;

    private const uint Argb32 = 5;

    private const uint PremultipliedArgb32 = 6;

    internal static async Task Capture( OwnedOverlay overlay, string path, string? output, CancellationToken cancellation )
    {
        OwnedSessionGuard.RequirePrivate( overlay.Nested.Root, overlay.Environment );
        using var connection = new DBusConnection( overlay.Environment["DBUS_SESSION_BUS_ADDRESS"] );
        await connection
            .ConnectAsync( )
            .ConfigureAwait( false );

        var raw = overlay.Private( "TMPDIR", "kwin-screenshot.raw" );
        using var descriptor = File.OpenHandle( raw, FileMode.Create, FileAccess.Write, FileShare.ReadWrite );
        var attributes = await connection
            .CallMethodAsync( Call( connection, descriptor, output ),
                static ( message, _ ) => message.GetBodyReader( ).ReadDictionaryOfStringToVariantValue( ) )
            .WaitAsync( TimeSpan.FromSeconds( 10 ), cancellation )
            .ConfigureAwait( false );

        var width = checked(( int ) attributes["width"].GetUInt32( ));
        var height = checked(( int ) attributes["height"].GetUInt32( ));
        var stride = checked(( int ) attributes["stride"].GetUInt32( ));
        var format = attributes["format"].GetUInt32( );
        Proof.Require( width is > 0 and <= MaximumDimension && height is > 0 and <= MaximumDimension && stride == width * BytesPerPixel,
            "KWin returned unsupported screenshot dimensions." );
        Proof.Require( format is Rgb32 or Argb32 or PremultipliedArgb32, "KWin returned unsupported QImage format " + format );
        await OwnedOverlay.Wait( ( ) => new FileInfo( raw ).Length == stride * height, null, "KWin's screenshot pixels", cancellation: cancellation )
            .ConfigureAwait( false );

        var alpha = format == Rgb32 ? SKAlphaType.Opaque : SKAlphaType.Premul;
        using var bitmap = new SKBitmap( new SKImageInfo( width, height, SKColorType.Bgra8888, alpha ) );
        var pixels = await File
            .ReadAllBytesAsync( raw, cancellation )
            .ConfigureAwait( false );

        System.Runtime.InteropServices.Marshal.Copy( pixels, 0, bitmap.GetPixels( ), pixels.Length );
        using var data = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
        await File
            .WriteAllBytesAsync( path, data.ToArray( ), cancellation )
            .ConfigureAwait( false );

        File.Delete( raw );
    }

    private static MessageBuffer Call( DBusConnection connection, SafeFileHandle descriptor, string? output )
    {
        using var writer = connection.GetMessageWriter( );
        var method = output is null ? "CaptureWorkspace" : "CaptureScreen";
        var signature = output is null ? "a{sv}h" : "sa{sv}h";
        writer.WriteMethodCallHeader( Service, ObjectPath, Service, method, signature );
        if ( output is not null )
        {
            writer.WriteString( output );
        }

        var options = writer.WriteDictionaryStart( );
        foreach ( var key in new[] { "native-resolution", "hide-caller-windows" } )
        {
            writer.WriteDictionaryEntryStart( );
            writer.WriteString( key );
            writer.WriteVariantBool( key == "native-resolution" );
        }

        writer.WriteDictionaryEnd( options );
        writer.WriteHandle( descriptor );

        return writer.CreateMessage( );
    }
}
