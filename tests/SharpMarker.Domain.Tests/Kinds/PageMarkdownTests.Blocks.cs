using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

public sealed partial class PageMarkdownTests
{
    [Theory]
    [InlineData( "prefix `first\nlast` suffix", "first last" )]
    [InlineData( "> ```\n> first  \n> last\t\n> ```", "first  \nlast\t\n" )]
    [InlineData( "- ```\n  first  \n  last\t\n  ```", "first  \nlast\t\n" )]
    [InlineData( "> > ~~~\n> > first\n> > ~~~", "first\n" )]
    public void NestedBlocksAndMultilineCodeSpansKeepLiteralWhitespace( string body, string expectedCode )
    {
        var page = Scene.Create( "" ) with { Shapes = [Text( body, 100, 100 )] };
        var actual = PageMarkdown.Format( page, Kinds, Context ).Text;
        Assert.Equal( expectedCode, Assert.Single( CommonMarkChecks.Parse( actual ).Descendants( "code" ) ).Value );
        Assert.Equal( body + "\n", actual );
    }

    [Theory]
    [InlineData( "- a\n- b", "- a  \n  - b", "ul", "a\nb" )]
    [InlineData( "```csharp\n    one  \n\n  two\t\n```", "```csharp\n      one  \n  \n    two\t\n  ```", "pre", "    one  \n\n  two\t\n" )]
    [InlineData( "    one  \n\n    two\t", "    one  \n  \n      two\t", "pre", "one  \n\ntwo\t\n" )]
    [InlineData( "> quoted\n> again", "> quoted  \n  > again", "blockquote", "quoted\nagain\n" )]
    public void GappedCalloutsKeepAuthoredBlocksBeneathTheirBoldNumber( string body, string continuation, string block, string content )
    {
        var first = Text( body, 100, 100 );
        var second = Text( "tail", 100, 300 );
        var two = Callout( 2 );
        var twelve = Callout( 12 );
        var page = Scene.Create( "" ) with { Shapes = [first, second, two, twelve, Join( two, first ), Join( twelve, second )] };
        var actual = PageMarkdown.Format( page, Kinds, Context ).Text;
        var list = Assert.Single( CommonMarkChecks.Parse( actual ).Elements( "ul" ) );
        var items = list.Elements( "li" ).ToArray( );
        Assert.Equal( 2, items.Length );
        Assert.Equal( "2.", Assert.Single( items[0].Elements( "p" ) ).Element( "strong" )?.Value );
        var authored = Assert.Single( items[0].Elements( block ) );
        if ( block == "ul" )
        {
            Assert.Equal( ["a", "b"], authored.Elements( "li" ).Select( item => item.Value.TrimEnd( '\n' ) ) );
        }
        else
        {
            Assert.Equal( content, authored.Value.TrimStart( '\n' ) );
        }

        Assert.Equal( "- **2.**\n\n  " + continuation + "\n- **12.**\n\n  tail\n", actual );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void LiteralCodeKeepsItsWhitespaceInsideAndOutsideAList( bool note )
    {
        var shape = Text( "~~~\nfirst  \n\n    last\t\n~~~", 100, 100 );
        if ( note )
        {
            shape = shape with { WrapWidth = 220, TextStyle = new( "Sans", 20, Background: StickyNotes.DefaultColor ) };
        }

        var page = Scene.Create( "" ) with { Shapes = [shape] };
        var actual = PageMarkdown.Format( page, Kinds, Context ).Text;
        var code = Assert.Single( CommonMarkChecks.Parse( actual ).Descendants( "code" ) );
        Assert.Equal( "first  \n\n    last\t\n", code.Value );
        var expected = note ? "- ~~~\n  first  \n  \n      last\t\n  ~~~\n" : "~~~\nfirst  \n\n    last\t\n~~~\n";
        Assert.Equal( expected, actual );
    }
}
