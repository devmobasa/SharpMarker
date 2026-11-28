using System.Collections.Immutable;
using CsCheck;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

public sealed class TextStyleBaselineTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private static readonly Style S = new( new Rgba( 255, 0, 0 ), 2, null, 1, LineCap.Round, LineJoin.Round );

    private sealed class BaselineText : ITextLayoutEngine
    {
        public TextLayout Layout( string text, TextStyle style, float? wrapWidth, string? language = null ) =>
            new( new Size2( text.Length * style.Size / 2, style.Size ), [new TextLine( text, 0, style.Size * 0.8f, [] )] );
    }

    private static readonly ShapeContext Ctx = new( new BaselineText( ), _ => null );

    private static Point2 World( Shape shape, Point2 local ) => shape
        .Placement.Transform( Kinds
            .For( shape )
            .LocalBounds( shape, Ctx ) )
        .Transform( local );

    private static void Near( Point2 e, Point2 a ) =>
        Assert.True( MathF.Abs( e.X - a.X ) <= 1e-3f && MathF.Abs( e.Y - a.Y ) <= 1e-3f, $"expected {e} got {a}" );

    // F2: font changes preserve the baseline start in world space.
    [Fact]
    public void R2_FontSizeKeepsBaselineStart( )
    {
        var t = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new Point2( 100, 100 ), 0.6f ),
            Style = S,
            Text = "ab",
            TextStyle = new( "Sans", 10 )
        };

        var changed = Kinds
            .For( t )
            .SetProperty( t, new( "fontSize" ), new PropertyValue.Number( 24 ), Ctx );

        Near( World( t, new Point2( 0, 8 ) ), World( changed, new Point2( 0, 24 * 0.8f ) ) );
    }
}
