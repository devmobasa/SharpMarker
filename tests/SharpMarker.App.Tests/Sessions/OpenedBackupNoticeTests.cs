using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;
using Daemon = SharpMarker.App.Tests.DaemonControlTests.Daemon;

namespace SharpMarker.App.Tests;

/// <summary>
/// A session that opens from its backup lacks the changes made after that save, so a card says which save was opened, why, and where an
/// unreadable newer file is kept.
/// </summary>
[Collection( "Native overlay" )]
public sealed class OpenedBackupNoticeTests
{
    private static readonly DateTimeOffset FirstSave = new( 2026, 11, 14, 15, 30, 0, TimeSpan.Zero );

    [Theory]
    [InlineData( true, "The newer file could not be read" )]
    [InlineData( false, "The newer file was missing" )]
    public void StartingFromTheBackupSaysWhichSaveWasOpenedEvenAfterTheNextSave( bool damaged, string reason )
    {
        using var app = new Daemon( save: true, prepare: ( paths, _ ) => LoseNewerSave( paths.DefaultSession, damaged ) );
        LastingFailureTests.Show( app );

        AssertOpened( app, reason, damaged );

        // The hide writes the missing file again, and the card stays, because that save does not bring the lost changes back.
        var persistence = ( SessionPersistence ) app.Field( "_persistence" )!;
        app.Hide( );
        app.DrainUntil( ( ) => !persistence.Saving );
        Assert.True( File.Exists( persistence.ActivePath ) );
        LastingFailureTests.Show( app );

        AssertOpened( app, reason, damaged );
    }

    [Fact]
    public void OpeningASessionFromItsBackupShowsTheCardAndOpeningASoundOneRemovesIt( )
    {
        using var folder = new TemporaryFolder( );
        var damaged = Path.Combine( folder.Path, "Lecture.wayscriber" );
        var sound = Path.Combine( folder.Path, "Sound.wayscriber" );
        LoseNewerSave( damaged, damaged: true );
        using ( var store = new SessionStore( sound ) )
        {
            store.Save( Session.Create( ), 0 ).Value!.Dispose( );
        }

        using var app = new Daemon( save: true );
        LastingFailureTests.Show( app );

        Open( app, damaged );
        AssertOpened( app, "The newer file could not be read", damaged: true );

        Open( app, sound );
        Assert.DoesNotContain( "Opened the backup", LastingFailureTests.Text( app ), StringComparison.Ordinal );
    }

    [Fact]
    public void ASessionReadFromItsOwnFileShowsNoCard( )
    {
        using var app = new Daemon( save: true, prepare: ( paths, _ ) => SaveTwice( paths.DefaultSession ) );

        LastingFailureTests.Show( app );

        Assert.DoesNotContain( "Opened the backup", LastingFailureTests.Text( app ), StringComparison.Ordinal );
    }

    private static void AssertOpened( Daemon app, string reason, bool damaged )
    {
        var text = LastingFailureTests.Text( app );
        var saved = FirstSave.ToLocalTime( ).ToString( "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture );
        Assert.Contains( "Opened the backup saved " + saved, text, StringComparison.Ordinal );
        Assert.Contains( reason, text, StringComparison.Ordinal );
        Assert.Equal( damaged, text.Contains( ".wayscriber.damaged-", StringComparison.Ordinal ) );
    }

    private static void Open( Daemon app, string path )
    {
        var persistence = ( SessionPersistence ) app.Field( "_persistence" )!;
        var operation = app.Controller.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations, true );
        app.Dispatch( new SessionFileRequest( operation.Id, SessionFileAction.Open, path, app.Controller.PersistenceSnapshot ) );
        app.DrainUntil( ( ) => persistence.ActivePath == path );
    }

    private static void LoseNewerSave( string path, bool damaged )
    {
        SaveTwice( path );
        if ( damaged )
        {
            File.WriteAllText( path, "damaged" );
        }
        else
        {
            File.Delete( path );
        }
    }

    /// <summary>Leaves the save of <see cref="FirstSave"/> as the backup of one made an hour later.</summary>
    private static void SaveTwice( string path )
    {
        var time = new ManualTimeProvider( utcNow: FirstSave );
        using var store = new SessionStore( path, time: time );
        using var first = store.Save( Session.Create( ), 0 ).Value!;
        time.Advance( TimeSpan.FromHours( 1 ) );
        using var second = store.Save( first.Session, first.Revision ).Value;
        Assert.NotNull( second );
    }

    private sealed class TemporaryFolder : IDisposable
    {
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory( "sm-opened-backup-" );

        internal string Path => _directory.FullName;

        public void Dispose( ) => _directory.Delete( true );
    }
}
