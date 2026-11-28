using System.Text.Json.Nodes;

namespace SharpMarker.Config.Tests;

/// <summary>
/// Only schema 2 of ui.json is read. An earlier schema came only from builds before Wayscriber 1.0, so such a file counts as absent and
/// the next save replaces it.
/// </summary>
public sealed class UiPreferencesSchemaTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-next-ui-schema-" ).FullName;

    private AppPaths Paths => new( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root, Path.Combine( _root, "data" ) );

    [Fact]
    public void AnEarlierSchemaStartsFromTheAuthoredToolbarAndTheNextSaveWritesSchemaTwo( )
    {
        Assert.True( new UiPreferencesStore( Paths, new( ) ).Save( new( ) { PositionX = 0.25f } )
            .Success );

        Assert.Equal( 2, SchemaVersion( ) );
        Assert.Equal( 0.25f, new UiPreferencesStore( Paths, new( ) ).Load( ).Toolbar.PositionX );

        var earlier = JsonNode.Parse( File.ReadAllText( Paths.Ui ) )!;
        earlier["schemaVersion"] = 1;
        File.WriteAllText( Paths.Ui, earlier.ToJsonString( ) );

        var store = new UiPreferencesStore( Paths, new( ) );
        var loaded = store.Load( );

        Assert.False( loaded.Restored );
        Assert.Null( loaded.Error );
        Assert.NotEqual( 0.25f, loaded.Toolbar.PositionX );

        Assert.True( store.Save( new( ) { PositionX = 0.5f } )
            .Success );

        Assert.Equal( 2, SchemaVersion( ) );
        Assert.Equal( 0.5f, new UiPreferencesStore( Paths, new( ) ).Load( ).Toolbar.PositionX );
    }

    private int SchemaVersion( ) => JsonNode.Parse( File.ReadAllText( Paths.Ui ) )!["schemaVersion"]!.GetValue<int>( );

    public void Dispose( ) => Directory.Delete( _root, true );
}
