using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

/// <summary>What the daemon saves of its session, and when.</summary>
[Collection( "Native overlay" )]
public sealed class DaemonSessionSaveTests
{
    /// <summary>
    /// A session file operation under way replaces the session it works on, so it refuses an explicit save as it refuses an autosave and
    /// holds back the hide save: the operation's adoption would otherwise meet a save in flight. The save goes ahead once it ends.
    /// </summary>
    [Fact]
    public void ASessionFileOperationUnderWayRefusesAnExplicitSave( )
    {
        using var daemon = new DaemonControlTests.Daemon( save: true );
        var persistence = ( SessionPersistence ) daemon.Field( "_persistence" )!;
        var operation = new OperationId( 1 );
        daemon.Sessions.FileOperationStarted( operation );

        daemon.Dispatch( new SaveSession( daemon.Controller.PersistenceSnapshot ) );

        Assert.False( persistence.Saving );
        daemon.Sessions.FileOperationEnded( operation );
        daemon.Dispatch( new SaveSession( daemon.Controller.PersistenceSnapshot ) );
        Assert.True( persistence.Saving );
        daemon.DrainUntil( ( ) => !persistence.Saving );
    }

    /// <summary>
    /// The first hide of a new profile with nothing drawn writes no session file, and the tour, which has a file of its own, stays as it was.
    /// </summary>
    [Fact]
    public void HidingANewProfileWithNothingDrawnWritesNoSession( )
    {
        using var daemon = new DaemonControlTests.Daemon( save: true );
        var persistence = ( SessionPersistence ) daemon.Field( "_persistence" )!;
        var paths = ( AppPaths ) daemon.Field( "_paths" )!;
        var tour = Tour( paths );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );

        daemon.Hide( );

        Assert.False( persistence.Saving );
        Assert.False( persistence.Dirty );
        Assert.False( File.Exists( persistence.ActivePath ) );
        Assert.Equal( tour, Tour( paths ) );
    }

    private static TourProgress Tour( AppPaths paths ) => new OnboardingStore( paths.Onboarding ).Load( existingProfile: false ).Tour;

    /// <summary>Showing and hiding a saved session without a change leaves its file as it was; a change made while shown is saved at the hide.</summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AHideSavesASessionOnlyWhenItChanged( bool change )
    {
        using var daemon = new DaemonControlTests.Daemon( save: true, saved: Session.Create( ) );
        var persistence = ( SessionPersistence ) daemon.Field( "_persistence" )!;
        var before = File.ReadAllBytes( persistence.ActivePath );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        if ( change )
        {
            daemon.Controller.Execute( CommandNames.SetDrawingThickness, 20f );
        }

        daemon.Hide( );
        daemon.DrainUntil( ( ) => !persistence.Saving );

        Assert.Equal( change, !before.AsSpan( ).SequenceEqual( File.ReadAllBytes( persistence.ActivePath ) ) );
        Assert.Equal( change, File.Exists( persistence.ActivePath + ".bak" ) );
    }
}
