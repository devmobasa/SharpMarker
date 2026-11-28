using System.Xml.Linq;
using Markdig;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

public sealed partial class PageMarkdownTests
{
    private const string CompactNestedText = "• parent\n  ☐ todo\n  ☑ done\n• tail\n\n9. nine\n10. ten";

    private const string SpacedNestedText = "• parent\n\n    ☐ todo\n    ☑ done\n• tail\n\n9. nine\n10. ten";

    private const string CompactNestedMarkdown = "- parent\n  - [ ] todo\n  - [x] done\n- tail\n\n9. nine\n10. ten\n";

    private const string SpacedNestedMarkdown = "- parent\n\n    - [ ] todo\n    - [x] done\n- tail\n\n9. nine\n10. ten\n";

    [Theory]
    [InlineData( false, false )]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( true, true )]
    public void ListOnlyTextAndNotesExportRealNestedListsAndTasksWithoutANoteWrapper( bool note, bool spacedNesting )
    {
        var body = spacedNesting ? SpacedNestedText : CompactNestedText;
        var shape = Text( body, 100, 100 );
        if ( note )
        {
            shape = shape with { WrapWidth = 220, TextStyle = shape.TextStyle with { Background = StickyNotes.DefaultColor } };
        }

        var page = Scene.Create( "" ) with { Shapes = [shape] };
        var actual = PageMarkdown.Format( page, Kinds, Context ).Text;
        var expected = spacedNesting ? SpacedNestedMarkdown : CompactNestedMarkdown;
        Assert.Equal( expected, actual );
        var pipeline = new MarkdownPipelineBuilder( ).UseTaskLists( ).Build( );
        var parsed = XElement.Parse( "<body>" + Markdown.ToHtml( actual, pipeline ) + "</body>" );
        var list = Assert.Single( parsed.Elements( "ul" ) );
        Assert.Equal( 2, list.Elements( "li" ).Count( ) );
        Assert.Equal( 2, list.Descendants( "input" ).Count( ) );
        Assert.Single( list.Descendants( "input" ), input => input.Attribute( "checked" ) is not null );
        Assert.Equal( "9", ( string? ) Assert.Single( parsed.Elements( "ol" ) ).Attribute( "start" ) );
        Assert.Equal( 2, Assert.Single( parsed.Elements( "ol" ) ).Elements( "li" ).Count( ) );
    }

    [Fact]
    public void MixedNoteKeepsItsWrapperAndNestsItsListBeneathTheProse( )
    {
        var shape = Text( "Plan\n• first\n  ☐ subtask\n• second\nAfter", 100, 100 );
        shape = shape with { WrapWidth = 220, TextStyle = shape.TextStyle with { Background = StickyNotes.DefaultColor } };
        var page = Scene.Create( "" ) with { Shapes = [shape] };
        var actual = PageMarkdown.Format( page, Kinds, Context ).Text;
        Assert.Equal( "- Plan\n\n  - first\n    - [ ] subtask\n  - second\n\n  After\n", actual );
        var parsed = SharpMarker.TestSupport.CommonMarkChecks.Parse( actual );
        var outer = Assert.Single( Assert.Single( parsed.Elements( "ul" ) ).Elements( "li" ) );
        Assert.Equal( ["Plan", "After"], outer.Elements( "p" ).Select( p => p.Value.TrimEnd( '\n' ) ) );
        Assert.Equal( 2, Assert.Single( outer.Elements( "ul" ) ).Elements( "li" ).Count( ) );
    }

    [Theory]
    [InlineData( "9. nine\n10. ten", "- 9. nine  \n  10. ten\n" )]
    [InlineData( "Plan\n9. nine\n10. ten\nAfter", "- Plan  \n  9. nine  \n  10. ten  \n  After\n" )]
    [InlineData( "999999999. item", "- 999999999. item\n" )]
    [InlineData( "1000000000. item", "- 1000000000. item\n" )]
    [InlineData( "10000000000. item", "- 10000000000. item\n" )]
    public void NumberedNotesWithoutUnicodeMarkersKeepTheirOriginalWrapperAndHardBreaks( string text, string expected )
    {
        var shape = Text( text, 100, 100 );
        shape = shape with { WrapWidth = 220, TextStyle = shape.TextStyle with { Background = StickyNotes.DefaultColor } };
        var page = Scene.Create( "" ) with { Shapes = [shape] };
        var actual = PageMarkdown.Format( page, Kinds, Context ).Text;
        Assert.Equal( expected, actual );
        var parsed = SharpMarker.TestSupport.CommonMarkChecks.Parse( actual );
        Assert.Single( Assert.Single( parsed.Elements( "ul" ) ).Elements( "li" ) );
        Assert.Empty( parsed.Elements( "ol" ) );
    }

    [Theory]
    [InlineData( false, "- item\n\n1000000000. literal  \n1000000001. literal\n" )]
    [InlineData( true, "- - item\n\n  1000000000. literal  \n  1000000001. literal\n" )]
    public void TenDigitPrefixesBesideUnicodeItemsRemainProse( bool note, string expected )
    {
        var shape = Text( "• item\n1000000000. literal\n1000000001. literal", 100, 100 );
        if ( note )
        {
            shape = shape with { WrapWidth = 220, TextStyle = shape.TextStyle with { Background = StickyNotes.DefaultColor } };
        }

        var page = Scene.Create( "" ) with { Shapes = [shape] };
        var actual = PageMarkdown.Format( page, Kinds, Context ).Text;
        Assert.Equal( expected, actual );
        var parsed = SharpMarker.TestSupport.CommonMarkChecks.Parse( actual );
        Assert.Empty( parsed.Descendants( "ol" ) );
        var paragraph = Assert.Single( parsed.Descendants( "p" ), item => item.Value.Trim( ).StartsWith( "1000000000.", StringComparison.Ordinal ) );
        Assert.Single( paragraph.Elements( "br" ) );
    }

    [Fact]
    public void UnicodeMarkersInsideCodeStayLiteralBesideConvertedLists( )
    {
        var text = "• item\n\n~~~\n☐ literal  \n☑ literal\n~~~";
        var page = Scene.Create( "" ) with { Shapes = [Text( text, 100, 100 )] };
        var actual = PageMarkdown.Format( page, Kinds, Context ).Text;
        Assert.Equal( "- item\n\n~~~\n☐ literal  \n☑ literal\n~~~\n", actual );
        var parsed = SharpMarker.TestSupport.CommonMarkChecks.Parse( actual );
        Assert.Single( parsed.Elements( "ul" ) );
        Assert.Equal( "☐ literal  \n☑ literal\n", Assert.Single( parsed.Descendants( "code" ) ).Value );
    }
}
