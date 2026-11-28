using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

public sealed partial class PageMarkdownTests
{
    private static readonly Style Ink = new( new( 30, 30, 30 ), 2, null, 1, LineCap.Round, LineJoin.Round );

    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private static readonly ShapeContext Context = new( new TestTextLayout( ), _ => null );

    [Fact]
    public void SamplePageKeepsAuthoredTextAndGroupsExplicitCalloutPairsAtTheFirstText( )
    {
        var page = Sample( );
        var actual = PageMarkdown.Format( page, Kinds, Context );
        Assert.Equal( 6, actual.ItemCount );
        var parsed = CommonMarkChecks.Parse( actual.Text );
        Assert.Equal( "Planning / 计划", Assert.Single( parsed.Elements( "h2" ) ).Value );
        Assert.Equal( ["2.", "12."], parsed.Elements( "ul" ).First( ).Descendants( "strong" ).Select( number => number.Value ) );
        Assert.Contains( parsed.Descendants( "a" ), link => ( string? ) link.Attribute( "href" ) == "https://example.com" );
        Golden( actual.Text );
    }

    [Fact]
    public void SampleSelectionOmitsHeadingAndUnselectedTextButUsesThePagesExplicitConnections( )
    {
        var page = Sample( );
        var selected = page.Shapes
            .OfType<TextShape>( )
            .Where( text => text.Text.StartsWith( "第二", StringComparison.Ordinal ) || text.Text.StartsWith( "待办", StringComparison.Ordinal ) )
            .Select( text => text.Id )
            .ToImmutableArray( );

        var actual = PageMarkdown.Format( page, Kinds, Context, selected );
        Assert.Equal( 2, actual.ItemCount );
        var parsed = CommonMarkChecks.Parse( actual.Text );
        Assert.Empty( parsed.Elements( "h2" ) );
        Assert.Equal( "12", ( string? ) Assert.Single( parsed.Elements( "ol" ) ).Attribute( "start" ) );
        Golden( actual.Text );
    }

    [Fact]
    public void ConsecutiveCalloutsKeepAnOrderedListWithMultilineTextAndNotes( )
    {
        var first = Text( "First line\nSecond line\n\n", 200, 300 );
        var second = Text( "第二步\n\n继续\n\n", 100, 100 ) with
        {
            WrapWidth = 220,
            TextStyle = new( "Sans", 20, Background: StickyNotes.DefaultColor )
        };
        var twelve = Callout( 12 );
        var thirteen = Callout( 13 );
        var page = Scene.Create( "" ) with { Shapes = [second, thirteen, Join( thirteen, second ), first, twelve, Join( twelve, first )] };
        var actual = PageMarkdown.Format( page, Kinds, Context );
        Assert.Equal( 2, actual.ItemCount );
        var list = Assert.Single( CommonMarkChecks.Parse( actual.Text ).Elements( "ol" ) );
        Assert.Equal( "12", ( string? ) list.Attribute( "start" ) );
        Assert.Equal( 2, list.Elements( "li" ).Count( ) );
        Golden( actual.Text );
    }

    [Theory]
    [InlineData( false, "first\nlast\n\n", "first  \nlast\n" )]
    [InlineData( true, "first\nlast\n\n", "- first  \n  last\n" )]
    [InlineData( false, "# Heading\nlast\n", "# Heading  \nlast\n" )]
    [InlineData( true, "first\n\nlast\n", "- first  \n  \n  last\n" )]
    [InlineData( false, "last\n \t\n\n", "last\n" )]
    [InlineData( true, "last\n \t\n\n", "- last\n" )]
    public void HardBreaksUseSpacesOnlyBetweenContentLinesAndDropTrailingBlankLines( bool note, string text, string expected )
    {
        var shape = Text( text, 200, 200 );
        if ( note )
        {
            shape = shape with { WrapWidth = 220, TextStyle = new( "Sans", 20, Background: StickyNotes.DefaultColor ) };
        }

        var page = Scene.Create( "" ) with { Shapes = [shape] };
        var actual = PageMarkdown.Format( page, Kinds, Context ).Text;
        Assert.Equal( expected, actual );
        if ( text == "first\nlast\n\n" )
        {
            Assert.Single( CommonMarkChecks.Parse( actual ).Descendants( "br" ) );
        }
    }

    [Fact]
    public void PageBodyCanBeReusedWithoutTheCopyHeading( )
    {
        var page = Sample( );
        var body = PageMarkdown.Format( page, Kinds, Context, includeHeading: false );
        var copy = PageMarkdown.Format( page, Kinds, Context );
        Assert.Equal( "## Planning / 计划\n\n" + body.Text, copy.Text );
        Assert.Equal( copy.ItemCount, body.ItemCount );
    }

    [Theory]
    [InlineData( "" )]
    [InlineData( "   " )]
    public void UnnamedPagesHaveNoHeading( string name )
    {
        var page = Scene.Create( name ) with { Shapes = [Text( "正文", 200, 200 )] };
        Assert.Equal( "正文\n", PageMarkdown.Format( page, Kinds, Context ).Text );
    }

