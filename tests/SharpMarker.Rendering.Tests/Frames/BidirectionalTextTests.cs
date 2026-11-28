using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

public sealed class BidirectionalTextTests
{
    [Fact]
    public void HebrewCaretsFollowTheRenderedOrder( )
    {
        using var text = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ), fallbackFont: BidirectionalFonts.Arabic( ) );
        var line = text.Layout( "אבג", new( "Sans", 24 ), null ).Lines[0];
        var positions = line.Carets
            .Select( stop => stop.X )
            .ToArray( );

        Assert.True( positions[0] > positions[1] );
        Assert.True( positions[1] > positions[2] );
        Assert.True( positions[2] > positions[3] );
    }

    [Theory]
    [InlineData( TextAlign.Left, true )]
    [InlineData( TextAlign.Right, false )]
    public void RtlAlignmentUsesParagraphStartAndEnd( TextAlign align, bool atRight )
    {
        using var text = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ), fallbackFont: BidirectionalFonts.Arabic( ) );
        var style = new TextStyle( "Sans", 24 ) { Align = align };
        var line = text.Layout( "אבג", style, 200 ).Lines[0];
        var left = line.Carets.Min( stop => stop.X );
        var right = line.Carets.Max( stop => stop.X );

        Assert.Equal( atRight ? 200 : 0, atRight ? right : left, 3 );
    }

    [Fact]
    public void LatinAndNumbersInsideHebrewKeepTheirOwnDirection( )
    {
        using var text = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ), fallbackFont: BidirectionalFonts.Arabic( ) );
        var line = text.Layout( "אב abc 123 גד", new( "Sans", 24 ), null ).Lines[0];
        var x = line.Carets.ToDictionary( stop => stop.Offset, stop => stop.X );

        Assert.True( x[0] > x[1] );
        Assert.True( x[4] < x[5] );
        Assert.True( x[7] < x[8] );
        Assert.True( x[11] > x[12] );
    }

    [Theory]
    [InlineData( "אב 123", true )]
    [InlineData( "123 אב", true )]
    [InlineData( "ab אבג", false )]
    public void ParagraphEdgesKeepStrongAndAlternativeCarets( string value, bool rtl )
    {
        using var text = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var layout = text.Layout( value, new( "Sans", 24 ), null );
        var line = layout.Lines[0];

        Assert.Equal( rtl, line.RightToLeft );
        Assert.Equal( rtl ? layout.Size.Width : 0, line.Carets[0].X, 3 );
        Assert.Equal( rtl ? 0 : layout.Size.Width, line.Carets[^1].X, 3 );
        Assert.NotEmpty( line.AlternateCarets );
    }

    [Fact]
    public void WrappedContinuationKeepsItsParagraphDirection( )
    {
        using var text = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ), fallbackFont: BidirectionalFonts.Arabic( ) );
        var layout = text.Layout( "אבג abc def ghi", new( "Sans", 24 ), 100 );

        Assert.True( layout.Lines.Length > 1 );
        Assert.Equal( "אבג abc def ghi", string.Concat( layout.Lines.Select( line => line.Text ) ) );
        Assert.All( layout.Lines, line => Assert.Equal( 100, line.Carets.Max( stop => stop.X ), 3 ) );
    }

    [Theory]
    [InlineData( "אבג abc def" )]
    [InlineData( "אבג                 abc def" )]
    public void DirectionalSoftWrapCollapsesTrailingSpacesBeforeAlignment( string value )
    {
        using var text = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var style = new TextStyle( "Sans", 24 ) { Align = TextAlign.Left };
        var layout = text.Layout( value, style, 80 );

        Assert.All( layout.Lines, line => Assert.All( line.Spans, span => Assert.InRange( span.Right, span.Left, 80 ) ) );
        Assert.True( layout.Size.Width <= 80 );
        Assert.All( layout.Lines.Where( line => line.Text.TrimEnd( ).Length < line.Text.Length && line.Spans.Length > 0 ), line =>
            Assert.Equal( 80, line.Spans.Max( span => span.Right ), 3 ) );
    }
}
