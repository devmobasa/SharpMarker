using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;
using Daemon = SharpMarker.App.Tests.DaemonControlTests.Daemon;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class PracticePersistenceTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AutosaveUsesTheRealDrawingWithOrWithoutPractice( bool firstRun )
    {
        var interval = TimeSpan.FromSeconds( 1 );
        var time = new ManualTimeProvider( );
        using var daemon = new Daemon( save: true, autosaveSeconds: ( int ) interval.TotalSeconds, time: time,
            prepare: firstRun ? PrepareFirstRun : null );

        daemon.DrainUntil<OnboardingFound>( _ => true );
        var controller = daemon.Controller;
        daemon.Run( controller.Execute( CommandNames.SetDrawingThickness, 20f ) );
        daemon.Sessions.Observe( );

        daemon.Run( controller.BeginOnboardingShowing( ) );

        Assert.Equal( firstRun, controller.DrawingBeforeTour is not null );
        if ( firstRun )
        {
            daemon.Run( controller.Execute( CommandNames.SetDrawingThickness, 30f ) );
        }

        time.Advance( interval );
        daemon.Sessions.AfterStep( );
        var owner = Assert.IsType<SessionPersistence>( daemon.Field( "_persistence" ) );
        daemon.DrainUntil( ( ) => File.Exists( owner.ActivePath ) && !owner.Saving );

        using var store = new SessionStore( owner.ActivePath );
        using var saved = store.Load( ).Value;

        Assert.NotNull( saved );
        Assert.Equal( BoardId.Overlay, saved.Session.Document.ActiveBoard.Id );
        Assert.Equal( 20, saved.Session.Tools.StyleFor( Tool.Pen ).Width );
    }

    private static void PrepareFirstRun( AppPaths paths, ConfigurationStore _ ) =>
        Assert.True( new OnboardingStore( paths.Onboarding ).Save( new( ) ).Success );
}
