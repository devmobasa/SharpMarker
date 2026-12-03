using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Services;

namespace SharpMarker.App.Tests;

[SupportedOSPlatform( "linux" )]
public sealed partial class ProfileShutdownTests
{
    private const string TestProfile = "SM_PROFILE_SHUTDOWN_TEST";

    private const string WriterStaged = "writer-staged";

    private const string Publish = "publish";

    private const string ShutdownComplete = "shutdown-complete";

    private const string Reader = "reader";

    private const string RelaunchWaiting = "relaunch-waiting";

    private const string ActivationSocket = "activation.sock";

    private const string InjectedStartupFailure = "Injected startup failure after queuing profile writes.";

    private const int PublishedUndoLimit = 37;

    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds( 15 );

    private static readonly TimeSpan ShutdownTimeout = TimeSpan.FromSeconds( 45 );

    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds( 20 );

    [Fact]
    public async Task ShutdownKeepsTheProfileLockedUntilTheProcessExits( )
    {
        var childProfile = Environment.GetEnvironmentVariable( TestProfile );
        if ( childProfile is not null )
        {
            await RunChild( AppPaths.ForProfile( childProfile ) );

            return;
        }

        var root = Directory.CreateTempSubdirectory( "sm-profile-shutdown-" );
        try
        {
            await CheckRelaunch( AppPaths.ForProfile( root.FullName ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( "--daemon" )]
    [InlineData( "--active" )]
    public void ABindFailureStopsStartupBeforeProfileWritersStart( string mode )
    {
        var root = Directory.CreateTempSubdirectory( "sm-profile-bind-failure-" );
        try
        {
            var paths = AppPaths.ForProfile( root.FullName );
            var options = LaunchOptions.Parse( [mode] );
            var config = new AppConfig( );
            Assert.True( new ConfigurationStore( paths ).Save( config ).Success );
            var socket = Path.Combine( paths.StateDirectory, ActivationSocket );
            Directory.CreateDirectory( socket );

            var error = Record.Exception( ( ) => ActiveApplication.Run( options, paths,
                ( store, loaded ) => TestApplication.Create( options, paths, store, loaded ) ) );
            using var next = DaemonInstance.Acquire( paths.StateDirectory );

            Assert.Contains( ActivationSocket, Assert.IsAssignableFrom<Exception>( error ).Message );
            Assert.True( Directory.Exists( socket ) );
            Assert.False( File.Exists( paths.Onboarding ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( "--daemon" )]
    [InlineData( "--active" )]
    public void AnInvalidStartupConfigurationReleasesTheProfile( string mode )
    {
        var root = Directory.CreateTempSubdirectory( "sm-profile-startup-failure-" );
        try
        {
            var paths = AppPaths.ForProfile( root.FullName );
            File.WriteAllText( paths.Config, "{" );
            var socket = Path.Combine( paths.StateDirectory, ActivationSocket );
            Directory.CreateDirectory( socket );

            var error = Assert.Throws<InvalidOperationException>( ( ) => ActiveApplication.Run( LaunchOptions.Parse( [mode] ), paths ) );

            Assert.Contains( "refusing to select a fallback session target", error.Message );
            Assert.True( Directory.Exists( socket ) );
            using var next = DaemonInstance.Acquire( paths.StateDirectory );
            Assert.NotNull( next );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void ARunningDaemonReceivesActivation( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-profile-activation-" );
        try
        {
            var paths = AppPaths.ForProfile( root.FullName );
            File.WriteAllText( paths.Config, "{" );
            using var holder = DaemonInstance.TryAcquire( paths.StateDirectory, daemon: true );
            Assert.NotNull( holder );
            var activated = new ConcurrentQueue<DaemonControl>( );
            holder.RegisterControls( activated.Enqueue );

            var status = ActiveApplication.Run( LaunchOptions.Parse( ["--active"] ), paths );

            Assert.Equal( 0, status );
            Assert.Equal( DaemonControl.Show, Assert.Single( activated ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public async Task FailedStartupKeepsTheProfileLockedWhileItsWriterFinishes( )
    {
        var childProfile = Environment.GetEnvironmentVariable( TestProfile );
        if ( childProfile is not null )
        {
            await RunFailedStartup( AppPaths.ForProfile( childProfile ) );

            return;
        }

        var root = Directory.CreateTempSubdirectory( "sm-profile-startup-writer-" );
        try
        {
            var paths = AppPaths.ForProfile( root.FullName );
            PrepareProfile( paths );

            using var writer = StartChild( paths.StateDirectory, nameof( FailedStartupKeepsTheProfileLockedWhileItsWriterFinishes ) );
            try
            {
                await WaitForMarker( paths.StateDirectory, ShutdownComplete, StartupTimeout );
                var exitedEarly = writer.HasExited;
                var error = Record.Exception( ( ) => DaemonInstance.Acquire( paths.StateDirectory ).Dispose( ) );

                Assert.False( exitedEarly );
                Assert.IsType<InvalidOperationException>( error );

                Mark( paths.StateDirectory, Publish );
                await RequireSuccessfulExit( writer );

                using var next = DaemonInstance.Acquire( paths.StateDirectory );
                VerifyPublishedSettings( paths, new ConfigurationStore( paths ).Load( ) );
            }
            finally
            {
                await StopChild( writer );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public async Task AStartupExceptionSurvivesAnActivationCloseFailure( )
    {
        var childProfile = Environment.GetEnvironmentVariable( TestProfile );
        if ( childProfile is not null )
        {
            CheckStartupException( AppPaths.ForProfile( childProfile ) );

            return;
        }

        var root = Directory.CreateTempSubdirectory( "sm-profile-close-failure-" );
        try
        {
            using var child = StartChild( root.FullName, nameof( AStartupExceptionSurvivesAnActivationCloseFailure ) );
            try
            {
                var errors = await RequireSuccessfulExit( child );

                Assert.Contains( "Closing the activation endpoint failed", errors );
                Assert.Contains( ActivationSocket, errors );
            }
            finally
            {
                await StopChild( child );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static void CheckStartupException( AppPaths paths )
    {
        var options = LaunchOptions.Parse( ["--daemon"] );
        var original = new InvalidOperationException( InjectedStartupFailure );
        var socket = Path.Combine( paths.StateDirectory, ActivationSocket );

        var error = Record.Exception( ( ) => ActiveApplication.Run( options, paths, ( _, _ ) =>
        {
            File.Delete( socket );
            Directory.CreateDirectory( socket );

            throw original;
        } ) );

        Assert.Same( original, error );
    }

    private static async Task CheckRelaunch( AppPaths paths )
    {
        var profile = paths.StateDirectory;
        PrepareProfile( paths );
        var invalidConfig = Path.Combine( profile, "invalid-config.json" );
        File.WriteAllText( invalidConfig, "{" );

        using var writer = StartChild( profile, nameof( ShutdownKeepsTheProfileLockedUntilTheProcessExits ) );
        try
        {
            await WaitForMarker( profile, ActivationSocket, StartupTimeout );
            var cancel = TestContext.Current.CancellationToken;
            var stop = Task.Run( ( ) => DaemonInstance.RequestControl( profile, DaemonControl.Stop ), cancel );
            var acknowledged = await stop.WaitAsync( StartupTimeout, cancel );
            var endpointExists = File.Exists( Path.Combine( profile, ActivationSocket ) );

            var refusal = Record.Exception(
                ( ) => ActiveApplication.Run( LaunchOptions.Parse( ["--daemon", "--config", invalidConfig] ), paths ) );

            Assert.True( acknowledged );
            Assert.False( endpointExists );
            Assert.False( File.Exists( Path.Combine( profile, ShutdownComplete ) ) );
            Assert.False( writer.HasExited );
            Assert.IsType<DaemonAlreadyRunningException>( refusal );

            await WaitForMarker( profile, ShutdownComplete, ShutdownTimeout );
            await RelaunchBeforeWriterExits( profile, writer );
        }
        finally
        {
            await StopChild( writer );
        }
    }

    private static async Task RelaunchBeforeWriterExits( string profile, Process writer )
    {
        Mark( profile, Reader );
        using var reader = StartChild( profile, nameof( ShutdownKeepsTheProfileLockedUntilTheProcessExits ) );
        try
        {
            await WaitForMarker( profile, RelaunchWaiting, StartupTimeout );

            Assert.False( writer.HasExited );
            Assert.False( reader.HasExited );

            Mark( profile, Publish );
            await RequireSuccessfulExit( writer );
            await RequireSuccessfulExit( reader );
        }
        finally
        {
            await StopChild( reader );
        }
    }

    private static async Task RunChild( AppPaths paths )
    {
        if ( File.Exists( Path.Combine( paths.StateDirectory, Reader ) ) )
        {
            RunRelaunch( paths );

            return;
        }

        var options = LaunchOptions.Parse( ["--daemon"] );
        Task? writes = null;
        var status = ActiveApplication.Run( options, paths, ( store, loaded ) =>
        {
            var app = TestApplication.Create( options, paths, store, loaded );
            writes = StagePublications( app.Settings, paths, store, loaded );

            return app;
        } );

        Assert.Equal( 1, status ); // The real shutdown wait expired.
        await FinishChildWrites( paths, writes );
    }

    private static async Task RunFailedStartup( AppPaths paths )
    {
        var options = LaunchOptions.Parse( ["--daemon"] );
        Task? writes = null;
        var error = Record.Exception( ( ) => ActiveApplication.Run( options, paths, ( store, loaded ) =>
        {
            using var app = TestApplication.Create( options, paths, store, loaded );
            writes = StagePublications( app.Settings, paths, store, loaded );

            throw new InvalidOperationException( InjectedStartupFailure );
        } ) );

        Assert.Equal( InjectedStartupFailure, Assert.IsType<InvalidOperationException>( error ).Message );
        await FinishChildWrites( paths, writes );
    }

    private static async Task FinishChildWrites( AppPaths paths, Task? writes )
    {
        var pending = Assert.IsAssignableFrom<Task>( writes );
        Assert.False( pending.IsCompleted );
        GC.Collect( );
        GC.WaitForPendingFinalizers( );

        Mark( paths.StateDirectory, ShutdownComplete );

        await pending.WaitAsync( StartupTimeout, TestContext.Current.CancellationToken );
    }

    private static void PrepareProfile( AppPaths paths )
    {
        var config = new AppConfig( ) { Daemon = new( ) { Tray = false }, Session = new( ) { Save = false } };
        Assert.True( new ConfigurationStore( paths ).Save( config ).Success );
        Assert.True( new OnboardingStore( paths.Onboarding ).Save( new OnboardingDocument( ) ).Success );
    }

    private static Task StagePublications( SettingsCoordinator settings, AppPaths paths, ConfigurationStore store, ConfigLoadResult loaded )
    {
        var profile = paths.StateDirectory;
        var files = FileOperations.Durable with
        {
            Move = ( source, target, replace ) =>
            {
                Mark( profile, WriterStaged );
                WaitForMarker( profile, Publish, ShutdownTimeout + StartupTimeout )
                    .GetAwaiter( )
                    .GetResult( );

                FileOperations.Durable.Move( source, target, replace );
            }
        };

        var tour = new OnboardingStore( paths.Onboarding, files );
        var answer = new OnboardingDocument { Tour = TourProgress.Skipped, BackgroundAnswered = true };
        var changed = loaded.Config with { Drawing = loaded.Config.Drawing with { UndoLimit = PublishedUndoLimit } };

        settings.WriteSettings( SettingsWriteKind.TourProgress, ( ) => RequireWrite( tour.Save( answer ) ) );
        settings.WriteSettings( SettingsWriteKind.Configuration, ( ) => RequireWrite( store.Save( changed, loaded.Version ) ) );

        WaitForMarker( profile, WriterStaged, StartupTimeout )
            .GetAwaiter( )
            .GetResult( );

        return settings.Work;
    }

    private static SettingsWriteResult RequireWrite( SettingsWriteResult result )
    {
        Assert.True( result.Success, result.Error.ToString( ) );

        return result;
    }

    private static void RunRelaunch( AppPaths paths )
    {
        var options = LaunchOptions.Parse( ["--active"] );
        var started = false;
        var status = ActiveApplication.Run( options, paths, ( store, loaded ) =>
        {
            VerifyPublishedSettings( paths, loaded );
            var app = TestApplication.Create( LaunchOptions.Parse( ["--daemon"] ), paths, store, loaded );
            app.Handle( new StopRequested( ) );
            started = true;

            return app;
        }, ( ) => Mark( paths.StateDirectory, RelaunchWaiting ) );

        Assert.Equal( 0, status );
        Assert.True( started );
    }

    private static void VerifyPublishedSettings( AppPaths paths, ConfigLoadResult loaded )
    {
        var answer = new OnboardingStore( paths.Onboarding ).Load( existingProfile: true );

        Assert.Equal( PublishedUndoLimit, loaded.Config.Drawing.UndoLimit );
        Assert.Equal( TourProgress.Skipped, answer.Tour );
        Assert.True( answer.BackgroundAnswered );
    }

    private static Process StartChild( string profile, string method )
    {
        var type = typeof( ProfileShutdownTests );
        var start = new ProcessStartInfo( Environment.GetEnvironmentVariable( "DOTNET_HOST_PATH" ) ?? "dotnet" )
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            ArgumentList = { type.Assembly.Location, "-method", $"{type.FullName}.{method}" }
        };

        start.Environment.Clear( );
        start.Environment["PATH"] = Environment.GetEnvironmentVariable( "PATH" );
        start.Environment["HOME"] = profile;
        start.Environment[TestProfile] = profile;

        return Assert.IsType<Process>( Process.Start( start ) );
    }

    private static async Task<string> RequireSuccessfulExit( Process child )
    {
        var cancel = TestContext.Current.CancellationToken;
        var output = child.StandardOutput.ReadToEndAsync( cancel );
        var errors = child.StandardError.ReadToEndAsync( cancel );

        await child.WaitForExitAsync( cancel ).WaitAsync( StartupTimeout, cancel );

        var diagnostic = await errors;
        Assert.True( child.ExitCode == 0, $"{await output}{diagnostic}" );

        return diagnostic;
    }

    private static async Task StopChild( Process child )
    {
        if ( !child.HasExited )
        {
            child.Kill( entireProcessTree: true );
            await child.WaitForExitAsync( CancellationToken.None );
        }
    }

    private static void Mark( string profile, string name ) => File.WriteAllText( Path.Combine( profile, name ), string.Empty );

    private static async Task WaitForMarker( string profile, string name, TimeSpan timeout )
    {
        var path = Path.Combine( profile, name );
        var elapsed = Stopwatch.StartNew( );
        while ( !File.Exists( path ) && elapsed.Elapsed < timeout )
        {
            await Task.Delay( PollInterval, TestContext.Current.CancellationToken );
        }

        Assert.True( File.Exists( path ), $"{path} did not appear within {timeout}." );
    }
}