    [Theory]
    [InlineData( 0 )]
    [InlineData( 1 )]
    [InlineData( 2 )]
    [InlineData( 3 )]
    public void NearbyOrPartlyAttachedCalloutsNeverNumberText( int attachment )
    {
        var text = Text( "literal *text*", 200, 200 );
        var callout = Callout( 7 );
        var arrow = Join( callout, text ) with
        {
            StartAttachment = attachment is 1 or 3 ? callout.Id : null,
            EndAttachment = attachment is 2 or 3 ? text.Id : null
        };
        if ( attachment == 3 )
        {
            // Both ends exist, but the other endpoint is absent from the page: no inferred pairing.
            arrow = arrow with { StartAttachment = ShapeId.New( ) };
        }

        var page = Scene.Create( "" ) with { Shapes = [text, callout, arrow] };
        var actual = PageMarkdown.Format( page, Kinds, Context );
        Assert.Equal( "literal *text*\n", actual.Text );
        Assert.Equal( 1, actual.ItemCount );
    }

    [Fact]
    public void RepeatedConnectionsProduceOneItemUsingTheLowestAttachedNumber( )
    {
        var text = Text( "pair", 200, 200 );
        var high = Callout( 12 );
        var low = Callout( 3 );
        var page = Scene.Create( "" ) with { Shapes = [text, high, low, Join( high, text ), Join( low, text ), Join( low, text )] };
        var actual = PageMarkdown.Format( page, Kinds, Context );
        Assert.Equal( "3. pair\n", actual.Text );
        Assert.Equal( 1, actual.ItemCount );
    }

    [Fact]
    public void EmptyTextAndNonTextSelectionsDoNotExportTheHeadingOrFallBackToThePage( )
    {
        var callout = Callout( 3 );
        var empty = Text( " \n\t", 200, 200 );
        var page = Scene.Create( "Named" ) with { Shapes = [empty, callout] };
        Assert.Equal( new MarkdownPage( "", 0 ), PageMarkdown.Format( page, Kinds, Context ) );

        page = page with { Shapes = page.Shapes.Add( Text( "not selected", 300, 300 ) ) };
        Assert.Equal( new MarkdownPage( "", 0 ), PageMarkdown.Format( page, Kinds, Context, [callout.Id] ) );
    }

    private static Scene Sample( )
    {
        var intro = Text( "# Raw **Markdown** — café 👩🏽‍💻\n中文说明", 100, 100 );
        var second = Text( "第二步\n继续操作", 200, 200 );
        var between = Text( "Between the numbered texts", 100, 300 );
        var first = Text( "First step\nKeep [links](https://example.com)", 200, 400 ) with
        {
            WrapWidth = 220,
            TextStyle = new( "Sans", 20, Background: StickyNotes.DefaultColor )
        };
        var note = first with { Id = ShapeId.New( ), Text = "待办 *原样*\n第二行\n\n第四行", Placement = new( new( 100, 500 ), 0 ) };
        var ending = Text( "End\n", 100, 700 );
        var one = Callout( 2 );
        var two = Callout( 12 );
        var forward = Join( one, first );
        var reverse = Join( two, second ) with { StartAttachment = second.Id, EndAttachment = two.Id };
        var unpaired = Callout( 99 );
        var numberedArrow = Join( one, first ) with { StartAttachment = null, EndAttachment = null, Label = 88 };
        var stamp = new StampShape { Id = ShapeId.New( ), Placement = default, Style = Ink };

        return Scene.Create( "Planning / 计划" ) with
        {
            Shapes = [ending, note, unpaired, stamp, first, between, second, intro, two, reverse, one, forward, numberedArrow],
            NextCallout = 100,
            NextArrowLabel = 89
        };
    }

    private static TextShape Text( string text, float x, float y ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( x, y ), 0 ),
        Style = Ink,
        Text = text,
        TextStyle = new( "Sans", 20 )
    };

    private static CalloutShape Callout( int number ) => new( ) { Id = ShapeId.New( ), Placement = default, Style = Ink, Number = number };

    private static ArrowShape Join( Shape first, Shape second ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = default,
        Style = Ink,
        Start = new( 0, 0 ),
        End = new( 100, 100 ),
        StartAttachment = first.Id,
        EndAttachment = second.Id
    };

    private static void Golden( string actual, [CallerMemberName] string member = "", [CallerFilePath] string source = "" )
    {
        var path = Path.Combine( Path.GetDirectoryName( source )!, $"{nameof( PageMarkdownTests )}.{member}.verified.txt" );
        var expected = File.Exists( path ) ? File.ReadAllText( path ).Replace( "\r\n", "\n", StringComparison.Ordinal ) : "";
        if ( expected != actual )
        {
            File.WriteAllText( path.Replace( ".verified.txt", ".received.txt", StringComparison.Ordinal ), actual );
        }

        Assert.Equal( expected, actual );
    }
}
