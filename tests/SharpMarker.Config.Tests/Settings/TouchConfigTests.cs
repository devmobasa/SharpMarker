using System.Text.Json;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class TouchConfigTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-touch-config-" );

    public void Dispose( ) => _root.Delete( true );

    [Fact]
    public void MissingTouchKeepsTheRolloutUntouchedAndTheDocumentedDefaults( )
    {
        var store = Store( );
        File.WriteAllText( store.WritePath, "{}" );
        var loaded = store.Load( );

        Assert.Empty( loaded.Issues );
        Assert.Null( loaded.Config.Touch.Gestures );
        Assert.True( loaded.Config.Touch.TouchpadPinch );
        Assert.True( loaded.Config.Touch.TwoFingerTapUndo );
        Assert.False( loaded.Config.Touch.ThreeFingerTapRedo );
        Assert.Equal( FingerDrawing.UnlessPenNearby, loaded.Config.Touch.FingerDrawing );
    }

    [Theory]
    [InlineData( null )]
    [InlineData( false )]
    [InlineData( true )]
    public async Task SaveAndReloadPreserveUntouchedNullAndExplicitChoices( bool? choice )
    {
        var document = new ConfigurationDocument( Store( ) );
        await document.LoadAsync( );
        document.Update( config => config with
        {
            Touch = new( )
            {
                Gestures = choice,
                FingerDrawing = FingerDrawing.Never,
                TwoFingerTapUndo = false,
                ThreeFingerTapRedo = true,
                TouchpadPinch = false
            },
            Overlay = config.Overlay with { ShowStatusBar = false }
        } );

        Assert.True( await document.SaveAsync( ) );
        using var saved = JsonDocument.Parse( File.ReadAllText( Store( ).WritePath ) );
        var touch = saved.RootElement.GetProperty( "touch" );
        Assert.Equal( choice, touch.GetProperty( "gestures" ).Deserialize<bool?>( ) );
        Assert.Equal( "never", touch.GetProperty( "fingerDrawing" ).GetString( ) );
        Assert.False( touch.GetProperty( "twoFingerTapUndo" ).GetBoolean( ) );
        Assert.True( touch.GetProperty( "threeFingerTapRedo" ).GetBoolean( ) );
        Assert.False( touch.GetProperty( "touchpadPinch" ).GetBoolean( ) );

        await document.ReloadAsync( );
        Assert.Equal( choice, document.Config.Touch.Gestures );
        Assert.Equal( FingerDrawing.Never, document.Config.Touch.FingerDrawing );
        Assert.False( document.Config.Touch.TwoFingerTapUndo );
        Assert.True( document.Config.Touch.ThreeFingerTapRedo );
        Assert.False( document.Config.Touch.TouchpadPinch );
    }

    [Theory]
    [InlineData( "always", FingerDrawing.Always, false )]
    [InlineData( "unlessPenNearby", FingerDrawing.UnlessPenNearby, false )]
    [InlineData( "never", FingerDrawing.Never, false )]
    [InlineData( "unknown", FingerDrawing.UnlessPenNearby, true )]
    public void FingerDrawingLoadsNamedModesAndReportsUnknownValues( string value, FingerDrawing expected, bool issue )
    {
        var store = Store( );
        File.WriteAllText( store.WritePath, "{\"touch\":{\"fingerDrawing\":\"" + value + "\"}}" );
        var loaded = store.Load( );

        Assert.Equal( expected, loaded.Config.Touch.FingerDrawing );
        Assert.Equal( issue, loaded.Issues.Any( found => found is { Key: "touch.fingerDrawing", Error: SettingsError.InvalidValue } ) );
        using var written = JsonDocument.Parse( ConfigurationStore.Format( loaded.Config ) );
        Assert.Equal( issue ? "unlessPenNearby" : value, written.RootElement.GetProperty( "touch" ).GetProperty( "fingerDrawing" ).GetString( ) );
    }

    [Theory]
    [InlineData( "\"0\"" )]
    [InlineData( "\"always,never\"" )]
    [InlineData( "\"Always\"" )]
    [InlineData( "\"UnlessPenNearby\"" )]
    [InlineData( "\"NEVER\"" )]
    [InlineData( "0" )]
    [InlineData( "99" )]
    public void InvalidAuthoredFingerDrawingIsReportedAndUsesTheDefault( string authored )
    {
        var store = Store( );
        File.WriteAllText( store.WritePath, "{\"touch\":{\"fingerDrawing\":" + authored + "}}" );
        var loaded = store.Load( );

        Assert.Equal( FingerDrawing.UnlessPenNearby, loaded.Config.Touch.FingerDrawing );
        Assert.Contains( loaded.Issues, found => found is { Key: "touch.fingerDrawing", Error: SettingsError.InvalidValue } );
    }

    [Fact]
    public void SharedKeysAndWireValuesKeepTheirStoredSpelling( )
    {
        Assert.Equal( "touch", TouchNames.Section );
        Assert.Equal( "gestures", TouchNames.Gestures );
        Assert.Equal( "twoFingerTapUndo", TouchNames.TwoFingerTapUndo );
        Assert.Equal( "threeFingerTapRedo", TouchNames.ThreeFingerTapRedo );
        Assert.Equal( "fingerDrawing", TouchNames.FingerDrawing );
        Assert.Equal( "touch.gestures", TouchNames.GesturesPath );
        Assert.Equal( "touch.twoFingerTapUndo", TouchNames.TwoFingerTapUndoPath );
        Assert.Equal( "touch.threeFingerTapRedo", TouchNames.ThreeFingerTapRedoPath );
        Assert.Equal( "touch.fingerDrawing", TouchNames.FingerDrawingPath );
        Assert.Equal( "always", TouchNames.Always );
        Assert.Equal( "unlessPenNearby", TouchNames.UnlessPenNearby );
        Assert.Equal( "never", TouchNames.Never );
        Assert.Equal( FingerDrawing.UnlessPenNearby, new TouchConfig { FingerDrawing = ( FingerDrawing ) 99 }.Normalize( ).FingerDrawing );
    }

    private ConfigurationStore Store( )
    {
        var store = new ConfigurationStore( new AppPaths( _root.FullName, _root.FullName, _root.FullName, _root.FullName ) );
        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );

        return store;
    }
}
