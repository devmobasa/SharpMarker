using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.Services.Styles;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ConfiguratorTests
{
    [Theory]
    [InlineData( typeof( LaunchConfigurator ) )]
    [InlineData( typeof( LaunchAbout ) )]
    public void CompanionEffectsUseDedicatedHandlers( Type effect ) =>
        Assert.Equal( "Companion", PreviewEffectExecutor.Coverage[effect].Handler.ToString( ) );

    [AvaloniaFact]
    public async Task ExternalSettingsReloadWhileHiddenWithoutChangingTheDrawing( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        var seed = new PreviewProfile( directory.Root );
        seed.Load( );
        seed.PrepareConfig( new( ) { Session = new( ) { Save = false } } )( );
        await panel.InitializeRecoveryAsync( );
        session.AddTestScene( );
        var snapshot = session.Snapshot;
        var paths = AppPaths.ForProfile( directory.Root );
        var store = new ConfigurationStore( paths );
        store.Load( );
        Assert.True( store.Save( new AppConfig( ) { Toolbar = new( ) { PositionY = 0.23f }, Session = new( ) { Save = false } } ).Success );

        var deadline = DateTime.UtcNow.AddSeconds( WaitTimes.TimeoutSeconds );
        while ( session.Controller.State.Toolbar.PositionY != 0.23f && DateTime.UtcNow < deadline )
        {
            await Task.Delay( WaitTimes.PollMilliseconds, TestContext.Current.CancellationToken );
        }

        Assert.Equal( 0.23f, session.Controller.State.Toolbar.PositionY );
        Assert.Same( snapshot.Document, session.Snapshot.Document );
        Assert.Same( snapshot.Histories, session.Snapshot.Histories );
        Assert.False( panel.IsInkVisible );
    }

    [AvaloniaFact]
    public async Task ExternalUiAndStylePublicationsReloadAndDisposalRetiresTheWatcher( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var seed = new PreviewProfile( directory.Root );
        seed.Load( );
        seed.PrepareConfig( new( ) { Session = new( ) { Save = false } } )( );

        using var session = new PreviewSession( );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        await panel.InitializeRecoveryAsync( );
        var external = new PreviewProfile( directory.Root );
        var current = external.Load( );
        var styles = StyleLibrary.BuiltIns;
        styles = styles with { Presets = styles.Presets.SetItem( 0, styles.Presets[0] with { Name = "External" } ) };
        external.PrepareStyles( styles )( );
        external.PrepareToolbar( current.Toolbar with { PositionY = 0.37f } )( );

        var deadline = DateTime.UtcNow.AddSeconds( WaitTimes.TimeoutSeconds );
        while ( !HasExternalPreferences( session ) && DateTime.UtcNow < deadline )
        {
            await Task.Delay( WaitTimes.PollMilliseconds, TestContext.Current.CancellationToken );
        }

        Assert.True( HasExternalPreferences( session ) );
        panel.Dispose( );
        var stopped = session.Preferences;
        external.Load( );
        external.PrepareToolbar( current.Toolbar with { PositionY = 0.41f } )( );
        await panel.ReloadProfileAsync( );
        Assert.Same( stopped, session.Preferences );
    }

    private static bool HasExternalPreferences( PreviewSession session ) =>
        session.Controller.State.Toolbar.PositionY == 0.37f && session.Preferences.Styles.Presets[0].Name == "External";

    private static class WaitTimes
    {
        internal const int TimeoutSeconds = 5;

        internal const int PollMilliseconds = 20;
    }
}
