using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class LastNoticeTests
{
    [Fact]
    public void ReplacingInfoRemembersPreviousTextWithoutAllocating( )
    {
        var s = Scenario.Start( );
        var notices = s.App.State.Notices;
        notices.Tell( "Warmup" );
        notices.Tell( "Previous message" );

        var before = GC.GetAllocatedBytesForCurrentThread( );
        notices.Tell( "Current message" );
        var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;

        Assert.Equal( 0L, allocated );
        Assert.Equal( "Current message", notices.Text );

        s.Command( CommandNames.ShowLastNotice );

        Assert.Equal( "Previous message", notices.Text );
    }

    [Fact]
    public void ThePaletteReopensTheNewestClosedInfoWithAFreshLifetime( )
    {
        var s = Scenario.Start( new( ) { Overlay = new( ) { NoticeMs = 2000, PaletteNoticeMs = 500 } } );
        s.App.Tell( "First message" );
        s.Advance( 2000 );
        s.App.Tell( "Second message" );
        s.Advance( 2000 );

        s.Command( CommandNames.OpenCommandPalette ).Text( "Show last notice" ).Key( TestKeys.Enter );

        Assert.Equal( "Second message", s.App.State.Notices.Text );
        s.Advance( 1999 );
        Assert.Equal( "Second message", s.App.State.Notices.Text );
        s.Advance( 1 );
        Assert.Null( s.App.State.Notices.Text );
    }

    [Fact]
    public void ReopeningAClosedNoticeDoesNotBringBackADeletedPagesUndoButton( )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.NewScene ).Command( CommandNames.DeleteScene );
        s.Advance( 30000 );
        Assert.DoesNotContain( "page-deleted", s.Surfaces );

        s.Command( CommandNames.RestoreDeletedScene );
        s.Command( CommandNames.ShowLastNotice );

        Assert.DoesNotContain( "page-deleted", s.Surfaces );
        Assert.Equal( 2, s.Session.Document.Scenes.Length );
        Assert.Empty( s.App.Commands.Bindings( new( CommandIds.PresentShowLastNotice ) ) );
    }

    [Fact]
    public void AClosedResultWithAStillValidActionReopensInItsOriginalPlace( )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.NewScene ).Command( CommandNames.DeleteScene );
        s.Advance( 30000 );
        Assert.DoesNotContain( "page-deleted", s.Surfaces );

        s.Command( CommandNames.ShowLastNotice );

        Assert.Contains( "page-deleted", s.Surfaces );
        Assert.Single( s.Session.Document.Scenes );
    }
}
