using System.Reflection;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Platform.Wayland;

namespace SharpMarker.App.Tests;

/// <summary>
/// The app reads the onboarding state off the owner thread; a new profile's state is written by then, and letting the application go
/// waits for it, so nothing is still writing into the profile afterwards. A profile with a session from before counts as toured.
/// </summary>
public sealed class OnboardingStartupTests
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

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
            var work = ( Task ) typeof( ActiveApplication ).GetField( "_onboardingWork", Flags )!.GetValue( app )!;

            // Spun for rather than awaited: an await that finds the load still running resumes on another thread, and the application must
            // be let go on the thread that made it, which owns its rendering.
            Assert.True( SpinWait.SpinUntil( ( ) => work.IsCompleted, TimeSpan.FromSeconds( 5 ) ) );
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
            var field = typeof( ActiveApplication ).GetField( "_onboardingWork", Flags )!;

            // The real load finishes first, so nothing it writes outlives the test; a load still under way stands in for it.
            var started = ( Task ) field.GetValue( app )!;

            // Spun for rather than awaited: the application is let go on the thread that made it, which owns its rendering.
            Assert.True( SpinWait.SpinUntil( ( ) => started.IsCompleted, TimeSpan.FromSeconds( 5 ) ) );
            var load = new TaskCompletionSource( );
            field.SetValue( app, load.Task );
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

    private static OwnerCompletionQueue<OwnerResult> Completions( ActiveApplication app ) =>
        ( OwnerCompletionQueue<OwnerResult> ) typeof( ActiveApplication ).GetField( "_completions", Flags )!.GetValue( app )!;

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
