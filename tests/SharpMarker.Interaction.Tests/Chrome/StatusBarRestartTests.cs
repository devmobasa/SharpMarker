using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class StatusBarRestartTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "wayscriber-status-restart-" ).FullName;

    private AppPaths Paths => new( _root, _root, _root, _root );

    public static TheoryData<string> Choices =>
    [
        "status-item:active_output", "status-item:selection_info", "status-item:board", "status-item:page", "status-item:color", "status-item:tool",
        "status-item:size", "status-item:context_indicators", "status-item:toolbar_hint", "status-item:help", "status-item:about", "status:interactive",
        "status-position:TopRight", "palette_zoom_position"
    ];

    [Theory]
    [MemberData( nameof( Choices ) )]
    public void EveryChoiceSurvivesDiskRestartWithoutToolbarMemoryAndAnAuthoredSeedEditRetiresIt( string command )
    {
        var config = new AppConfig { Toolbar = new( ) { RememberState = false } };
        var store = new UiPreferencesStore( Paths, config.Toolbar, overlayConfig: config );
        store.Load( );
        var s = Scenario.Start( config );
        SaveOverlayPreferences effect;
        if ( command == PaletteCommandNames.ZoomPosition )
        {
            s
                .Command( command )
                .Key( TestKeys.Home )
                .Key( TestKeys.Enter );

            effect = Assert.Single( s.Effects.OfType<SaveOverlayPreferences>( ) );
        }
        else
        {
            var outcome = s.App.Widgets.ToolbarPreference( command );
            effect = Assert.Single( outcome.Effects.OfType<SaveOverlayPreferences>( ) );
        }

        Assert.True( store.PrepareSave( overlay: effect.Preferences )( ).Success );
        var chosen = s.App.State.StatusBarOptions;

        var restartedStore = new UiPreferencesStore( Paths, config.Toolbar, overlayConfig: config );
        var loaded = restartedStore.Load( );
        var restarted = Scenario.Start( config );
        restarted.App.ConfigureOverlayPreferences( loaded.Overlay );
        Assert.Equal( chosen, restarted.App.State.StatusBarOptions );
        Assert.False( File.Exists( Paths.Config ) );

        var edited = config with { Overlay = chosen };
        var changed = restartedStore.Reconfigure( edited );
        Assert.Empty( changed.Overlay.Values );
        Assert.True( restartedStore.PrepareSave( )( ).Success );
        var reverted = new UiPreferencesStore( Paths, config.Toolbar, overlayConfig: config ).Load( );
        var fresh = Scenario.Start( config );
        fresh.App.ConfigureOverlayPreferences( reverted.Overlay );
        Assert.Equal( config.Overlay, fresh.App.State.StatusBarOptions );
    }

    [Fact]
    public void UnknownPositionOverridesAreDiscardedInsteadOfReachingLayout( )
    {
        var config = new AppConfig( );
        var preferences = new OverlayPreferences( ).With( OverlayPreference.StatusPosition, config, ( BadgePosition ) int.MaxValue );
        var s = Scenario.Start( config );
        s.App.ConfigureOverlayPreferences( preferences );
        Assert.Equal( BadgePosition.BottomLeft, s.App.State.StatusBarOptions.StatusBarPosition );
    }

    public void Dispose( ) => Directory.Delete( _root, true );
}
