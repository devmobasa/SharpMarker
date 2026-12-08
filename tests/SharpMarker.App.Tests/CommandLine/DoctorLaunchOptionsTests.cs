using System.Text.Json;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Integration;

namespace SharpMarker.App.Tests;

public sealed class DoctorLaunchOptionsTests
{
    [Fact]
    public void DoctorPrintsTextAndJsonOnlyWithTheJsonFlag( )
    {
        var text = LaunchOptions.Parse( ["--doctor"] );
        var json = LaunchOptions.Parse( ["--json", "--doctor"] );

        Assert.Equal( (true, false), (text.Doctor, text.Json) );
        Assert.Equal( (true, true), (json.Doctor, json.Json) );
    }

    [Fact]
    public void JsonAloneIsRefused( )
    {
        var error = Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--json"] ) );

        Assert.Equal( "Use --json with --doctor, a listing, or a daemon control request.", error.Message );
    }

    [Theory]
    [InlineData( "--active" )]
    [InlineData( "--daemon" )]
    [InlineData( "--toggle" )]
    [InlineData( "--about" )]
    [InlineData( "--check-update" )]
    [InlineData( "--print-config" )]
    [InlineData( "--list-commands" )]
    [InlineData( "--service-status" )]
    [InlineData( "--verbose" )]
    public void DoctorStandsAlone( string other )
    {
        var error = Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--doctor", other] ) );

        Assert.Equal( "--doctor can be combined only with --json.", error.Message );
    }

    [Fact]
    public void TheJsonKeepsChordsAndNonAsciiPathsReadable( )
    {
        var json = DoctorCommand.Json( ReadableReport( ) );

        Assert.Contains( "\"chord\": \"Ctrl+F1\"", json );
        Assert.Contains( "\"path\": \"~/会话.wayscriber\"", json );
        Assert.Equal( "Ctrl+F1", JsonSerializer.Deserialize( json, DoctorJson.Default.DoctorReport )!.HyprlandKeys.Keys[0].Chord );
    }

    [Fact]
    public void TheReportExplainsEveryGlobalTheConnectionBinds( )
    {
        Assert.Equal( WaylandGlobals.Bound.Order( StringComparer.Ordinal ), WaylandProtocolCatalog.Interfaces.Order( StringComparer.Ordinal ) );
    }

    private static DoctorReport ReadableReport( ) => new( 1, DateTimeOffset.UnixEpoch, new( "0.1.0", null, "linux-x64", true, ".NET", null ),
        new( null, null, null, null ), new( DoctorReach.Unset, null, [] ), new( DoctorReach.Unset, null, [] ), [],
        new( new( DoctorReach.Unset, null, null ), new( false, null, null ),
            new( SetupFileState.NotInstalled, SetupFileState.NotInstalled, null, null, null ) ),
        new( DoctorHyprlandState.Read, null, [new( "present.toggle-help", "Ctrl+F1", "exec kitty", false )] ),
        [new( DoctorPathId.Session, "~/会话.wayscriber", false, false, null, null )], new( UiLanguageNames.English, UiLanguageNames.Automatic, null, null ) );
}
