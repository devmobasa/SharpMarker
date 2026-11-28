using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

/// <summary>Per-layout toolbar overrides in config.json and ui.json: loading, issues and saving.</summary>
public sealed class ToolbarLayoutOverridesFileTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-next-layout-overrides-" ).FullName;

    private AppPaths Paths => new( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root, Path.Combine( _root, "data" ) );

    public void Dispose( ) => Directory.Delete( _root, recursive: true );

    private ConfigurationStore Write( string json )
    {
        var store = new ConfigurationStore( Paths );
        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
        File.WriteAllText( store.WritePath, json );

        return store;
    }

    [Fact]
    public void ConfigJsonOverridesLoadAndSaveWithoutInventingFields( )
    {
        var store = Write( """{"toolbar":{"layoutOverrides":{"simple":{"presets":false,"hiddenItems":["pen","pen"]},"advanced":{"useIcons":true}}}}""" );

        var result = store.Load( );
        var overrides = result.Config.Toolbar.LayoutOverrides!;

        Assert.Empty( result.Issues );
        Assert.False( overrides.Simple!.Presets );
        Assert.Equal( ["pen"], overrides.Simple.HiddenItems!.Value );
        Assert.True( overrides.Advanced!.UseIcons );
        Assert.Null( overrides.Regular );
        Assert.True( store.Save( result.Config )
            .Success );

        var saved = JsonNode.Parse( File.ReadAllText( store.WritePath ) )!["toolbar"]!["layoutOverrides"]!;

        Assert.Equal( """{"simple":{"presets":false,"hiddenItems":["pen"]},"advanced":{"useIcons":true}}""", saved.ToJsonString( ) );
    }

    [Fact]
    public void EmptyAuthoredOverridesStayInTheFileButNotInEffectiveConfigurationOutput( )
    {
        const string original = """{"toolbar":{"layoutOverrides":{"simple":{},"regular":null},"layout":"Simple"}}""";
        var store = Write( original );

        var result = store.Load( );

        Assert.Empty( result.Issues );
        Assert.True( store.Save( result.Config )
            .Success );

        Assert.Equal( original, File.ReadAllText( store.WritePath ) );
        Assert.DoesNotContain( "layoutOverrides", ConfigurationStore.Format( result.Config ), StringComparison.Ordinal );
        Assert.Null( new ConfigurationStore( Paths ).Load( )
            .Config.Toolbar.LayoutOverrides );
    }

    [Fact]
    public void AnUnknownLayoutKeyIsReportedLikeAnyUnknownKeyAndTheKnownOnesSurvive( )
    {
        const string json = """
                            {"toolbar":{"layoutOverrides":{"expert":{"presets":false},"simple":{"presets":false,"colour":true},"regular":{"quickColors":"no"}}}}
                            """;
        var store = Write( json );

        var result = store.Load( );

        Assert.Equal( ["toolbar.layoutOverrides.expert", "toolbar.layoutOverrides.simple.colour", "toolbar.layoutOverrides.regular.quickColors"],
            result.Issues.Select( issue => issue.Key ) );

        Assert.Equal( [SettingsError.UnknownKey, SettingsError.UnknownKey, SettingsError.InvalidValue], result.Issues.Select( issue => issue.Error ) );
        Assert.False( result.Config.Toolbar.LayoutOverrides!.Simple!.Presets );
        Assert.Null( result.Config.Toolbar.LayoutOverrides.Regular );
    }

    [Fact]
    public void OverridesChangedOnTheOverlayArePersistedAndRestored( )
    {
        var authored = new ToolbarConfig( );
        var store = new UiPreferencesStore( Paths, authored );
        var changed = authored.WithOverride( ToolbarLayout.Simple, ToolbarLayoutSetting.Presets, false );

        Assert.True( store.Save( changed )
            .Success );

        var restored = store.Load( );

        Assert.True( restored.Restored );
        Assert.False( restored.Toolbar.LayoutOverrides!.Simple!.Presets );
        Assert.False( new UiPreferencesStore( Paths, authored.WithOverride( ToolbarLayout.Simple, ToolbarLayoutSetting.Presets, true ) ).Load( )
            .Restored );
    }
}
