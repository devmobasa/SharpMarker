using System.Text.Json;
using SharpMarker.App;

namespace SharpMarker.App.Tests;

public sealed partial class CliMannersTests
{
    [Theory]
    [InlineData( "--list-commands", "commands", "name", "toggle_freeze" )]
    [InlineData( "--list-languages", "languages", "code", "zh-CN" )]
    public async Task ListingJsonCarriesAVersionAndCatalogueEntries( string command, string collection, string key, string value )
    {
        var result = await _cli.Run( command, "--json" );

        Assert.Equal( 0, result.ExitCode );
        Assert.Empty( result.Error );
        Assert.Single( result.Output.TrimEnd( ).Split( '\n' ) );
        using var report = JsonDocument.Parse( result.Output );
        Assert.Equal( 1, report.RootElement.GetProperty( "version" ).GetInt32( ) );
        Assert.Contains( report.RootElement.GetProperty( collection ).EnumerateArray( ), entry => entry.GetProperty( key ).GetString( ) == value );
        Assert.False( Directory.Exists( _cli.Paths.StateDirectory ) );
    }

    [Fact]
    public async Task SessionInfoJsonReportsThePathAndAnAbsentSession( )
    {
        var result = await _cli.Run( "--session-info", "--json" );

        Assert.Equal( 0, result.ExitCode );
        using var report = JsonDocument.Parse( result.Output );
        Assert.Equal( 1, report.RootElement.GetProperty( "version" ).GetInt32( ) );
        Assert.Equal( _cli.Paths.DefaultSession, report.RootElement.GetProperty( "path" ).GetString( ) );
        Assert.Equal( "no-file", report.RootElement.GetProperty( "state" ).GetString( ) );
        Assert.False( Directory.Exists( _cli.Paths.StateDirectory ) );
    }

    [Theory]
    [InlineData( "--toogle", "usage", 2, "--toggle" )]
    [InlineData( "--toggle", "not-running", 3, "wayscriber --daemon" )]
    public async Task JsonErrorsAreOneObjectOnStandardOutput( string command, string code, int exit, string next )
    {
        var result = await _cli.Run( command, "--json" );

        Assert.Equal( exit, result.ExitCode );
        Assert.Empty( result.Error );
        using var report = JsonDocument.Parse( result.Output );
        Assert.Equal( code, report.RootElement.GetProperty( "code" ).GetString( ) );
        Assert.Contains( next, report.RootElement.GetProperty( "message" ).GetString( ) );
    }

    [Fact]
    public async Task UnreadableSessionInfoJsonReportsTheFailureWithoutAPartialListing( )
    {
        CommandLineTests.WriteConfig( _cli.Paths.DefaultSession, "broken root" );

        var result = await _cli.Run( "--session-info", "--json" );

        Assert.Equal( 1, result.ExitCode );
        Assert.Empty( result.Error );
        using var report = JsonDocument.Parse( result.Output );
        Assert.Equal( "refused", report.RootElement.GetProperty( "code" ).GetString( ) );
        Assert.Contains( "the file is not valid JSON", report.RootElement.GetProperty( "message" ).GetString( ) );
    }

    [Fact]
    public void JsonForATerminalIsIndented( )
    {
        using var output = new StringWriter( );

        CliOutput.Write( output, new CliSuccess( ), context => context.CliSuccess, indented: true );

        Assert.Contains( "\n  \"version\": 1", output.ToString( ) );
    }
}
