using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed partial class PaperPaintingTests
{
    /// <summary>
    /// An opaque board paints the same pixels as paper laid over that colour. Reusing the painter across colours must not keep the old
    /// board's colour, and clipped fractional placements must retain the same coverage.
    /// </summary>
    public static TheoryData<PaperKind, float> CompositingCases
    {
        get
        {
            var cases = new TheoryData<PaperKind, float>( );
            foreach ( var kind in Enum.GetValues<PaperKind>( ) )
            {
                foreach ( var scale in new[] { 1f, 1.25f, 5f / 3f, 2f } )
                {
                    cases.Add( kind, scale );
                }
            }

            return cases;
        }
    }

    [Theory]
    [MemberData( nameof( CompositingCases ) )]
    [Trait( "Category", "MacKnownFailure" )]
    public void OpaquePaperMatchesPaperCompositedOverTheBoardsColour( PaperKind kind, float scale )
    {
        using var tiles = new PaperTiles( );
        foreach ( var color in new[] { White, new Rgba( 210, 230, 240 ), Black, new Rgba( 22, 23, 26 ), White } )
        {
            using var expected = PaperOverColour( kind, color, scale, opaqueBoard: false );
            using var actual = PaperOverColour( kind, color, scale, opaqueBoard: true, tiles );

            Assert.Equal( expected.Bytes, actual.Bytes );
        }
    }

    private static SKBitmap PaperOverColour( PaperKind kind, Rgba color, float scale, bool opaqueBoard, PaperTiles? tiles = null )
    {
        var target = new SKBitmap( 960, 540, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var canvas = new SKCanvas( target );
        canvas.Clear( new SKColor( color.R, color.G, color.B ) );
        canvas.ClipRect( new( 11, 17, 933, 523 ) );
        canvas.Translate( .6f, .35f );
        canvas.Scale( scale );
        var boardColor = opaqueBoard ? color : color with { A = 0 };
        var board = Board( kind, boardColor, Paper.MinSpacing );
        BoardPainter.Paint( canvas, board, tiles: tiles );

        return target;
    }
}
