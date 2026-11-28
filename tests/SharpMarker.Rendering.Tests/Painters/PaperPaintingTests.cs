using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// A board's paper: each pattern where it belongs, in ink that contrasts with the board, anchored to the board as it moves and zooms at
/// any output scale, under a picture that takes the board's colour, in Print colours and on a translucent board.
/// </summary>
public sealed partial class PaperPaintingTests
{
    private static readonly Rgba White = new( 250, 250, 250 );

    private static readonly Rgba Black = new( 12, 13, 16 );

    public static TheoryData<string, int> Goldens
    {
        get
        {
            var cases = new TheoryData<string, int>( );
            foreach ( var kind in new[] { "grid", "dots", "lines", "isometric-lines", "isometric-dots" } )
            {
                cases.Add( kind, 1 );
                cases.Add( kind, 2 );
            }

            return cases;
        }
    }
}
