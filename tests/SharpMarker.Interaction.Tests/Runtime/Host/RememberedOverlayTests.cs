using SharpMarker.Config;
using SharpMarker.TestSupport;
using SharpMarker.Interaction.Names;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Tests;

/// <summary>Commands write through to ui.json, and a new runtime restores only choices whose authored seed still matches.</summary>
public sealed class RememberedOverlayTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-next-overlay-restart-" ).FullName;

    private AppPaths Paths => new( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root, Path.Combine( _root, "data" ) );

    [Theory]
    [InlineData( CommandNames.ToggleStatusBar, true )]
    [InlineData( CommandNames.ToggleStatusBar, false )]
    [InlineData( CommandNames.ToggleFloatingBadge, true )]
    [InlineData( CommandNames.ToggleFloatingBadge, false )]
    [InlineData( CommandNames.ToggleZoomChip, true )]
    [InlineData( CommandNames.ToggleZoomChip, false )]
    [InlineData( CommandNames.ToggleInputHud, true )]
    [InlineData( CommandNames.ToggleInputHud, false )]
    [InlineData( CommandNames.ToggleInputHud, true, true )]
    [InlineData( CommandNames.ToggleInputHud, false, true )]
    [InlineData( CommandNames.ToggleClickHighlights, true )]
    [InlineData( CommandNames.ToggleClickHighlights, false )]
    [InlineData( CommandNames.ToggleClickHighlights, true, true )]
    [InlineData( CommandNames.ToggleClickHighlights, false, true )]
    [InlineData( PresetNoticeNames.Command, true, true )]
    [InlineData( PresetNoticeNames.Command, false, true )]
    public void EachToggleSurvivesRestartAndUnrelatedReloadButAnAuthoredEditWins( string command, bool seed, bool fromSettings = false )
    {
        var config = Configuration( seed );
        var store = Store( config );
        var scenario = Start( config, store );
        Assert.Equal( seed, IsOn( scenario, command ) );
        if ( fromSettings )
        {
            scenario.App.OpenToolbarMenu( TokenNames.Settings, new( 300, 50, 340, 84 ) );
            var id = command == PresetNoticeNames.Command ? "preset-toasts" : scenario.App.Commands.Get( command ).Id.Value;
            ToolbarGridSupport.Click( scenario, id );
        }
        else
        {
            Toggle( scenario, command );
        }

        Assert.Equal( !seed, IsOn( scenario, command ) );
        Assert.Single( scenario.Effects.OfType<SaveOverlayPreferences>( ) );
        SaveEffects( store, scenario );

        var restartedStore = Store( config );
        var restarted = Start( config, restartedStore );
        Assert.Equal( !seed, IsOn( restarted, command ) );
        var unrelated = config with
        {
            Drawing = config.Drawing with { FontSize = 32 },
            InputHud = config.InputHud with { FadeMs = 0, FontSize = 24, ShowBareModifiers = true },
            ClickHighlight = config.ClickHighlight with { Radius = 160, OutlineColor = "#12345678", UsePenColor = true }
        };
        Reload( restarted, restartedStore, unrelated );
        Assert.Equal( !seed, IsOn( restarted, command ) );
        Assert.Equal( !seed, IsOn( Start( unrelated, Store( unrelated ) ), command ) );

        var edited = Configuration( !seed );
        Reload( restarted, restartedStore, edited );
        Assert.Equal( !seed, IsOn( restarted, command ) );
        Assert.Equal( !seed, IsOn( Start( edited, Store( edited ) ), command ) );
        Reload( restarted, restartedStore, config );
        Assert.Equal( seed, IsOn( restarted, command ) );
        Assert.Equal( seed, IsOn( Start( config, Store( config ) ), command ) );
        Assert.False( File.Exists( Paths.Config ) );
        Assert.Empty( restarted.Effects.OfType<SaveSession>( ) );
    }

    [Theory]
    [InlineData( CommandNames.ToggleStatusBar )]
    [InlineData( CommandNames.ToggleFloatingBadge )]
    [InlineData( CommandNames.ToggleZoomChip )]
    [InlineData( CommandNames.ToggleInputHud )]
    [InlineData( CommandNames.ToggleClickHighlights )]
    [InlineData( PresetNoticeNames.Command )]
    public void EditingTheAuthoredSeedWhileStoppedDropsTheChoicePermanently( string command )
    {
        var config = Configuration( true );
        var store = Store( config );
        var scenario = Start( config, store );
        Toggle( scenario, command );
        SaveEffects( store, scenario );
        var edited = Configuration( false );
        var editedStore = Store( edited );
        var restarted = Start( edited, editedStore );
        Assert.False( IsOn( restarted, command ) );
        Assert.True( editedStore.PrepareSave( )( ).Success );
        Assert.True( IsOn( Start( config, Store( config ) ), command ) );
    }

    [Theory]
    [InlineData( CommandNames.ToggleStatusBar )]
    [InlineData( CommandNames.ToggleFloatingBadge )]
    [InlineData( CommandNames.ToggleZoomChip )]
    [InlineData( CommandNames.ToggleInputHud )]
    [InlineData( CommandNames.ToggleClickHighlights )]
    [InlineData( PresetNoticeNames.Command )]
    public void TogglingBackToTheAuthoredValueRemovesTheSavedOverride( string command )
    {
        var config = Configuration( true );
        var store = Store( config );
        var scenario = Start( config, store );
        Toggle( scenario, command );
        SaveEffects( store, scenario );
        scenario.Effects.Clear( );
        Toggle( scenario, command );
        SaveEffects( store, scenario );
        Assert.Empty( Store( config ).Load( ).Overlay.Values );
        Assert.True( IsOn( Start( config, Store( config ) ), command ) );
    }

    [Theory]
    [InlineData( CommandNames.TogglePresenterMode )]
    [InlineData( CommandNames.ToggleFocusMode )]
    public void TemporaryChromeModesDoNotSaveButTheStatusCommandThatLeavesThemDoes( string mode )
    {
        var config = Configuration( false );
        var store = Store( config );
        var scenario = Start( config, store ).Command( mode );
        Assert.Empty( scenario.Effects.OfType<SaveOverlayPreferences>( ) );
        scenario.Command( CommandNames.ToggleStatusBar );
        Assert.True( scenario.App.State.StatusVisible );
        SaveEffects( store, scenario );
        Assert.True( Start( config, Store( config ) ).App.State.StatusVisible );
    }

    private Scenario Start( AppConfig config, UiPreferencesStore store )
    {
        var loaded = store.Load( );
        // Tall enough that the Settings pane lists every row without scrolling, so a test clicks any of them.
        var scenario = Scenario.Start( config, size: new( 800, 900 ) );
        scenario.App.ConfigureToolbar( loaded.Toolbar );
        scenario.App.ConfigureOverlayPreferences( loaded.Overlay );
        if ( loaded.NeedsSave )
        {
            Assert.True( store.PrepareSave( )( ).Success );
        }

        return scenario;
    }

    private static void Reload( Scenario scenario, UiPreferencesStore store, AppConfig config )
    {
        var loaded = store.Reconfigure( config );
        scenario.Effects.Clear( );
        scenario.Effects.AddRange( scenario.App.ApplyConfiguration( config ).Effects );
        scenario.App.ConfigureToolbar( loaded.Toolbar );
        SaveEffects( store, scenario );
        Assert.True( store.PrepareSave( )( ).Success );
    }

    private static void SaveEffects( UiPreferencesStore store, Scenario scenario )
    {
        foreach ( var effect in scenario.Effects.OfType<SaveOverlayPreferences>( ) )
        {
            Assert.True( store.PrepareSave( overlay: effect.Preferences )( ).Success );
        }

        Assert.Empty( scenario.Effects.OfType<SaveConfiguration>( ) );
    }

    private static void Toggle( Scenario scenario, string command )
    {
        if ( command == PresetNoticeNames.Command )
        {
            scenario.Effects.AddRange( scenario.App.Widgets.ToolbarPreference( command ).Effects );

            return;
        }

        scenario.Command( command );
    }

    private static bool IsOn( Scenario scenario, string command ) => command switch
    {
        PresetNoticeNames.Command => scenario.App.State.StyleLibrary.PresetToasts,
        CommandNames.ToggleStatusBar => scenario.App.State.StatusVisible,
        _ => scenario.App.Widgets.IsChecked( command )
    };

    private static AppConfig Configuration( bool seed ) => new( )
    {
        Toolbar = new( ) { RememberState = false, ShowPresetToasts = seed },
        Overlay = new( ) { ShowStatusBar = seed, ShowFloatingBadge = seed, ShowZoomPill = seed },
        InputHud = new( ) { Enabled = seed },
        ClickHighlight = new( ) { Enabled = seed }
    };

    private UiPreferencesStore Store( AppConfig config ) => new( Paths, config.Toolbar, overlayConfig: config );

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
