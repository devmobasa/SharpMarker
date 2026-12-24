using System.Text;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Images;
using SharpMarker.Services.Import;
using SharpMarker.Services.Integration;
using SharpMarker.Services.Processes;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.App.Tests;

/// <summary>
/// The app reads the onboarding state off the owner thread; a new profile's state is written by then, and letting the application go
/// waits for it, so nothing is still writing into the profile afterwards. A profile with a session from before counts as toured.
/// </summary>
public sealed class OnboardingStartupTests
{
    [Fact]
    public void FindingLegacySettingsPreviewsTheirImportWithoutWritingTheProfile( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-onboarding-import-" );
        try
        {
            var paths = AppPaths.ForProfile( Path.Combine( root.FullName, "destination" ) );
            var config = WayscriberSources.ConfigFile( root.FullName, null );
            var missing = OnboardingImport.Find( paths, root.FullName, configHome: null, dataHome: null );
            Directory.CreateDirectory( Path.GetDirectoryName( config )! );
            const string source = "[drawing]\ndefault_thickness = 7.5\n";
            File.WriteAllText( config, source );

            var preview = OnboardingImport.Find( paths, root.FullName, configHome: null, dataHome: null );

            Assert.Null( missing );
            Assert.NotNull( preview );
            Assert.Equal( 1, preview.Settings );
            Assert.Equal( "wayscriber --import-wayscriber", preview.Command );
            Assert.False( Directory.Exists( paths.StateDirectory ) );
            Assert.Equal( source, File.ReadAllText( config ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( "--daemon-toggle" )]
    [InlineData( "--toggle" )]
    public void AHyprlandToggleComesFromTheCompositorInsteadOfThePreferredTrigger( string option )
    {
        var binds = HyprlandBinds.Parse( $$"""
            [
              {"modmask":64,"key":"D","dispatcher":"exec","arg":"wayscriber --active"},
              {"modmask":65,"key":"G","dispatcher":"exec","arg":"wayscriber {{option}}"}
            ]
            """ );

        var key = OnboardingStartup.TourToggleBinding( binds );

        Assert.Equal( "Shift+Super+G", key );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task TheTourReadsTheGnomeBindingWithoutApplyingOne( bool installed )
    {
        var setup = GnomeSetup( ( ) => installed );

        var key = await OnboardingStartup.TourToggleBindingAsync( setup, TestContext.Current.CancellationToken );

        Assert.Equal( installed ? "<Super>x" : null, key );
    }

    [Theory]
    [InlineData( false, "Desktop integration · 1 of 3 done", "No shortcut" )]
    [InlineData( true, "Desktop integration · 2 of 3 done", "<Super>x" )]
    public void ClosingSettingsUpdatesTheIntegrationCountAndReadyShortcutInTheSameRun( bool applyShortcut, string title, string shortcut )
    {
        var root = Directory.CreateTempSubdirectory( "sm-onboarding-settings-" );
        try
        {
            var paths = Paths( root );
            Assert.True( new OnboardingStore( paths.Onboarding ).Save( new( ) { Step = 5, ImportAnswered = true } ).Success );
            File.WriteAllText( Path.Combine( paths.StateDirectory, ConfiguratorProfileNames.BundledExecutable ), "" );
            using var app = StartWithShortcutSetup( paths, applyShortcut );
            Assert.True( SpinWait.SpinUntil( ( ) => !app.Jobs.Unfinished.Contains( OwnerJob.OnboardingLoad ), TimeSpan.FromSeconds( 5 ) ) );
            var queue = app.Completions;
            var controller = app.Controller;
            queue.Drain( app.Handle );
            controller.BeginOnboardingShowing( );
            var before = TourCard( controller );
            Assert.Equal( "Desktop integration · 0 of 3 done", before.Title );

            app.Effects( Assert.Single( Click( controller, TourCardLayout.LaterBox( before.Panel ) ).Effects.OfType<LaunchConfigurator>( ) ) );
            Assert.True( SpinWait.SpinUntil( ( ) => DrainAndCheckSettingsClosed( app, controller, queue ), TimeSpan.FromSeconds( 5 ) ) );

            var updated = TourCard( controller );
            Assert.Equal( title, updated.Title );

            Click( controller, TourCardLayout.NextBox( updated.Panel ) );

            var ready = TourCard( controller );
            Assert.Equal( "Wayscriber is ready", ready.Title );
            Assert.Equal( shortcut, ready.Tasks[0].Key );
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static bool DrainAndCheckSettingsClosed( ActiveApplication app, InteractionController controller, OwnerCompletionQueue<OwnerResult> queue )
    {
        queue.Drain( app.Handle );

        return !controller.State.Operations.IsBusy( OperationSlot.Configurator );
    }

    private static ActiveApplication StartWithShortcutSetup( AppPaths paths, bool applyShortcut )
    {
        var installed = false;
        var setup = GnomeSetup( ( ) => installed );

        Task<CompanionResult> ApplySettings( HelperCommand _, CancellationToken stop )
        {
            stop.ThrowIfCancellationRequested( );
            installed = applyShortcut;
            Directory.CreateDirectory( Path.GetDirectoryName( paths.ServiceUnit )! );
            File.WriteAllText( paths.ServiceUnit, "prepared unit" );

            return Task.FromResult( new CompanionResult( null ) );
        }

        var config = new ConfigurationStore( paths );
        Assert.True( config.Save( new( ) { Session = new( ) { Save = false }, Ui = new( ) { Language = UiLanguageNames.English } } ).Success );
        var launch = LaunchOptions.Parse( ["--active"] );
        var tools = TestDesktopTools.Create( ) with { DetectShortcutSetup = ( _, _ ) => Task.FromResult( setup ) };

        return new( launch, paths, config, config.Load( ), ApplicationLanguages.Shipped.ForLaunch( launch.Language ), ApplySettings, paths.StateDirectory,
            tools );
    }

    private static ShortcutSetup GnomeSetup( Func<bool> installed ) => new( ShortcutBackend.Gnome, "/opt/wayscriber", ( args, _ ) =>
    {
        Assert.Equal( "get", args[0] );
        var value = args[2] switch
        {
            "custom-keybindings" => installed( ) ? "['/test/']" : "[]",
            "command" => "'/opt/wayscriber --daemon-toggle'",
            _ => "'<Super>x'"
        };

        return Task.FromResult( new ProcessResult( 0, Encoding.UTF8.GetBytes( value ), "" ) );
    } );

    private static TourCardVisual TourCard( InteractionController controller ) => Assert.Single( controller.Build( ).Select( node => node.Payload )
        .OfType<TourCardVisual>( ) );

    private static Outcome Click( InteractionController controller, Rect2 bounds )
    {
        var now = TimeProvider.System.GetTimestamp( );
        controller.Handle( new PointerButton( now, bounds.Center, MouseButton.Left, true, Modifiers.None ) );

        return controller.Handle( new PointerButton( now, bounds.Center, MouseButton.Left, false, Modifiers.None ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void TheOnboardingReadReportsThePreparedServiceInThePrivateProfile( bool installed )
    {
        var root = Directory.CreateTempSubdirectory( "sm-onboarding-service-" );
        try
        {
            var paths = Paths( root );
            if ( installed )
            {
                Directory.CreateDirectory( Path.GetDirectoryName( paths.ServiceUnit )! );
                File.WriteAllText( paths.ServiceUnit, "prepared unit" );
            }

            using var app = Start( paths );

            // Spun for rather than awaited: an await that finds the load still running resumes on another thread, and the application must
            // be let go on the thread that made it, which owns its rendering.
            Assert.True( SpinWait.SpinUntil( ( ) => !app.Jobs.Unfinished.Contains( OwnerJob.OnboardingLoad ), TimeSpan.FromSeconds( 5 ) ) );
            Assert.Equal( installed, DrainOnboarding( Completions( app ) )?.BackgroundInstalled );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void AContendedReleaseMarkerDoesNotDelayFirstRunOnboarding( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-onboarding-release-lock-" );
        try
        {
            var paths = Paths( root );
            Directory.CreateDirectory( paths.StateDirectory );
            var markerLock = Path.Combine( paths.StateDirectory, "whats-new.json" ) + PathNames.Lock;
            using var held = FileOperations.Durable.TryLock( markerLock );
            Assert.NotNull( held );

            using var app = Start( paths );
            var queue = Completions( app );

            Assert.True( SpinWait.SpinUntil( ( ) => DrainOnboarding( queue ) is not null, FileOperations.Durable.LockRetryBudget / 2 ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void ANewProfilesStateIsWrittenBeforeTheApplicationIsLetGo( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-onboarding-startup-" );
        try
        {
            var paths = Paths( root );
            Start( paths )
                .Dispose( );

            Assert.Equal( TourProgress.Pending, new OnboardingStore( paths.Onboarding ).Load( existingProfile: true )
                .Tour );
            Assert.True( File.Exists( Path.Combine( paths.StateDirectory, "whats-new.json" ) ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    /// <summary>Letting the application go waits for a load still under way, which may be writing into the profile.</summary>
    [Fact]
    public void LettingTheApplicationGoWaitsForTheLoad( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-onboarding-startup-" );
        try
        {
            var app = Start( Paths( root ) );

            // The real load finishes first, so nothing it writes outlives the test; a load still under way stands in for it.
            // Spun for rather than awaited: the application is let go on the thread that made it, which owns its rendering.
            Assert.True( SpinWait.SpinUntil( ( ) => !app.Jobs.Unfinished.Contains( OwnerJob.OnboardingLoad ), TimeSpan.FromSeconds( 5 ) ) );
            var load = new TaskCompletionSource( );
            app.Jobs.Track( OwnerJob.OnboardingLoad, load.Task );
            var finished = 0;
            _ = Task.Run( async ( ) =>
            {
                await Task
                    .Delay( 300 )
                    .ConfigureAwait( false );

                Volatile.Write( ref finished, 1 );
                load.SetResult( );
            }, TestContext.Current.CancellationToken );

            app.Dispose( );

            Assert.Equal( 1, Volatile.Read( ref finished ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void LettingTheApplicationGoWaitsForTheReleaseNoticeRead( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-onboarding-release-wait-" );
        try
        {
            var app = Start( Paths( root ) );
            Assert.True( SpinWait.SpinUntil( ( ) => !app.Jobs.Unfinished.Contains( OwnerJob.OnboardingLoad ), TimeSpan.FromSeconds( 5 ) ) );

            var release = new TaskCompletionSource( );
            app.Jobs.Track( OwnerJob.ReleaseNotice, release.Task );
            var finished = 0;
            _ = Task.Run( async ( ) =>
            {
                await Task
                    .Delay( 300 )
                    .ConfigureAwait( false );

                Volatile.Write( ref finished, 1 );
                release.SetResult( );
            }, TestContext.Current.CancellationToken );

            app.Dispose( );

            Assert.Equal( 1, Volatile.Read( ref finished ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void LettingTheApplicationGoCancelsTheOnboardingProbe( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-onboarding-cancel-" );
        try
        {
            var paths = Paths( root );
            var entered = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
            var cancelled = 0;
            var config = new ConfigurationStore( paths );
            Assert.True( config.Save( new( ) { Overlay = new( ) { PreferredOutput = "TEST" }, Session = new( ) { Save = false } } )
                .Success );

            var launch = LaunchOptions.Parse( ["--active"] );
            var tools = TestDesktopTools.Create( ) with
            {
                DetectShortcutSetup = async ( _, stop ) =>
                {
                    entered.TrySetResult( );
                    try
                    {
                        await Task
                            .Delay( Timeout.Infinite, stop )
                            .ConfigureAwait( false );
                    }
                    catch ( OperationCanceledException )
                    {
                        Volatile.Write( ref cancelled, 1 );

                        throw;
                    }

                    return new ShortcutSetup( ShortcutBackend.Manual, "", ( _, _ ) => throw new InvalidOperationException( ) );
                }
            };

            var app = new ActiveApplication( launch, paths, config, config.Load( ), ApplicationLanguages.Shipped.ForLaunch( launch.Language ),
                ( _, _ ) => Task.FromResult( new CompanionResult( null ) ), paths.StateDirectory, tools );

            Assert.True( SpinWait.SpinUntil( ( ) => entered.Task.IsCompleted, TimeSpan.FromSeconds( 5 ) ) );

            app.Dispose( );

            Assert.Equal( 1, Volatile.Read( ref cancelled ) );
            Assert.DoesNotContain( OwnerJob.OnboardingLoad, app.Jobs.Unfinished );
            Assert.True( File.Exists( Path.Combine( paths.StateDirectory, "whats-new.json" ) ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void StoppingTheAppWhileOnboardingReadsTheDesktopStillWritesTheMarker( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-onboarding-stop-" );
        try
        {
            var paths = Paths( root );
            var entered = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
            var cancelled = 0;
            var config = new ConfigurationStore( paths );
            Assert.True( config.Save( new( ) { Overlay = new( ) { PreferredOutput = "TEST" }, Session = new( ) { Save = false } } )
                .Success );

            var launch = LaunchOptions.Parse( ["--daemon", "--no-tray"] );
            var tools = TestDesktopTools.Create( ) with
            {
                DetectShortcutSetup = async ( _, stop ) =>
                {
                    entered.TrySetResult( );
                    try
                    {
                        await Task
                            .Delay( Timeout.Infinite, stop )
                            .ConfigureAwait( false );
                    }
                    catch ( OperationCanceledException )
                    {
                        Volatile.Write( ref cancelled, 1 );

                        throw;
                    }

                    return new ShortcutSetup( ShortcutBackend.Manual, "", ( _, _ ) => throw new InvalidOperationException( ) );
                }
            };

            using var app = new ActiveApplication( launch, paths, config, config.Load( ), ApplicationLanguages.Shipped.ForLaunch( launch.Language ),
                ( _, _ ) => Task.FromResult( new CompanionResult( null ) ), paths.StateDirectory, tools );

            Assert.True( SpinWait.SpinUntil( ( ) => entered.Task.IsCompleted, TimeSpan.FromSeconds( 5 ) ) );
            app.Completions.Post( new StopRequested( ) );

            var status = app.RunLoop( );

            Assert.Equal( 0, status );
            Assert.Equal( 1, Volatile.Read( ref cancelled ) );
            Assert.DoesNotContain( OwnerJob.OnboardingLoad, app.Jobs.Unfinished );
            Assert.True( File.Exists( Path.Combine( paths.StateDirectory, "whats-new.json" ) ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void AProfileWithASessionFromBeforeCountsAsToured( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-onboarding-startup-" );
        try
        {
            var paths = Paths( root );
            Directory.CreateDirectory( Path.GetDirectoryName( paths.Ui )! );
            File.WriteAllText( paths.Ui, "{}" );
            Start( paths )
                .Dispose( );

            Assert.Equal( TourProgress.Completed, new OnboardingStore( paths.Onboarding ).Load( existingProfile: false )
                .Tour );
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static OwnerCompletionQueue<OwnerResult> Completions( ActiveApplication app ) => app.Completions;

    private static OnboardingFound? DrainOnboarding( OwnerCompletionQueue<OwnerResult> queue )
    {
        OnboardingFound? found = null;
        queue.Drain( result =>
        {
            if ( result is OnboardingFound onboarding )
            {
                found = onboarding;
            }

            result.Dispose( );
        } );

        return found;
    }

    private static AppPaths Paths( DirectoryInfo root ) => new( root.FullName, root.FullName, root.FullName, root.FullName );

    private static ActiveApplication Start( AppPaths paths )
    {
        var config = new ConfigurationStore( paths );
        Assert.True( config.Save( new( ) { Overlay = new( ) { PreferredOutput = "TEST" }, Session = new( ) { Save = false } } )
            .Success );

        return TestApplication.Create( LaunchOptions.Parse( ["--active"] ), paths, config, config.Load( ) );
    }
}
