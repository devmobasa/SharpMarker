using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json.Serialization;
using SkiaSharp;

namespace SharpMarker.Spikes;

internal sealed record RasterResult( int Width, int Height, double Scale, double RenderP95Ms );

internal static class RasterSpike
{
    public static RasterResult Render( string path, int width, int height, double scale, string fontPath )
    {
        using var surface = SKSurface.Create( new SKImageInfo( width, height, SKColorType.Bgra8888, SKAlphaType.Premul ) );
        using var face = SKTypeface.FromFile( fontPath );
        using var font = new SKFont( face, 14 ) { Edging = SKFontEdging.Antialias, Hinting = SKFontHinting.None };
        using var paint = new SKPaint { IsAntialias = true };

        void Draw( )
        {
            var canvas = surface.Canvas;
            canvas.Clear( SKColors.White );
            canvas.Save( );
            canvas.Scale( ( float ) scale );
            paint.Color = new SKColor( 26, 26, 28 );
            canvas.DrawRoundRect( new SKRect( 10, 10, 750, 100 ), 10, 10, paint );
            paint.Color = SKColors.White;
            canvas.DrawText( "SharpMarker   Pen   Select   Shapes   Undo   Redo   Settings", 25, 35, SKTextAlign.Left, font, paint );
            canvas.DrawText( "Width  6 px             Opacity  100%        office café  á", 25, 68, SKTextAlign.Left, font, paint );
            paint.Color = SKColors.DodgerBlue;
            canvas.DrawRoundRect( new SKRect( 130, 76, 480, 79 ), 1.5f, 1.5f, paint );
            canvas.DrawCircle( 260, 77, 5, paint );
            paint.Color = SKColors.White;
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = 1;
            canvas.DrawRect( 690, 23, 12, 12, paint );
            canvas.DrawLine( 720, 25, 730, 35, paint );
            canvas.DrawLine( 730, 25, 720, 35, paint );
            paint.Style = SKPaintStyle.Fill;
            canvas.Restore( );
        }

        var p95 = Benchmark.P95( Draw, 100 );
        Draw( );
        using var image = surface.Snapshot( );
        using var pixels = image.PeekPixels( );
        var bytes = new byte[pixels.RowBytes * height];
        Marshal.Copy( pixels.GetPixels( ), bytes, 0, bytes.Length );
        File.WriteAllBytes( path, bytes );
        using var data = image.Encode( SKEncodedImageFormat.Png, 100 );
        using var output = File.Create( path + ".png" );
        data.SaveTo( output );

        return new( width, height, scale, p95 );
    }

    public static double Error( string reference, string actual )
    {
        using var expected = SKBitmap.Decode( reference );
        using var image = SKBitmap.Decode( actual );
        Benchmark.Require( expected.Width == image.Width && expected.Height == image.Height, "screenshot has native dimensions" );
        double sum = 0;
        var count = 0;
        for ( var y = 16; y < 150; y++ )
        {
            for ( var x = 16; x < 1240; x++ )
            {
                var a = expected.GetPixel( x, y );
                var b = image.GetPixel( x, y );
                sum += (a.Red - b.Red) * (a.Red - b.Red) + (a.Green - b.Green) * (a.Green - b.Green) + (a.Blue - b.Blue) * (a.Blue - b.Blue);
                count += 3;
            }
        }

        return sum / count;
    }
}
