#pragma warning disable CA1416
using System.Diagnostics;
using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

public sealed class ConfigurationPathIdentityTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-review-" ).FullName;

    private readonly ITestOutputHelper _out;

    public ConfigurationPathIdentityTests( ITestOutputHelper output ) => _out = output;

    private AppPaths Paths => new( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root, Path.Combine( _root, "data" ) );

    private string WritePrimary( string json )
    {
        var path = Paths.Config;
        Directory.CreateDirectory( Path.GetDirectoryName( path )! );
        File.WriteAllText( path, json );

        return path;
    }

    [Fact]
    public void ChosenConfigSymlinkIsRefusedOnReadAndWrite( )
    {
        var real = Path.Combine( _root, "dotfiles", "config.json" );
        Directory.CreateDirectory( Path.GetDirectoryName( real )! );
        File.WriteAllText( real, "{\"drawing\":{\"fontSize\":30}}" );
        Directory.CreateDirectory( Path.GetDirectoryName( Paths.Config )! );
        File.CreateSymbolicLink( Paths.Config, real );
        var loaded = new ConfigurationStore( Paths ).Load( );
        _out.WriteLine( string.Join( ",", loaded.Issues ) + " fontSize=" + loaded.Config.Drawing.FontSize );
        Assert.True( loaded.HasFileError );
        Assert.Equal( SettingsError.SymbolicLink, loaded.FileIssue!.Error );
        var changed = loaded with { Config = loaded.Config with { Drawing = loaded.Config.Drawing with { FontSize = 32 } } };
        Assert.False( new ConfigurationStore( Paths ).SaveSnapshot( changed ).Success );

        Assert.NotNull( new FileInfo( Paths.Config ).LinkTarget );
        Assert.Equal( "{\"drawing\":{\"fontSize\":30}}", File.ReadAllText( real ) );
    }

    [Theory]
    [InlineData( "644" )]
    [InlineData( "640" )]
    [Trait( "Category", "Unix" )]
    public void SavePreservesExistingMode( string octal )
    {
        var path = WritePrimary( "{}" );
        File.SetUnixFileMode( path, ( UnixFileMode ) Convert.ToInt32( octal, 8 ) );
        Assert.True( new ConfigurationStore( Paths ).Save( new( ) )
            .Success );

        var mode = File.GetUnixFileMode( path );
        _out.WriteLine( Convert.ToString( ( int ) mode, 8 ) );
        Assert.Equal( ( UnixFileMode ) Convert.ToInt32( octal, 8 ), mode );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
