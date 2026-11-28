using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>A translucent highlighter stays vivid on a dark board instead of turning muddy, and is unchanged on a light one.</summary>
public sealed class HighlighterBoardTests
{
    private static readonly Rgba Yellow = new( 255, 214, 10 );

    [Theory]
    [InlineData( 0, 0, 0, 0.7f )]
    [InlineData( 40, 44, 52, 0.7f )]
    [InlineData( 250, 250, 250, 0.35f )]
    public void AHighlighterOverADarkBoardIsDrawnTwiceAsOpaque( byte r, byte g, byte b, float effective )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var stroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 100, 150 ), 0 ),
            Points = [new( 0, 0 ), new( 200, 0 )],
            Kind = StrokeKind.Highlighter,
            Style = Session
                    .Create( )
                    .Tools.StyleFor( Tool.Highlighter ) with
            {
                Stroke = Yellow,
                Width = 20,
                Opacity = 0.35f
            }
        };

        composer.Render( pixels, ComposerTests.Frame( [stroke], background: new BoardBackground( new( r, g, b ) ) ), new( new( 400, 300 ) ) );

        var painted = pixels.GetPixel( 200, 150 );
        Assert.InRange( painted.Red, Blend( Yellow.R, r, effective ) - 3, Blend( Yellow.R, r, effective ) + 3 );
        Assert.InRange( painted.Green, Blend( Yellow.G, g, effective ) - 3, Blend( Yellow.G, g, effective ) + 3 );
        Assert.InRange( painted.Blue, Blend( Yellow.B, b, effective ) - 3, Blend( Yellow.B, b, effective ) + 3 );
    }

    private static int Blend( byte ink, byte board, float alpha ) => ( int ) MathF.Round( ink * alpha + board * (1 - alpha) );
}
