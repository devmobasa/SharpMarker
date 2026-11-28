using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Styles;

namespace SharpMarker.Services.Tests;

public sealed class StyleLibraryFailureTests
{
    [Fact]
    public void ConcurrentLibrariesRefuseStaleWritesAndFutureSchemasRemainUntouched( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-style-conflict-" );
        try
        {
            var path = Path.Combine( root.FullName, "styles.json" );
            var first = new StyleLibraryStore( path );
            var stale = new StyleLibraryStore( path );
            var loaded = first.Load( );
            var older = stale.Load( );
            Assert.True( first.Save( loaded.Value!, loaded.Version )
                .Success );

            Assert.Equal( SettingsError.Conflict, stale.Save( older.Value!, older.Version )
                .Error );

            const string future = "{\"schemaVersion\":999,\"presets\":[],\"palettes\":[]}";
            File.WriteAllText( path, future );
            var unsupported = new StyleLibraryStore( path );
            Assert.Equal( SettingsError.UnsupportedSchema, unsupported.Load( )
                .Error );

            Assert.Equal( SettingsError.UnsupportedSchema, unsupported.Save( StyleLibrary.BuiltIns )
                .Error );

            Assert.Equal( future, File.ReadAllText( path ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void FailedPublicationLeavesTheLiveLibraryAndNoTemporaryFile( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-style-atomic-" );
        try
        {
            var path = Path.Combine( root.FullName, "styles.json" );
            var first = new StyleLibraryStore( path );
            Assert.True( first.Save( StyleLibrary.BuiltIns )
                .Success );

            var before = File.ReadAllBytes( path );
            var files = FileOperations.Durable with { Move = ( _, _, _ ) => throw new IOException( "Injected publish failure" ) };
            var failing = new StyleLibraryStore( path, files );
            var loaded = failing.Load( );
            Assert.Equal( SettingsError.Io, failing.Save( loaded.Value! )
                .Error );

            Assert.Equal( before, File.ReadAllBytes( path ) );
            Assert.Empty( Directory.GetFiles( root.FullName, "*.tmp-*" ) );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
