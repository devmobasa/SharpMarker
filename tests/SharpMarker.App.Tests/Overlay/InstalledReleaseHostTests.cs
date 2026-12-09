using System.Runtime.Versioning;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Services.Images;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
[SupportedOSPlatform( "linux" )]
public sealed class InstalledReleaseHostTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void OpeningSettingsWhileHiddenClearsThePendingReleaseCue( bool visitedSettings )
    {
        AppPaths? paths = null;
        using var daemon = new DaemonControlTests.Daemon( prepare: ( profile, _ ) =>
        {
            paths = profile;
            Assert.True( new OnboardingStore( profile.Onboarding ).Save( new( ) { Tour = TourProgress.Completed } ).Success );
            WhatsNewStore.Seed( profile, "0.0.0" );
        } );
        daemon.DrainUntil<OnboardingFound>( _ => true );
        if ( visitedSettings )
        {
            Assert.True( WhatsNewStore.Take( Assert.IsType<AppPaths>( paths ), AppBuild.InformationalVersion ) );
        }

        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.PumpUntil( ( ) => ReleaseCueShown( daemon ), TimeSpan.FromMilliseconds( 700 ) );

        Assert.Equal( !visitedSettings, ReleaseCueShown( daemon ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ReturningFromSettingsRefreshesThePendingCueOnTheSameOverlay( bool visitedSettings )
    {
        AppPaths? paths = null;
        var time = new ManualTimeProvider( );
        using var companion = new StandInTool( "exit 0\n", "wayscriber-configurator" );
        using var daemon = new DaemonControlTests.Daemon( language: UiLanguageNames.English, time: time, companionDirectory: companion.Folder,
            prepare: ( profile, store ) =>
        {
            paths = profile;
            var config = store.Load( ).Config;
            Assert.True( store.Save( config with { Overlay = config.Overlay with { ShowStatusBar = false } } ).Success );
            Assert.True( new OnboardingStore( profile.Onboarding ).Save( new( ) { Tour = TourProgress.Completed } ).Success );
            WhatsNewStore.Seed( profile, "0.0.0" );
        }, launcher: ( _, _ ) =>
        {
            if ( visitedSettings )
            {
                Assert.True( WhatsNewStore.Take( Assert.IsType<AppPaths>( paths ), AppBuild.InformationalVersion ) );
            }

            return Task.FromResult( new CompanionResult( null ) );
        } );
        daemon.DrainUntil<OnboardingFound>( _ => true );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );

        var overlay = daemon.Overlay;
        Assert.False( daemon.Controller.State.StatusVisible );
        var release = WhatsNewStore.PendingNotice( Assert.IsType<AppPaths>( paths ), AppBuild.InformationalVersion, null );
        Assert.NotNull( release );
        daemon.Run( daemon.Controller.OfferInstalledRelease( release ) );
        Assert.Null( daemon.Controller.OnboardingProgress?.LastNotifiedRelease );

        daemon.Run( daemon.Controller.Execute( CommandNames.OpenConfigurator ) );
        daemon.PumpUntil( ( ) => !daemon.Controller.State.Operations.IsBusy( OperationSlot.Configurator ) );

        Assert.Contains( "wl_surface.attach null", daemon.Requests );
        Assert.Same( overlay, daemon.Overlay );
        Assert.Equal( "Settings closed", daemon.Controller.State.Notices.Text );

        time.Advance( TimeSpan.FromMilliseconds( MessageLimits.ToastDefaultMs + 1 ) );
        daemon.Run( daemon.Controller.Handle( new Tick( time.GetTimestamp( ) ) ) );
        daemon.Run( daemon.Controller.Execute( CommandNames.ToggleStatusBar ) );
        daemon.PumpUntil( ( ) => ReleaseCueShown( daemon ), TimeSpan.FromMilliseconds( 700 ) );

        Assert.True( daemon.Controller.State.StatusVisible );
        Assert.Equal( !visitedSettings, ReleaseCueShown( daemon ) );
        Assert.Equal( visitedSettings ? null : release, daemon.Controller.OnboardingProgress?.LastNotifiedRelease );
    }

    [Fact]
    public void ALateReleaseCuePaintsWhileTheOnboardingSaveIsHeld( )
    {
        using var releaseSave = new ManualResetEventSlim( );
        using var daemon = new DaemonControlTests.Daemon( prepare: ( profile, _ ) =>
            Assert.True( new OnboardingStore( profile.Onboarding ).Save( new( ) { Tour = TourProgress.Completed } ).Success ) );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.PumpUntil( ( ) => false, TimeSpan.FromMilliseconds( 300 ) );

        var overlay = daemon.Overlay;
        Assert.NotNull( overlay );
        var status = Assert.Single( daemon.Controller.Build( ), node => node.Payload is StatusVisual );
        var before = Enumerable
            .Range( ( int ) status.Bounds.Left, ( int ) status.Bounds.Width )
            .Select( x => new Point2( x, status.Bounds.Center.Y ) )
            .ToDictionary( point => point, overlay.ShownPixel );

        daemon.Settings.QueueSettingsWork( releaseSave.Wait );
        try
        {
            daemon.Handle( new InstalledReleaseFound( overlay, "1.0.1", Revision: 0 ) );

            Assert.True( ReleaseCueShown( daemon ) );
            daemon.PumpUntil( ( ) => before.Any( pixel => overlay.ShownPixel( pixel.Key ) != pixel.Value ), TimeSpan.FromSeconds( 1 ) );

            Assert.Contains( before, pixel => overlay.ShownPixel( pixel.Key ) != pixel.Value );
            Assert.False( daemon.SettingsWritten );
        }
        finally
        {
            releaseSave.Set( );
        }
    }

    private static bool ReleaseCueShown( DaemonControlTests.Daemon daemon ) => daemon.Controller
        .Build( )
        .Any( node => node.Payload is StatusVisual status && status.Parts.Any( part => part.Segment.Action == StatusAction.WhatsNew ) );
}
