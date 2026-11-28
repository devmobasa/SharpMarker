using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class MarkdownReadingOrderTests
{
    [Fact]
    public void MarkdownMatchesFindIncludingNotePaddingRotationAndStableTies( )
    {
        var session = Session.Create( );
        var right = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 400, 180 ), 0 ),
            Style = session.Tools.StyleFor( Tool.Text ),
            Text = "needle right",
            TextStyle = new( "Sans", 20 )
        };
        var left = right with
        {
            Id = ShapeId.New( ),
            Text = "needle left",
            Placement = new( new( 100, 190 ), 0 ),
            TextStyle = new( "Sans", 20, Background: StickyNotes.DefaultColor )
        };
        var tied = left with { Id = ShapeId.New( ), Text = "needle tied" };
        var rotated = right with { Id = ShapeId.New( ), Text = "needle rotated", Placement = new( new( 300, 300 ), 90 ) };
        var page = session.Document.Active with { Name = "", Shapes = [rotated, right, left, tied] };
        session = session with { Document = session.Document with { Scenes = [page] } };
        var s = Scenario.Start( session: session );
        var index = new PageTextIndex( );
        index.Refresh( s.App.State );
        Assert.Equal( new[] { left.Id, tied.Id, right.Id, rotated.Id }, index.Entries.Select( entry => entry.Shape ) );

        var expected = index.Entries.Select( entry => page.Shapes.OfType<TextShape>( ).Single( text => text.Id == entry.Shape ).Text );
        var actual = PageMarkdown.Format( page, s.App.State.Kinds, s.App.State.ShapeContext );
        Assert.Equal( string.Join( "\n\n", expected ) + "\n", actual.Text );
    }
}
