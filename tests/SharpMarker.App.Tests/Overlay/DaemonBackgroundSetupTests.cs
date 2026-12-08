using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Services.Integration;
using Daemon = SharpMarker.App.Tests.DaemonControlTests.Daemon;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class DaemonBackgroundSetupTests
{
    [Theory]
    [InlineData( false, false )]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( true, true )]
    public void TheTourRunsFakeBackgroundSetupOnceAndReportsItsPathOrFailureInItsLanguage( bool chinese, bool fail )
    {
        const string installedPath = "/opt/test/wayscriber.service";
        var calls = 0;
        var onboardingPath = "";
        using var daemon = new Daemon( launch: ["--active"], language: chinese ? "zh-CN" : "en",
            prepare: ( paths, _ ) =>
            {
                onboardingPath = paths.Onboarding;
                Assert.True( new OnboardingStore( onboardingPath ).Save( new( ) { Step = 5 } ).Success );
            }, backgroundSetup: _ =>
            {
                Interlocked.Increment( ref calls );

                if ( fail )
                {
                    return Task.FromException<SetupResult>( new IOException( "fake setup refused" ) );
                }

                return Task.FromResult( new SetupResult( SetupResultKind.ServiceStarted, installedPath ) );
            } );

        daemon.DrainUntil<OnboardingFound>( _ => true );
        daemon.Run( daemon.Controller.BeginOnboardingShowing( ) );

        Assert.Equal( chinese ? "桌面集成 · 已完成 0/3 项" : "Desktop integration · 0 of 3 done", BackgroundCard( daemon )!.Title );

        daemon.Run( daemon.Controller.Handle( new KeyEvent( 0, KeyCode.Y, "", true, false, Modifiers.None ) ) );
        daemon.Run( daemon.Controller.Handle( new KeyEvent( 1, KeyCode.Y, "", true, false, Modifiers.None ) ) );
        daemon.DrainUntil<BackgroundSetupFinished>( _ => true );

        var message = BackgroundMessage( daemon );
        Assert.Equal( 1, Volatile.Read( ref calls ) );

        if ( fail )
        {
            Assert.Contains( chinese ? "无法启用后台模式" : "could not be enabled", message );
            Assert.Contains( "fake setup refused", message );
        }
        else
        {
            Assert.Contains( chinese ? "已启用后台模式" : "Background mode enabled", message );
            Assert.Contains( installedPath, message );
        }

        daemon.DrainUntil( ( ) => daemon.SettingsWritten );

        var saved = new OnboardingStore( onboardingPath ).Load( existingProfile: false );
        Assert.True( saved.BackgroundAnswered );
        Assert.Equal( !fail, saved.BackgroundEnabled );
    }

    [Theory]
    [InlineData( true, false )]
    [InlineData( false, true )]
    public void ABackgroundLaunchOrAnInstalledServiceSkipsTheBackgroundTourStep( bool daemonMode, bool installed )
    {
        using var daemon = new Daemon( launch: daemonMode ? ["--daemon"] : ["--active"],
            backgroundSetup: _ => throw new InvalidOperationException( "unexpected setup" ) );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );

        daemon.Handle( new OnboardingFound( new( ) { Step = 5 }, installed, installed, installed ? "Super+G" : null ) );

        Assert.Equal( "Wayscriber is ready", BackgroundCard( daemon )!.Title );
    }

    [Fact]
    public void NoRemembersTheAnswerAndOffersSettingsWithoutStartingSetup( )
    {
        using var daemon = new Daemon( launch: ["--active"],
            backgroundSetup: _ => throw new InvalidOperationException( "unexpected setup" ) );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.Handle( new OnboardingFound( new( ) { Step = 5 } ) );
        daemon.Run( daemon.Controller.Handle( new KeyEvent( 0, KeyCode.N, "", true, false, Modifiers.None ) ) );

        Assert.Equal( "Wayscriber is ready", BackgroundCard( daemon )!.Title );
        Assert.Contains( "Settings › Background", BackgroundMessage( daemon ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ADisabledDaemonReportsTheRequiredSettingBeforeAnySetup( bool chinese )
    {
        var calls = 0;
        using var daemon = new Daemon( launch: ["--active"], language: chinese ? "zh-CN" : "en",
            prepare: ( _, store ) => Assert.True( store.Save( store.Load( ).Config with { Daemon = new( ) { Enabled = false } } ).Success ),
            backgroundSetup: _ =>
            {
                calls++;

                return Task.FromResult( new SetupResult( SetupResultKind.Installed ) );
            } );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.Handle( new OnboardingFound( new( ) { Step = 5 } ) );
        daemon.Run( daemon.Controller.Handle( new KeyEvent( 0, KeyCode.Y, "", true, false, Modifiers.None ) ) );

        Assert.Equal( 0, calls );
        Assert.Contains( chinese ? "守护进程模式已禁用" : "Daemon mode is disabled", BackgroundMessage( daemon ) );
    }

    private static TourCardVisual? BackgroundCard( Daemon daemon ) => daemon.Controller
        .Build( )
        .Select( node => node.Payload )
        .OfType<TourCardVisual>( )
        .SingleOrDefault( );

    private static string? BackgroundMessage( Daemon daemon ) => daemon.Controller
        .Build( )
        .Where( node => node.Key.Owner is "background-mode-toast:label" or "result-settings:label" )
        .Select( node => (( WidgetVisual ) node.Payload).Label )
        .SingleOrDefault( );
}
