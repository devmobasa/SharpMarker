using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

public sealed partial class PageMarkdownTests
{
    [Theory]
    [InlineData( "- first\n- ~~~\n  • literal\n  ~~~", "- first  \n- ~~~\n  • literal\n  ~~~\n", "• literal\n" )]
    [InlineData( "• first\n- ~~~\n  ☐ literal  \n  ~~~", "- first\n- ~~~\n  ☐ literal  \n  ~~~\n", "☐ literal  \n" )]
    [InlineData( "• first\n- ```\n  ☑ literal\n  ```", "- first\n- ```\n  ☑ literal\n  ```\n", "☑ literal\n" )]
    [InlineData( "• first\n- `begin\n  • literal\n  end`", "- first\n- `begin\n  • literal\n  end`\n", "begin • literal end" )]
    [InlineData( "• first\n- `begin\n    ☐ literal\n  end`", "- first\n- `begin\n    ☐ literal\n  end`\n", "begin ☐ literal end" )]
    public void ListContainersNeverRewriteFencedCodeOrMultilineCodeSpans( string body, string expected, string code )
    {
        var page = Scene.Create( "" ) with { Shapes = [Text( body, 100, 100 )] };
        var actual = PageMarkdown.Format( page, Kinds, Context ).Text;
        var parsed = CommonMarkChecks.Parse( actual );
        Assert.Equal( code, Assert.Single( parsed.Descendants( "code" ) ).Value );
        Assert.Equal( expected, actual );
    }

    [Theory]
    [InlineData( "~~~" )]
    [InlineData( "```" )]
    public void ACodeSpanCannotAcquireAFenceWhenItsLiteralBulletIsNormalized( string fence )
    {
        var body = "• first\n- `begin\n  • " + fence + "\n  • literal\n  end`";
        var page = Scene.Create( "" ) with { Shapes = [Text( body, 100, 100 )] };
        var actual = PageMarkdown.Format( page, Kinds, Context ).Text;
        var expected = "- first\n- `begin\n  • " + fence + "\n  • literal\n  end`\n";
        Assert.Equal( expected, actual );
        var parsed = CommonMarkChecks.Parse( actual );
        Assert.Equal( "begin • " + fence + " • literal end", Assert.Single( parsed.Descendants( "code" ) ).Value );
    }

    [Fact]
    public void AsciiOnlyListIndentationKeepsItsOriginalHardBreakFormatting( )
    {
        var body = "- first\n\n    paragraph\n    tail\nend";
        var page = Scene.Create( "" ) with { Shapes = [Text( body, 100, 100 )] };
        var actual = PageMarkdown.Format( page, Kinds, Context ).Text;
        Assert.Equal( "- first  \n\n    paragraph\n    tail\nend\n", actual );
    }

    [Fact]
    public void ACodeSpansClosingLineKeepsTheFollowingAuthoredHardBreak( )
    {
        var body = "prefix `first\nlast` suffix\nnext";
        var page = Scene.Create( "" ) with { Shapes = [Text( body, 100, 100 )] };
        var actual = PageMarkdown.Format( page, Kinds, Context ).Text;
        Assert.Equal( "prefix `first\nlast` suffix  \nnext\n", actual );
        var parsed = CommonMarkChecks.Parse( actual );
        Assert.Equal( "first last", Assert.Single( parsed.Descendants( "code" ) ).Value );
        Assert.Single( parsed.Descendants( "br" ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ReturningToAnAncestorIndentKeepsNestedSiblingsAsItems( bool note )
    {
        var body = "• parent\n\n    • child\n\n        • grandchild\n\n    • sibling";
        var shape = Text( body, 100, 100 );
        if ( note )
        {
            shape = shape with { WrapWidth = 220, TextStyle = shape.TextStyle with { Background = StickyNotes.DefaultColor } };
        }

        var page = Scene.Create( "" ) with { Shapes = [shape] };
        var actual = PageMarkdown.Format( page, Kinds, Context ).Text;
        Assert.Equal( "- parent\n\n    - child\n\n        - grandchild\n\n    - sibling\n", actual );
        var parsed = CommonMarkChecks.Parse( actual );
        var root = Assert.Single( parsed.Elements( "ul" ) );
        var parent = Assert.Single( root.Elements( "li" ) );
        var childList = Assert.Single( parent.Elements( "ul" ) );
        var children = childList
            .Elements( "li" )
            .ToArray( );

        Assert.Equal( 2, children.Length );
        Assert.Equal( "sibling", children[1].Value.Trim( ) );
        var nested = Assert.Single( children[0].Elements( "ul" ) );
        Assert.Equal( "grandchild", Assert.Single( nested.Elements( "li" ) ).Value.Trim( ) );
    }
}
