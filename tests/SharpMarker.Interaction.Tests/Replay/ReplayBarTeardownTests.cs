using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The replay and its bar come and go together, whatever takes the bar away.</summary>
public sealed class ReplayBarTeardownTests
{
    [Fact]
    public void AnOpenedSessionThatIsRefusedLeavesNoReplayWithoutItsBar( )
    {
        var s = Scenario.StartCanvas( );
        s.App.ConfigureSessions( new( "Demonstration", FileOperationsAvailable: true ) );
        s.Press( 100, 100 )
            .Move( 200, 150 )
            .Release( )
            .Command( CommandNames.OpenSessionPanel );

        Click( s, "Open…" );
        var request = Assert.Single( s.Effects.OfType<SessionFileRequest>( ) );
        s.Command( CommandNames.ReplayDrawing );
        Assert.Contains( "replay-bar", s.Surfaces );
        Assert.NotNull( s.App.State.Replay );

        var opened = Session.Create( "Opened" );
        var invalid = opened with { PageOffsets = opened.PageOffsets.SetItem( SceneId.New( ), new( 10, 0 ) ) };
        s.Complete( request, new SessionFileResolved( invalid, true, true, "Opened" ) );

        Assert.Equal( "The opened session was invalid", s.App.State.Notices.Text );
        Assert.DoesNotContain( "replay-bar", s.Surfaces );
        Assert.Null( s.App.State.Replay );
    }

    private static void Click( Scenario s, string label )
    {
        var node = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual visual && visual.Label == label );

        s
            .Press( node.Bounds.Center.X, node.Bounds.Center.Y )
            .Release( );
    }
}
