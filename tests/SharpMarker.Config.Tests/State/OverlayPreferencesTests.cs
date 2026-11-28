using System.Text.Json;
using System.Text.Json.Nodes;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class OverlayPreferencesTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-next-overlay-preferences-" ).FullName;

    private AppPaths Paths => new( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root, Path.Combine( _root, "data" ) );

    [Fact]
    public void OverlayChoicesRoundTripWithTheirSeedsBesideTheToolbar( )
    {
        var config = new AppConfig( );
        var store = Store( config );
        store.Load( );
        var overlay = new OverlayPreferences( )
            .With( OverlayPreference.StatusBar, config, false )
            .With( OverlayPreference.FloatingBadge, config, false )
            .With( OverlayPreference.ZoomPill, config, false )
            .With( OverlayPreference.InputHud, config, true )
            .With( OverlayPreference.ClickHighlights, config, true )
            .With( OverlayPreference.ToolbarPresetToasts, config, false );

        Assert.True( store.PrepareSave( config.Toolbar with { PositionX = 0.75f }, overlay )( ).Success );
        var restored = Store( config ).Load( );
        Assert.True( restored.Restored );
        Assert.Equal( 0.75f, restored.Toolbar.PositionX );
        Assert.False( restored.Overlay.Get( OverlayPreference.StatusBar, config ) );
        Assert.False( restored.Overlay.Get( OverlayPreference.FloatingBadge, config ) );
        Assert.False( restored.Overlay.Get( OverlayPreference.ZoomPill, config ) );
        Assert.True( restored.Overlay.Get( OverlayPreference.InputHud, config ) );
        Assert.True( restored.Overlay.Get( OverlayPreference.ClickHighlights, config ) );
        Assert.False( restored.Overlay.Get( OverlayPreference.ToolbarPresetToasts, config ) );

        using var json = JsonDocument.Parse( File.ReadAllBytes( Paths.Ui ) );
        Assert.Equal( 2, json.RootElement.GetProperty( "schemaVersion" ).GetInt32( ) );
        var entries = json.RootElement.GetProperty( "overlay" ).GetProperty( "values" );
        Assert.True( entries.GetProperty( "statusBar" ).GetProperty( "seed" ).GetBoolean( ) );
        Assert.False( entries.GetProperty( "statusBar" ).GetProperty( "value" ).GetBoolean( ) );
        Assert.False( entries.GetProperty( "clickHighlights" ).GetProperty( "seed" ).GetBoolean( ) );
        Assert.True( entries.GetProperty( "clickHighlights" ).GetProperty( "value" ).GetBoolean( ) );
        Assert.True( entries.GetProperty( "toolbarPresetToasts" ).GetProperty( "seed" ).GetBoolean( ) );
        Assert.False( entries.GetProperty( "toolbarPresetToasts" ).GetProperty( "value" ).GetBoolean( ) );
        Assert.False( File.Exists( Paths.Config ) );
    }

    [Fact]
    public void ReconcileDropsMismatchedSeedsAndRedundantChoicesWithoutDroppingOtherValues( )
    {
        var config = new AppConfig( );
        var store = Store( config );
        var overlay = new OverlayPreferences( )
            .With( OverlayPreference.StatusBar, config, false )
            .With( OverlayPreference.InputHud, config, true );

        Assert.True( store.PrepareSave( overlay: overlay )( ).Success );
        var json = JsonNode.Parse( File.ReadAllBytes( Paths.Ui ) )!;
        json["overlay"]!["values"]!["zoomPill"] = new JsonObject { ["seed"] = true, ["value"] = true };
        json["overlay"]!["values"]!["floatingBadge"] = new JsonObject { ["seed"] = "invalid", ["value"] = false };
        File.WriteAllText( Paths.Ui, json.ToJsonString( ) );
        var changed = config with { Overlay = config.Overlay with { ShowStatusBar = false } };
        var changedStore = Store( changed );
        var loaded = changedStore.Load( );
        Assert.True( loaded.NeedsSave );
        Assert.Single( loaded.Overlay.Values );
        Assert.True( loaded.Overlay.Get( OverlayPreference.InputHud, changed ) );
        Assert.True( changedStore.PrepareSave( )( ).Success );
        var reverted = Store( config ).Load( );
        Assert.True( reverted.Overlay.Get( OverlayPreference.StatusBar, config ) );
        Assert.Single( reverted.Overlay.Values );

        var cleared = reverted.Overlay.With( OverlayPreference.InputHud, config, false );
        Assert.Empty( cleared.Values );
    }

    [Fact]
    public void PendingToolbarAndOverlayWritesKeepBothChoicesAcrossUnrelatedReloads( )
    {
        var config = new AppConfig( );
        var store = Store( config );
        store.Load( );
        var toolbarWrite = store.PrepareSave( config.Toolbar with { PositionX = 0.75f } );
        var overlay = new OverlayPreferences( ).With( OverlayPreference.InputHud, config, true );
        var overlayWrite = store.PrepareSave( overlay: overlay );
        var changed = config with { Drawing = config.Drawing with { FontSize = 32 } };
        var reloaded = store.Reconfigure( changed );
        Assert.Equal( 0.75f, reloaded.Toolbar.PositionX );
        Assert.True( reloaded.Overlay.Get( OverlayPreference.InputHud, changed ) );
        var reloadWrite = store.PrepareSave( );
        Assert.False( File.Exists( Paths.Ui ) );
        Assert.True( toolbarWrite( ).Success );
        Assert.True( overlayWrite( ).Success );
        Assert.True( reloadWrite( ).Success );
        var restored = Store( changed ).Load( );
        Assert.Equal( 0.75f, restored.Toolbar.PositionX );
        Assert.True( restored.Overlay.Get( OverlayPreference.InputHud, changed ) );
    }

    [Fact]
    public void DisablingToolbarMemoryKeepsOverlayChoicesAndDiscardsOnlyTheToolbar( )
    {
        var config = new AppConfig( );
        var store = Store( config );
        var overlay = new OverlayPreferences( ).With( OverlayPreference.InputHud, config, true );
        Assert.True( store.PrepareSave( config.Toolbar with { PositionX = 0.75f }, overlay )( ).Success );
        var disabled = config with { Toolbar = config.Toolbar with { RememberState = false } };
        var reloaded = store.Reconfigure( disabled );
        Assert.False( reloaded.Restored );
        Assert.Equal( 0.5f, reloaded.Toolbar.PositionX );
        Assert.True( store.PrepareSave( )( ).Success );
        var restored = Store( disabled ).Load( );
        Assert.True( restored.Overlay.Get( OverlayPreference.InputHud, disabled ) );
        Assert.True( File.Exists( Paths.Ui ) );
        store.Reconfigure( config );
        Assert.True( store.PrepareSave( overlay: new( ) )( ).Success );
        Assert.Equal( 0.5f, Store( config ).Load( ).Toolbar.PositionX );
    }

    [Theory]
    [InlineData( "{", SettingsError.InvalidJson )]
    [InlineData( "{\"schemaVersion\":2,\"baseFingerprint\":\"x\",\"toolbar\":null}", SettingsError.InvalidJson )]
    [InlineData( "{\"schemaVersion\":3}", SettingsError.UnsupportedSchema )]
    public void CorruptOrFutureFilesFallBackWithoutLosingTheFile( string json, SettingsError error )
    {
        Directory.CreateDirectory( Paths.StateDirectory );
        File.WriteAllText( Paths.Ui, json );
        var store = Store( new( ) );
        var loaded = store.Load( );
        Assert.Equal( error, loaded.Error );
        Assert.Empty( loaded.Overlay.Values );
        Assert.False( loaded.Restored );
        Assert.Equal( json, File.ReadAllText( Paths.Ui ) );
        if ( error == SettingsError.UnsupportedSchema )
        {
            Assert.Equal( error, store.PrepareSave( overlay: new( ) )( ).Error );
            Assert.Equal( json, File.ReadAllText( Paths.Ui ) );
        }
    }

    private UiPreferencesStore Store( AppConfig config ) => new( Paths, config.Toolbar, overlayConfig: config );

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
