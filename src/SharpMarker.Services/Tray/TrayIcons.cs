using SharpMarker.Config;
using SkiaSharp;
using Tmds.DBus.Protocol;

namespace SharpMarker.Services.Tray;

internal static class TrayIcons
{
    private static readonly Dictionary<TrayIconState, VariantValue> Icons = Enum
        .GetValues<TrayIconState>( )
        .ToDictionary( state => state, Create );

    internal static VariantValue For( TrayIconState state ) => Icons[state];

    private static VariantValue Create( TrayIconState state )
    {
        var images = new Tmds.DBus.Protocol.Array<Struct<int, int, Tmds.DBus.Protocol.Array<byte>>>( );
        foreach ( var size in new[] { 32, 64 } )
        {
            images.Add( Struct.Create( size, size, new Tmds.DBus.Protocol.Array<byte>( Draw( state, size ) ) ) );
        }

        return images;
    }

    private static byte[] Draw( TrayIconState state, int size )
    {
        using var bitmap = new SKBitmap( size, size, SKColorType.Bgra8888, SKAlphaType.Unpremul );
        using var canvas = new SKCanvas( bitmap );
        using var paint = new SKPaint { IsAntialias = true };
        canvas.Clear( SKColors.Transparent );
        canvas.Scale( size / 48f );
        paint.Color = state switch
        {
            TrayIconState.Hidden => new SKColor( 100, 110, 125 ),
            TrayIconState.Passthrough => new SKColor( 175, 110, 12 ),
            TrayIconState.Frozen => new SKColor( 12, 125, 145 ),
            TrayIconState.Drawing => new SKColor( 40, 140, 75 ),
            _ => new SKColor( 38, 98, 190 )
        };

        canvas.DrawRoundRect( new SKRect( 0, 0, 48, 48 ), 12, 12, paint );
        paint.Color = new SKColor( 190, 226, 255 );
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = 3.5f;
        paint.StrokeCap = SKStrokeCap.Round;
        using var swoosh = SKPath.ParseSvgPathData( AppIconArtwork.Swoosh );
        canvas.DrawPath( swoosh, paint );
        paint.Style = SKPaintStyle.Fill;
        canvas.Save( );
        canvas.Translate( 25.5f, 21.5f );
        canvas.RotateDegrees( 45 );
        DrawPath( canvas, paint, AppIconArtwork.Barrel, SKColors.White );
        DrawPath( canvas, paint, AppIconArtwork.Collar, new SKColor( 38, 98, 190 ) );
        DrawPath( canvas, paint, AppIconArtwork.Holder, SKColors.White );
        DrawPath( canvas, paint, AppIconArtwork.Tip, new SKColor( 190, 226, 255 ) );
        canvas.Restore( );

        // A shape as well as colour distinguishes passthrough and frozen at small tray sizes.
        paint.Color = SKColors.White;
        if ( state == TrayIconState.Frozen )
        {
            canvas.DrawRect( 34, 4, 3, 10, paint );
            canvas.DrawRect( 40, 4, 3, 10, paint );
        }
        else if ( state == TrayIconState.Passthrough )
        {
            canvas.DrawRect( 33, 8, 11, 3, paint );
            using var arrow = SKPath.ParseSvgPathData( "M 39 4 L 45 9.5 L 39 15 Z" );
            canvas.DrawPath( arrow, paint );
        }

        var bytes = new byte[size * size * 4];
        for ( var y = 0; y < size; y++ )
        {
            for ( var x = 0; x < size; x++ )
            {
                var color = bitmap.GetPixel( x, y );
                var offset = (y * size + x) * 4;
                bytes[offset] = color.Alpha;
                bytes[offset + 1] = color.Red;
                bytes[offset + 2] = color.Green;
                bytes[offset + 3] = color.Blue;
            }
        }

        return bytes;
    }

    private static void DrawPath( SKCanvas canvas, SKPaint paint, string geometry, SKColor color )
    {
        using var path = SKPath.ParseSvgPathData( geometry );
        paint.Color = color;
        canvas.DrawPath( path, paint );
    }
}
