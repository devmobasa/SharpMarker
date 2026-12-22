using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

public sealed partial class PageMarkdownTests
{
    private const string Hidden = "[redacted]";

    [Theory]
    [InlineData( RedactionMode.Secure )]
    [InlineData( RedactionMode.BlackOut )]
    public void ATextUnderARedactionThatHidesItIsReplaced( RedactionMode mode )
    {
        var secret = Text( "The password", 100, 100 );
        var plain = Text( "In plain sight", 100, 400 );
        var page = Scene.Create( "" ) with { Shapes = [secret, plain, Redaction( mode )] };

        var whole = PageMarkdown.Format( page, Kinds, Context, hiddenText: Hidden );
        var selected = PageMarkdown.Format( page, Kinds, Context, [secret.Id], hiddenText: Hidden );
        var without = PageMarkdown.Format( page, Kinds, Context );

        Assert.Equal( new MarkdownPage( "[redacted]\n\nIn plain sight\n", 2 ), whole );
        Assert.Equal( new MarkdownPage( "[redacted]\n", 1 ), selected );
        Assert.Equal( new MarkdownPage( "In plain sight\n", 1 ), without );
    }

    [Theory]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    public void ATextUnderAVisualOnlyRedactionStays( RedactionMode mode )
    {
        var page = Scene.Create( "" ) with { Shapes = [Text( "Softened", 100, 100 ), Redaction( mode )] };

        var actual = PageMarkdown.Format( page, Kinds, Context, hiddenText: Hidden );

        Assert.Equal( "Softened\n", actual.Text );
    }

    [Fact]
    public void ATextOverARedactionStays( )
    {
        var page = Scene.Create( "" ) with { Shapes = [Redaction( RedactionMode.Secure ), Text( "A caption", 100, 100 )] };

        var actual = PageMarkdown.Format( page, Kinds, Context, hiddenText: Hidden );

        Assert.Equal( "A caption\n", actual.Text );
    }

    [Fact]
    public void ACalloutUnderARedactionNumbersNothing( )
    {
        var step = Text( "Open the menu", 100, 400 );
        var callout = Callout( 7 ) with { Placement = new( new( 120, 120 ), 0 ) };
        var page = Scene.Create( "" ) with { Shapes = [step, callout, Join( callout, step ), Redaction( RedactionMode.Secure )] };

        var actual = PageMarkdown.Format( page, Kinds, Context, hiddenText: Hidden );

        Assert.Equal( "Open the menu\n", actual.Text );
    }

    /// <summary>A redaction over the upper left of the page, clear of what stands at 400 and below.</summary>
    private static RedactionShape Redaction( RedactionMode mode ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( 80, 80 ), 0 ),
        Style = Ink,
        Area = new( RedactionAreaKind.Rectangle, new( 200, 100 ) ),
        Mode = mode
    };
}
