using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class ConfigurationFileSafetyTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-config-recheck-" ).FullName;

    private AppPaths Paths => new( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root, Path.Combine( _root, "data" ) );

    [Theory]
    [InlineData( "\"1\"" )]
    [InlineData( "1.0" )]
    [InlineData( "null" )]
    public void MalformedSchemaCanBeRepairedButFutureIntegerCannot( string version )
    {
        Directory.CreateDirectory( Path.GetDirectoryName( Paths.Config )! );
        File.WriteAllText( Paths.Config, "{\"schemaVersion\":" + version + ",\"drawing\":{\"fontSize\":30}}" );
        var store = new ConfigurationStore( Paths );
        var loaded = store.Load( );
        Assert.Contains( loaded.Issues, issue => issue.Error == SettingsError.InvalidJson );
        Assert.True( store.SaveSnapshot( loaded )
            .Success );

        File.WriteAllText( Paths.Config, "{\"schemaVersion\":3000000000}" );
        var original = File.ReadAllBytes( Paths.Config );
        Assert.Equal( SettingsError.UnsupportedSchema, store.SaveSnapshot( store.Load( ) )
            .Error );

        Assert.Equal( original, File.ReadAllBytes( Paths.Config ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void PermissionFailureIsIo( )
    {
        Assert.SkipWhen( LinuxFileStatus.OfLink( _root )?.UserId == 0, "Root bypasses directory execute permissions." );
        var folder = Directory.CreateDirectory( Path.Combine( _root, "locked" ) ).FullName;

        var path = Path.Combine( folder, "config.json" );
        File.WriteAllText( path, "{}" );
        File.SetUnixFileMode( folder, UnixFileMode.UserRead | UnixFileMode.UserWrite );
        try
        {
            var store = new ConfigurationStore( Paths, path );
            Assert.Contains( store.Load( )
                .Issues, issue => issue.Error == SettingsError.Io );
        }
        finally
        {
            File.SetUnixFileMode( folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }
    }

    [Fact]
    public void DanglingConfigLinksCannotCreateDestinationFolders( )
    {
        var link = Path.Combine( _root, "linked.json" );
        var missingFolder = Path.Combine( _root, "not-cloned", "dotfiles" );
        File.CreateSymbolicLink( link, Path.Combine( missingFolder, "config.json" ) );
        var linked = new ConfigurationStore( Paths, link );
        var loaded = linked.Load( );
        Assert.Contains( loaded.Issues, issue => issue.Error == SettingsError.SymbolicLink );
        Assert.Equal( SettingsError.SymbolicLink, linked.SaveSnapshot( loaded )
            .Error );

        Assert.Equal( SettingsError.SymbolicLink, linked.Save( new( ) )
            .Error );

        Assert.False( Directory.Exists( Path.Combine( _root, "not-cloned" ) ) );
        Assert.NotNull( new FileInfo( link ).LinkTarget );
    }

    [Fact]
    [Trait( "Category", "Unix" )]
    public void NewConfigFilesAreCreatedWithSixHundredMode( )
    {
        var store = new ConfigurationStore( Paths );
        Assert.True( store.Save( new( ) )
            .Success );

        Assert.Equal( UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode( store.WritePath ) );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
