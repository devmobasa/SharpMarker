using System.Runtime.Versioning;
using System.Text.Json;

namespace SharpMarker.App.Tests;

[SupportedOSPlatform( "linux" )]
public sealed class CommandListingTests : IDisposable
{
    private readonly CommandLineTests _cli = new( );

    public void Dispose( ) => _cli.Dispose( );

    [Fact]
    public async Task JsonCommandListingDescribesValuesAndEffectiveKeysWithoutADaemon( )
    {
        CommandLineTests.WriteConfig( _cli.Paths.Config, """{"schemaVersion":1,"keybindings":{"zoom.toggle-freeze":["Ctrl+F12"]}}""" );

        var result = await _cli.Run( "--list-commands", "--json" );

        Assert.Equal( 0, result.ExitCode );
        using var json = JsonDocument.Parse( result.Output );
        Assert.Equal( 1, json.RootElement.GetProperty( "version" ).GetInt32( ) );
        var rows = json.RootElement.GetProperty( "commands" ).EnumerateArray( ).ToArray( );
        var board = Assert.Single( rows, row => row.GetProperty( "name" ).GetString( ) == "palette_board" );
        Assert.Equal( "palette.palette-board", board.GetProperty( "id" ).GetString( ) );
        Assert.Equal( "board", board.GetProperty( "valueKind" ).GetString( ) );
        Assert.True( board.GetProperty( "requiresValue" ).GetBoolean( ) );
        Assert.Equal( JsonValueKind.Null, board.GetProperty( "available" ).ValueKind );
        Assert.NotEmpty( board.GetProperty( "keywords" ).GetString( )! );
        Assert.NotEmpty( board.GetProperty( "category" ).GetString( )! );
        var freeze = Assert.Single( rows, row => row.GetProperty( "name" ).GetString( ) == "toggle_freeze" );
        Assert.False( freeze.GetProperty( "requiresValue" ).GetBoolean( ) );
        Assert.NotEmpty( freeze.GetProperty( "defaultKeys" ).EnumerateArray( ) );
        Assert.Equal( "Ctrl+F12", Assert.Single( freeze.GetProperty( "currentKeys" ).EnumerateArray( ) ).GetString( ) );
        Assert.False( Directory.Exists( _cli.Paths.StateDirectory ) );
    }
}
