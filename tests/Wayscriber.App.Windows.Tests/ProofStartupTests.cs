using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Wayscriber.Desktop;

namespace Wayscriber.App.Windows.Tests;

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

        var startup = panel.InitializeOwnerAsync( );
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

    [AvaloniaFact]
    public async Task ShowDrawingActivationOpensAndKeepsDrawingWithoutShowingControls( )
    {
        using var profile = new TemporaryProfile( );
        using var session = new PreviewSession( );
        var proof = new ProofApplication( new( profile.DirectoryPath ), profileAvailable: true, instance: null, log: null );
        var options = new PreviewPanelOptions( Windowed: true ) { SettingsPath = profile.SettingsPath, WindowedSample = false };
        var services = new PreviewPanelServices
        {
            Displays = new StaticDisplays( ),
            Composition = new ImmediateComposition( ),
            Time = new FixedTime( )
        };

        using var panel = new PreviewPanel( options, proof.Quit, session, services );
        try
        {
            await panel.InitializeOwnerAsync( );
            await proof.ActivateAsync( panel, Task.FromResult( true ), PreviewActivation.ShowDrawing );
            Avalonia.Threading.Dispatcher.UIThread.RunJobs( );

            Assert.False( panel.IsVisible );
            Assert.True( panel.IsDrawing );
            Assert.True( panel.IsInkVisible );

            await proof.ActivateAsync( panel, Task.FromResult( true ), PreviewActivation.ShowDrawing );
            Avalonia.Threading.Dispatcher.UIThread.RunJobs( );

            Assert.False( panel.IsVisible );
            Assert.True( panel.IsDrawing );

            await proof.ActivateAsync( panel, Task.FromResult( true ), PreviewActivation.ShowControls );
            Avalonia.Threading.Dispatcher.UIThread.RunJobs( );

            Assert.True( panel.IsVisible );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public async Task ShowDrawingActivationDoesNothingAfterShutdownOrFailedStartup( )
    {
        using var session = new PreviewSession( );
        var proof = new ProofApplication( new( AppContext.BaseDirectory ), profileAvailable: false, instance: null, log: null );
        var options = new PreviewPanelOptions( Windowed: true ) { ProfileAvailable = false, WindowedSample = false };
        var services = new PreviewPanelServices
        {
            Displays = new StaticDisplays( ),
            Composition = new ImmediateComposition( ),
            Time = new FixedTime( )
        };

        using var panel = new PreviewPanel( options, proof.Quit, session, services );
        try
        {
            await proof.ActivateAsync( panel, Task.FromResult( false ), PreviewActivation.ShowDrawing );
            Assert.False( panel.IsInkVisible );

            proof.Quit( );
            await proof.ActivateAsync( panel, Task.FromResult( true ), PreviewActivation.ShowDrawing );
            Assert.False( panel.IsInkVisible );
            Assert.False( panel.IsVisible );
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
        private const string FolderPrefix = "wayscriber-proof-startup-";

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

    private sealed class StaticDisplays : IPreviewDisplays
    {
        public IReadOnlyList<PreviewDisplay> Read( ) => [new( 1, "Primary", new Avalonia.PixelRect( 0, 0, 1280, 720 ), 1, 1, IsPrimary: true )];

        public void Place( Window window, PreviewDisplay display, bool windowed )
        {
        }

        public bool IsValid( Window window, PreviewDisplay display, bool windowed ) => window.ClientSize.Width > 0 && window.ClientSize.Height > 0;

        public void SetInput( Window window, bool drawing, bool windowed )
        {
        }

        public void ConfigurePanel( Window window )
        {
        }
    }

    private sealed class ImmediateComposition : IPreviewComposition
    {
        public Task RenderedAsync( PreviewCanvas canvas ) => Task.CompletedTask;
    }

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow( ) => DateTimeOffset.UnixEpoch;
    }
}
