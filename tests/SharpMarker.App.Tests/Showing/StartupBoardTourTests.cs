using SharpMarker.Config;
using SharpMarker.Domain;
using Daemon = SharpMarker.App.Tests.DaemonControlTests.Daemon;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class StartupBoardTourTests
{
    [Theory]
    [InlineData( null, "whiteboard", false )]
    [InlineData( "blackboard", "blackboard", true )]
    [InlineData( "overlay", "overlay", false )]
    [InlineData( "missing", "whiteboard", true )]
    public void AnExplicitStartupBoardIsVisibleBeforeTheTour( string? requested, string expected, bool loadedBeforeOpening )
    {
        using var daemon = new Daemon( mode: "whiteboard", prepare: ( paths, _ ) =>
            Assert.True( new OnboardingStore( paths.Onboarding ).Save( new( ) ).Success ) );
        var controller = daemon.Controller;
        if ( loadedBeforeOpening )
        {
            daemon.DrainUntil<OnboardingFound>( _ => true );
        }

        if ( requested is not null )
        {
            daemon.Handle( new TrayRequested( new( CommandNames.SwitchBoard, new BoardId( requested ) ) ) );
        }

        ShowingInternals.Invoke( daemon.Showing, "ApplyMode" );
        daemon.Run( controller.BeginOnboardingShowing( ) );
        if ( !loadedBeforeOpening )
        {
            daemon.Run( controller.ConfigureOnboarding( new( ) ) );
        }

        Assert.Null( controller.DrawingBeforeTour );
        Assert.Equal( new BoardId( expected ), controller.State.Session.Document.ActiveBoard.Id );

        daemon.Run( controller.Suspend( ) );
        daemon.Run( controller.BeginOnboardingShowing( ) );

        Assert.NotNull( controller.DrawingBeforeTour );
        Assert.Same( controller.DrawingBeforeTour, controller.PersistenceSnapshot );
        Assert.Equal( new BoardId( expected ), controller.PersistenceSnapshot.Document.ActiveBoard.Id );
    }
}
