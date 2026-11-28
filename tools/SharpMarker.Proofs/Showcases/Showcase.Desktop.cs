using SkiaSharp;

namespace SharpMarker.Proofs.Showcases;

internal sealed partial class Showcase
{
    /// <summary>A repository-owned editor fixture, shown by imv beneath the real overlay, with light and dark areas for contrast.</summary>
    private static async Task Desktop( OwnedOverlay overlay, CancellationToken cancellation )
    {
        var image = overlay.Private( "TMPDIR", LocalNames.ShowcaseEditorPng );
        using ( var bitmap = new SKBitmap( 1280, 800 ) )
        {
            using var canvas = new SKCanvas( bitmap );
            canvas.Clear( new( 228, 233, 237 ) );
            using var paint = new SKPaint { IsAntialias = true, Color = new( 20, 27, 35 ) };
            canvas.DrawRect( new( 640, 0, 1280, 800 ), paint );
            using var face = SKTypeface.FromFamilyName( "Monospace" );
            using var font = new SKFont( face, 18 );
            using var titleFace = SKTypeface.FromFamilyName( FontNames.Sans, SKFontStyle.Bold );
            using var title = new SKFont( titleFace, 23 );
            paint.Color = new( 80, 101, 117 );
            canvas.DrawText( "FIELD NOTES", 60, 165, SKTextAlign.Left, title, paint );
            canvas.DrawText( "A small idea, clearly explained.", 60, 207, SKTextAlign.Left, font, paint );
            canvas.DrawText( "01   Sketch the path", 60, 278, SKTextAlign.Left, font, paint );
            canvas.DrawText( "02   Keep the important detail", 60, 312, SKTextAlign.Left, font, paint );
            canvas.DrawText( "03   Share a useful picture", 60, 346, SKTextAlign.Left, font, paint );
            paint.Color = new( 83, 173, 204 );
            canvas.DrawText( "notes.cs   /   working draft", 685, 165, SKTextAlign.Left, title, paint );
            paint.Color = new( 170, 188, 203 );
            string[] lines =
            [
                "// Make room for a good idea.", "public record Point(double X, double Y);", "", "var start = new Point(120, 240);",
                "var end   = new Point(900, 440);", "", "canvas.DrawPath(start, end);", "canvas.KeepTheInkVisible();"
            ];

            for ( var index = 0; index < lines.Length; index++ )
            {
                canvas.DrawText( lines[index], 685, 235 + index * 31, SKTextAlign.Left, font, paint );
            }

            paint.Color = new( 101, 122, 136 );
            canvas.DrawText( "Wayscriber   /   annotation study", 60, 650, SKTextAlign.Left, font, paint );
            canvas.DrawText( "main   +0 -0     UTF-8     C#", 685, 650, SKTextAlign.Left, font, paint );
            using var data = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
            await File
                .WriteAllBytesAsync( image, data.ToArray( ), cancellation )
                .ConfigureAwait( false );
        }

        var viewer = overlay.Spawn( [WidgetCommands.Imv, LocalNames.F, image], LocalNames.ShowcaseBackground );
        await OwnedOverlay
            .WaitAsync( async ( ) => (await overlay
                                         .Query( "clients" )
                                         .ConfigureAwait( false ))?.AsArray( )
                                     .Count >
                                     0, viewer, "The showcase editor fixture", cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 800, cancellation )
            .ConfigureAwait( false );
    }
}

file static class LocalNames
{
    internal const string F = "-f";

    internal const string ShowcaseBackground = "showcase-background";

    internal const string ShowcaseEditorPng = "showcase-editor.png";
}
