using System.Runtime.Versioning;
using System.Text.Json;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;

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

    [Fact]
    public void RegionAliasReportsTheLiveDestinationAndItsRefusal( )
    {
        var config = new AppConfig { Capture = new( ) { CopyToClipboard = false } };
        var text = UiText.English;
        var catalogue = new CommandCatalog( config, text.Commands, text.Drag );

        var listing = CommandListing.Describe( catalogue, text, config, name => name == CommandNames.CaptureFileRegion ? "Busy" : null );

        var region = Assert.Single( listing.Commands, command => command.Name == "capture_region" );
        Assert.Equal( catalogue.Get( CommandNames.CaptureFileRegion ).Id.Value, region.Id );
        Assert.False( region.Available );
        Assert.Equal( "Busy", region.Reason );
    }

    [Theory]
    [InlineData( "rename_scene" )]
    [InlineData( "rename_board" )]
    public void CatalogueDescribesRenameAsOptionalText( string name )
    {
        var config = new AppConfig( );
        var text = UiText.English;
        var catalogue = new CommandCatalog( config, text.Commands, text.Drag );

        var listing = CommandListing.Describe( catalogue, text, config );

        var command = Assert.Single( listing.Commands, row => row.Name == name );
        Assert.True( command.TakesValue );
        Assert.False( command.RequiresValue );
        Assert.Equal( "text", command.ValueKind );
    }
}
