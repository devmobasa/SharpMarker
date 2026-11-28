using System.Text.Json.Nodes;
using SkiaSharp;

namespace SharpMarker.Proofs.Spikes;

/// <summary>Offline contact sheets retain every screenshot and its filename for a human visual audit.</summary>
internal static class VisualAuditSheets
{
    internal static readonly Proof Proof = new( "spike", "visual-sheets", "Offline contact sheets of headless screenshots.",
        [LocalNames.Input], [LocalNames.Pattern], [], Run );

    private static Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        var input = options.Arguments.Require( LocalNames.Input );
        var pattern = options.Arguments.Optional( LocalNames.Pattern ) ?? LocalNames.PngPattern;
        var files = Directory.GetFiles( input, pattern ).Order( StringComparer.Ordinal ).ToArray( );
        Proof.Require( files.Length > 0, "The input has no matching images." );
        var sheets = 0;
        using var face = SKTypeface.FromFamilyName( "monospace" );
        using var font = new SKFont( face, LocalNames.CaptionSize );
        using var paint = new SKPaint { Color = SKColors.White, IsAntialias = true };
        using var bitmap = new SKBitmap( LocalNames.SheetWidth, LocalNames.SheetHeight );
        using var canvas = new SKCanvas( bitmap );
        canvas.Clear( LocalNames.Background );
        var x = 0;
        var y = 0;
        var rowHeight = 0;
        var manifest = new List<string>( );
        foreach ( var file in files )
        {
            cancellation.ThrowIfCancellationRequested( );
            using var image = SKBitmap.Decode( file );
            Proof.Require( image is not null, "Cannot decode " + file );
            var scale = MathF.Min( LogicalScale( file ), ( float ) LocalNames.CellWidth / image!.Width );
            var height = ( int ) MathF.Ceiling( image.Height * scale );
            if ( y + height + LocalNames.CaptionHeight > bitmap.Height )
            {
                Save( options.Output, bitmap, sheets++ );
                canvas.Clear( LocalNames.Background );
                x = 0;
                y = 0;
                rowHeight = 0;
            }

            canvas.DrawText( Path.GetFileNameWithoutExtension( file ), x + LocalNames.Gap, y + LocalNames.CaptionSize, SKTextAlign.Left, font, paint );
            var target = new SKRect( x, y + LocalNames.CaptionHeight, x + image.Width * scale, y + LocalNames.CaptionHeight + height );
            canvas.DrawBitmap( image, target, new SKSamplingOptions( SKFilterMode.Linear ) );
            manifest.Add( $"{sheets:000}\t{x}\t{y}\t{file}" );
            rowHeight = Math.Max( rowHeight, height + LocalNames.CaptionHeight + LocalNames.Gap );
            x += LocalNames.CellWidth;
            if ( x >= bitmap.Width )
            {
                x = 0;
                y += rowHeight;
                rowHeight = 0;
            }
        }

        Save( options.Output, bitmap, sheets++ );
        File.WriteAllLines( Path.Combine( options.Output, LocalNames.Manifest ), manifest );

        return Task.FromResult( new JsonObject
        {
            [LocalNames.Images] = files.Length,
            [LocalNames.Sheets] = sheets,
            [SharpMarker.Tooling.ProtocolNames.OwnedCompositor] = false
        } );
    }

    private static float LogicalScale( string file )
    {
        var name = Path.GetFileNameWithoutExtension( file );
        if ( name.EndsWith( "-2", StringComparison.Ordinal ) || name.EndsWith( "-2x", StringComparison.Ordinal ) )
        {
            return 0.5f;
        }

        if ( name.EndsWith( "-1.667", StringComparison.Ordinal ) )
        {
            return 3f / 5;
        }

        return 1;
    }

    private static void Save( string output, SKBitmap bitmap, int index )
    {
        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, 100 );
        File.WriteAllBytes( Path.Combine( output, $"sheet-{index:000}.png" ), encoded.ToArray( ) );
    }

    private static class LocalNames
    {
        internal const string Input = "--input";

        internal const string Pattern = "--pattern";

        internal const string PngPattern = "*.png";

        internal const string Manifest = "images.tsv";

        internal const string Images = "images";

        internal const string Sheets = "sheets";

        internal const int SheetWidth = 1800;

        internal const int SheetHeight = 2400;

        internal const int CellWidth = SheetWidth / 2;

        internal const int CaptionSize = 14;

        internal const int CaptionHeight = 24;

        internal const int Gap = 8;

        internal static readonly SKColor Background = new( 35, 35, 35 );
    }
}
