using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>A match off the screen slides into view, so it is clear where it was; reduced motion and closing Find end the slide at once.</summary>
public sealed partial class FindTextTests
{
    [Fact]
    public void AnOffscreenMatchSlidesIntoViewAndTheBoardKeepsWhereItEnds( )
    {
        var s = OffscreenMatch( ReducedMotion.Off );
        Assert.Equal( default, s.App.State.Viewport.Offset );
        Assert.True( s.App.IsTransitioning );

        s.Advance( 100 );
        var part = s.App.State.Viewport.Offset;
        s.Advance( 300 );
        var end = s.App.State.Viewport.Offset;

        Assert.True( end.X > 0, "The match is to the right, so the view moves right over the board." );
        Assert.InRange( part.X, 1, end.X - 1 );
        Assert.False( s.App.IsTransitioning );
        Assert.Equal( end, s.Session.PageOffsets[s.Scene.Id] );
        Assert.Equal( end, OffscreenMatch( ReducedMotion.On ).App.State.Viewport.Offset );
    }

    [Fact]
    public void ClosingFindDuringTheSlideEndsItWhereItWasGoing( )
    {
        var end = OffscreenMatch( ReducedMotion.On ).App.State.Viewport.Offset;
        var s = OffscreenMatch( ReducedMotion.Off )
            .Advance( 50 )
            .Key( TestKeys.Escape );

        Assert.Equal( end, s.App.State.Viewport.Offset );
        Assert.Equal( end, s.Session.PageOffsets[s.Scene.Id] );
        Assert.False( s.App.IsTransitioning );
    }

    [Fact]
    public void APanelThatClosesFindDuringTheSlideEndsItWhereItWasGoing( )
    {
        var end = OffscreenMatch( ReducedMotion.On ).App.State.Viewport.Offset;
        var s = OffscreenMatch( ReducedMotion.Off )
            .Advance( 50 )
            .Command( CommandNames.ToggleHelp );

        Assert.DoesNotContain( "find-text", s.Surfaces );
        Assert.Equal( end, s.App.State.Viewport.Offset );
        Assert.Equal( end, s.Session.PageOffsets[s.Scene.Id] );
    }

    [Fact]
    public void ANewPageDuringTheSlideFinishesItOnItsOwnPageAndStaysPut( )
    {
        var end = OffscreenMatch( ReducedMotion.On ).App.State.Viewport.Offset;
        var s = OffscreenMatch( ReducedMotion.Off ).Advance( 100 );
        var page = s.Scene.Id;

        s.Command( CommandNames.NewScene ).Advance( 400 ).Advance( 400 );

        Assert.NotEqual( page, s.Scene.Id );
        Assert.Equal( default, s.App.State.Viewport.Offset );
        Assert.Equal( end, s.Session.PageOffsets[page] );
    }

    /// <summary>A highlight marks where a match rests, so it waits while the page with the match slides in, and shows once it is there.</summary>
    [Fact]
    public void HighlightsWaitForThePageThatSlidesIn( )
    {
        var session = Session.Create( );
        var first = session.Document.Active;
        session = DocumentEdits
            .Create( session ).Value;

        var second = session.Document.Active;
        session = WithText( session, first.Id, Text( "needle first", 200, 200 ) );
        session = WithText( session, second.Id, Text( "needle second", 200, 200 ) );
        session = session with { Document = session.Document.Activate( first.Id ) };
        var s = Scenario
            .Start( session: session )
            .Key( TestKeys.CtrlF )
            .Text( "needle" );

        Click( s, "find-text:scope" );
        s.Key( TestKeys.Enter );
        Assert.Equal( second.Id, s.Scene.Id );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is FindHighlightVisual );

        s.Advance( 400 );
        Assert.Contains( s.App.Build( ), node => node.Payload is FindHighlightVisual );
    }

    /// <summary>A whiteboard page with a note in view and one far to the right, found by typing its word.</summary>
    private static Scenario OffscreenMatch( ReducedMotion motion )
    {
        var shapes = ImmutableArray.Create<Shape>( Text( "visible", 200, 200 ), Text( "outside", 1800, 300 ) );
        var session = Session.Create( start: BoardId.Whiteboard );
        var page = session.Document.Active.Id;
        var scenes = session.Document.Scenes.Select( scene => scene.Id == page ? scene with { Shapes = shapes } : scene );
        session = session with { Document = session.Document with { Scenes = [.. scenes] } };
        var config = new AppConfig { Ui = new( ) { ReducedMotion = motion } };

        return Scenario
            .Start( config, session: session )
            .Key( TestKeys.CtrlF )
            .Text( "outside" );
    }
}
