using System.Globalization;
using System.Text.Json;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Services.Tests;

public sealed class DoctorJsonTests
{
    [Fact]
    public void TheWireShapeUsesCamelCaseMembersAndKebabCaseValues( )
    {
        using var json = JsonDocument.Parse( JsonSerializer.Serialize( DoctorSamples.Report( ), DoctorJson.Default.DoctorReport ) );
        var root = json.RootElement;

        Assert.Equal( ["schema", "generated", "build", "desktop", "wayland", "portals", "tools", "background", "hyprlandKeys", "paths",
            "language", "commandsReceived", "performance", "unfinishedRecordings"], Members( root ) );
        Assert.Equal( ["buckets", "budgetMs", "readyMs", "firstShownMs"], Members( At( root, "performance" ) ) );
        Assert.Equal( ["state", "entries"], Members( At( root, "commandsReceived" ) ) );
        Assert.Equal( ["version", "commit", "runtimeIdentifier", "nativeAot", "runtime", "executable"], Members( At( root, "build" ) ) );
        Assert.Equal( ["interface", "version", "need", "features"], Members( At( root, "wayland", "protocols", "0" ) ) );
        Assert.Equal( ["tray", "daemon", "service"], Members( At( root, "background" ) ) );
        Assert.Equal( ["id", "path", "exists", "folder", "bytes", "modified"], Members( At( root, "paths", "0" ) ) );
        Assert.Equal( ["state", "detail", "keys"], Members( At( root, "hyprlandKeys" ) ) );
        Assert.Equal( ["command", "chord", "bind", "yours"], Members( At( root, "hyprlandKeys", "keys", "0" ) ) );

        Assert.Equal( 1, At( root, "schema" ).GetInt32( ) );
        Assert.Equal( "2026-10-29T09:30:15+00:00", Text( root, "generated" ) );
        Assert.Equal( "hyprland", Text( root, "desktop", "compositor", "kind" ) );
        Assert.Equal( "reached", Text( root, "wayland", "reach" ) );
        Assert.Equal( "ext_image_copy_capture_manager_v1", Text( root, "wayland", "protocols", "2", "interface" ) );
        Assert.Equal( JsonValueKind.Null, At( root, "wayland", "protocols", "2", "version" ).ValueKind );
        Assert.Equal( "optional", Text( root, "wayland", "protocols", "2", "need" ) );
        Assert.Equal( "screen-capture", Text( root, "wayland", "protocols", "2", "features", "0" ) );
        Assert.Equal( "missing", Text( root, "tools", "1", "state" ) );
        Assert.Equal( "deu", Text( root, "tools", "0", "missingLanguages", "0" ) );
        Assert.Equal( "not-installed", Text( root, "background", "service", "desktopEntry" ) );
        Assert.Equal( 4242, At( root, "background", "daemon", "processId" ).GetInt32( ) );
        Assert.Equal( "state-folder", Text( root, "paths", "1", "id" ) );
        Assert.Equal( "zh-CN", Text( root, "language", "code" ) );
        Assert.Equal( "read", Text( root, "hyprlandKeys", "state" ) );
        Assert.Equal( "present.toggle-help", Text( root, "hyprlandKeys", "keys", "0", "command" ) );
        Assert.Equal( "F1", Text( root, "hyprlandKeys", "keys", "0", "chord" ) );
        Assert.Equal( "exec kitty", Text( root, "hyprlandKeys", "keys", "0", "bind" ) );
        Assert.True( At( root, "hyprlandKeys", "keys", "1", "yours" ).GetBoolean( ) );
    }

    [Fact]
    public void SettingsReadsBackWhatTheExecutableWrote( )
    {
        var report = DoctorSamples.Report( );

        var read = DoctorReportReader.Parse( JsonSerializer.Serialize( report, DoctorJson.Default.DoctorReport ) );

        Assert.NotNull( read );
        Assert.Equal( DoctorSamples.Text( report ), DoctorSamples.Text( read ) );
    }

    [Theory]
    [InlineData( "not json" )]
    [InlineData( "{}" )]
    public void AnythingButThisSchemaIsRefused( string json )
    {
        Assert.Null( DoctorReportReader.Parse( json ) );
    }

    [Fact]
    public void AnotherSchemaVersionIsRefused( )
    {
        var json = JsonSerializer.Serialize( DoctorSamples.Report( ) with { Schema = 2 }, DoctorJson.Default.DoctorReport );

        Assert.Null( DoctorReportReader.Parse( json ) );
    }

    /// <summary>Follows member names and array positions from <paramref name="element"/>.</summary>
    private static JsonElement At( JsonElement element, params string[] path )
    {
        foreach ( var step in path )
        {
            element = Step( element, step );
        }

        return element;
    }

    private static JsonElement Step( JsonElement element, string step ) =>
        element.ValueKind == JsonValueKind.Array ? element[int.Parse( step, CultureInfo.InvariantCulture )] : element.GetProperty( step );

    private static string? Text( JsonElement element, params string[] path ) => At( element, path ).GetString( );

    private static IEnumerable<string> Members( JsonElement element ) => element
        .EnumerateObject( )
        .Select( member => member.Name );
}
