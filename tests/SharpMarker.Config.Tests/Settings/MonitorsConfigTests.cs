using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

/// <summary>Use several monitors and the monitors' roles, as the configuration file stores them.</summary>
public sealed class MonitorsConfigTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-next-monitors-" ).FullName;

    [Fact]
    public void SeveralMonitorsStayOffByDefault( )
    {
        var overlay = new AppConfig( ).Overlay;

        Assert.False( overlay.UseSeveralMonitors );
        Assert.False( overlay.Monitors.IncludeNew );
        Assert.Empty( overlay.Monitors.Roles );
    }

    [Fact]
    public void RolesKeepTheirStoredNamesThroughSaving( )
    {
        var store = Store( );
        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
        File.WriteAllText( store.WritePath, """
                                            {"overlay":{"useSeveralMonitors":true,"monitors":{"includeNew":true,"roles":[{"name":"left","output":"DP-1"},
                                            {"name":"projector","make":"Epson","model":"EB-W49"}]}}}
                                            """ );

        var loaded = store.Load( );
        Assert.Empty( loaded.Issues );
        Assert.True( loaded.Config.Overlay.UseSeveralMonitors );
        Assert.True( loaded.Config.Overlay.Monitors.IncludeNew );
        Assert.NotEqual( loaded.Config.Overlay.Monitors, loaded.Config.Overlay.Monitors with { IncludeNew = false } );
        Assert.Equal( ["left", "projector"], loaded.Config.Overlay.Monitors.Roles.Select( role => role.Name ) );

        var written = JsonNode.Parse( ConfigurationStore.Format( loaded.Config ) )!["overlay"]!;
        Assert.True( written["useSeveralMonitors"]!.GetValue<bool>( ) );
        Assert.True( written["monitors"]!["includeNew"]!.GetValue<bool>( ) );
        Assert.Equal( "DP-1", written["monitors"]!["roles"]![0]!["output"]!.GetValue<string>( ) );
        Assert.Equal( "EB-W49", written["monitors"]!["roles"]![1]!["model"]!.GetValue<string>( ) );
    }

    [Fact]
    public void RolesWithoutANameOrARuleAreDroppedAndATakenNameIsKeptOnce( )
    {
        var settings = new MonitorsConfig
        {
            Roles =
            [
                new( ) { Name = "left", Output = "DP-1" }, new( ) { Name = "", Output = "DP-2" }, new( ) { Name = "make only", Make = "Dell" },
                new( ) { Name = "left", Output = "HDMI-A-1" }, new( ) { Name = "right", Make = "Dell", Model = "U2720Q" }
            ]
        };

        var normalized = settings.Normalize( );

        Assert.Equal( ["left", "right"], normalized.Roles.Select( role => role.Name ) );
        Assert.Equal( "DP-1", normalized.Roles[0].Output );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );

    private ConfigurationStore Store( ) =>
        new( new AppPaths( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root, Path.Combine( _root, "data" ) ), null, null );
}
