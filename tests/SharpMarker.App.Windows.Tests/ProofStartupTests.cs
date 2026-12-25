using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using SharpMarker.Desktop;

namespace SharpMarker.App.Windows.Tests;

[Trait( "Category", "MacKnownFailure" )]
public sealed class ProofStartupTests
{
    [AvaloniaTheory]
    [InlineData( true, false )]
    [InlineData( true, true )]
    [InlineData( false, false )]
    [InlineData( false, true )]
    public async Task StartupFailureWaitsForTheOutcomeOfQuit( bool confirmQuit, bool cancelled )
    {
        using var session = new PreviewSession( );
        var dialogs = new QuitDialogs( );
        var proof = new ProofApplication( new( AppContext.BaseDirectory ), profileAvailable: false, instance: null, log: null );
        using var panel = new PreviewPanel( new PreviewPanelOptions( Windowed: true ) { ProfileAvailable = false, WindowedSample = false }, proof.Quit,
            session, new PreviewPanelServices { Dialogs = dialogs } );
        session.AddTestScene( );
        var error = new NotSupportedException( "The recovery startup failed." );
        var reports = new List<(string Where, Exception Error)>( );
        var stop = TestContext.Current.CancellationToken;

        var startup = FailedStartup( cancelled, error );

        Task observed = Task.CompletedTask;
        var quitting = Task.CompletedTask;
        try
        {
            quitting = panel.RequestQuitAsync( );
            var readiness = proof.ObserveStartupAsync( startup, panel, ( where, fault ) => reports.Add( (where, fault) ) );
            observed = readiness;

            Assert.False( readiness.IsCompleted );
            Assert.Empty( reports );

            dialogs.Decision.SetResult( confirmQuit ? UnsavedDecision.Discard : UnsavedDecision.Cancel );
            var ready = await readiness.WaitAsync( TestTimeout, stop );

            Assert.False( ready );
            AssertStartupReport( confirmQuit, cancelled, error, reports );
        }
        finally
        {
            await FinishQuitTestAsync( panel, dialogs, quitting, observed );
        }
    }

    [AvaloniaTheory]
    [InlineData( true, false )]
    [InlineData( true, true )]
    [InlineData( false, false )]
    [InlineData( false, true )]
    public async Task QuitQueuedDuringRecoveryDecidesWhetherStartupFailureReports( bool confirmQuit, bool cancelled )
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
            Assert.False( dialogs.Requested.Task.IsCompleted );

            ReleaseRecovery( release, cancelled, error );

            await Task
                .WhenAny( startup )
                .WaitAsync( TestTimeout, stop );

            await dialogs.Requested.Task.WaitAsync( TestTimeout, stop );
            await Dispatcher.Yield( DispatcherPriority.Background );

            Assert.Equal( cancelled ? TaskStatus.Canceled : TaskStatus.Faulted, startup.Status );
            Assert.False( readiness.IsCompleted );
            Assert.Empty( reports );

            dialogs.Decision.SetResult( confirmQuit ? UnsavedDecision.Discard : UnsavedDecision.Cancel );
            var ready = await readiness.WaitAsync( TestTimeout, stop );
            await quitting.WaitAsync( TestTimeout, stop );

            Assert.False( ready );
            AssertStartupReport( confirmQuit, cancelled, error, reports );
        }
        finally
        {
            release.TrySetCanceled( );

            await FinishQuitTestAsync( panel, dialogs, quitting, readiness );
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
            AssertStartupReport( false, cancelled, error, reports );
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

    private static async Task FinishQuitTestAsync( PreviewPanel panel, QuitDialogs dialogs, Task quitting, Task observed )
    {
        dialogs.Decision.TrySetResult( UnsavedDecision.Discard );
        try
        {
            await Task
                .WhenAll( quitting, observed )
                .WaitAsync( TestTimeout );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    private static void AssertStartupReport( bool committed, bool cancelled, Exception error, List<(string Where, Exception Error)> reports )
    {
        if ( committed )
        {
            Assert.Empty( reports );

            return;
        }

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

        internal TaskCompletionSource<UnsavedDecision> Decision { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        public Task<UnsavedDecision> ConfirmUnsavedAsync( Window owner )
        {
            Requested.TrySetResult( );

            return Decision.Task;
        }

        public Task<string?> OpenDrawingAsync( Window owner ) => throw new NotSupportedException( );

        public Task<string?> SaveFileAsync( Window owner, string title, string extension, string suggestedPath ) => throw new NotSupportedException( );
    }
}
