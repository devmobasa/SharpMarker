using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

public sealed partial class PageMarkdownTests
{
    [Theory]
    [InlineData( 999999999, "999999999. item\n", "ol" )]
    [InlineData( 1000000000, "- **1000000000.**\n\n  item\n", "ul" )]
    [InlineData( int.MaxValue, "- **2147483647.**\n\n  item\n", "ul" )]
    public void CommonMarkOrderedMarkersStopAtNineDigits( int number, string expected, string element )
    {
        var text = Text( "item", 100, 100 );
        var callout = Callout( number );
        var page = Scene.Create( "" ) with { Shapes = [text, callout, Join( callout, text )] };
        var actual = PageMarkdown.Format( page, Kinds, Context ).Text;
        var list = Assert.Single( CommonMarkChecks.Parse( actual ).Elements( element ) );
        Assert.Single( list.Elements( "li" ) );
        if ( element == "ol" )
        {
            Assert.Equal( "999999999", ( string? ) list.Attribute( "start" ) );
        }
        else
        {
            Assert.Equal( number + ".", Assert.Single( list.Descendants( "strong" ) ).Value );
        }

        Assert.Equal( expected, actual );
    }

    [Fact]
    public void AConsecutiveGroupCrossingNineDigitsUsesLiteralNumbersForEveryItem( )
    {
        var first = Text( "first", 100, 100 );
        var second = Text( "second", 100, 300 );
        var low = Callout( 999999999 );
        var high = Callout( 1000000000 );
        var page = Scene.Create( "" ) with { Shapes = [first, second, low, high, Join( low, first ), Join( high, second )] };
        var actual = PageMarkdown.Format( page, Kinds, Context ).Text;
        var list = Assert.Single( CommonMarkChecks.Parse( actual ).Elements( "ul" ) );
        Assert.Equal( ["999999999.", "1000000000."], list.Descendants( "strong" ).Select( number => number.Value ) );
        Assert.Equal( "- **999999999.**\n\n  first\n- **1000000000.**\n\n  second\n", actual );
    }
}
