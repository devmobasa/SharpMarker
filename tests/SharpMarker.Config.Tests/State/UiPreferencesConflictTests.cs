using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

/// <summary>
/// The overlay owns its remembered choices and writes them whole. A file that changed since this store last read or wrote it, from
/// outside or by a write whose publication was not confirmed, is written over by the next save, rather than refusing every save until the
/// app restarts.
/// </summary>
public sealed class UiPreferencesConflictTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-next-ui-conflict-" ).FullName;

    private AppPaths Paths => new( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root, Path.Combine( _root, "data" ) );

    [Fact]
    public void ASaveAfterTheFileChangedOutsideWritesOverIt( )
    {
        var store = new UiPreferencesStore( Paths, new( ) );
        Assert.True( store.Save( new( ) { PositionX = 0.25f } )
            .Success );

        File.WriteAllText( Paths.Ui, File.ReadAllText( Paths.Ui ).Replace( "0.25", "0.5", StringComparison.Ordinal ) );

        Assert.True( store.Save( new( ) { PositionX = 0.75f } )
            .Success );
        Assert.Equal( 0.75f, new UiPreferencesStore( Paths, new( ) ).Load( ).Toolbar.PositionX );
    }

    [Fact]
    public void ASaveAfterOneWhoseFlushFailedWritesAgain( )
    {
        var failFlush = false;
        var files = FileOperations.Durable with { FlushDirectory = directory => Flush( directory, ref failFlush ) };
        var store = new UiPreferencesStore( Paths, new( ), files );
        Assert.True( store.Save( new( ) { PositionX = 0.25f } )
            .Success );

        failFlush = true;
        Assert.Equal( SettingsError.Io, store.Save( new( ) { PositionX = 0.5f } )
            .Error );

        Assert.True( store.Save( new( ) { PositionX = 0.75f } )
            .Success );
        Assert.Equal( 0.75f, new UiPreferencesStore( Paths, new( ) ).Load( ).Toolbar.PositionX );
    }

    /// <summary>Flushes <paramref name="directory"/>, or fails once after the rename, as a full disk can, when <paramref name="fail"/> asks.</summary>
    private static void Flush( string directory, ref bool fail )
    {
        if ( fail )
        {
            fail = false;

            throw new IOException( "Flush failed" );
        }

        FileOperations.Durable.FlushDirectory( directory );
    }

    public void Dispose( ) => Directory.Delete( _root, true );
}
