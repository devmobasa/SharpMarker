#pragma warning disable CA1416
using System.Diagnostics;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

public sealed class ConfigurationValueRecoveryTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-review-" ).FullName;

    private readonly ITestOutputHelper _out;

    public ConfigurationValueRecoveryTests( ITestOutputHelper output ) => _out = output;

    private AppPaths Paths => new( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root, Path.Combine( _root, "data" ) );

    private string WritePrimary( string json )
    {
        var path = Paths.Config;
        Directory.CreateDirectory( Path.GetDirectoryName( path )! );
        File.WriteAllText( path, json );

        return path;
    }

    [Theory]
    [InlineData( "{\"drawing\":{\"fontSize\":30,\"fontFamily\":null}}" )]
    [InlineData( "{\"drawing\":{\"fontSize\":30},\"capture\":{\"format\":null}}" )]
    [InlineData( "{\"drawing\":{\"fontSize\":30},\"capture\":{\"screenshotDirectory\":null}}" )]
    [InlineData( "{\"drawing\":{\"fontSize\":30},\"daemon\":{\"activationSignal\":null}}" )]
    [InlineData( "{\"drawing\":{\"fontSize\":30},\"toolbar\":{\"hiddenItems\":null}}" )]
    [InlineData( "{\"drawing\":{\"fontSize\":30},\"keybindings\":{\"tool.pen\":null}}" )]
    [InlineData( "{\"drawing\":{\"fontSize\":30},\"drawing2\":1}" )]
    [InlineData( "{\"drawing\":{\"fontSize\":30},\"Toolbar\":{\"PositionX\":0.2}}" )]
    public void BadKeysDoNotDiscardGoodKeys( string json )
    {
        WritePrimary( json );
        var loaded = new ConfigurationStore( Paths ).Load( );
        _out.WriteLine( string.Join( ",", loaded.Issues ) + " fontSize=" + loaded.Config.Drawing.FontSize );
        Assert.NotEmpty( loaded.Issues );
        Assert.All( loaded.Issues, issue => Assert.NotNull( issue.Key ) );
        Assert.Equal( 30, loaded.Config.Drawing.FontSize );
    }

    [Fact]
    public void CaseDuplicateCommandIds( )
    {
        WritePrimary( "{\"drawing\":{\"fontSize\":30},\"keybindings\":{\"tool.pen\":[\"P\"],\"TOOL.PEN\":[\"Q\"]}}" );
        var loaded = new ConfigurationStore( Paths ).Load( );
        Assert.Equal( 30, loaded.Config.Drawing.FontSize );
        Assert.Equal( "Q", Assert.Single( loaded.Config.Keybindings[new( "tool.pen" )] ) );
        Assert.Equal( SettingsError.DuplicateKey, Assert.Single( loaded.Issues )
            .Error );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );

    [Fact]
    public void OverflowFloatFallsBackOnlyForThatKey( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-overflow-" ).FullName;

        try
        {
            var paths = new AppPaths( root + "/s", root + "/c", root, root + "/d" );
            Directory.CreateDirectory( Path.GetDirectoryName( paths.Config )! );
            File.WriteAllText( paths.Config, "{\"drawing\":{\"fontSize\":1e39,\"defaultThickness\":10}}" );
            var loaded = new ConfigurationStore( paths ).Load( );
            Assert.Equal( 20, loaded.Config.Drawing.FontSize );
            Assert.Equal( 10, loaded.Config.Drawing.DefaultThickness );
            Assert.Equal( SettingsError.InvalidValue, Assert.Single( loaded.Issues )
                .Error );
        }
        finally
        {
            Directory.Delete( root, true );
        }
    }
}
