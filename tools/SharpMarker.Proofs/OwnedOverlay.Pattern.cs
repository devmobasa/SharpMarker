using System.Diagnostics;
using SkiaSharp;

namespace SharpMarker.Proofs;

internal sealed partial class OwnedOverlay
{
    /// <summary>
    /// Shows an asymmetric image on the desktop in imv, which draws no decorations, so the overlay taking the keyboard focus changes nothing.
    /// Four coloured quadrants, a black mark near one corner and a 16-pixel checker over all of it make any wrong rotation, flip, crop or
    /// stand-in image change pixels. Returns the viewer, so a proof can close the window again.
    /// </summary>
    public async Task<Process> ShowPattern( CancellationToken cancellation, int width = 320, int height = 200 )
    {
        var image = Private( "TMPDIR", ProtocolNames.PatternPng );
        using ( var bitmap = new SKBitmap( width, height ) )
        {
            using var canvas = new SKCanvas( bitmap );
            using var paint = new SKPaint( );
            var (halfWidth, halfHeight) = (width / 2f, height / 2f);
            (SKColor Color, SKRect Area)[] quadrants =
            [
                (SKColors.Red, new( 0, 0, halfWidth, halfHeight )),
                (SKColors.Lime, new( halfWidth, 0, width, halfHeight )), (SKColors.Blue, new( 0, halfHeight, halfWidth, height )),
                (SKColors.Yellow, new( halfWidth, halfHeight, width, height ))
            ];

            foreach ( var (color, area) in quadrants )
            {
                paint.Color = color;
                canvas.DrawRect( area, paint );
            }

            paint.Color = new SKColor( 0, 0, 0, 90 );
            for ( var y = 0; y < height; y += 16 )
            {
                for ( var x = y / 16 % 2 * 16; x < width; x += 32 )
                {
                    canvas.DrawRect( new SKRect( x, y, x + 16, y + 16 ), paint );
                }
            }

            paint.Color = SKColors.Black;
            canvas.DrawRect( new( 20, 20, 60, 40 ), paint );
            using var data = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
            await File
                .WriteAllBytesAsync( image, data.ToArray( ), cancellation )
                .ConfigureAwait( false );
        }

        IReadOnlyList<string> command = [WidgetCommands.Imv, image];
        if ( Nested is Compositors.ContainerCompositor container )
        {
            command = [WidgetCommands.Imv, "-i", container.PatternApplicationId, image];
        }

        var viewer = Spawn( command, "image" );
        await WaitAsync( async ( ) => (await Query( "clients" )
                                          .ConfigureAwait( false ))?.AsArray( )
                                      .Count >
                                      0, viewer, "The image window", cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 800, cancellation )
            .ConfigureAwait( false );

        if ( Nested is Compositors.ContainerCompositor settled )
        {
            await settled
                .SettlePattern( )
                .ConfigureAwait( false );
        }

        return viewer;
    }
}
