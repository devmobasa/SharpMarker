namespace SharpMarker.Config.Tests;

public sealed class ConfigurationNoFollowTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AFileReplacedByALinkAfterStoreConstructionIsNeverReadOrWritten( bool save )
    {
        var root = Directory.CreateTempSubdirectory( "config-no-follow-" );
        try
        {
            var paths = AppPaths.ForProfile( root.FullName );
            Directory.CreateDirectory( Path.GetDirectoryName( paths.Config )! );
            var target = Path.Combine( root.FullName, "source-session.json" );
            const string original = """{"drawing":{"fontSize":33},"boards":[],"version":8}""";
            File.WriteAllText( target, original );
            File.WriteAllText( paths.Config, "{}" );
            var store = new ConfigurationStore( paths );
            File.Delete( paths.Config );
            File.CreateSymbolicLink( paths.Config, target );

            if ( save )
            {
                Assert.Equal( SettingsError.SymbolicLink, store.Save( new( ) ).Error );
                Assert.Equal( SettingsError.SymbolicLink, store.SaveSnapshot( store.Load( ) ).Error );
            }
            else
            {
                var loaded = store.Load( );

                Assert.Equal( SettingsError.SymbolicLink, loaded.FileIssue!.Error );
                Assert.Null( loaded.ReadPath );
            }

            Assert.Equal( original, File.ReadAllText( target ) );
            Assert.NotNull( new FileInfo( paths.Config ).LinkTarget );
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }
}
