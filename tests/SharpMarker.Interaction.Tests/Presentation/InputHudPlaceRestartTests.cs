using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class InputHudPlaceRestartTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "wayscriber-hud-place-" ).FullName;

    private AppPaths Paths => new( _root, _root, _root, _root );

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void AChosenPlaceSurvivesRestartAndUnrelatedReloadButAnAuthoredEditWins( bool fromGrid )
    {
        var config = new AppConfig { Toolbar = new( ) { RememberState = false } };
        var store = new UiPreferencesStore( Paths, config.Toolbar, overlayConfig: config );
        store.Load( );
        var s = Scenario.Start( config );
        var outcome = fromGrid ? s.App.Widgets.ToolbarPreference( "hud-place:TopRight" ) : s.App.Execute( CommandNames.CycleInputHudPosition );
        var chosen = fromGrid ? InputHudPosition.TopRight : InputHudPosition.BottomLeft;
        var effect = Assert.Single( outcome.Effects.OfType<SaveOverlayPreferences>( ) );
        Assert.True( store.PrepareSave( overlay: effect.Preferences )( ).Success );

        var restartedStore = new UiPreferencesStore( Paths, config.Toolbar, overlayConfig: config );
        var restarted = Scenario.Start( config );
        restarted.App.ConfigureOverlayPreferences( restartedStore.Load( ).Overlay );
        Assert.Equal( chosen, restarted.App.State.InputHudOptions.Position );
        Assert.False( File.Exists( Paths.Config ) );

        var unrelated = config with { InputHud = config.InputHud with { FontSize = 24 } };
        restartedStore.Reconfigure( unrelated );
        restarted.App.ApplyConfiguration( unrelated );
        Assert.Equal( unrelated.InputHud with { Position = chosen }, restarted.App.State.InputHudOptions );

        var edited = config with { InputHud = config.InputHud with { Position = InputHudPosition.TopCenter } };
        Assert.Empty( restartedStore.Reconfigure( edited ).Overlay.Values );
        var effects = restarted.App.ApplyConfiguration( edited ).Effects;
        Assert.Equal( InputHudPosition.TopCenter, restarted.App.State.InputHudOptions.Position );
        Assert.Empty( Assert.Single( effects.OfType<SaveOverlayPreferences>( ) ).Preferences.Values );
    }

    [Fact]
    public void UnknownPlacesAreDiscardedInsteadOfReachingLayout( )
    {
        var config = new AppConfig( );
        var preferences = new OverlayPreferences( ).With( OverlayPreference.InputHudPosition, config, ( InputHudPosition ) int.MaxValue );
        var s = Scenario.Start( config );
        s.App.ConfigureOverlayPreferences( preferences );
        Assert.Equal( InputHudPosition.BottomCenter, s.App.State.InputHudOptions.Position );
        Assert.Empty( s.App.Widgets.ToolbarPreference( "hud-place:" + int.MaxValue ).Effects );
        Assert.Equal( InputHudPosition.BottomCenter, s.App.State.InputHudOptions.Position );
    }

    public void Dispose( ) => Directory.Delete( _root, true );
}
