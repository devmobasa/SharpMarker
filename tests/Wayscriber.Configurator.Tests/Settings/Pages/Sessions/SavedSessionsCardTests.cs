using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Wayscriber.Config;
using Wayscriber.Config.Storage;
using Wayscriber.Domain;
using Wayscriber.Services.Persistence;
using Wayscriber.Services.Portals;
using Wayscriber.TestSupport;

namespace Wayscriber.Configurator.Tests;

/// <summary>
/// The Session page's Saved sessions card over a temporary recent list and session folder. Reveal is a stand-in that only records the
/// path, so nothing opens on the desktop.
/// </summary>
[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed partial class SavedSessionsCardTests
{
    private sealed class Host( EditorWindow window, AppPaths paths, SessionLibrary library, List<string> revealed )
    {
        internal EditorWindow Window => window;

        internal AppPaths Paths => paths;

        internal SessionLibrary Library => library;

        internal List<string> Revealed => revealed;

        internal string Status => AboutWindowTests.Find<TextBlock>( window, SavedSessionsNames.Status ).Text ?? "";

        /// <summary>The card lists the recent list in its own order, so a session's position comes from the same list.</summary>
        internal int Index( string path ) => library
            .Load( )
            .Items.ToList( )
            .FindIndex( item => item.Entry.Path == path );

        internal void Click( string path, string part ) => Press( Find<Button>( path, part ) );

        internal T Find<T>( string path, string part ) where T : Control => AboutWindowTests.Find<T>( window, SavedSessionsNames.Of( Index( path ), part ) );

        /// <summary>Activates an enabled button as the shared Settings tests do, without depending on where the page has scrolled.</summary>
        internal static void Press( Button button )
        {
            Assert.True( button.IsEffectivelyEnabled );
            AboutWindowTests.Click( button );
            Dispatcher.UIThread.RunJobs( );
        }

        internal bool Exists( string name ) => window
            .GetLogicalDescendants( )
            .OfType<Control>( )
            .Any( control => control.Name == name );
    }

    /// <summary>Runs <paramref name="test"/> with one saved session, Lecture, labelled Lecture 4, listed once the card has loaded.</summary>
    private static async Task Run( Func<Host, string, Task> test, AppConfig? saved = null, FileOperations? files = null,
        ConfiguratorText? text = null, Func<Task<FolderRevealOutcome>>? reveal = null )
    {
        var root = Directory.CreateTempSubdirectory( "sm-saved-sessions-" );
        try
        {
            // The card names files without the links above them, and the temporary folder of macOS is below one.
            var folder = NativeFiles.ResolvePath( root.FullName );
            var paths = new AppPaths( folder, folder, folder, folder );
            Directory.CreateDirectory( paths.SessionsDirectory );
            var path = Saved( paths, "Lecture", "Lecture 4" );
            if ( saved is not null )
            {
                Assert.True( new ConfigurationStore( paths ).Save( saved ).Success );
            }

            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            var library = new SessionLibrary( paths.Catalogue, files: files );
            var revealed = new List<string>( );
            var source = new SavedSessionsSource( library, ( path, _ ) =>
            {
                revealed.Add( path );

                return reveal?.Invoke( ) ?? Task.FromResult( FolderRevealOutcome.Opened );
            } );

            var window = new EditorWindow( document, text ?? ConfiguratorText.English, ConfiguratorLanguages.Shipped, section: SettingNames.Session,
                savedSessions: source );

            window.Show( );
            window.UpdateLayout( );
            try
            {
                var host = new Host( window, paths, library, revealed );
                await Until( ( ) => host.Exists( SavedSessionsNames.Of( 0, SavedSessionsNames.Details ) ) );
                await test( host, path );
            }
            finally
            {
                window.Close( );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static string Saved( AppPaths paths, string name, string label )
    {
        var path = System.IO.Path.Combine( paths.SessionsDirectory, name + ".wayscriber" );
        using var store = new SessionStore( path );
        using var saved = store.Save( Session.Create( name ), 0 )
            .Value!;

        var catalogue = new SessionCatalogue( paths.Catalogue );
        Assert.True( catalogue.Record( new( saved.Session.Info.Id, name, path, saved.Session.Info.CreatedUtc, null, saved.SavedAtUtc ) ).Success );
        Assert.True( catalogue.RenameDisplayName( path, label ).Success );

        return path;
    }

    /// <summary>Waits for a worker result; <paramref name="describe"/> says what the card showed instead when it never came.</summary>
    private static async Task Until( Func<bool> condition, Func<string>? describe = null )
    {
        for ( var attempt = 0; attempt < 500 && !condition( ); attempt++ )
        {
            Dispatcher.UIThread.RunJobs( );
            await Task.Delay( 10, TestContext.Current.CancellationToken );
        }

        Assert.True( condition( ), describe?.Invoke( ) );
    }

    [AvaloniaFact]
    public async Task TheSessionPageListsSavedSessionsBelowTheSessionFileSettings( )
    {
        await Run( async ( host, path ) =>
        {
            Host.Press( AboutWindowTests.Find<Button>( host.Window, SavedSessionsNames.Refresh ) );
            await Until( ( ) => host.Status.Length == 0 );

            var details = host.Find<StackPanel>( path, SavedSessionsNames.Details );
            var lines = details.Children.OfType<TextBlock>( ).Select( line => line.Text ).ToArray( );
            Assert.Equal( "Lecture 4", lines[0] );
            Assert.Equal( path, lines[1] );
            Assert.StartsWith( "Created ", lines[2], StringComparison.Ordinal );
            Assert.Contains( " · last opened Never · last saved ", lines[2], StringComparison.Ordinal );
            Assert.StartsWith( "primary · ", lines[3], StringComparison.Ordinal );
            Assert.Equal( "Lecture 4", host.Find<TextBox>( path, SavedSessionsNames.DisplayName ).Text );
            Assert.Equal( SessionLibrary.SiblingTarget( path, "copy" ), host.Find<TextBox>( path, SavedSessionsNames.DuplicateTarget ).Text );
            Assert.Equal( SessionLibrary.SiblingTarget( path, "moved" ), host.Find<TextBox>( path, SavedSessionsNames.MoveTarget ).Text );
            foreach ( var key in new[] { "autosaveIdleMs", "autosaveFailureBackoffMs", "persistHistory", "restoreToolState", "backupRetention",
                         "compress", "autoCompressThresholdKb", "maxFileSizeMb" } )
            {
                Assert.True( host.Exists( FieldNames.Of( SettingNames.Session, key ) ), key );
            }
        } );
    }

    /// <summary>
    /// The card runs one action at a time, and a rebuild while one runs, as Discard, Reset all or a language switch makes, keeps it so: the
    /// rebuilt page shows the same card, still busy, rather than an idle card that reads the list beside the running action.
    /// </summary>
    [AvaloniaFact]
    public async Task ARebuildWhileAnActionRunsKeepsTheBusyCard( )
    {
        var reveal = new TaskCompletionSource<FolderRevealOutcome>( TaskCreationOptions.RunContinuationsAsynchronously );
        await Run( async ( host, path ) =>
        {
            host.Click( path, SavedSessionsNames.Reveal );
            Assert.Equal( ConfiguratorText.English.SavedSessions.Working, host.Status );

            host.Window.Rebuild( );
            await Until( ( ) => host.Exists( SavedSessionsNames.Of( 0, SavedSessionsNames.Details ) ) );

            Assert.False( AboutWindowTests.Find<Button>( host.Window, SavedSessionsNames.Refresh ).IsEnabled );
            Assert.Equal( ConfiguratorText.English.SavedSessions.Working, host.Status );

            reveal.SetResult( FolderRevealOutcome.Opened );
            await Until( ( ) => host.Status == "Opened folder for Lecture 4." );
            Assert.True( AboutWindowTests.Find<Button>( host.Window, SavedSessionsNames.Refresh ).IsEnabled );
        }, reveal: ( ) => reveal.Task );
    }

    /// <summary>A rebuild in the same words keeps the card's list and what was typed in it, rather than reading the list again.</summary>
    [AvaloniaFact]
    public async Task ARebuildInTheSameWordsKeepsTheListAndWhatWasTyped( )
    {
        await Run( async ( host, path ) =>
        {
            var name = host.Find<TextBox>( path, SavedSessionsNames.DisplayName );
            SettingsWindowTests.Type( name, "Week 4" );

            host.Window.Rebuild( );
            await AboutWindowTests.Settle( );

            Assert.Same( name, host.Find<TextBox>( path, SavedSessionsNames.DisplayName ) );
            Assert.Equal( "Week 4", name.Text );
            Assert.Empty( host.Status );
        } );
    }

    /// <summary>A reveal that fails in a way the card did not expect says the folder could not be opened, and the card stays usable.</summary>
    [AvaloniaFact]
    public async Task ARevealThatFailsUnexpectedlySaysTheFolderCouldNotBeOpened( )
    {
        await Run( async ( host, path ) =>
        {
            host.Click( path, SavedSessionsNames.Reveal );
            await Until( ( ) => host.Status == "Could not open the folder for Lecture 4.", ( ) => host.Status );

            Assert.True( AboutWindowTests.Find<Button>( host.Window, SavedSessionsNames.Refresh ).IsEnabled );
        }, reveal: ( ) => Task.FromException<FolderRevealOutcome>( new InvalidOperationException( "no portal" ) ) );
    }

    [AvaloniaFact]
    public async Task RenameRevealAndForgetChangeOnlyTheRecentList( )
    {
        await Run( async ( host, path ) =>
        {
            var bytes = File.ReadAllBytes( path );

            SettingsWindowTests.Type( host.Find<TextBox>( path, SavedSessionsNames.DisplayName ), "Week 4" );
            host.Click( path, SavedSessionsNames.SaveName );
            await Until( ( ) => host.Status == "Renamed session to Week 4." );
            Assert.Equal( "Week 4", Assert.Single( host.Library.Load( ).Items ).Entry.DisplayName );

            host.Click( path, SavedSessionsNames.Reveal );
            await Until( ( ) => host.Status == "Opened folder for Week 4." );
            Assert.Equal( [path], host.Revealed );

            host.Click( path, SavedSessionsNames.Forget );
            await Until( ( ) => host.Status == "Removed Week 4 from the recent list; no files were changed." );
            Assert.Empty( host.Library.Load( ).Items );
            Assert.True( host.Exists( SavedSessionsNames.Empty ) );
            Assert.Equal( bytes, File.ReadAllBytes( path ) );
        } );
    }

    [AvaloniaFact]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task ActionsWriteFilesAsTheSavedSessionSettingsAsk( )
    {
        var compressed = new AppConfig { Session = new( ) { Compress = SessionCompression.On } };
        await Run( async ( host, path ) =>
        {
            var copy = SessionLibrary.SiblingTarget( path, "copy" );
            await Until( ( ) => host.Exists( SavedSessionsNames.Of( 0, SavedSessionsNames.Duplicate ) ) );
            host.Click( path, SavedSessionsNames.Duplicate );
            await Until( ( ) => host.Status == "Duplicated Lecture 4 to " + copy + ".", ( ) => host.Status );

            Assert.Equal( [0x1f, 0x8b], File.ReadAllBytes( copy )[..2] );
        }, compressed );
    }

    [AvaloniaFact]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task DuplicateMoveAndATwoStepClearChangeFilesAndRefuseASessionInUse( )
    {
        await Run( async ( host, path ) =>
        {
            var copy = SessionLibrary.SiblingTarget( path, "copy" );
            host.Click( path, SavedSessionsNames.Duplicate );
            await Until( ( ) => host.Status == "Duplicated Lecture 4 to " + copy + "." );
            Assert.True( File.Exists( copy ) );

            using ( SessionStore.TryAcquireOwnership( path ) )
            {
                host.Click( path, SavedSessionsNames.Move );
                await Until( ( ) => host.Status == ConfiguratorText.English.SavedSessions.Errors[SessionLibraryError.InUse], ( ) => host.Status );
                Assert.True( File.Exists( path ) );
            }

            var moved = SessionLibrary.SiblingTarget( path, "moved" );
            host.Click( path, SavedSessionsNames.Move );
            await Until( ( ) => host.Status == "Moved Lecture 4 to " + moved + "." );
            Assert.False( File.Exists( path ) );
            Assert.True( File.Exists( moved ) );

            host.Click( moved, SavedSessionsNames.Clear );
            await Until( ( ) => host.Exists( SavedSessionsNames.Of( host.Index( moved ), SavedSessionsNames.ConfirmClear ) ) );
            Assert.True( File.Exists( moved ) );
            host.Click( moved, SavedSessionsNames.CancelClear );
            await Until( ( ) => host.Exists( SavedSessionsNames.Of( host.Index( moved ), SavedSessionsNames.Clear ) ) );
            Assert.True( File.Exists( moved ) );

            host.Click( moved, SavedSessionsNames.Clear );
            await Until( ( ) => host.Exists( SavedSessionsNames.Of( host.Index( moved ), SavedSessionsNames.ConfirmClear ) ) );
            host.Click( moved, SavedSessionsNames.ConfirmClear );
            await Until( ( ) => host.Status.StartsWith( "Cleared saved data for Lecture 4; the recovery copy is " +
                                                       System.IO.Path.Combine( host.Paths.SessionsDirectory, "Lecture moved.recovery-" ),
                StringComparison.Ordinal ) );

            Assert.False( File.Exists( moved ) );
            Assert.Single( Directory.GetFiles( host.Paths.SessionsDirectory, "Lecture moved.recovery-*.wayscriber" ) );
            Assert.True( File.Exists( copy ) );
        }, files: FastLocks.Operations );
    }
}
