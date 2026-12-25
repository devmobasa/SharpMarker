using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Desktop;

namespace SharpMarker.App.Windows.Tests;

[Trait( "Category", "MacKnownFailure" )]
public sealed class ProofStartupTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task QuitQueuedDuringRecoverySilentlyCompletesWithoutFaulting( bool cancelled )
    {
        using var profile = new TemporaryProfile( );
        using var session = new PreviewSession( );
        var dialogs = new QuitDialogs( );
        var proof = new ProofApplication( new( profile.DirectoryPath ), profileAvailable: true, instance: null, log: null );
        using var panel = new PreviewPanel( new PreviewPanelOptions( Windowed: true ) { SettingsPath = profile.SettingsPath, WindowedSample = false },
            proof.Quit, session, new PreviewPanelServices { Dialogs = dialogs } );
        var error = new NotSupportedException( "The recovery startup failed." );
        var reports = new List<(string Where, Exception Error)>( );
        var stop = TestContext.Current.CancellationToken;

        var opening = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var release = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        RecoveryOf( panel ).OpeningStore = ( ) =>
        {
            opening.SetResult( );

            return release.Task;
        };

        var startup = panel.InitializeWindowsOwnerAsync( );
        var readiness = proof.ObserveStartupAsync( startup, panel, ( where, fault ) => reports.Add( (where, fault) ) );
        var quitting = Task.CompletedTask;
        try
        {
            var first = await Task
                .WhenAny( opening.Task, readiness )
                .WaitAsync( TestTimeout, stop );

            Assert.Same( opening.Task, first );
            Assert.False( startup.IsCompleted );

            session.AddTestScene( );
            quitting = panel.RequestQuitAsync( );

            Assert.False( quitting.IsCompleted );

            ReleaseRecovery( release, cancelled, error );

            var ready = await readiness.WaitAsync( TestTimeout, stop );
            await quitting.WaitAsync( TestTimeout, stop );

            Assert.False( ready );
            Assert.False( dialogs.Requested.Task.IsCompleted );
            Assert.Empty( reports );
        }
        finally
        {
            release.TrySetCanceled( );

            try
            {
                await Task
                    .WhenAll( quitting, readiness )
                    .WaitAsync( TestTimeout );
            }
            finally
            {
                panel.Dispose( );
                panel.Close( );
            }
        }
    }

    [AvaloniaTheory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public async Task StartupFailureReportsWithoutNormalQuit( bool faultShutdown, bool cancelled )
    {
        using var session = new PreviewSession( );
        var proof = new ProofApplication( new( AppContext.BaseDirectory ), profileAvailable: false, instance: null, log: null );
        using var panel = new PreviewPanel( new PreviewPanelOptions( Windowed: true ) { ProfileAvailable = false, WindowedSample = false }, proof.Quit,
            session );
        var error = new NotSupportedException( "The recovery startup failed." );
        var reports = new List<(string Where, Exception Error)>( );
        var stop = TestContext.Current.CancellationToken;
        if ( faultShutdown )
        {
            proof.Fault( "native message", new InvalidOperationException( "An unrelated fault initiated shutdown." ) );
        }

        var startup = FailedStartup( cancelled, error );

        try
        {
            var ready = await proof
                .ObserveStartupAsync( startup, panel, ( where, fault ) => reports.Add( (where, fault) ) )
                .WaitAsync( TestTimeout, stop );

            Assert.False( ready );
            AssertStartupReport( cancelled, error, reports );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    private static Task FailedStartup( bool cancelled, Exception error ) => cancelled ? Task.FromCanceled( new( true ) ) : Task.FromException( error );

    private static PreviewRecovery RecoveryOf( PreviewPanel panel )
    {
        var field = typeof( PreviewPanel ).GetField( RecoveryField, BindingFlags.Instance | BindingFlags.NonPublic );
        Assert.NotNull( field );

        return Assert.IsType<PreviewRecovery>( field.GetValue( panel ) );
    }

    private static void ReleaseRecovery( TaskCompletionSource release, bool cancelled, Exception error )
    {
        if ( cancelled )
        {
            release.SetCanceled( );
        }
        else
        {
            release.SetException( error );
        }
    }

    private static void AssertStartupReport( bool cancelled, Exception error, List<(string Where, Exception Error)> reports )
    {
        var report = Assert.Single( reports );
        Assert.Equal( "profile start", report.Where );
        if ( cancelled )
        {
            Assert.IsAssignableFrom<OperationCanceledException>( report.Error );
        }
        else
        {
            Assert.Same( error, report.Error );
        }
    }

    private const int TestTimeoutSeconds = 10;

    private const string RecoveryField = "_recovery";

    private static TimeSpan TestTimeout => TimeSpan.FromSeconds( TestTimeoutSeconds );

    private sealed class TemporaryProfile : IDisposable
    {
        private const string FolderPrefix = "sharpmarker-proof-startup-";

        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory( FolderPrefix );

        internal string DirectoryPath => _directory.FullName;

        internal string SettingsPath => Path.Combine( DirectoryPath, ProofNames.SettingsFile );

        public void Dispose( ) => _directory.Delete( recursive: true );
    }

    private sealed class QuitDialogs : IPreviewDialogs
    {
        internal TaskCompletionSource Requested { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        public Task<UnsavedDecision> ConfirmUnsavedAsync( Window owner )
        {
            Requested.TrySetResult( );

            return Task.FromResult( UnsavedDecision.Cancel );
        }

        public Task<string?> OpenDrawingAsync( Window owner ) => throw new NotSupportedException( );

        public Task<string?> SaveFileAsync( Window owner, string title, string extension, string suggestedPath ) => throw new NotSupportedException( );
    }
}
